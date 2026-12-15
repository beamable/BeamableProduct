using cli.Services.Unity;
using System.CommandLine;
using Beamable.Server;

namespace cli.UnityCommands;

public class ReleaseSharedUnityCodeCommandArgs : CommandArgs
{
	public string csProjPath;
	public string unityProjectPath;
	public string packageRelativeTarget;
	public string relativeSrc;
	public string packageId;

	/// <summary>
	/// Extra source folders that live outside the csproj folder, each written as <c>srcDir=relativeDst</c>,
	/// where <c>relativeDst</c> is relative to the folder the main source is copied into.
	/// </summary>
	public List<string> extraSources = new List<string>();
}

public class ReleaseSharedUnityCodeCommandOutput
{
	public string message;
}

public class ReleaseSharedUnityCodeCommand : AtomicCommand<ReleaseSharedUnityCodeCommandArgs, ReleaseSharedUnityCodeCommandOutput>, IStandaloneCommand, ISkipManifest
{
	public override bool IsForInternalUse => true;

	public ReleaseSharedUnityCodeCommand() : base("release-shared-code", "Copy the various shared code projects into the Beamable Unity SDK")
	{
	}

	public override void Configure()
	{
		AddArgument(new Argument<string>("csprojPath", "path to csproj project"), (args, csProjPath) =>
		{
			if (!File.Exists(csProjPath))
			{
				throw new CliException($"no file exists at given csProjPath=[{Path.GetFullPath(csProjPath)}]");
			}

			if (!csProjPath.EndsWith(".csproj"))
			{
				throw new CliException($"given csproj path must be a .csproj file. csProjPath=[{Path.GetFullPath(csProjPath)}]");
			}
			
			args.csProjPath = csProjPath;
		});

		AddArgument(new Argument<string>("unityPath", "relative path to Unity destination for src files"),
			(args, unityPath) =>
			{
				if (Path.HasExtension(unityPath))
				{
					throw new CliException($"given unityPath must be a directory, unityPath=[${unityPath}]");
				}
				args.unityProjectPath = unityPath;
			});

		AddArgument(new Argument<string>("packageId", "the name of the package to copy into"),
			(args, i) => args.packageId = i);
		
		AddArgument(new Argument<string>("packageRelativePath", "relative path to Unity destination for src files"),
			(args, unityPath) =>
			{
				if (Path.HasExtension(unityPath))
				{
					throw new CliException($"given packageRelativeTarget must be a directory, unityPath=[${unityPath}]");
				}
				args.packageRelativeTarget = unityPath;
			});
		
		AddArgument(new Argument<string>("relativeSrc", "relative path to src files"),
			(args, relativeSrc) =>
			{
				if (Path.HasExtension(relativeSrc))
				{
					throw new CliException($"given relativeSrc must be a directory, relativeSrc=[${relativeSrc}]");
				}
				args.relativeSrc = relativeSrc;
			});

		AddOption(
			new Option<List<string>>(new string[] { "--extra-source" }, () => new List<string>(),
				"An extra source folder to copy, written as srcDir=relativeDst, where relativeDst is relative to the folder the main source is copied into")
			{
				AllowMultipleArgumentsPerToken = true,
				Arity = ArgumentArity.ZeroOrMore
			},
			(args, i) => args.extraSources = i);
	}

	/// <summary>
	/// Parse the <c>srcDir=relativeDst</c> entries given through <c>--extra-source</c>.
	/// </summary>
	public static List<UnityProjectUtil.ExtraSource> ParseExtraSources(IEnumerable<string> entries)
	{
		var output = new List<UnityProjectUtil.ExtraSource>();
		if (entries == null)
		{
			return output;
		}

		foreach (var entry in entries)
		{
			// split on the last '=', so that a source path is free to contain one.
			var separator = entry.LastIndexOf('=');
			if (separator <= 0 || separator == entry.Length - 1)
			{
				throw new CliException($"given extra-source must be written as srcDir=relativeDst. extra-source=[{entry}]");
			}

			var srcFolder = entry.Substring(0, separator);
			var relativeDst = entry.Substring(separator + 1);
			if (!Directory.Exists(srcFolder))
			{
				throw new CliException($"no directory exists at given extra-source srcDir=[{Path.GetFullPath(srcFolder)}]");
			}

			if (Path.IsPathRooted(relativeDst))
			{
				throw new CliException($"given extra-source relativeDst must be a relative path. relativeDst=[{relativeDst}]");
			}

			output.Add(new UnityProjectUtil.ExtraSource { srcFolder = srcFolder, relativeDst = relativeDst });
		}

		return output;
	}

	public override async Task<ReleaseSharedUnityCodeCommandOutput> GetResult(ReleaseSharedUnityCodeCommandArgs args)
	{
		
		// we know that the CLI csproj is relative to the unity client path...
		var info = UnityProjectUtil.GetUnityInfo(args.unityProjectPath, args.packageId);

		if (!info.beamableNugetVersion.StartsWith("0.0.123"))
		{
			// in this case, we actually want to run a different command...
			var subArgs = args.Create<DownloadAllNugetDepsToUnityCommandArgs>();
			subArgs.unityProjectPath = args.unityProjectPath;
			await DownloadAllNugetDepsToUnityCommand.DownloadAllPackages(subArgs);
			return new ReleaseSharedUnityCodeCommandOutput { message = "downloaded used nuget version" };
		}

		// the target is cleaned before the copy, so where it is has to be settled first: the
		// target stays inside the package, and every extra source stays inside the target.
		var dstPath = UnityProjectUtil.ResolveInside(info.packageFolder, args.packageRelativeTarget, "packageRelativePath");
		var extraSources = ParseExtraSources(args.extraSources);
		foreach (var extraSource in extraSources)
		{
			UnityProjectUtil.ResolveInside(dstPath, extraSource.relativeDst, "extra-source relativeDst");
		}

		Log.Information($"Copying code src=[{args.csProjPath}] to dst=[{dstPath}]");
		foreach (var extraSource in extraSources)
		{
			Log.Information($"Copying extra code src=[{extraSource.srcFolder}] to dst=[{Path.Combine(dstPath, extraSource.relativeDst)}]");
		}

		// capture the existing meta files before deleting anything, so established guids survive.
		var snapshot = UnityProjectUtil.CaptureMetaSnapshot(dstPath);

		// clean up all old cs and meta files, while leaving possible Unity specific files, like asmdef files.
		UnityProjectUtil.DeleteGeneratedFiles(dstPath, new string[]{".cs", ".cs.meta"});

		var srcDir = Path.Combine(Path.GetDirectoryName(args.csProjPath), args.relativeSrc);

		// CopyProject backfills the folder meta files from the snapshot once the copy has landed.
		// the extra sources are written in the same pass, under the same target folder, so that their
		// files keep the package relative paths, and therefore the guids, they have always had.
		UnityProjectUtil.CopyProject(srcDir, dstPath, snapshot, extraSources);

		// prune only after the copy, so folders that the new source still uses keep their meta files.
		UnityProjectUtil.PruneEmptyDirectoriesAndMetaFiles(dstPath);
		return new ReleaseSharedUnityCodeCommandOutput
		{
			message = $"Copying code src=[{args.csProjPath}] to dst=[{dstPath}]"
		};
	}
}
