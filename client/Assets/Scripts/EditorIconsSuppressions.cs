#if UNITY_EDITOR && UNITY_6000_7_OR_NEWER
using System.Diagnostics.CodeAnalysis;

// Keep the icon cache and window preferences shared across Play Mode sessions.
// EditorIcons compiles into Assembly-CSharp even though it only runs in the Editor.
[assembly: SuppressMessage("CodeReloadSafety", "UAL0010", Scope = "type", Target = "~T:EditorIcons")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0013", Scope = "type", Target = "~T:EditorIcons")]
#endif
