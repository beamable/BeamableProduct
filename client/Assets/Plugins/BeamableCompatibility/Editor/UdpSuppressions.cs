#if UNITY_6000_7_OR_NEWER
using System.Diagnostics.CodeAnalysis;

// Keep UDP's Editor state and request callbacks intact while we evaluate removal (#5028).
// This file must compile alongside UDP in Assembly-CSharp-Editor-firstpass.
[assembly: SuppressMessage("CodeReloadSafety", "UAL0010", Scope = "type", Target = "~T:UnityEngine.UDP.Editor.Utils")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0013", Scope = "type", Target = "~T:UnityEngine.UDP.Editor.Utils")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0010", Scope = "type", Target = "~T:UnityEngine.UDP.Editor.AppStoreStyles")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0013", Scope = "type", Target = "~T:UnityEngine.UDP.Editor.AppStoreStyles")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0010", Scope = "type", Target = "~T:UnityEngine.UDP.Editor.AppStoreOnboardApi")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0013", Scope = "type", Target = "~T:UnityEngine.UDP.Editor.AppStoreOnboardApi")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0010", Scope = "type", Target = "~T:UnityEngine.UDP.Editor.Analytics.Common")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0013", Scope = "type", Target = "~T:UnityEngine.UDP.Editor.Analytics.Common")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0010", Scope = "type", Target = "~T:UnityEngine.UDP.Editor.Analytics.EditorAnalyticsApi")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0013", Scope = "type", Target = "~T:UnityEngine.UDP.Editor.Analytics.EditorAnalyticsApi")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0010", Scope = "type", Target = "~T:UnityEngine.UDP.Editor.Analytics.WebRequestQueue")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0013", Scope = "type", Target = "~T:UnityEngine.UDP.Editor.Analytics.WebRequestQueue")]
#endif
