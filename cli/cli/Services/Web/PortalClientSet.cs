using Beamable.Server;
using System.Security.Cryptography;
using System.Text;

namespace cli.Services.Web;

/// <summary>All clients in one extension share one types module and must advance together.</summary>
internal static class PortalClientSet
{
    internal static void Publish(string extension, List<WebClientCodeGenerator> generators, List<string> missing)
    {
        var root = Path.GetFullPath(Path.Combine(extension, "beamable", "clients"));
        var index = Path.Combine(root, "types", "index.ts");
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var types = WebClientCodeGenerator.RenderTypes(generators, out var conflict);
        if (types != null) files.Add(index, types);
        foreach (var generator in generators)
        {
            var name = generator.ClientFileName;
            if (name.Contains('/') || name.Contains('\\'))
                throw new InvalidDataException($"Invalid portal client filename {name}.");
            if (!files.TryAdd(Path.Combine(root, name), generator.RenderClient())) conflict ??= name;
        }

        // MSBuild may invoke separate CLI processes for dependencies of the same extension.
        // No await while holding a thread-owned mutex.
        var key = SHA256.HashData(Encoding.UTF8.GetBytes(root.ToUpperInvariant()));
        using var gate = new Mutex(false, "beam-portal-" + Convert.ToHexString(key));
        try { gate.WaitOne(); }
        catch (AbandonedMutexException) { /* The previous generator exited. We own the mutex. */ }
        try
        {
            var reasons = new List<string>();
            if (missing.Count > 0)
                reasons.Add("missing OpenAPI documents for " + string.Join(", ", missing.Select(
                    id => string.IsNullOrWhiteSpace(id) ? "<empty>" : id).Distinct()));
            if (conflict != null) reasons.Add($"conflicting definitions for {conflict}");

            // A previous index may contain declarations used only by an unavailable client.
            // We cannot reconstruct them from the available specs or safely merge arbitrary TS.
            var preserve = conflict != null || files.Count == 0 || (missing.Count > 0 &&
                (File.Exists(index) || Directory.Exists(root) && Directory.EnumerateFiles(root, "*Client.ts").Any()));
            if (!preserve) WriteChanges(files);
            if (reasons.Count > 0)
            {
                var action = preserve ? "Left client files and types unchanged" : "Generated available clients and matching types";
                Log.Warning($"{action} for extension {extension} because of {string.Join(", ", reasons)}. " +
                            "Check dependencies, rebuild the affected services and run dotnet beam project generate pe-client.");
            }
        }
        finally { gate.ReleaseMutex(); }
    }

    // Stage on the destination volume before replacing any file. Keep backups until the
    // whole set succeeds so a locked client cannot strand a newer index on disk.
    private static void WriteChanges(Dictionary<string, string> files)
    {
        var staged = new List<(string Path, string Temp, string Backup)>();
        var committed = 0;
        try
        {
            foreach (var (path, content) in files)
            {
                var exists = File.Exists(path);
                if (exists && File.ReadAllText(path).Replace("\r\n", "\n") == content) continue;
                if (Directory.Exists(path)) throw new IOException($"Expected a portal client file at {path}.");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                staged.Add((path, temp, exists ? temp + ".bak" : null));
                File.WriteAllText(temp, content);
            }

            foreach (var (path, temp, backup) in staged)
            {
                if (backup == null) File.Move(temp, path);
                else File.Replace(temp, path, backup);
                committed++;
            }
        }
        catch
        {
            for (var i = committed - 1; i >= 0; i--)
            {
                var (path, _, backup) = staged[i];
                if (backup == null) File.Delete(path);
                else File.Move(backup, path, overwrite: true);
            }
            throw;
        }
        finally
        {
            foreach (var (_, temp, _) in staged) File.Delete(temp);
        }
        foreach (var (_, _, backup) in staged)
            if (backup != null) File.Delete(backup);
    }
}
