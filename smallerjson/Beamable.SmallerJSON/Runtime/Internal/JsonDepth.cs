using System;

namespace Beamable.Serialization.SmallerJSON
{
	/// <summary>
	/// How deep arrays and objects may be nested.
	///
	/// The parsers, the writer and the code that turns a tree into typed objects all call
	/// themselves for each level of nesting. Without a limit, a document such as a hundred
	/// thousand opening brackets, or an object that refers to itself, uses up the stack of the
	/// thread. That cannot be caught: it ends the process. With the limit, it is an exception.
	///
	/// The limit is far above what real documents have, and low enough for the 512 KB stack of
	/// a secondary thread on a phone.
	/// </summary>
	internal static class JsonDepth
	{
		/// <summary>
		/// The deepest nesting that is read and written. A value that is not inside any array or
		/// object is at level 0, so a document of 256 arrays inside each other is still read.
		/// </summary>
		public const int Max = 256;

		// The throws are in methods of their own, so that the methods that check the depth stay
		// small enough to be inlined.

		public static void ThrowTooDeepToRead()
		{
			throw new FormatException(
				$"The JSON is nested deeper than {Max} levels of arrays and objects, which is the most SmallerJSON reads.");
		}

		public static void ThrowTooDeepToWrite()
		{
			throw new CannotSerializeException(
				$"The value is nested deeper than {Max} levels, which is the most SmallerJSON writes. An object that refers to itself, directly or through other objects, never ends and is reported this way too.");
		}

		public static void ThrowTooDeepToConvert()
		{
			throw new FormatException(
				$"The JSON tree is nested deeper than {Max} levels, which is the most SmallerJSON converts. A dictionary or list that contains itself never ends and is reported this way too.");
		}
	}
}
