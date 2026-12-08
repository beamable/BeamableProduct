// This folder is compiled only for net8.0 and later. It is not copied to Unity, and it is not
// part of the source that ships inside Beamable.Common.
//
// It is the place for code that needs APIs Unity does not have, such as
// System.Runtime.Intrinsics and System.Buffers.SearchValues. Nothing here is vectorized yet;
// see Runtime/Internal/JsonScan.cs for how to move a method over.

namespace Beamable.Serialization.SmallerJSON
{
	internal static partial class JsonScan
	{
		/// <summary>
		/// Which version of this class was compiled: "portable" without this folder, "modern" with it.
		/// </summary>
		public const string Build = "modern";
	}
}
