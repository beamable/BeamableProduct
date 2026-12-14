using Beamable.Server;
using cli.Commands.Project;
using cli.Services;
using cli.Utils;
using CliWrap;
using System.Xml.Linq;

namespace cli.Deployment.Services;

/// <summary>State shared by the builds of one local plan only.</summary>
internal sealed class DeploymentBuild
{
    internal const string PortalProperty = "BeamPreventPortalExtensionClients";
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

    internal DeploymentBuild(BeamoLocalManifest manifest, List<BeamoServiceDefinition> selected)
    {
        _services = manifest.ServiceDefinitions;
        _serviceCount = selected.Count;
        var extensions = _services.Where(d => d.Protocol == BeamoProtocolType.PortalExtension && d.IsLocal)
            .Select(d => d.PortalExtensionDefinition).ToList();
        var dependencies = extensions.Where(e => e?.Properties != null)
            .SelectMany(e => e.MicroserviceDependencies).ToHashSet();
        var unknown = extensions.Any(e => e?.Properties == null);
        var clientReferences = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        _clientSources = new List<string>();
        foreach (var service in selected)
        {
            var project = manifest.HttpMicroserviceLocalProtocols[service.BeamoId].Metadata.msbuildProject;
            bool IsTrue(string key) => string.Equals(project.GetPropertyValue(key), "true", StringComparison.OrdinalIgnoreCase);
            if (dependencies.Contains(service.BeamoId) && !IsTrue(PortalProperty))
            {
                if (!project.Targets.ContainsKey("GeneratePortalExtensionClients")) unknown = true;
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

        // If a filtered plan cannot account for every dependency, leave generation with MSBuild.
        DeferPortalClients = !unknown && dependencies.IsSubsetOf(selected.Select(d => d.BeamoId));

        // The Unix publish consumes non-RID Release specs for marked C# references. Prepare
        // shared upstreams before consumers can race to run _BeamEnsureServiceOapi on a clean build.
        _releaseReferences.AddRange(_projects.Where(p => clientReferences.Contains(p.Project)));
    }

    internal async Task PrepareReleaseReferences(string dotnet, int parallelism, CancellationToken token)
    {
        if (_releaseReferences.Count == 0 || !DeferPortalClients) return;
        // The runtime's normal ensure/generate targets remain active, including on fallback.
        var paths = await BuildHost(_releaseReferences, dotnet, parallelism, token, "Release");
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
            ["DOTNET_CLI_UI_LANGUAGE"] = "en"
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

    internal async Task PrepareHost(string dotnet, int parallelism, CancellationToken token)
    {
        if (!DeferPortalClients || _projects.Count == 0)
        {
            PublishTiming.Skip("openapi.host_build", DeferPortalClients ? "no-compatible-projects" : "msbuild-owned-portal-clients");
            return;
        }
        var paths = await BuildHost(_projects, dotnet, parallelism, token);
        foreach (var (id, path) in paths) _specifications.Add(id, path);
        _allHostSpecsReady = paths.Count == _serviceCount;
    }

    // One restore graph and one MSBuild invocation allow MSBuild to share project references.
    // The existing generate-oapi hook writes the host spec after building each service, including
    // upstream services whose generated clients are needed during downstream compilation.
    private static async Task<Dictionary<string, string>> BuildHost(
        IReadOnlyList<HostProject> projects, string dotnet, int parallelism, CancellationToken token,
        string configuration = "Debug")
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
            args.Add($"-p:{PortalProperty}=true");
            env[PortalProperty] = "true";
            if (log != null)
            {
                args.Add($"-logger:cli.Utils.{nameof(MsBuildSolutionLogger)},{typeof(DeploymentBuild).Assembly.Location}");
                env[MsBuildSolutionLogger.LOG_PATH_ENV_VAR] = log;
                env[MsBuildSolutionLogger.TIMING_ENV_VAR] = "1";
            }
            var result = await Cli.Wrap(dotnet).WithArguments(args).WithEnvironmentVariables(env)
                .WithValidation(CommandResultValidation.None).ExecuteAsync(token);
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
                else PublishTiming.Skip("openapi.reuse", "missing-or-unchanged", project.Id);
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
