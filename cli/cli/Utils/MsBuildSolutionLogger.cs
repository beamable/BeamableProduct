using System.Diagnostics;
using System.Text.Json;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace cli.Utils;


[Serializable]
public class SolutionLogs
{
    public Dictionary<string, ProjectLogs> projects = new Dictionary<string, ProjectLogs>();
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<BuildTiming> timings;
}

public sealed class BuildTiming
{
    public string Project, Target;
    public long StartMs, ElapsedMs;
    public int ExecCount;
    public bool Succeeded;
}

[Serializable]
public class ProjectLogs
{
    public bool success;
    public string message;
    public List<CustomLogEvent> errors = new List<CustomLogEvent>();
    public List<CustomLogEvent> warnings = new List<CustomLogEvent>();
}

[Serializable]
[DebuggerDisplay("[{severity}] {message} - {file}:{lineNumber},{colNumber}")]
public class CustomLogEvent
{
    public string severity;
    public string message;
    public string code;
    public string file;
    public int lineNumber;
    public int colNumber;
    
}

public class MsBuildSolutionLogger : Logger
{
    public const string LOG_PATH_ENV_VAR = "BEAM_MSBUILD_LOG_PATH";
    
    private SolutionLogs logs = new SolutionLogs();
    private string _path;
    public const string TIMING_ENV_VAR = "BEAM_MSBUILD_TIMINGS";

    // A project can be built repeatedly and concurrently with different global properties.
    private readonly Dictionary<(int node, int project, int target), BuildTiming> _running = new();
    private readonly Stopwatch _clock = new();

    private static (int, int, int) Key(BuildEventContext context) =>
        (context.NodeId, context.ProjectContextId, context.TargetId);
    
    public override void Initialize(IEventSource eventSource)
    {
        eventSource.ErrorRaised += EventSourceOnErrorRaised;
        eventSource.WarningRaised += EventSourceOnWarningRaised;
        eventSource.ProjectFinished += EventSourceOnProjectFinished;
        if (Environment.GetEnvironmentVariable(TIMING_ENV_VAR) == "1")
        {
            logs.timings = new List<BuildTiming>();
            _clock.Start();
            eventSource.TargetStarted += (_, e) =>
            {
                if (e.TargetName is "GeneratePortalExtensionClients" or "generate-oapi" or
                    "ResolveAndCopyCollectorFiles" or "_BeamEnsureServiceOapi" or "_BeamGenerateClientsFromRefs" or
                    "BeamablePreBuildOutputLockCheck" or "CoreCompile" or "Restore" or "Publish")
                    _running[Key(e.BuildEventContext)] = new BuildTiming
                    {
                        Project = Path.GetFileName(e.ProjectFile), Target = e.TargetName, StartMs = _clock.ElapsedMilliseconds
                    };
            };
            eventSource.TaskStarted += (_, e) =>
            {
                if (e.TaskName == "Exec" && _running.TryGetValue(Key(e.BuildEventContext), out var target))
                    target.ExecCount++;
            };
            eventSource.TargetFinished += (_, e) =>
            {
                if (!_running.Remove(Key(e.BuildEventContext), out var target)) return;
                target.ElapsedMs = _clock.ElapsedMilliseconds - target.StartMs;
                target.Succeeded = e.Succeeded;
                logs.timings.Add(target);
            };
        }
        _path = Environment.GetEnvironmentVariable(LOG_PATH_ENV_VAR);
        _path ??= "publishLogs.json";
        
    }


    public override void Shutdown()
    {
        var json = JsonSerializer.Serialize(logs, new JsonSerializerOptions
        {
            IncludeFields = true,
            WriteIndented = true
        });
        File.WriteAllText(_path, json);
        base.Shutdown();
    }
    
    
    private void EventSourceOnProjectFinished(object sender, ProjectFinishedEventArgs e)
    {
        if (!logs.projects.TryGetValue(e.ProjectFile, out var project))
        {
            project = logs.projects[e.ProjectFile] = new ProjectLogs();
        }

        project.success = e.Succeeded;
        project.message = e.Message;
    }

    private void EventSourceOnWarningRaised(object sender, BuildWarningEventArgs e)
    {
        if (!logs.projects.TryGetValue(e.ProjectFile, out var project))
        {
            project = logs.projects[e.ProjectFile] = new ProjectLogs();
        }
        project.warnings.Add(new CustomLogEvent
        {
            code = e.Code,
            file = e.File,
            colNumber = e.ColumnNumber,
            lineNumber = e.LineNumber,
            message = e.Message,
            severity = "WARN"
        });
    }


    private void EventSourceOnErrorRaised(object sender, BuildErrorEventArgs e)
    {
        if (!logs.projects.TryGetValue(e.ProjectFile, out var project))
        {
            project = logs.projects[e.ProjectFile] = new ProjectLogs();
        }
        project.errors.Add(new CustomLogEvent
        {
            code = e.Code,
            file = e.File,
            colNumber = e.ColumnNumber,
            lineNumber = e.LineNumber,
            message = e.Message,
            severity = "ERR"
        });
    }
}