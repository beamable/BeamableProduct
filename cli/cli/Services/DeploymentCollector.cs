using Beamable.Server;
using cli.Utils;
using Microsoft.Build.Evaluation;
using System.Runtime.InteropServices;

namespace cli.Deployment.Services;

// Resolve into the collector's existing directory before MSBuild evaluates BeamCollectorExists
// for every service. The runtime still owns the Copy task and all nonstandard configurations.
internal static class DeploymentCollector
{
    internal static async Task Prepare(IEnumerable<Project> projects, bool buildHost, CancellationToken token)
    {
        var batch = projects.ToArray();
        if (batch.Length < 2 || RuntimeInformation.OSArchitecture is not (Architecture.X64 or Architecture.Arm64)) return;
        var platform = CollectorManager.GetCurrentPlatform();
        var arch = RuntimeInformation.OSArchitecture;
        var root = CollectorManager.GetCollectorBasePathForCli();
        var hostName = CollectorManager.GetCollectorName(platform, arch);
        // Only prepare a homogeneous batch. Mixed versions, opt-outs and custom resolvers stay MSBuild-owned.
        if (!batch.All(p => UsesDefaultCollector(p, root, hostName))) return;

        if (buildHost && !(platform == OSPlatform.Linux && arch == Architecture.X64))
            await PrepareFiles(root, platform, arch, CollectorManager.ResolveCollector, token);
        await PrepareFiles(root, OSPlatform.Linux, Architecture.X64, CollectorManager.ResolveCollector, token);
    }

    internal static bool UsesDefaultCollector(Project project, string root, string hostName)
    {
        string Property(string key) => project.GetPropertyValue(key);
        bool Matches(string property, string file) =>
            string.Equals(Property(property).LocalizeSlashes(), Path.Combine(root, file),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        return project.Targets.TryGetValue("ResolveAndCopyCollectorFiles", out var target) &&
               Path.GetFileName(target.FullPath) == "Beamable.Microservice.Runtime.targets" &&
               project.GetProperty("BeamCollectorExists")?.Xml?.ContainingProject.FullPath == target.FullPath &&
               Property("BeamProjectType") == "service" &&
               !string.Equals(Property("BeamDisableCollectorResolution"), "true", StringComparison.OrdinalIgnoreCase) &&
               Property("BeamCollectorVersion") == CollectorManager.Version &&
               Property("BeamableDotnetPath") == "dotnet" && Property("BeamableTool") == "beam" &&
               Property("BeamCollectorPlatformArchArg") == "" &&
               Matches("BeamCollectorBinaryFilepath", hostName) &&
               Matches("BeamCollectorConfigFilepath", CollectorManager.configFileName);
    }

    internal static async Task PrepareFiles(string root, OSPlatform platform, Architecture arch,
        Func<string, bool, OSPlatform, Architecture, Task<CollectorInfo>> resolve, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var binary = CollectorManager.GetCollectorName(platform, arch);
        var config = CollectorManager.configFileName;
        var files = new[] { config, binary };
        if (files.All(name => File.Exists(Path.Combine(root, name)))) return;

        using var timing = PublishTiming.Start("collector.prepare", binary);
        // A failed download must never leave an incomplete binary that makes the runtime skip its Exec.
        var staging = Path.Combine(root, $".download-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(staging);
            foreach (var name in files)
                if (File.Exists(Path.Combine(root, name)))
                    File.Copy(Path.Combine(root, name), Path.Combine(staging, name));

            await resolve(staging, true, platform, arch);
            token.ThrowIfCancellationRequested();
            if (!files.All(name => new FileInfo(Path.Combine(staging, name)) is { Exists: true, Length: > 0 }))
                throw new IOException("Incomplete collector download.");

            // Make the configuration visible first. Never overwrite another invocation's files.
            foreach (var name in files)
            {
                var destination = Path.Combine(root, name);
                if (File.Exists(destination)) continue;
                try { File.Move(Path.Combine(staging, name), destination); }
                catch (IOException) when (File.Exists(destination)) { /* Another plan published it first. */ }
            }
            timing?.Finish();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException
                                   or InvalidDataException || ex is TaskCanceledException && !token.IsCancellationRequested)
        {
            timing?.Finish("failed", "msbuild-fallback");
            Log.Trace($"Collector preparation failed ({ex.GetType().Name}). Leaving resolution to MSBuild.");
        }
        finally
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Trace($"Could not remove temporary collector files ({ex.GetType().Name}).");
            }
        }
        token.ThrowIfCancellationRequested();
    }
}
