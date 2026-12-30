using Beamable.Server;
using System.Security.Cryptography;
using System.Text;

namespace cli.Services.Web;

/// <summary>All clients in one extension share one types module and must advance together.</summary>
internal static class PortalClientSet
{
    internal static void Publish(string extension, List<WebClientCodeGenerator> generators, List<string> missing) =>
        Publish(extension, () => (generators, missing));

    /// <summary>
    /// Loads and writes the set while holding the extension's lock. Services build in parallel and each one starts a
    /// generator, so a set loaded before waiting could replace a newer one.
    /// </summary>
    internal static void Publish(string extension, Func<(List<WebClientCodeGenerator> Generators, List<string> Missing)> load)
    {
        var root = Path.GetFullPath(Path.Combine(extension, "beamable", "clients"));

        // MSBuild may invoke separate CLI processes for dependencies of the same extension.
        // No await while holding a thread-owned mutex. Without the prefix, a mutex on macOS and Linux only
        // excludes processes of the same session.
        var key = SHA256.HashData(Encoding.UTF8.GetBytes(root.ToUpperInvariant()));
        using var gate = new Mutex(false, "Global\\beam-portal-" + Convert.ToHexString(key));
        try { gate.WaitOne(); }
        catch (AbandonedMutexException) { /* The previous generator exited. We own the mutex. */ }
        try
        {
            var (generators, missing) = load();
            Write(extension, root, generators, missing);
        }
        finally { gate.ReleaseMutex(); }
    }

    private static void Write(string extension, string root, List<WebClientCodeGenerator> generators, List<string> missing)
    {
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

        var reasons = new List<string>();
        if (missing.Count > 0)
            reasons.Add("missing OpenAPI documents for " + string.Join(", ", missing.Select(
                id => string.IsNullOrWhiteSpace(id) ? "<empty>" : id).Distinct()));
        if (conflict != null) reasons.Add($"conflicting definitions for {conflict}");

        // A previous index may contain declarations used only by an unavailable client.
        // We cannot reconstruct them from the available specs or safely merge arbitrary TS.
        // An index next to only the clients generated here holds nothing else, so those stay up to date.
        var clients = Directory.Exists(root) ? Directory.GetFiles(root, "*Client.ts") : Array.Empty<string>();
        var preserve = conflict != null || files.Count == 0 || (missing.Count > 0 &&
            (clients.Any(c => !files.ContainsKey(c)) || File.Exists(index) && clients.Length == 0));
        if (!preserve) WriteChanges(files);
        if (reasons.Count == 0) return;
        var action = preserve ? "Left client files and types unchanged" : "Generated available clients and matching types";
        Log.Warning($"{action} for extension {extension} because of {string.Join(", ", reasons)}. " +
                    "Check dependencies, rebuild the affected services and run dotnet beam project generate pe-client.");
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
            // Restore every file that can be restored. A second failure must not replace the original one.
            for (var i = committed - 1; i >= 0; i--)
            {
                var (path, _, backup) = staged[i];
                try
                {
                    if (backup == null) File.Delete(path);
                    else File.Move(backup, path, overwrite: true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Log.Warning($"Could not restore the portal client file {path} ({ex.GetType().Name})." +
                                (backup == null ? "" : $" Its previous content is in {backup}."));
                }
            }
            foreach (var (_, temp, _) in staged) TryDelete(temp);
            throw;
        }

        foreach (var (_, _, backup) in staged)
            if (backup != null) TryDelete(backup);
    }

    // The files that matter are already in place.
    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Trace($"Could not remove the temporary file {path} ({ex.GetType().Name}).");
        }
    }
}
