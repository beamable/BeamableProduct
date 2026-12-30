using Beamable.Server;
using cli.Commands.Project;
using cli.Services;
using cli.Utils;
using CliWrap;
using System.Xml.Linq;
using Microsoft.Build.Evaluation;

namespace cli.Deployment.Services;

/// <summary>State shared by the builds of one local plan only.</summary>
internal sealed class DeploymentBuild
{
    internal const string PortalProperty = "BeamPreventPortalExtensionClients";
    private const string PortalTarget = "GeneratePortalExtensionClients";
    private const string StopReason = "Stopped service to generate Release Plan.";
    internal bool DeferPortalClients { get; }
    private readonly Dictionary<string, string> _specifications = new();
    internal IReadOnlyDictionary<string, string> Specifications => _specifications;
    private readonly int _serviceCount;
    private bool _allHostSpecsReady;
    private readonly List<BeamoServiceDefinition> _services;
    private readonly List<string> _clientSources;
    private readonly List<HostProject> _projects = new();
    private readonly List<HostProject> _releaseReferences = new();
    private readonly SemaphoreSlim _writers = new(1, 1);

    // A previous runtime, a custom output layout or an explicit opt-out can require the original run.
    internal record HostProject(string Id, string Project, string Framework)
    {
        internal string Spec(string configuration) => Path.Combine(Path.GetDirectoryName(Project), "bin",
            configuration, Framework, Beamable.Common.Constants.OPEN_API_FILE_NAME);
    }

    // Unknown extensions and filtered plans with dependencies outside the selection stay MSBuild-owned.
    private static HashSet<string> PortalDependencies(BeamoLocalManifest manifest, List<BeamoServiceDefinition> selected)
    {
        var extensions = manifest.ServiceDefinitions.Where(d => d.Protocol == BeamoProtocolType.PortalExtension && d.IsLocal)
            .Select(d => d.PortalExtensionDefinition).ToList();
        if (extensions.Any(e => e?.Properties == null)) return null;
        var dependencies = extensions.SelectMany(e => e.MicroserviceDependencies).ToHashSet();
        return dependencies.IsSubsetOf(selected.Select(d => d.BeamoId)) ? dependencies : null;
    }

    private static bool PortalDisabled(Project project) =>
        string.Equals(project.GetPropertyValue(PortalProperty), "true", StringComparison.OrdinalIgnoreCase);

    private static bool MissingImports(Project project)
    {
        var directory = project.GetPropertyValue("MSBuildProjectExtensionsPath").LocalizeSlashes();
        return !string.IsNullOrEmpty(directory) && !File.Exists(Path.Combine(
            Path.GetFullPath(directory, project.DirectoryPath), Path.GetFileName(project.FullPath) + ".nuget.g.targets"));
    }

    // The target name alone is insufficient. Older runtimes (including 7.2.3) always
    // invoke pe-client. Never add a second owner to a graph with an unknown hook.
    private static bool CanSuppressPortalTargets(Project project, HashSet<Project> visited)
    {
        if (!visited.Add(project)) return true;
        if (project.Targets.TryGetValue(PortalTarget, out var target) &&
            !string.Equals(target.Condition?.Trim(), $"'$({PortalProperty})' != 'true'", StringComparison.OrdinalIgnoreCase))
            return false;
        if (MissingImports(project) && project.GetItems("PackageReference").Count > 0) return false;
        foreach (var reference in project.GetItems("ProjectReference"))
        {
            var dependency = LoadedReference(project, reference);
            if (dependency == null || !CanSuppressPortalTargets(dependency, visited)) return false;
        }
        return true;
    }

    // Discovery runs before publish's implicit restore. On a fresh checkout the runtime target
    // may only become visible once NuGet writes the project's generated imports.
    internal static async Task RestorePortalImports(BeamoLocalManifest manifest, List<BeamoServiceDefinition> selected,
        string dotnet, string solution, CancellationToken token)
    {
        var dependencies = PortalDependencies(manifest, selected);
        if (dependencies == null || dependencies.Count == 0) return;

        var projects = selected.Select(s => manifest.HttpMicroserviceLocalProtocols[s.BeamoId].Metadata.msbuildProject);
        var clients = dependencies.Select(id => manifest.HttpMicroserviceLocalProtocols[id].Metadata.msbuildProject);
        if (!clients.Any(p => !PortalDisabled(p))) return;

        // Include references in the same scan. A shared project can also carry the portal target.
        token.ThrowIfCancellationRequested();
        var graph = new HashSet<Project>();
        void Collect(Project project)
        {
            if (!graph.Add(project)) return;
            foreach (var reference in project.GetItems("ProjectReference"))
                if (LoadedReference(project, reference) is { } dependency) Collect(dependency);
        }
        foreach (var project in projects) Collect(project);
        var refresh = graph.Where(MissingImports).ToHashSet();
        if (refresh.Count == 0) return;
        using var timing = PublishTiming.Start("portal.restore");
        // Reusable MSBuild workers can inherit the redirected streams and keep CliWrap
        // waiting for EOF long after the restore process has exited.
        var args = new List<string> { "restore", "-nodeReuse:false" };
        if (!string.IsNullOrEmpty(solution)) args.Add(solution);
        var result = await ExecuteBuild(Cli.Wrap(dotnet).WithArguments(args), timing, token);
        if (result.ExitCode != 0)
        {
            timing?.Finish("failed", "msbuild-owned");
            return; // Let publish run its normal configuration-specific restore and report any errors.
        }

        refresh.RemoveWhere(MissingImports);
        var visited = new HashSet<Project>();
        void Refresh(Project project)
        {
            if (!visited.Add(project)) return;
            token.ThrowIfCancellationRequested();
            if (refresh.Contains(project))
            {
                project.MarkDirty();
                project.ReevaluateIfNecessary();
            }

            // A collection also contains unrelated projects, including services outside the plan.
            foreach (var reference in project.GetItems("ProjectReference"))
                if (LoadedReference(project, reference) is { } dependency) Refresh(dependency);
        }

        foreach (var service in selected)
        {
            var protocol = manifest.HttpMicroserviceLocalProtocols[service.BeamoId];
            var project = protocol.Metadata.msbuildProject;
            Refresh(project);
            if (!refresh.Contains(project)) continue;

            // Discovery captured OutDir before NuGet imports could change it. Both fallback
            // federation reads and client generation must see the same path as a warm scan.
            var path = ProjectContextUtil.GetServiceOpenApiPath(project);
            if (path != protocol.ExpectedOpenApiDocPath) protocol.OpenApiDoc = null;
            service.OpenApiPath = protocol.ExpectedOpenApiDocPath = path;
        }
        timing?.Finish();
    }

    // Arbitrary MSBuild output may contain credentials. Only retain bounded diagnostic codes.
    private static async Task<CommandResult> ExecuteBuild(Command command, PublishTiming timing, CancellationToken token)
    {
        command = command.WithValidation(CommandResultValidation.None);
        if (timing == null) return await command.ExecuteAsync(token);

        var codes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        void Capture(string line)
        {
            if (codes.Count >= 12) return;
            var match = System.Text.RegularExpressions.Regex.Match(line, @"\b(?:MSB|NU|CS|NETSDK)\d{4,5}\b");
            if (match.Success) codes.Enqueue(match.Value);
        }
        var process = command.WithStandardOutputPipe(PipeTarget.ToDelegate(Capture))
            .WithStandardErrorPipe(PipeTarget.ToDelegate(Capture)).ExecuteAsync(token);
        timing.Diagnostic($"pid={process.ProcessId} started");
        try
        {
            var result = await process;
            timing.Diagnostic($"exit={result.ExitCode} elapsed_ms={result.RunTime.TotalMilliseconds:F0} codes=[{string.Join(",", codes)}]");
            return result;
        }
        catch (OperationCanceledException)
        {
            timing.Finish("cancelled");
            throw;
        }
    }

    internal DeploymentBuild(BeamoLocalManifest manifest, List<BeamoServiceDefinition> selected)
    {
        _services = manifest.ServiceDefinitions;
        _serviceCount = selected.Count;
        var dependencies = PortalDependencies(manifest, selected);
        var unknown = dependencies == null;
        var clientReferences = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        _clientSources = new List<string>();
        foreach (var service in selected)
        {
            var project = manifest.HttpMicroserviceLocalProtocols[service.BeamoId].Metadata.msbuildProject;
            bool IsTrue(string key) => string.Equals(project.GetPropertyValue(key), "true", StringComparison.OrdinalIgnoreCase);
            if (dependencies?.Contains(service.BeamoId) == true && !PortalDisabled(project))
            {
                if (!project.Targets.ContainsKey(PortalTarget)) unknown = true;
                else _clientSources.Add(service.BeamoId);
            }

            if (!IsTrue("BeamPreventOapiGen"))
            {
                foreach (var reference in project.GetItems("ProjectReference"))
                    if (string.Equals(reference.GetMetadataValue("GenerateBeamClient"), "true", StringComparison.OrdinalIgnoreCase))
                        clientReferences.Add(reference.GetMetadataValue("FullPath"));
            }

            var framework = project.GetPropertyValue("TargetFramework");
            var directory = service.AbsoluteProjectDirectory;
            if (string.IsNullOrEmpty(framework) || string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(service.OpenApiPath) ||
                !string.IsNullOrEmpty(project.GetPropertyValue("TargetFrameworks")) ||
                !string.IsNullOrEmpty(project.GetPropertyValue("RuntimeIdentifier")))
            {
                PublishTiming.Skip("openapi.host_project", "unsupported-configuration", service.BeamoId);
                continue;
            }
            if (IsTrue("BeamPreventOapiGen") || File.Exists(Path.Combine(directory, "Properties", "launchSettings.json")))
            {
                PublishTiming.Skip("openapi.host_project", IsTrue("BeamPreventOapiGen") ? "hook-disabled" : "launch-profile", service.BeamoId);
                continue;
            }

            var host = new HostProject(service.BeamoId, service.AbsoluteProjectPath, framework);
            if (string.Equals(Path.GetFullPath(service.OpenApiPath), host.Spec("Debug"), StringComparison.Ordinal))
                _projects.Add(host);
            else PublishTiming.Skip("openapi.host_project", "custom-output", service.BeamoId);
        }

        if (!unknown && _clientSources.Count > 0)
        {
            var visited = new HashSet<Project>();
            unknown = selected.Any(s => !CanSuppressPortalTargets(
                manifest.HttpMicroserviceLocalProtocols[s.BeamoId].Metadata.msbuildProject, visited));
        }
        DeferPortalClients = !unknown;

        // The Unix publish consumes non-RID Release specs for marked C# references. Prepare
        // shared upstreams before consumers can race to run _BeamEnsureServiceOapi on a clean build.
        _releaseReferences.AddRange(_projects.Where(p => clientReferences.Contains(p.Project)));
    }

    internal Task PrepareCollectors(BeamoLocalManifest manifest, List<BeamoServiceDefinition> selected, CancellationToken token) =>
        DeploymentCollector.Prepare(selected.Select(s => manifest.HttpMicroserviceLocalProtocols[s.BeamoId].Metadata.msbuildProject),
            _projects.Count > 1, token);

    internal async Task PrepareReleaseReferences(string dotnet, int parallelism, CancellationToken token)
    {
        if (_releaseReferences.Count == 0 || !DeferPortalClients) return;
        // The runtime's normal ensure/generate targets remain active, including on fallback.
        var paths = await BuildHost(_releaseReferences, dotnet, parallelism, deferPortalClients: true, token, "Release");
        foreach (var upstream in _releaseReferences.Where(p => !paths.ContainsKey(p.Id)))
            Log.Warning($"Could not refresh the Release OpenAPI document for {upstream.Id}. The MSBuild client generator may use an older document at {upstream.Spec("Release")}.");
    }

    // When the graph cannot cover a project, its independent builds may still share bin/obj.
    // Docker work and reads in fully coordinated plans stay parallel.
    internal async Task<T> Fallback<T>(Func<Task<T>> work, CancellationToken token)
    {
        using var wait = PublishTiming.Start("fallback.queue_wait");
        await _writers.WaitAsync(token);
        try
        {
            wait?.Finish();
            return await work();
        }
        finally { _writers.Release(); }
    }

    internal Task<MicroserviceFederationsConfig> LoadFederations(BeamoServiceDefinition service, string framework,
        string dotnet, CancellationToken token)
    {
        async Task<MicroserviceFederationsConfig> Read()
        {
            if (_specifications.TryGetValue(service.BeamoId, out var path))
                PublishTiming.Skip("openapi.run_and_build", "fresh-host-spec", service.BeamoId);
            else
                path = await RunForSpec(service, framework, dotnet, token);

            return await PublishTiming.Measure("federation.read",
                () => BeamoServiceDefinition.ReloadFederationsData(path, service.BeamoId), service.BeamoId);
        }

        // A fallback run can rebuild references and rewrite their specs. Keep reads under
        // the same lock in mixed plans. The fully coordinated path has no more writers.
        return _allHostSpecsReady ? Read() : Fallback(Read, token);
    }

    private async Task<string> RunForSpec(BeamoServiceDefinition service, string framework,
        string dotnet, CancellationToken token)
    {
        var output = Path.Combine(service.AbsoluteProjectDirectory, "bin", "Release", framework, "unix-x64");
        var spec = Path.Combine(output, Beamable.Common.Constants.OPEN_API_FILE_NAME);
        var previous = File.GetLastWriteTimeUtc(spec);
        using var host = PublishTiming.Start("openapi.run_and_build", service.BeamoId);
        var env = new Dictionary<string, string>
        {
            ["DOTNET_WATCH_SUPPRESS_EMOJIS"] = "1",
            ["DOTNET_WATCH_RESTART_ON_RUDE_EDIT"] = "1",
            ["OPEN_API_OUTPUT_PATH"] = output,
            ["BEAM_STOP_SERVICE_REASON"] = StopReason,
            ["DOTNET_CLI_UI_LANGUAGE"] = "en",
            // `dotnet run` has no node reuse switch. A surviving worker would hold the redirected streams open.
            ["MSBUILDDISABLENODEREUSE"] = "1"
        };
        var args = new List<string> { "run", "--project", service.AbsoluteProjectPath };
        if (DeferPortalClients)
        {
            env[PortalProperty] = "true";
            args.Add($"-p:{PortalProperty}=true");
        }
        args.Add("--generate-oapi");
        var result = await Cli.Wrap(dotnet)
            .WithArguments(args)
            .WithEnvironmentVariables(env)
            .WithStandardOutputPipe(PipeTarget.ToDelegate(line => Log.Debug($"generate oapi service=[{service.BeamoId}] output=[{line}]")))
            .WithStandardErrorPipe(PipeTarget.ToDelegate(line => Log.Error($"generate oapi service=[{service.BeamoId}] error=[{line}]")))
            .WithValidation(CommandResultValidation.None)
            .ExecuteAsync(token);
        var fresh = result.ExitCode == 0 && IsFresh(spec, previous);
        host?.Finish(fresh ? "ok" : "failed");
        if (fresh)
        {
            // The explicit run writes to the Unix staging directory. Portal generation must
            // consume the same current document even when the Debug hook didn't run.
            _specifications.Add(service.BeamoId, spec);
            return spec;
        }

        // Older projects may use a custom OutDir. Preserve the path the original
        // deployment reader used if the explicit run didn't produce a current file.
        var separator = Path.DirectorySeparatorChar;
        var legacy = service.OpenApiPath?.Replace($"{separator}Debug{separator}{framework}{separator}",
            $"{separator}Release{separator}{framework}{separator}unix-x64{separator}");
        var fallback = File.Exists(legacy) ? legacy : spec;
        if (result.ExitCode != 0 || File.Exists(fallback))
            Log.Warning($"OpenAPI generation for {service.BeamoId} exited with code {result.ExitCode} without a verified document. Federation components from {fallback} may be incomplete or stale.");
        return fallback;
    }

    internal static bool IsFresh(string path, DateTime previous) =>
        File.Exists(path) && File.GetLastWriteTimeUtc(path) != previous;

    internal Task GenerateClients()
    {
        if (DeferPortalClients && _clientSources.Count > 0)
            return GeneratePortalExtensionClientsCommand.Generate(_services, _clientSources, Specifications);

        PublishTiming.Skip("portal.clients", DeferPortalClients ? "no-enabled-dependencies" : "msbuild-owned");
        return Task.CompletedTask;
    }

    private static Project LoadedReference(Project project, ProjectItem reference)
    {
        var path = reference.GetMetadataValue("FullPath");
        return string.IsNullOrEmpty(path) ? null :
            project.ProjectCollection.GetLoadedProjects(path).FirstOrDefault(p => p.FullPath == path);
    }

    // Any build can write into a Docker context, directly or through an imported package, and evaluating
    // the projects can't rule that out. Read every staged Release context first. A missing report needs a
    // publish followed immediately by Docker, so those pairs run alone. The Debug host build runs last.
    internal static async Task<BuildImageOutput[]> BuildStagedImages(int count, int parallelism,
        Func<int, Task> host, Func<int, Task<BuildImageOutput>> image, CancellationToken token,
        Func<int, bool> needsPublish = null)
    {
        token.ThrowIfCancellationRequested();
        var indices = Enumerable.Range(0, count).ToArray();
        var staged = indices.Where(i => needsPublish?.Invoke(i) != true).ToArray();
        using var phase = PublishTiming.Start("publish.images");
        var results = new BuildImageOutput?[count];
        var next = -1;
        var stopped = 0;
        async Task Worker()
        {
            try
            {
                while (Volatile.Read(ref stopped) == 0)
                {
                    token.ThrowIfCancellationRequested();
                    var slot = Interlocked.Increment(ref next);
                    if (slot >= staged.Length) return;
                    var index = staged[slot];
                    var report = await image(index);
                    results[index] = report;
                    if (!report.success) Interlocked.Exchange(ref stopped, 1);
                }
            }
            catch
            {
                Interlocked.Exchange(ref stopped, 1);
                throw;
            }
        }

        await Task.WhenAll(Enumerable.Range(0, Math.Min(staged.Length, parallelism)).Select(_ => Worker()));
        token.ThrowIfCancellationRequested();
        if (stopped == 0)
        {
            foreach (var index in indices.Except(staged))
            {
                var report = await image(index);
                token.ThrowIfCancellationRequested();
                results[index] = report;
                if (report.success) continue;
                stopped = 1;
                break;
            }
        }
        phase?.Finish(stopped == 0 ? "ok" : "failed");
        if (stopped == 0) await host(parallelism);
        token.ThrowIfCancellationRequested();
        return results.Where(r => r.HasValue).Select(r => r.Value).ToArray();
    }

    internal async Task PrepareHost(string dotnet, int parallelism, CancellationToken token)
    {
        if (_projects.Count == 0)
        {
            PublishTiming.Skip("openapi.host_build", "no-compatible-projects");
            return;
        }
        // When MSBuild owns the portal clients, its hook runs once per service in this build. Without the
        // shared build, every service would wait its turn for a separate run.
        var paths = await BuildHost(_projects, dotnet, parallelism, DeferPortalClients, token);
        foreach (var (id, path) in paths) _specifications.Add(id, path);
        _allHostSpecsReady = paths.Count == _serviceCount;
    }

    // One restore graph and one MSBuild invocation allow MSBuild to share project references.
    // The existing generate-oapi hook writes the host spec after building each service, including
    // upstream services whose generated clients are needed during downstream compilation.
    private static async Task<Dictionary<string, string>> BuildHost(
        IReadOnlyList<HostProject> projects, string dotnet, int parallelism, bool deferPortalClients,
        CancellationToken token, string configuration = "Debug")
    {
        var specs = new Dictionary<string, string>();
        var before = projects.ToDictionary(p => p.Id, p => File.GetLastWriteTimeUtc(p.Spec(configuration)));
        var file = Path.Combine(Path.GetTempPath(), $"beam-host-{Guid.NewGuid():N}.proj");
        var log = PublishTiming.Enabled ? file + ".json" : null;
        using var timing = PublishTiming.Start("openapi.host_build", configuration);
        try
        {
            var graph = new XElement("Project",
                new XElement("Import", new XAttribute("Project", "$(MSBuildToolsPath)/NuGet.targets")),
                new XElement("ItemGroup", projects.Select(p =>
                    new XElement("RestoreGraphProjectInputItems", new XAttribute("Include", Microsoft.Build.Evaluation.ProjectCollection.Escape(p.Project))))),
                new XElement("Target", new XAttribute("Name", "Build"),
                    new XElement("MSBuild", new XAttribute("Projects", "@(RestoreGraphProjectInputItems)"),
                        new XAttribute("Targets", "Build"), new XAttribute("BuildInParallel", "true"))));
            graph.Save(file);
            var env = new Dictionary<string, string>
            {
                ["BEAM_STOP_SERVICE_REASON"] = StopReason,
                ["DOTNET_CLI_UI_LANGUAGE"] = "en"
            };
            var args = new List<string> { "msbuild", file, "-restore", "-target:Build", "-nodeReuse:false", "-nologo", "-verbosity:minimal",
                $"-maxCpuCount:{parallelism}", $"-p:Configuration={configuration}", "-p:BeamPreventBuildCacheInvalidation=true" };
            if (deferPortalClients)
            {
                args.Add($"-p:{PortalProperty}=true");
                env[PortalProperty] = "true";
            }
            if (log != null)
            {
                args.Add($"-logger:cli.Utils.{nameof(MsBuildSolutionLogger)},{typeof(DeploymentBuild).Assembly.Location}");
                env[MsBuildSolutionLogger.LOG_PATH_ENV_VAR] = log;
                env[MsBuildSolutionLogger.TIMING_ENV_VAR] = "1";
            }
            timing?.Diagnostic($"configuration={configuration} workers={parallelism} projects=[{string.Join(",", projects.Select(p => p.Id))}]");
            var result = await ExecuteBuild(Cli.Wrap(dotnet).WithArguments(args).WithEnvironmentVariables(env), timing, token);
            if (log != null) timing?.ReadBuildTargets(log);
            if (result.ExitCode != 0)
            {
                timing?.Finish("failed", "original-generation");
                Log.Trace($"Shared {configuration} host build exited with {result.ExitCode}. Falling back to existing OpenAPI generation.");
                return specs;
            }

            foreach (var project in projects)
            {
                var path = project.Spec(configuration);
                if (IsFresh(path, before[project.Id]))
                    specs.Add(project.Id, path);
                else
                {
                    timing?.Diagnostic($"project={project.Id} expected={Path.GetRelativePath(Path.GetDirectoryName(project.Project), path)} before={before[project.Id]:O} after={File.GetLastWriteTimeUtc(path):O}");
                    PublishTiming.Skip("openapi.reuse", "missing-or-unchanged", project.Id);
                }
            }
            timing?.Finish();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Trace($"Cannot stage the host build ({ex.GetType().Name}). Falling back to per-service OpenAPI generation.");
        }
        finally
        {
            try
            {
                File.Delete(file);
                if (log != null) File.Delete(log);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Trace($"Could not remove temporary host project ({ex.GetType().Name}).");
            }
        }
        return specs;
    }
}
