using Beamable.Common.BeamCli;
using Beamable.Common.Dependencies;
using cli.Commands.Project;
using cli.Deployment.Services;
using Spectre.Console;
using System.CommandLine;
using Beamable.Server;

namespace cli.DeploymentCommands;

public interface IHasDeployPlanArgs : IHasSolutionFileArg
{
	public string Comment { get; set; }
	public string[] ServiceComments { get; set; }

	public string FromManifestFile { get; set; }
	public string ManifestId { get; set; }
	public bool UseLatestDeployedManifest { get; set; }
	public DeployMode DeployMode { get; set; }
	public bool RunHealthChecks { get; set; }
	bool UseSequentialBuild { get; set; }
	int MaxParallelTask { get; set; }
	int MaxConcurrentUploads { get; set; }
	/// <summary>The manifest scope this deploy targets — realm (default) or zone. See <see cref="DeployScope"/>.</summary>
	DeployScope Scope { get; set; }
}

/// <summary>Deploys that can give overridden bundle components back to their bundle.</summary>
public interface IHasEndOverridesArg
{
	string[] EndOverrides { get; set; }
}

public interface IHasDockerComposeArgs
{
	public string DockerComposeDirectoryPath { get; set; }
}

public class PlanDeploymentCommandArgs : CommandArgs, IHasDeployPlanArgs, IHasDockerComposeArgs, IHasEndOverridesArg
{
	public string[] EndOverrides { get; set; }
	public string toFile;
	public string Comment { get; set; }
	public string[] ServiceComments { get; set; }
	public string FromManifestFile { get; set; }
	public string ManifestId { get; set; }
	public bool UseLatestDeployedManifest { get; set; }
	public DeployMode DeployMode { get; set; }
	public bool RunHealthChecks { get; set; }
	public bool UseSequentialBuild { get; set; }
	public int MaxParallelTask { get; set; }
	public int MaxConcurrentUploads { get; set; }
	public DeployScope Scope { get; set; }
	public string SlnFilePath;


	public string SolutionFilePath
	{
		get => SlnFilePath;
		set => SlnFilePath = value;
	}

	public string DockerComposeDirectoryPath { get; set; }
}

public class PlanReleaseProgressChannel : IResultChannel
{
	public string ChannelName => "progress";
}

public class PlanReleaseProgress
{
	public string name;
	public float ratio;
	public bool isKnownLength;
	public string serviceName;
}

public class DeploymentPlanMetadata
{
	public bool success;
	public DeployablePlan plan;
	public string planPath;
}


public static class PlanCommandExtensions {
	
	

	public static void ApplyDeployComments<TArgs>(this AppCommand<TArgs> self, DeployablePlan plan, TArgs args)
		where TArgs : CommandArgs, IHasDeployPlanArgs
	{
		{
			// clear all the comments to start, so that they don't carry over between deploys. 
			plan.manifest.comments?.Clear();
			if (plan.manifest?.manifest != null)
				foreach (var service in plan.manifest.manifest)
				{
					service.comments?.Clear();
				}
		}

		if (!string.IsNullOrEmpty(args.Comment))
		{
			plan.manifest.comments = args.Comment;
		}

		// TODO: maybe delete this?
		if (args.ServiceComments != null)
		{
			foreach (var commentGroup in args.ServiceComments)
			{
				var commentParts = commentGroup.Split("::", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
				if (commentParts.Length != 2)
				{
					Log.Warning($"Invalid service-comment supplied. Must be in the exact form 'beamId::comment'. invalid-comment=[{commentGroup}]");
					continue;
				}

				var service = commentParts[0];
				var comment = commentParts[1];

				var foundService = plan.manifest.manifest.FirstOrDefault(x => x.serviceName == service);
				if (foundService == null)
				{
					Log.Warning($"Invalid service-comment supplied. Must reference a service in the plan. invalid-comment=[{commentGroup}]");
					continue;
				}
				
				foundService.comments = comment;
			}
		}
	}
	
	public static async Task<(DeployablePlan, string)> InteractivePlan<T, TArgs>(this T self,
		IDependencyProvider provider,
		TArgs args,
		bool excludeAuthoredBundleComponents = true,
		bool savePlanToTemp = true,
		HashSet<string> includeOnlyBeamoIds = null
		)
		where T : AppCommand<TArgs>
				, IResultSteam<RunProjectBuildErrorStreamChannel, RunProjectBuildErrorStream>
				, IResultSteam<PlanReleaseProgressChannel, PlanReleaseProgress>
		where TArgs : CommandArgs, IHasDeployPlanArgs
	{
		
		var progressReporter = (IResultSteam<PlanReleaseProgressChannel, PlanReleaseProgress>)self;
		DeployablePlan plan = null;
		List<BuildImageOutput> buildResults = null;
		await AnsiConsole
			.Progress()
			.StartAsync(async ctx =>
				{
					var progressTasks = new Dictionary<string, ProgressTask>();

					(plan, buildResults) = await DeployUtil.Plan(
						provider,
						args,
						excludeAuthoredBundleComponents: excludeAuthoredBundleComponents,
						includeOnlyBeamoIds: includeOnlyBeamoIds,
						progressHandler:
						(name, progress, isKnownLength, serviceName) =>
						{
							if (!progressTasks.TryGetValue(name, out var progressTask))
							{
								progressTasks[name] = progressTask = ctx.AddTask(name, maxValue: 1);
								if (!isKnownLength)
								{
									progressTask.IsIndeterminate = true;
								}
							}

							progressReporter.SendResults(new PlanReleaseProgress
							{
								name = name,
								isKnownLength = isKnownLength,
								ratio = progress,
								serviceName = serviceName
							});
							
							progressTask.Value = progress;
						});
					
					
				}
			);

		if (plan == null)
		{
			foreach (var report in buildResults)
			{
				if (report.success) continue;
				Log.Error($"service=[{report.service}] has build errors");
				foreach (var error in report.sourceReport.report.errors)
				{
					Log.Error($" -{error.formattedMessage}");
				}
				self.SendResults<RunProjectBuildErrorStreamChannel, RunProjectBuildErrorStream>(new RunProjectBuildErrorStream
				{
					serviceId = report.service,
					report = report.sourceReport.report
				});
			}
			
			throw new CliException("Unable to generate a plan. Please re-run with --logs v", 2, true);
		}
		else
		{
			// bundle plan/publish save their own BundlePlanFile in temp/bundles-plans instead, so a
			// bundle build never becomes `deploy release --from-latest-plan`'s most recent plan.
			var planPath = savePlanToTemp ? await PublishTiming.Measure("plan.save", () => DeployUtil.SavePlanToTempFolder(args.DependencyProvider, plan)) : null;
			return (plan, planPath);
		}
	}

}

public class PlanDeploymentCommand 
	: AppCommand<PlanDeploymentCommandArgs>
	, IResultSteam<DefaultStreamResultChannel, DeploymentPlanMetadata>
	, IResultSteam<RunProjectBuildErrorStreamChannel, RunProjectBuildErrorStream>
	, IResultSteam<PlanReleaseProgressChannel, PlanReleaseProgress>
{
	public override bool AutoLogOutput => false;

	public PlanDeploymentCommand() : base("plan", "Plan a deployment for later release")
	{
	}

	public override void Configure()
	{
		DeployArgs.AddPlanOptions(this);
		DeployArgs.AddEndOverrideOption(this);
		DeployArgs.AddScopeOption(this);
		DeployArgs.AddDockerComposeOutputOptions(this);
		SolutionCommandArgs.ConfigureSolutionFlag(this, _ => throw new CliException("Must have a valid .beamable folder"));

		AddOption(new Option<string>(new string[] { "--to-file", "--out", "-o" }, "A file path to save the plan"),
			(args, i) => args.toFile = i);
		
	}

	public override async Task Handle(PlanDeploymentCommandArgs args)
	{
		// For `--scope zone`, pin the requester to the zone (cid.zid) so the beamo manifest APIs
		// operate on the zone manifest; for realm (default) this is a no-op.
		using var scopeHandle = await DeployArgs.ApplyDeployScopeAsync(args, args.Scope);

		(DeployablePlan plan, var planPath) = await this.InteractivePlan(
			args.DependencyProvider, 
			args);
		
		DeployUtil.PrintPlanInfo(plan, args, out var hasChanges);
		this.ApplyDeployComments(plan, args);
		DeployUtil.PrintPlanNextSteps(args.toFile ?? planPath, hasChanges);
		if (!string.IsNullOrEmpty(args.toFile))
			await PublishTiming.Measure("plan.export", () => DeployArgs.MaybeSaveToFile(args.toFile, plan));
		Log.Information("Saved plan: " + planPath);

		if (!string.IsNullOrEmpty(args.DockerComposeDirectoryPath))
		{
			var secret = await ConfigGetSecret.GetSecret(args);
			await DeployUtil.CreateDockerComposeFile(plan, secret, args);
			Log.Information("Docker Compose Project: " + args.DockerComposeDirectoryPath);
			Log.Information("  To run the project, use `docker compose`");
			Log.Information($"   > cd {args.DockerComposeDirectoryPath}");
			Log.Information($"   > docker compose up");
		}

		var results = new DeploymentPlanMetadata
		{
			success = plan != null,
			plan = plan, 
			planPath = args.toFile ?? planPath
		};
		this.SendResults<DefaultStreamResultChannel, DeploymentPlanMetadata>(results);
	}
}
