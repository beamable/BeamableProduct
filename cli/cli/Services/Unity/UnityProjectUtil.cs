using Beamable.Common.BeamCli.Contracts;
using cli.UnityCommands;
using Newtonsoft.Json;
using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using Beamable.Server;

namespace cli.Services.Unity;

public static class UnityProjectUtil
{
	/// <summary>
	/// Take the src files from a dotnet project, and copy them into a target Unity project.
	/// Meta files will generated for the cs files as well.
	/// 
	/// </summary>
	/// <param name="csProjPath"></param>
	/// <param name="targetUnityPath"></param>
	/// <returns></returns>
	public static CopyProjectSrcToUnityCommandOutput CopyProject(string srcFolder, string targetUnityPath, UnityMetaSnapshot snapshot = null, IEnumerable<ExtraSource> extraSources = null)
	{
		Log.Debug($"Copying src files from {srcFolder} to {targetUnityPath}");

		// TODO: at some point, this may be too much memory to hold all at once if we are copying an absolutely massive project. In that case, consider a streaming approach.
		var sourceFiles = Enumerable.ToList<GeneratedFileDescriptor>(GetAllSourceInDirectory(srcFolder));

		if (extraSources != null)
		{
			// every destination is checked before the first file is written, so that a bad entry
			// does not leave a copy that is half done.
			extraSources = extraSources.ToList();
			foreach (var extraSource in extraSources)
			{
				ResolveInside(targetUnityPath, extraSource.relativeDst, "extra-source relativeDst");
			}

			foreach (var extraSource in extraSources)
			{
				Log.Debug($"Copying extra src files from {extraSource.srcFolder} to {Path.Combine(targetUnityPath, extraSource.relativeDst)}");
				foreach (var file in GetAllSourceInDirectory(Path.GetFullPath(extraSource.srcFolder)))
				{
					// the file name is relative to the target folder, and it is also the seed for the
					// meta guid, so prefixing it keeps the guid a file had when it lived in the main source.
					file.FileName = Path.Combine(extraSource.relativeDst, file.FileName);
					sourceFiles.Add(file);
				}
			}
		}
		var metaFiles = UnityCliGenerator.GenerateMetaFiles(sourceFiles);

		WriteFilesAtDirectory(targetUnityPath, sourceFiles);
		WriteFilesAtDirectory(targetUnityPath, metaFiles);

		// every folder needs a meta file too, including a folder that holds nothing but other folders.
		// this runs after the copy, so a folder that still exists keeps the guid it already had.
		EnsureFolderMetaFiles(targetUnityPath, snapshot);
		
		return new CopyProjectSrcToUnityCommandOutput
		{
			filesCopied = sourceFiles.Count
		};
	}

	/// <summary>
	/// Resolve a relative path against a folder, and check that the result is that folder or
	/// something inside it. A path such as <c>../elsewhere</c> or <c>Runtime/../..</c> is relative
	/// and still leads out of the folder; the copy would then delete and write source and meta
	/// files at a place nobody chose.
	///
	/// Links are not followed. The check is about the path that is written, not about where a
	/// link in it may lead.
	/// </summary>
	/// <param name="root">the folder the result has to stay in</param>
	/// <param name="relative">a path relative to <paramref name="root"/></param>
	/// <param name="what">what the path is, for the message of the exception</param>
	/// <returns>the full path</returns>
	/// <exception cref="CliException">when the path leads out of <paramref name="root"/></exception>
	public static string ResolveInside(string root, string relative, string what)
	{
		var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));

		// a rooted path makes Path.Combine drop the root, and then fails the check below.
		var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(fullRoot, relative)));

		var isInside = fullPath == fullRoot ||
		               fullPath.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal);
		if (!isInside)
		{
			throw new CliException($"given {what} must stay inside the target folder. {what}=[{relative}] resolves to [{fullPath}], which is outside of [{fullRoot}]");
		}

		return fullPath;
	}

	/// <summary>
	/// A source folder that lives outside the main source folder given to <see cref="CopyProject"/>.
	/// </summary>
	public class ExtraSource
	{
		/// <summary>
		/// The folder to copy .cs files from.
		/// </summary>
		public string srcFolder;

		/// <summary>
		/// Where the files go, relative to the folder the main source is copied into.
		/// </summary>
		public string relativeDst;
	}

	/// <summary>
	/// Write all files into a directory. 
	/// </summary>
	/// <param name="targetDirectory"></param>
	/// <param name="files"></param>
	private static void WriteFilesAtDirectory(string targetDirectory, List<GeneratedFileDescriptor> files)
	{
		foreach (var file in files)
		{
			var fullPath = Path.Combine(targetDirectory, file.FileName);
			var dir = Path.GetDirectoryName(fullPath);
			
			if (Directory.Exists(dir))
			{
				File.SetAttributes(dir, FileAttributes.None);
			}
			else
			{
				// a new directory must stay writable. On macOS and Linux a read only directory rejects
				// the file that is about to be written into it, so the copy would fail on the first
				// folder that did not exist yet.
				Directory.CreateDirectory(dir);
			}
			
			if (File.Exists(fullPath))
			{
				File.SetAttributes(fullPath, FileAttributes.None);
			}
			File.WriteAllText(fullPath, file.Content);
			File.SetAttributes(fullPath, FileAttributes.ReadOnly);
		}
	}

	/// <summary>
	/// Given a path to a csproj, iterate through all the .cs files in the sub directories of the csproj.
	/// This does not honor true MSBuild configurations, this is just a file directory scan.
	///
	/// The resulting paths are relative to the csProjPath's folder
	/// </summary>
	/// <param name="csProjPath"></param>
	/// <returns></returns>
	private static IEnumerable<GeneratedFileDescriptor> GetAllSourceFiles(string csProjPath)
	{
		var dir = Path.GetFullPath(Path.GetDirectoryName(csProjPath));
		return GetAllSourceInDirectory(dir);
	}
	
	private static IEnumerable<GeneratedFileDescriptor> GetAllSourceInDirectory(string dir)
	{
		var toExplore = new Queue<string>();
		toExplore.Enqueue(dir);

		while (toExplore.Count > 0)
		{
			var current = toExplore.Dequeue();

			var files = Directory.GetFiles(current, "*.cs", SearchOption.TopDirectoryOnly);
			foreach (var file in files)
			{
				// TODO: If a project requires a non cs file, then this will not copy it.
				if (!file.EndsWith(".cs")) continue;
				var path = Path.GetRelativePath(dir, file);
				var content = "// This file generated by a copy-operation from another project. \n// Edits to this file will be overwritten by the build process. \n\n" + File.ReadAllText(file);
				yield return new GeneratedFileDescriptor { FileName = path, Content = content};
			}

			var subDirs = Directory.GetDirectories(current);
			foreach (var subDir in subDirs)
			{
				var dirName = Path.GetFileName(subDir);
				if (dirName == "bin") continue;
				if (dirName == "obj") continue;
				toExplore.Enqueue(subDir);
			}
		}
	}

	/// <summary>
	/// A nuget package that has been fetched into memory, ready to be written into a Unity project.
	/// </summary>
	public class FetchedNugetPackage
	{
		public string packageId;
		public string packageVersion;
		public byte[] archiveBytes;

		/// <summary>
		/// The comment prepended to every extracted file, recording where the file came from.
		/// </summary>
		public string fileHeader;
	}

	/// <summary>
	/// Fetch a nuget package into memory without touching the file system.
	/// </summary>
	/// <remarks>
	/// This is deliberately separate from <see cref="WritePackageToUnity"/> so that a caller which is
	/// about to delete the generated code it is replacing can confirm the replacement exists first.
	/// A pinned version that has not been published yet would otherwise leave the Unity project with
	/// its generated source deleted and nothing to put back.
	/// </remarks>
	/// <exception cref="CliException">The package version could not be downloaded.</exception>
	public static async Task<FetchedNugetPackage> FetchPackage(string packageId, string packageVersion)
	{
		var packageUrl = $"https://www.nuget.org/api/v2/package/{packageId}/{packageVersion}";
		var detailUrl = $"https://www.nuget.org/packages/{packageId}/{packageVersion}";

		using (HttpClient client = new HttpClient())
		{
			byte[] zipBytes;
			try
			{
				Log.Debug($"Fetching nuget package from {packageUrl}");
				zipBytes = await client.GetByteArrayAsync(packageUrl);
			}
			catch (HttpRequestException ex)
			{
				var reason = ex.StatusCode == HttpStatusCode.NotFound
					? $"No such package version exists on nuget.org. If {packageVersion} has not been published yet, publish it or pin an already published version."
					: ex.Message;
				throw new CliException(
					$"Failed to download nuget package {packageId}@{packageVersion}. {reason} url=[{packageUrl}]");
			}

			return new FetchedNugetPackage
			{
				packageId = packageId,
				packageVersion = packageVersion,
				archiveBytes = zipBytes,
				fileHeader =
					$"// this file was copied from nuget package {packageId}@{packageVersion}\n// {detailUrl}\n"
			};
		}
	}

	/// <summary>
	/// Write the source files of an already fetched nuget package into a target unity project.
	/// This will generate meta files as well.
	/// </summary>
	/// <param name="package">A package returned by <see cref="FetchPackage"/>.</param>
	/// <param name="packageSrc">The path inside the archive to copy from.</param>
	/// <param name="outputPath">The Unity folder to copy into.</param>
	/// <param name="snapshot">Meta files captured before the target folder was cleaned, used to keep already established guids stable.</param>
	/// <exception cref="CliException"></exception>
	public static async Task WritePackageToUnity(FetchedNugetPackage package, string packageSrc, string outputPath,
		UnityMetaSnapshot snapshot = null)
	{
		// Extract files in memory without saving the entire archive to disk
		using (MemoryStream memoryStream = new MemoryStream(package.archiveBytes))
		{
			using (ZipArchive zipArchive = new ZipArchive(memoryStream))
			{
				await ExtractPackageSource(zipArchive, packageSrc, outputPath, package.fileHeader, snapshot);
			}
		}
	}

	/// <summary>
	/// Download a nuget package from nuget.org and copy the src files into a target unity project.
	/// This will generate meta files as well.
	/// </summary>
	/// <remarks>
	/// A caller that deletes the code it is replacing should call <see cref="FetchPackage"/> before
	/// deleting anything, then <see cref="WritePackageToUnity"/>, rather than using this method.
	/// </remarks>
	/// <param name="packageId"></param>
	/// <param name="packageVersion"></param>
	/// <param name="packageSrc"></param>
	/// <param name="outputPath"></param>
	/// <param name="snapshot">Meta files captured before the target folder was cleaned, used to keep already established guids stable.</param>
	/// <exception cref="CliException"></exception>
	public static async Task DownloadPackage(string packageId, string packageVersion, string packageSrc, string outputPath, UnityMetaSnapshot snapshot = null)
	{
		var package = await FetchPackage(packageId, packageVersion);
		await WritePackageToUnity(package, packageSrc, outputPath, snapshot);
	}

	/// <summary>
	/// Copy every entry under <paramref name="packageSrc"/> out of a nuget archive and into a Unity folder,
	/// generating a meta file for each extracted file.
	/// </summary>
	/// <remarks>
	/// A nuget archive holds no directory entries and no meta files, so this recreates directories without
	/// giving them a meta file. Callers must follow up with <see cref="EnsureFolderMetaFiles"/>.
	/// </remarks>
	public static async Task ExtractPackageSource(ZipArchive zipArchive, string packageSrc, string outputPath,
		string fileHeader, UnityMetaSnapshot snapshot = null)
	{
		// Iterate through each entry in the zip archive
		Log.Debug($"checking log entries for prefix=[{packageSrc}]");
		foreach (ZipArchiveEntry entry in zipArchive.Entries)
		{
			// Check if the entry is one of the files we want to save
			if (!entry.FullName.StartsWith(packageSrc))
			{
				Log.Debug($"skipping {entry.FullName}");
				continue;
			}

			var relativePath = entry.FullName.Substring(packageSrc.Length);
			string filePath = Path.Combine(outputPath, relativePath);

			// Ensure the directory for the file exists
			Directory.CreateDirectory(Path.GetDirectoryName(filePath));

			// Extract the entry to a file on disk
			try
			{
				if (File.Exists(filePath))
				{
					File.Delete(filePath);
				}

				using (Stream entryStream = entry.Open())
				using (FileStream fileStream = File.Create(filePath))
				using (StreamWriter writer = new StreamWriter(fileStream))
				{
					await writer.WriteLineAsync(fileHeader);
					await writer.FlushAsync();
					await entryStream.CopyToAsync(fileStream);
				}

				Log.Debug($"Extracted and saved: {entry.FullName} to {filePath}");

				// seed the guid from the path relative to the package, never the absolute path, so the
				// same file gets the same guid on a build machine and in a local checkout.
				var relativeAssetPath = NormalizeRelativePath(Path.GetRelativePath(outputPath, filePath));
				var metaGuid = snapshot != null && snapshot.TryGetFileGuid(relativeAssetPath, out var existingGuid)
					? existingGuid
					: UnityCliGenerator.ComputeMetaGuid(relativeAssetPath);
				var metaDesc = UnityCliGenerator.GenerateMetaFileWithGuid(filePath, metaGuid);
				await File.WriteAllTextAsync(metaDesc.FileName, metaDesc.Content);
				Log.Debug($"Saved meta file: {metaDesc.FileName}");
			}
			catch (Exception ex)
			{
				Log.Warning($"Failed to handle {entry.FullName}. {ex.GetType().Name} - {ex.Message}");
				throw new CliException(
					$"Failed to handle {entry.FullName}. {ex.GetType().Name} - {ex.Message}");
			}
		}
	}

	/// <summary>
	/// Capture a collection of information about a Beamable unity project
	/// </summary>
	/// <param name="unityPath"></param>
	/// <param name="packageId"></param>
	/// <returns></returns>
	/// <exception cref="CliException"></exception>
	public static GetUnityVersionInfoCommandOutput GetUnityInfo(string unityPath, string packageId)
	{
		if (!TryGetPackageFolder(unityPath, out var packagePath, packageId))
		{
			throw new CliException("No beamable package is installed at that unity location");
		}
		if (!TryGetPackageFolder(unityPath, out var corePackagePath, "com.beamable"))
		{
			throw new CliException("No beamable package is installed at that unity location");
		}
		if (!TryGetUnityProjectNugetVersion(corePackagePath, out var versionData))
		{
			Log.Warning("Given beamable unity project does not have version file");
			versionData = new EnvironmentVersionData
			{
				nugetPackageVersion = "0.0.0"
			};
		}

		if (!TryGetUnityProjectPackageVersion(packagePath, out var packageData))
		{
			Log.Warning("Given beamable package does not have package.json file");
			packageData = new UnityProjectUtil.UnityPackage()
			{
				version = "0.0.0"
			};
		}
		
		return new GetUnityVersionInfoCommandOutput
		{
			packageFolder = packagePath,
			beamableNugetVersion = versionData.nugetPackageVersion,
			sdkVersion = packageData.version
		};
	}

	/// <summary>
	/// Identify where the package folder for the given PackageId is. It could be a local package (/Packages),
	/// or an installed package (/Library/PackageCache) folder.
	/// </summary>
	/// <param name="unityPath"></param>
	/// <param name="packagePath"></param>
	/// <param name="packageId"></param>
	/// <returns></returns>
	public static bool TryGetPackageFolder(string unityPath, out string packagePath, string packageId = "com.beamable")
	{
		packagePath = null;
		var localPackagePath = Path.Combine(unityPath, "Packages", packageId);
		if (Directory.Exists(localPackagePath))
		{
			packagePath = localPackagePath;
			return true;
		}
		
		var packageCache = Path.Combine(unityPath, "Library", "PackageCache");
		var cachedPackages = Directory.GetDirectories(packageCache);
		foreach (var cachedPackage in cachedPackages)
		{
			var cachedPackageName = Path.GetFileName(cachedPackage);
			if (cachedPackageName.StartsWith(packageId + "@"))
			{
				packagePath = cachedPackage; // Library/PackageCache/com.beamable@2.0.0
				return true;
			}
		}

		return false;
	}

	public static bool TryGetUnityProjectNugetVersion(string packagePath, out EnvironmentVersionData versionData)
	{
		versionData = null;
		var versionPath = Path.Combine(packagePath, "Runtime/Environment/Resources/versions-default.json");
		if (!File.Exists(versionPath))
		{
			return false;
		}
		var json = File.ReadAllText(versionPath);
		versionData = JsonConvert.DeserializeObject<EnvironmentVersionData>(json);
		return true;
	}

	public static bool TryGetUnityProjectPackageVersion(string packagePath, out UnityPackage data)
	{
		data = null;
		var packageJsonPath = Path.Combine(packagePath, "package.json");
		if (!File.Exists(packageJsonPath))
		{
			return false;
		}
		var json = File.ReadAllText(packageJsonPath);
		data = JsonConvert.DeserializeObject<UnityPackage>(json);
		return true;
	}

	[Serializable]
	public class UnityPackage
	{
		public string version;
	}

	/// <summary>
	/// Delete the generated source files (and their file metas) under <paramref name="folder"/>,
	/// leaving every directory and every directory meta in place. This is step one of the
	/// delete -> repopulate -> prune sequence; it must not remove directories, because the
	/// replacement source has not arrived yet and a directory that survives keeps its meta GUID.
	/// </summary>
	public static void DeleteGeneratedFiles(string folder, string[] extensions)
	{
		if (!Directory.Exists(folder))
		{
			return;
		}

		foreach (var ext in extensions)
		{
			var filesToDelete = Directory.GetFiles(folder, $"*{ext}", SearchOption.AllDirectories);
			foreach (var file in filesToDelete)
			{
				File.SetAttributes(file, FileAttributes.None);
				File.Delete(file);
			}
		}
	}

	/// <summary>
	/// Delete every directory under <paramref name="folder"/> that is still empty after the
	/// replacement source has been written, along with its sibling directory meta. This is the
	/// final step of the delete -> repopulate -> prune sequence, so a directory the new source
	/// repopulated is left alone and keeps its established GUID.
	/// </summary>
	public static void PruneEmptyDirectoriesAndMetaFiles(string folder)
	{
		if (!Directory.Exists(folder))
		{
			return;
		}

		var directories = Directory.GetDirectories(folder, "*", SearchOption.AllDirectories)
			.OrderByDescending(directory => directory.Length);

		foreach (var directory in directories)
		{
			if (Directory.EnumerateFileSystemEntries(directory).Any())
			{
				continue;
			}

			Directory.Delete(directory);

			var metaFile = $"{directory}.meta";
			if (!File.Exists(metaFile))
			{
				continue;
			}

			File.SetAttributes(metaFile, FileAttributes.None);
			File.Delete(metaFile);
		}
	}

	/// <summary>
	/// Generate a directory meta for every directory under <paramref name="folder"/> that does not
	/// already have one, so a directory the replacement source introduces is importable by Unity.
	/// Directories that already have a meta are left untouched, preserving their GUIDs.
	/// </summary>
	/// <param name="folder">The root folder to backfill. The root itself never gets a meta.</param>
	/// <param name="snapshot">
	/// Optional meta files captured before the folder was regenerated. A directory whose meta was
	/// captured there gets that exact content back, so a Unity-authored meta keeps its GUID rather
	/// than being replaced by a generated one.
	/// </param>
	/// <returns>
	/// The relative paths of the directories whose meta file was written. Returned rather than logged,
	/// so this stays callable from contexts that have no logger configured.
	/// </returns>
	public static List<string> EnsureFolderMetaFiles(string folder, UnityMetaSnapshot snapshot = null)
	{
		var restored = new List<string>();
		if (!Directory.Exists(folder))
		{
			return restored;
		}

		foreach (var directory in Directory.GetDirectories(folder, "*", SearchOption.AllDirectories))
		{
			var metaFile = $"{directory}.meta";
			if (File.Exists(metaFile))
			{
				continue;
			}

			var relativePath = NormalizeRelativePath(Path.GetRelativePath(folder, directory));
			if (IsUnityHiddenPath(relativePath))
			{
				continue;
			}

			string content;
			if (snapshot != null &&
			    snapshot.folderMetaContentByRelativePath.TryGetValue(relativePath, out var capturedContent))
			{
				content = capturedContent;
			}
			else
			{
				// nothing to restore, so seed the guid from the package relative path to keep it
				// identical between a local checkout and a build machine.
				content = UnityCliGenerator.GenerateFolderMetaFile(directory,
					UnityCliGenerator.ComputeMetaGuid(relativePath)).Content;
			}

			WriteFileAllowingReadOnlyParent(metaFile, content);
			restored.Add(relativePath);
		}

		return restored;
	}

	/// <summary>
	/// The meta files that existed in a Unity folder before it was regenerated.
	/// Captured so that established asset guids survive a delete-and-replace cycle.
	/// </summary>
	public class UnityMetaSnapshot
	{
		/// <summary>
		/// Verbatim content of each directory meta file, keyed by the directory path relative to the
		/// snapshot root. Stored verbatim so a Unity-authored meta is restored exactly as it was.
		/// </summary>
		public readonly Dictionary<string, string> folderMetaContentByRelativePath =
			new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		/// <summary>
		/// The guid of each file meta, keyed by the <i>asset</i> path relative to the snapshot root.
		/// For example <c>Runtime/Api/AliasHelper.cs</c>, not <c>Runtime/Api/AliasHelper.cs.meta</c>.
		/// </summary>
		public readonly Dictionary<string, string> fileGuidByRelativePath =
			new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		public bool TryGetFileGuid(string relativeAssetPath, out string guid) =>
			fileGuidByRelativePath.TryGetValue(NormalizeRelativePath(relativeAssetPath), out guid);
	}

	/// <summary>
	/// Relative paths are used as dictionary keys and as guid hash seeds, so they must not depend on
	/// the host platform's directory separator.
	/// </summary>
	private static string NormalizeRelativePath(string relativePath) => relativePath.Replace('\\', '/');

	private static readonly Regex GuidLinePattern =
		new Regex(@"^\s*guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.Multiline);

	/// <summary>
	/// Record the existing meta files under <paramref name="root"/> before it is regenerated, so that
	/// <see cref="EnsureFolderMetaFiles"/> and <see cref="ExtractPackageSource"/> can put the same
	/// guids back rather than minting new ones.
	/// </summary>
	public static UnityMetaSnapshot CaptureMetaSnapshot(string root)
	{
		var snapshot = new UnityMetaSnapshot();
		if (!Directory.Exists(root))
		{
			return snapshot;
		}

		foreach (var directory in Directory.GetDirectories(root, "*", SearchOption.AllDirectories))
		{
			var metaFile = $"{directory}.meta";
			if (!File.Exists(metaFile))
			{
				continue;
			}

			var relativePath = NormalizeRelativePath(Path.GetRelativePath(root, directory));
			snapshot.folderMetaContentByRelativePath[relativePath] = File.ReadAllText(metaFile);
		}

		foreach (var metaFile in Directory.GetFiles(root, "*.meta", SearchOption.AllDirectories))
		{
			var assetPath = metaFile.Substring(0, metaFile.Length - ".meta".Length);
			if (Directory.Exists(assetPath))
			{
				// folder metas were captured above, verbatim
				continue;
			}

			var match = GuidLinePattern.Match(File.ReadAllText(metaFile));
			if (!match.Success)
			{
				continue;
			}

			var relativePath = NormalizeRelativePath(Path.GetRelativePath(root, assetPath));
			snapshot.fileGuidByRelativePath[relativePath] = match.Groups[1].Value;
		}

		return snapshot;
	}

	/// <summary>
	/// Unity ignores any path segment ending in <c>~</c>, so those directories must not get a meta file.
	/// </summary>
	public static bool IsUnityHiddenPath(string relativePath) =>
		relativePath.Split('/').Any(segment => segment.EndsWith("~"));

	/// <summary>
	/// Directories written by <see cref="CopyProject"/> are marked read only, which on unix clears the
	/// write permission bit and would block writing a sibling meta file.
	/// </summary>
	private static void WriteFileAllowingReadOnlyParent(string filePath, string content)
	{
		var parent = Path.GetDirectoryName(filePath);
		if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
		{
			File.SetAttributes(parent, FileAttributes.None);
		}

		if (File.Exists(filePath))
		{
			File.SetAttributes(filePath, FileAttributes.None);
		}

		File.WriteAllText(filePath, content);
	}

	/// <summary>
	/// Find every directory under <paramref name="root"/> that Unity would import but that has no
	/// sibling meta file. The root itself and Unity-hidden directories are excluded.
	/// </summary>
	public static List<string> FindDirectoriesMissingMetaFiles(string root)
	{
		var missing = new List<string>();
		if (!Directory.Exists(root))
		{
			return missing;
		}

		foreach (var directory in Directory.GetDirectories(root, "*", SearchOption.AllDirectories))
		{
			var relativePath = NormalizeRelativePath(Path.GetRelativePath(root, directory));
			if (IsUnityHiddenPath(relativePath))
			{
				continue;
			}

			if (File.Exists($"{directory}.meta"))
			{
				continue;
			}

			missing.Add(relativePath);
		}

		missing.Sort(StringComparer.Ordinal);
		return missing;
	}

	/// <summary>
	/// Deletes files with the specified extensions, then removes any descendant directories left empty.
	/// Directories containing Unity-owned files, such as assembly definitions, are preserved.
	/// </summary>
	/// <remarks>
	/// Pruning in the same pass as the delete is what dropped 62 folder metas from the 6.1.0-PREVIEW
	/// RC1 and RC2 tarballs. Prefer <see cref="DeleteGeneratedFiles"/>, then repopulating the folder,
	/// then <see cref="EnsureFolderMetaFiles"/> and <see cref="PruneEmptyDirectoriesAndMetaFiles"/>.
	/// </remarks>
	/// <param name="folder">The root folder to clean. The root folder itself is never deleted.</param>
	/// <param name="extensions">The file extensions to delete.</param>
	public static void DeleteAllFilesWithExtensionsAndEmptyDirectories(string folder, string[] extensions)
	{
		DeleteGeneratedFiles(folder, extensions);
		PruneEmptyDirectoriesAndMetaFiles(folder);
	}
}
