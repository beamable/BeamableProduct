using System.Text.Json;
using System.Collections.Concurrent;

namespace cli;

/// <summary>Invocation-local, verbose-only publish diagnostics. Child durations may overlap.</summary>
internal sealed class PublishTiming : IDisposable
{
    private static readonly AsyncLocal<PublishTiming> Current = new();
    private readonly PublishTiming _parent;
    private readonly Run _run;
    private readonly string _phase, _subject;
    private readonly long _id, _start;
    private bool _closed;

    private sealed class Run
    {
        public readonly string Id = Guid.NewGuid().ToString("N");
        public readonly ConcurrentQueue<(string phase, string subject, long ms)> Samples = new();
        public Func<long> Clock;
        public Action<string> Write;
        public long NextId;
    }

    private PublishTiming(Run run, string phase, string subject, long? start = null)
    {
        _parent = Current.Value;
        _run = run;
        _phase = phase;
        _subject = subject;
        _id = Interlocked.Increment(ref run.NextId);
        _start = start ?? run.Clock();
        Current.Value = this;
    }

    internal static bool Enabled => Current.Value != null;

    internal static PublishTiming Begin(string command, Func<long> elapsedMs, Action<string> write) =>
        new(new Run { Clock = elapsedMs, Write = write }, command, null, 0);

    // The verbosity option and logger become available partway through command preparation.
    internal PublishTiming StartPreparation() => new(_run, "prepare", null, _start);

    internal static PublishTiming Start(string phase, string subject = null) =>
        Current.Value is { } parent ? new PublishTiming(parent._run, phase, subject) : null;

    internal static void Skip(string phase, string reason, string subject = null) =>
        Start(phase, subject)?.Finish("skipped", reason);

    internal static async Task<T> Measure<T>(string phase, Func<Task<T>> work, string subject = null)
    {
        using var timer = Start(phase, subject);
        try
        {
            var value = await work();
            timer?.Finish();
            return value;
        }
        catch (OperationCanceledException)
        {
            timer?.Finish("cancelled");
            throw;
        }
    }

    internal static async Task Measure(string phase, Func<Task> work, string subject = null)
    {
        await Measure(phase, async () => { await work(); return true; }, subject);
    }

    internal void Diagnostic(string message) => _run.Write($"publish run={_run.Id} op={_id} {_phase} {message}");

    internal void ReadBuildTargets(string path)
    {
        try
        {
            var data = JsonSerializer.Deserialize<Utils.SolutionLogs>(File.ReadAllText(path),
                new JsonSerializerOptions { IncludeFields = true });
            if (data?.timings != null)
                foreach (var target in data.timings) BuildTarget(target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Diagnostics must not change the result of a successful build.
            Skip("msbuild.timings", ex.GetType().Name);
        }
    }

    internal void BuildTarget(Utils.BuildTiming target)
    {
        var phase = "msbuild." + target.Target;
        _run.Samples.Enqueue((phase, target.Project, target.ElapsedMs));
        _run.Write($"publish run={_run.Id} parent={_id} phase={phase} project=[{target.Project}] build_offset_ms={target.StartMs} elapsed_ms={target.ElapsedMs} exec_tasks={target.ExecCount} success={target.Succeeded}");
    }

    internal void Finish(string outcome = "ok", string reason = null)
    {
        if (_closed) return;
        _closed = true;
        Current.Value = _parent;
        long ms = _run.Clock() - _start;
        string subject = _subject?.Replace('\r', ' ').Replace('\n', ' ');
        _run.Write($"publish run={_run.Id} op={_id} parent={_parent?._id ?? 0} phase={_phase} subject=[{subject}] start_ms={_start} elapsed_ms={ms} outcome={outcome} reason={reason}");
        if (_id != 1)
        {
            if (outcome != "skipped") _run.Samples.Enqueue((_phase, subject, ms));
            return;
        }

        foreach (var group in _run.Samples.GroupBy(x => x.phase))
        {
            var slowest = group.MaxBy(x => x.ms);
            _run.Write($"publish run={_run.Id} phase={group.Key} count={group.Count()} cumulative_ms={group.Sum(x => x.ms)} max_ms={slowest.ms} slowest=[{slowest.subject}]");
        }
    }

    // Early exit from a timed operation must still leave a duration in the log.
    public void Dispose() => Finish("failed");
}
