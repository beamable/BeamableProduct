#if UNITY_6000_7_OR_NEWER
using System.Diagnostics.CodeAnalysis;

// SteamManager lives in Assembly-CSharp and resets its statics on SubsystemRegistration.
// Revisit these exceptions when upgrading Steamworks.NET (#5025).
[assembly: SuppressMessage("CodeReloadSafety", "UAL0010", Scope = "type", Target = "~T:SteamManager")]
[assembly: SuppressMessage("CodeReloadSafety", "UAL0013", Scope = "type", Target = "~T:SteamManager")]
#endif
