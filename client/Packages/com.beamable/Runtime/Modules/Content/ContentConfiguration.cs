using Beamable.Common.BeamCli.Contracts;
using Beamable.Common.Content;
using Beamable.Modules.Content;
using System;
using System.Linq;
using UnityEngine;
using static Beamable.Common.Constants.Features.ContentManager;
using static Beamable.Common.Constants.MenuItems.Assets;

namespace Beamable.Content
{
#if BEAMABLE_DEVELOPER
	[CreateAssetMenu(
		fileName = "Content Configuration",
		menuName = Paths.MENU_ITEM_PATH_ASSETS_BEAMABLE_CONFIGURATIONS + "/" +
				  "Content Configuration")]
#endif
	public class ContentConfiguration : ModuleConfigurationObject
	{
		public static ContentConfiguration Instance => Get<ContentConfiguration>();

		[Tooltip("Multiple content namespaces are an advanced feature. You can deploy content to a parallel content namespace. You will need to write code in your game to decide which namespace to use. Beamable features like Commerce, Inventory, or Events will only work with content deployed to the \"global\" namespace. ")]
		[ReadonlyIf(nameof(multipleContentNamespacesSettingLocked), negate = false)]
		public bool EnableMultipleContentNamespaces = false;

		[HideInInspector]
		public bool multipleContentNamespacesSettingLocked;

#if UNITY_EDITOR
		[HideInInspector]
		[Obsolete("Local content mode uses the namespace selected in the Content window. This field is ignored.")]
		public string EditorManifestID = DEFAULT_MANIFEST_ID;

        [Tooltip("In editor, when downloading content, this controls the batch size of the download. By default, it is 100.")]
        public OptionalInt EditorDownloadBatchSize;

        /// <summary>
        /// Controls the maximum parallel content-file downloads used by editor content sync. Leave unset to use the CLI default; use 0 for unbounded parallelism.
        /// </summary>
        [Tooltip("In editor, when syncing content from the realm, this controls how many content files can be downloaded in parallel. Leave unset to use the CLI default. Use 0 for unbounded parallelism.")]
        public OptionalInt EditorSyncDownloadMaxParallelCount;
#endif

		[Tooltip("When enabled, content checksum will be calculated based on default object property order.")]
		public bool EnablePropertyOrderDependenceForContentChecksum = true;

		// Local Mode is a per-developer, per-project preference, never part of the shared asset:
		// pulling a teammate's configuration must not change this developer's content source.
		// Without a saved preference, Local Mode is off. Unsaved instances keep the value in memory.
		[NonSerialized] private bool _transientLocalContent;
#if UNITY_EDITOR
		[NonSerialized] private bool _isProjectAsset;
		// One Editor per project and the setter is the only writer, so the value can be cached.
#if UNITY_6000_7_OR_NEWER
		[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
		private static string _localContentPreferenceKey;
#if UNITY_6000_7_OR_NEWER
		[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
		private static bool? _localContentPreference;
#endif
		public bool EnableLocalContentInEditor
		{
			get
			{
#if UNITY_EDITOR
				if (IsProjectAsset)
					return _localContentPreference ??= UnityEditor.EditorPrefs.GetBool(LocalContentPreferenceKey, false);
#endif
				return _transientLocalContent;
			}
			set
			{
#if UNITY_EDITOR
				if (IsProjectAsset)
				{
					UnityEditor.EditorPrefs.SetBool(LocalContentPreferenceKey, value);
					_localContentPreference = value;
					return;
				}
#endif
				_transientLocalContent = value;
			}
		}

#if UNITY_EDITOR
		// An asset stays an asset for its lifetime; only unsaved instances keep asking.
		private bool IsProjectAsset => _isProjectAsset || (_isProjectAsset = UnityEditor.AssetDatabase.Contains(this));
		internal static string LocalContentPreferenceKey =>
			_localContentPreferenceKey ??= LocalContentPreferenceKeyFor(Application.dataPath);
		// For tests that write EditorPrefs directly.
		internal static void ResetLocalContentPreferenceCache() => _localContentPreference = null;
		internal static string LocalContentPreferenceKeyFor(string projectAssetsPath)
		{
			var path = System.IO.Path.GetFullPath(projectAssetsPath).Replace('\\', '/').TrimEnd('/');
			if (Application.platform == RuntimePlatform.WindowsEditor) path = path.ToLowerInvariant();
			return "Beamable.Content.LocalMode." + Hash128.Compute(path);
		}
#endif

		[Tooltip("When using Local Content Mode In Editor, simulate how long each content reference will take to fetch.")]
		public OptionalFloat LocalContentReferenceDelaySeconds;

		[Tooltip("When using Local Content Mode In Editor, simulate how long the manifest will take to fetch.")]
		public OptionalFloat LocalContentManifestDelaySeconds;

		[Tooltip("This is the starting manifest ID that will be used when the game starts up. If you change it here, the Beamable API will initialize with content from this namespace. You can also update the setting at runtime.")]
		[SerializeField, ReadonlyIf(nameof(EnableMultipleContentNamespaces), negate = true, specialDrawer = ReadonlyIfAttribute.SpecialDrawer.DelayedString)]
		private string _runtimeManifestID = DEFAULT_MANIFEST_ID;
		public string RuntimeManifestID
		{
			get => ValidateManifestID(_runtimeManifestID);
			set => _runtimeManifestID = ValidateManifestID(value);
		}
		
		[Tooltip("Show schema mismatch notices for the local C# model. Turning this off hides notices only. Unsupported fields remain protected during normal edits, and an edit refused for that reason still offers the schema review.")]
		public bool validateSchemaDifference = true;

		[Tooltip("When enabled, the SDK asks the backend to omit content tags from the public manifest. This reduces manifest download size for games that use tags only for backend organization. Note: client-side tag-based ContentQuery filtering (e.g. \"tag:weapon\") will return no results when this is enabled, because the manifest does not carry tag data.")]
		public bool OmitContentManifestTags = false;

		[Header("Baking")]
		[Tooltip("Create zip archive of content upon baking. Makes first content resolve call longer due to decompression.")]
		public bool EnableBakedContentCompression = true;

		[Tooltip("Re-bake content on each build. This option is available only on Standalone build target.")]
		public bool BakeContentOnBuild = true;

		[Tooltip("This options is used for disable content download exceptions to allow manual repairs.")]
		public bool DisableContentDownloadExceptions = false;

		[Header("Content Snapshot")]
		[Tooltip("This define what will be the AutoSnapshot types to be taken after publishing content from Unity.")]
		public AutoSnapshotType OnPublishAutoSnapshotType = AutoSnapshotType.LocalOnly;

		[Tooltip("This define the max stored local snapshot taken when auto creating snapshot during publish, when hit the desired value, the older one will be replaced by the new auto generated one")]
		public OptionalInt MaxLocalAutoSnapshot;
		
			
		
		[Header("Content Editor")]
		[Tooltip("This option will change the Max size of Content Items before showing it as a list.")]
		public int MaxContentVisibleItems = 15;

		[Tooltip("Controls how many published content history entries are shown per page in the Content Manager. Values are clamped between 10 and 50.")]
		[Range(10, 50)]
		public int HistoryEntriesPerPage = 10;

		public ContentTextureConfiguration ContentTextureConfiguration;

		public ContentParameterProvider ParameterProvider
		{
			get
			{
				var manifestID = RuntimeManifestID;
				if (!EnableMultipleContentNamespaces && manifestID != DEFAULT_MANIFEST_ID)
				{
					Debug.LogWarning($"Beamable API is using manifest with id '{manifestID}' while manifest namespaces feature is disabled!");
				}

				return new ContentParameterProvider()
				{
					manifestID = manifestID,
					EnableLocalContentInEditor = EnableLocalContentInEditor,
					OmitContentManifestTags = OmitContentManifestTags
				};
			}
		}

		private void OnValidate()
		{
#if UNITY_EDITOR
			HistoryEntriesPerPage = Mathf.Clamp(HistoryEntriesPerPage, 10, 50);
#endif

			if (!EnableMultipleContentNamespaces)
			{
				_runtimeManifestID = DEFAULT_MANIFEST_ID;
			}
			else if (!IsValidManifestID(_runtimeManifestID, out var runtimeMessage))
			{
				Debug.LogWarning($"Invalid runtime manifest ID: {runtimeMessage}");
				_runtimeManifestID = DEFAULT_MANIFEST_ID;
			}
		}

		public static bool IsValidManifestID(string name, out string message)
		{
			const int MAX_NAME_LENGTH = 36;

			message = null;
			if (string.IsNullOrWhiteSpace(name))
			{
				message = "Name can not be empty string.";
				return false;
			}

			if (name.Length > MAX_NAME_LENGTH)
			{
				message = $"Name can not be longer then {MAX_NAME_LENGTH.ToString()} characters.";
				return false;
			}

			bool TestChar(Char c)
			{
				return char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.';
			}

			if (!name.All(TestChar))
			{
				message = "Name can contain only letters, digits, '-', '_' and '.'.";
				return false;
			}
			return true;
		}

		public string ValidateManifestID(string id)
		{
			return IsValidManifestID(id, out var _)
				? id
				: DEFAULT_MANIFEST_ID;
		}
	}
}
