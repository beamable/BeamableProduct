// On main the JsonSerializable streams are part of Beamable.Common and use three things from
// the rest of it. The comparison only takes the JSON sources, so those three are given here.
using System;

namespace Beamable.Common
{
	public static class BeamableLogger
	{
		public static void Log(string message) { UnityEngine.Debug.Log(message); }
		public static void LogWarning(string message) { UnityEngine.Debug.LogWarning(message); }
		public static void LogError(string message) { UnityEngine.Debug.LogError(message); }
		public static void LogErrorFormat(string format, params object[] args) { UnityEngine.Debug.LogError(string.Format(format, args)); }
		public static void Assert(bool condition) { }
	}
}

namespace Beamable.Common.Spew
{
	public static class NetMsgLogger
	{
		public static void LogFormat(string format, params object[] args) { }
	}
}

namespace Beamable.Common.Content
{
	[Serializable]
	public class Optional<T>
	{
		public bool HasValue;
		public T Value;
	}
}
