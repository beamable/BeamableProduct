using Beamable.Server;
using Beamable.Server.Api.Notifications;
using cli.Portal;
using cli.Services.Web;
using cli.Utils;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace cli.Services.PortalExtension;


[Serializable]
public class ExtensionBuildMetaData
{
	public string Name;
	public string ToolkitVersion;
	public PortalExtensionPackageProperties Properties;

	/// <summary>
	/// The ids of the sites this extension declares (<c>beamable.sites[].id</c>) and renders with
	/// <c>&lt;BeamExtensionSite site="…" /&gt;</c>. Filled from the declarations at build, never from the
	/// source. May be null/empty (or absent entirely in metadata built before this field existed).
	/// </summary>
	public List<string> ExtensionSites;
}

public class PortalExtensionDiscoveryService : Microservice
{

	// Note: this creates source code leaking, even tho the service has an ever changing Guid
	[Callable]
	public ExtensionBuildData RequestPortalExtensionData(string currentHash = "")
	{
		var observer = Provider.GetService<PortalExtensionObserver>();

		ExtensionBuildData buildData = observer.GetAppBuild(currentHash);

		return buildData;
	}
}

/// <summary>
/// Zone (cid.zid) variant of <see cref="PortalExtensionDiscoveryService"/>. Used as the route source when a
/// portal extension declares <c>beamable.serviceScope: "zone"</c>, so its backing service boots as a
/// <see cref="ZoneMicroservice"/> (no realm SDK). The route body is identical — it only needs
/// <see cref="ZoneMicroservice.Provider"/> to reach the neutral <see cref="PortalExtensionObserver"/>.
/// </summary>
public class PortalExtensionDiscoveryZoneService : ZoneMicroservice
{
	[Callable]
	public ExtensionBuildData RequestPortalExtensionData(string currentHash = "")
	{
		var observer = Provider.GetService<PortalExtensionObserver>();
		return observer.GetAppBuild(currentHash);
	}
}

[Serializable]
public class ExtensionBuildData
{
	public bool IsFullBuild;
	public string FullData;

	public bool IsError;
	public string ErrorMessage;
	public string ErrorStackTrace;

	public int DiffAlgorithmVersion;
	public DiffInstructions DiffInstructionsJs;
	public DiffInstructions DiffInstructionsCss;
	public DiffInstructions DiffInstructionsMetadata;

	public string CurrentHash;
}

public class PortalExtensionObserver
{
	private static readonly string[] _defaultFilesExtensionsToObserve = new string[] { "css", "js", "html", "tsx", "jsx", "ts" };
	private bool _alreadyStarted;

	private PortalExtensionDef _metaData;

	private PortalExtensionBuildHistory _buildHistory;

	private CancellationTokenSource _cancelToken;

	// The watcher raises OnChanged on thread-pool threads with no serialisation, so two events can
	// reach BuildExtension at once and collide writing metadata.json. Rebuilds are serialised here.
	private readonly object _buildLock = new object();
	private IMicroserviceServerNotificationsApi _notificationsApi;
	private IMicroserviceAttributes _attributes;
	private BeamActivity _rootActivity;
	private BeamoLocalManifest _manifest;

	public string AppFilesPath => _metaData.AbsolutePath;

	public PortalExtensionDef ExtensionMetaData
	{
		get
		{
			if (_metaData == null)
			{
				throw new Exception("The property ExtensionMetaData needs a valid path");
			}

			return _metaData;
		}
		set
		{
			if (value is null)
			{
				throw new Exception("Value for this property cannot be null");
			}

			_metaData = value;
		}
	}

	public BeamActivity RootActivity
	{
		get => _rootActivity;
		set => _rootActivity = value;
	}

	public string MetadataPath => Path.Combine(AppFilesPath, "assets", "metadata.json");

	/// <summary>The error of the most recent build, or null when it succeeded (or none ran yet).</summary>
	public string LatestBuildError
	{
		get
		{
			if (_buildHistory == null || _buildHistory.Count == 0) return null;
			var latest = _buildHistory.GetFirst();
			return latest.IsError ? latest.ErrorMessage : null;
		}
	}

	public List<string> FileExtensions = new List<string>();

	public void CancelDiscovery()
	{
		_cancelToken.Cancel();
	}

	public void ConfigureServiceData(IMicroserviceServerNotificationsApi notificationApi, IMicroserviceAttributes attributes, BeamActivity beamActivity, BeamoLocalManifest manifest)
	{
		_notificationsApi = notificationApi;
		_attributes = attributes;
		_rootActivity = beamActivity;
		_manifest = manifest;
	}

	public void ConfigureServiceData(PortalExtensionDef extensionMetaData, BeamActivity beamActivity)
	{
		_metaData = extensionMetaData;
		_rootActivity = beamActivity;
	}

	public void BuildExtension()
	{
		lock (_buildLock)
		{
			BuildExtensionUnsafe();
		}
	}

	private void BuildExtensionUnsafe()
	{
		using var childActivity = _rootActivity.CreateChild("Build extension");

		if (_buildHistory == null)
		{
			_buildHistory = new PortalExtensionBuildHistory(10);
		}

		StartProcessResult result = StartProcessUtil.Run("npm", "run beam-build", useShell: true, workingDirectoryPath: AppFilesPath).WaitForResult();
		CreateMetaDataFile();

		if (result.exit != 0)
		{
			// Bundlers report the failing import/syntax error on stdout as often as on stderr, so keep
			// whichever one actually carries the message.
			var buildError = string.IsNullOrWhiteSpace(result.stderr) ? result.stdout : result.stderr;

			// Without this the reason only ever reaches the portal payload, never the terminal the user is
			// watching, so a broken extension looks like it silently did nothing.
			Log.Error("Portal extension [{name}] failed to build. npm exited with {exit}.\n{buildError}",
				_metaData.Name, result.exit, buildError);

			_buildHistory.Add(new PortalExtensionBuild()
			{
				 IsError = true,
				 ErrorMessage = buildError,
				 Checksum = Guid.NewGuid().ToString() // Just put a random guid here, this is just so it's not confused with an empty string, that means that no build was found
			});
			return;
		}

		// An invalid site declaration fails a build that compiled, like a compile error: the portal shows it, and the
		// terminal says why.
		var declarationError = PortalExtensionSiteDeclarationChecks.GetErrorMessage(_metaData.Name, _metaData.Properties);
		if (declarationError != null)
		{
			Log.Error(declarationError);
			_buildHistory.Add(new PortalExtensionBuild()
			{
				IsError = true,
				ErrorMessage = declarationError,
				Checksum = Guid.NewGuid().ToString()
			});
			return;
		}

		try
		{
			var build = CreateAppBuildData();
			_buildHistory.Add(build);

			var mainJsPath = Path.Combine(AppFilesPath, "assets", "index.js");
			var mainCssPath = Path.Combine(AppFilesPath, "assets", "style.css");

			long metadataBytes = File.Exists(MetadataPath) ? new FileInfo(MetadataPath).Length : 0;
			long jsSizeBytes = File.Exists(mainJsPath) ? new FileInfo(mainJsPath).Length : 0;
			long cssSizeBytes = File.Exists(mainCssPath) ? new FileInfo(mainCssPath).Length : 0;


			childActivity.SetTags(new TelemetryAttributeCollection()
				.With(TelemetryAttributes.PortalExtensionMetadataSize(metadataBytes))
				.With(TelemetryAttributes.PortalExtensionJsSize(jsSizeBytes))
				.With(TelemetryAttributes.PortalExtensionCssSize(cssSizeBytes))
				.With(TelemetryAttributes.PortalExtensionTotalSize(metadataBytes + jsSizeBytes + cssSizeBytes))
				.With(TelemetryAttributes.PortalExtensionName(_metaData.Name)));
		}
		catch (Exception e)
		{
			throw new CliException($"Failed to generate portal extension metadata file. \nCheck exception: [\n{e.Message}] \nStackTrace: [{e.StackTrace}]"
				.Trim());
		}
	}

	/// <summary>
	/// Installs the extension's dependencies as its lockfile pins them, then, given a <paramref name="localWebPackages"/>
	/// overlay (a local run of a stack with the local web packages), puts those builds over them. A deploy passes none,
	/// so it always ships what the lockfile pins.
	/// </summary>
	public void InstallDeps(WebPackagesOverlay localWebPackages = null)
	{
		using var childActivity = _rootActivity.CreateChild("Install Dependencies");

		// Vite resolves a file:-linked library's own imports (e.g. portal-ui's antlr4) from the library's folder,
		// and npm never installs a linked package's deps, so each library needs its own node_modules (as CI does).
		foreach (var libDir in LinkedLibraryDirs(AppFilesPath))
			InstallLibraryDeps(libDir);

		StartProcessResult result = StartProcessUtil.Run("npm", "install", useShell: true, workingDirectoryPath: AppFilesPath).WaitForResult();
		if (result.exit != 0)
		{
			throw new CliException($"Failed to generate portal extension dependencies. \nCheck errors: \n{result.stderr} \nAll logs: {result.stdout}"
				.Trim());
		}

		var marker = Path.Combine(AppFilesPath, "node_modules", WebPackagesService.OverlayMarker);
		if (localWebPackages != null)
			WebPackagesService.ApplyOverlay(AppFilesPath, localWebPackages);
		else if (File.Exists(marker))
			File.Delete(marker); // the install above put the locked versions back

		childActivity.SetTag(TelemetryAttributes.PortalExtensionName(_metaData.Name));
		// Don't need to track for Duration for install as Activity already does it
	}

	/// <summary>The folders of the portal extension libraries <paramref name="packageDir"/> links with <c>file:</c>, transitively.</summary>
	public static List<string> LinkedLibraryDirs(string packageDir)
	{
		var found = new List<string>();
		var pending = new Stack<string>();
		pending.Push(packageDir);
		while (pending.Count > 0)
		{
			var dir = pending.Pop();
			JObject root;
			try { root = JObject.Parse(File.ReadAllText(Path.Combine(dir, "package.json"))); }
			catch { continue; }

			foreach (var block in new[] { "dependencies", "devDependencies" })
			{
				if (root[block] is not JObject deps) continue;
				foreach (var (_, token) in deps)
				{
					var value = token?.ToString();
					if (value == null || !value.StartsWith("file:")) continue;
					var libDir = Path.GetFullPath(Path.Combine(dir, value.Substring("file:".Length)));
					if (found.Contains(libDir, StringComparer.OrdinalIgnoreCase)) continue;
					var info = BeamoLocalSystem.TryReadPortalExtensionPackage(Path.Combine(libDir, "package.json"));
					if (info?.BeamableProperties?.IsPortalExtensionLib != true) continue;
					found.Add(libDir);
					pending.Push(libDir);
				}
			}
		}

		return found;
	}

	/// <summary>
	/// Runs <c>npm install</c> in a library folder unless its last install is newer than its package.json and lockfile.
	/// Extensions start as parallel processes that share libraries, so a machine-wide mutex keeps two installs out of
	/// one folder.
	/// </summary>
	private static void InstallLibraryDeps(string libDir)
	{
		var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(libDir.ToLowerInvariant())))[..32];
		using var mutex = new Mutex(false, "beam-npm-install-" + key);
		try { mutex.WaitOne(); }
		catch (AbandonedMutexException) { /* a killed install held it; we own it now */ }

		try
		{
			// npm rewrites node_modules/.package-lock.json last on every successful install.
			var installed = File.GetLastWriteTimeUtc(Path.Combine(libDir, "node_modules", ".package-lock.json"));
			if (installed >= File.GetLastWriteTimeUtc(Path.Combine(libDir, "package.json"))
			    && installed >= File.GetLastWriteTimeUtc(Path.Combine(libDir, "package-lock.json")))
				return;

			var result = StartProcessUtil.Run("npm", "install", useShell: true, workingDirectoryPath: libDir).WaitForResult();
			if (result.exit != 0)
				throw new CliException($"Failed to install the dependencies of portal extension library [{libDir}]. \nCheck errors: \n{result.stderr} \nAll logs: {result.stdout}"
					.Trim());
		}
		finally
		{
			mutex.ReleaseMutex();
		}
	}

	/// <summary>
	/// Writes <c>assets/metadata.json</c>, creating the assets folder if the build has not produced it yet.
	/// Public so the folder/stale-directory handling can be covered without shelling out to npm.
	/// </summary>
	public void CreateMetaDataFile()
	{
		var metadataContent = new ExtensionBuildMetaData
		{
			Name = ExtensionMetaData.Name,
			ToolkitVersion = ExtensionMetaData.GetToolkitVersion(),
			Properties = ExtensionMetaData.Properties,
			// From the declarations only, never a scan of the source: this also runs after a failed build.
			ExtensionSites = GetDeclaredSiteIds(ExtensionMetaData.Properties)
		};

		var metadataContentJson = JsonConvert.SerializeObject(metadataContent, Formatting.Indented);

		try
		{
			string metaDataDir = Path.GetDirectoryName(MetadataPath);

			// Create the *assets* folder, not the metadata file's own path. Creating MetadataPath here left a
			// directory named "metadata.json" behind, and every later run then failed the write below with
			// "Access to the path ... is denied" no matter what the build did.
			if (!string.IsNullOrEmpty(metaDataDir) && !Directory.Exists(metaDataDir))
			{
				Directory.CreateDirectory(metaDataDir);
			}

			// Self-heal a workspace an earlier CLI already poisoned that way. Nothing else ever puts a
			// directory at this path, so removing it is safe and saves the user a manual delete.
			if (Directory.Exists(MetadataPath))
			{
				Directory.Delete(MetadataPath, true);
			}

			File.WriteAllText(MetadataPath, metadataContentJson);
		}
		catch (Exception e)
		{
			// A raw IO exception here escapes the CliException handler that wraps the extension startup and
			// takes the whole `beam project run` process down; surface it as a CLI error instead.
			throw new CliException(
				$"Failed to write the portal extension metadata file at [{MetadataPath}]. Message = [{e.Message}] StackTrace = [{e.StackTrace}]");
		}
	}

	/// <summary>The ids of the sites the extension declares (<c>beamable.sites[].id</c>), once each, in order.</summary>
	public static List<string> GetDeclaredSiteIds(PortalExtensionPackageProperties properties)
	{
		return (properties?.Sites ?? new List<PortalExtensionSiteDeclaration>())
			.Select(s => s?.Id)
			.Where(id => !string.IsNullOrEmpty(id))
			.Distinct()
			.ToList();
	}

	public PortalExtensionBuild CreateAppBuildData()
	{
		var mainJsPath = Path.Combine(AppFilesPath, "assets", "index.js");
		var mainCssPath = Path.Combine(AppFilesPath, "assets", "style.css");
		var metadataPath = Path.Combine(AppFilesPath, "assets", "metadata.json");

		if (!File.Exists(mainJsPath) || !File.Exists(mainCssPath) || !File.Exists(metadataPath))
		{
			throw new CliException($"Could not find the portal extension built files. These should exist: [\"{mainJsPath}\", \"{mainCssPath}\", \"{metadataPath}\"]");
		}

		string[] currentJsLines = File.ReadLines(mainJsPath).ToArray();
		string[] currentCssLines = File.ReadLines(mainCssPath).ToArray();
		string[] currentMetadataLines = File.ReadLines(metadataPath).ToArray();

		var computedHash = GetBuildHash(currentJsLines, currentCssLines, currentMetadataLines);
		var bundle = ConvertBuiltFiles(new []{mainJsPath, mainCssPath, metadataPath});

		return new PortalExtensionBuild()
		{
			javascriptLines = currentJsLines,
			cssLines = currentCssLines,
			metadataLines = currentMetadataLines,
			FullBuild =  bundle,
			Checksum = computedHash,
		};
	}

	public (string hash, string bundle) GetFullBundleWithOnlyMetadata()
	{
		string[] currentMetadataLines = File.ReadLines(MetadataPath).ToArray();
		var computedHash = GetBuildHash(Array.Empty<string>(), Array.Empty<string>(), currentMetadataLines);
		var bundle = ConvertBuiltFiles(new []{MetadataPath});

		return (computedHash, bundle);
	}

	public ExtensionBuildData GetAppBuild(string clientHash)
	{
		var recentBuild = _buildHistory.GetFirst();

		if (recentBuild.IsError)
		{
			(string hash, string bundle) = GetFullBundleWithOnlyMetadata();
			return new ExtensionBuildData() { IsError = true, ErrorMessage = recentBuild.ErrorMessage, ErrorStackTrace = "", FullData = bundle, CurrentHash = hash };
		}

		if (_buildHistory.Get(clientHash, out var oldBuild))
		{
			// calculate diff
			var diffJs = PortalExtensionDiff.GetDiffInstructions(oldBuild.javascriptLines, recentBuild.javascriptLines);
			var diffCss = PortalExtensionDiff.GetDiffInstructions(oldBuild.cssLines, recentBuild.cssLines);
			var diffMetadata = PortalExtensionDiff.GetDiffInstructions(oldBuild.metadataLines, recentBuild.metadataLines);

			return new ExtensionBuildData()
			{
				CurrentHash = recentBuild.Checksum,
				IsFullBuild = false,
				DiffInstructionsJs = diffJs,
				DiffInstructionsCss = diffCss,
				DiffInstructionsMetadata = diffMetadata,
				DiffAlgorithmVersion = PortalExtensionDiff.AlgorithmVersion
			};
		}

		return new ExtensionBuildData()
		{
			IsFullBuild = true,
			CurrentHash = recentBuild.Checksum,
			FullData = recentBuild.FullBuild,
		};
	}

	public static string GetBuildHash(string[] fileA, string[] fileB, string[] fileC)
	{
		var sequenceA = fileA.Select((val, index) => new KeyValuePair<string, string>($"A:{index}", val));

		var sequenceB = fileB.Select((val, index) => new KeyValuePair<string, string>($"B:{index}", val));

		var sequenceC = fileC.Select((val, index) => new KeyValuePair<string, string>($"C:{index}", val));

		var combined = sequenceA.Concat(sequenceB).Concat(sequenceC);

		StringBuilder sb = new StringBuilder();
		foreach (var item in combined)
		{
			sb.Append($"[{item.Key},{item.Value}]");
		}

		using (SHA256 sha256 = SHA256.Create())
		{
			byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
			return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
		}
	}

	public async Task StartExtensionFileWatcher(CancellationToken token = default)
	{
		if (_alreadyStarted)
		{
			return;
		}

		_alreadyStarted = true;

		var fileExtensions = _defaultFilesExtensionsToObserve.ToList();
		fileExtensions.AddRange(FileExtensions);
		fileExtensions = fileExtensions.Distinct().ToList();

		// Watch the extension itself plus any shared libraries it depends on, so editing a linked
		// library rebuilds the extension that consumes it.
		var watchPaths = new List<string> { AppFilesPath };
		watchPaths.AddRange(GetLinkedLibraryPaths());

		var watchers = new List<FileSystemWatcher>();
		try
		{
			foreach (var watchPath in watchPaths)
			{
				var watcher = new FileSystemWatcher(watchPath);
				watcher.Filters.Clear();

				foreach (var ext in fileExtensions)
				{
					watcher.Filters.Add($"*.{ext}");
				}

				watcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName;

				watcher.IncludeSubdirectories = true;
				watcher.EnableRaisingEvents = true;

				watcher.Changed += OnChanged;
				watcher.Created += OnChanged;
				watcher.Deleted += OnChanged;
				watcher.Renamed += OnChanged;

				watchers.Add(watcher);
			}

			while (!token.IsCancellationRequested)
			{
				await Task.Delay(250, token);
			}
		}
		finally
		{
			foreach (var watcher in watchers)
			{
				watcher.Dispose();
			}
		}
	}

	/// <summary>
	/// Resolves the real source directories of any "file:" library dependencies declared in the
	/// extension's package.json, so they can be watched for live-rebuild alongside the extension.
	/// </summary>
	private List<string> GetLinkedLibraryPaths()
	{
		var paths = new List<string>();
		try
		{
			var packagePath = ExtensionMetaData.AbsolutePackageJsonPath;
			if (!File.Exists(packagePath))
			{
				return paths;
			}

			var root = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(packagePath));
			if (root["dependencies"] is not Newtonsoft.Json.Linq.JObject dependencies)
			{
				return paths;
			}

			foreach (var (_, token) in dependencies)
			{
				var value = token?.ToString();
				if (string.IsNullOrEmpty(value) || !value.StartsWith("file:"))
				{
					continue;
				}

				var relPath = value.Substring("file:".Length);
				var resolved = Path.GetFullPath(Path.Combine(AppFilesPath, relPath));
				if (Directory.Exists(resolved))
				{
					paths.Add(resolved);
				}
			}
		}
		catch
		{
			// If the package.json can't be read we simply don't add extra watchers.
		}

		return paths;
	}

	private string ConvertBuiltFiles(string[] paths)
	{
		using (var memoryStream = new MemoryStream())
		{
			using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
			{
				foreach (var path in paths)
				{
					var file1Entry = archive.CreateEntry(Path.GetFileName(path));
					using (var entryStream = file1Entry.Open())
					using (var streamWriter = new StreamWriter(entryStream))
					{
						streamWriter.Write(File.ReadAllText(path));
					}
				}
			}

			memoryStream.Position = 0;
			byte[] zipBytes = memoryStream.ToArray();
			return Convert.ToBase64String(zipBytes);
		}
	}

	private void OnChanged(object sender, FileSystemEventArgs e)
	{
		string assetsFolder = $"assets{Path.DirectorySeparatorChar}"; 
		string nodeModuleFolder = $"node_modules{Path.DirectorySeparatorChar}";
		string beamableClients = Path.Combine("beamable", "clients");
		
		if (e.Name != null && (e.Name.Contains(assetsFolder) || e.Name.Contains(nodeModuleFolder) || e.Name.Contains(beamableClients)))
		{
			return; // this case we ignore because these are the build files
		}

		// A FileSystemWatcher callback runs on a thread-pool thread, so anything that escapes here takes the
		// whole `beam project run` process down with it — killing every service and extension in the group,
		// not just this one. A failed rebuild has to stay a failed rebuild.
		try
		{
			// build the app since there are new changes in the src files
			BuildExtension();

			//TODO: check this back once event subscriptions change
			_notificationsApi?.NotifyServer(true, "notify-portalextension",
				new PortalExtensionNotifyPayload()
				{
					serviceName = _attributes.MicroserviceName ,
					extensionName = _metaData.Name,
					extensionProperties = _metaData.Properties
				});
		}
		catch (Exception ex)
		{
			Log.Error($"Portal extension [{_metaData?.Name}] failed to rebuild after a file change: {ex.Message}");
		}
	}

	[Serializable]
	public class PortalExtensionNotifyPayload
	{
		public string serviceName;
		public string extensionName;
		public PortalExtensionPackageProperties extensionProperties;
	}
}
