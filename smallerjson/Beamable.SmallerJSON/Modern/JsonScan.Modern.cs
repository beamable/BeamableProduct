// This file is for runtimes that have .NET 8 or later: the net8.0 build of the package, and Unity
// from the version that runs scripts on CoreCLR. Unity gets every file of this folder as source,
// and an older Unity (C# 9, .NET Standard 2.1) must see nothing in it, so the whole file is
// inside this condition. The shared code leaves out its portable version of each method under the
// opposite condition.
#if NET8_0_OR_GREATER
// This folder is compiled only for net8.0 and later. It is not copied to Unity, and it is not
// part of the source that ships inside Beamable.Common.
//
// It is the place for code that needs APIs Unity does not have, such as
// System.Runtime.Intrinsics and System.Buffers.SearchValues. See Runtime/Internal/JsonScan.cs
// for how to move a method over.

using System;
using System.Buffers;
using System.Text;

namespace Beamable.Serialization.SmallerJSON
{
	/// <summary>
	/// The searches of <see cref="JsonScan"/> on the vectorized searches of the runtime, which use
	/// the widest registers the processor has (AdvSimd on Arm64; SSE, AVX2 or AVX-512 on x64).
	///
	/// A vectorized search costs a little to set up. The strings of a JSON document are mostly
	/// short, so each method first looks at a few characters with a plain loop, and only calls
	/// the runtime for what is left after those.
	/// </summary>
	internal static partial class JsonScan
	{
		/// <summary>
		/// Which version of this class was compiled: "portable" without this folder, "modern" with it.
		/// </summary>
		public const string Build = "modern";

		// how far the plain loop goes before the vectorized search takes over.
		private const int PlainSteps = 8;

		// between two tokens there is most often no whitespace, or one space. Only indented
		// documents have runs that are worth a vectorized search.
		private const int PlainWhiteSpaceSteps = 2;

		private static readonly SearchValues<char> WhiteSpaceChars = SearchValues.Create(" \t\n\r");
		private static readonly SearchValues<char> PlainInStringChars = SearchValues.Create(CreatePlainInStringChars());
		private static readonly SearchValues<char> QuoteBackslashOrControlChars = SearchValues.Create(CreateQuoteBackslashOrControlChars());

		private static string CreatePlainInStringChars()
		{
			var builder = new StringBuilder();
			for (char c = (char)0; c < 128; c++)
			{
				if (IsPlainInString(c))
				{
					builder.Append(c);
				}
			}

			return builder.ToString();
		}

		private static string CreateQuoteBackslashOrControlChars()
		{
			var builder = new StringBuilder("\"\\");
			for (char c = (char)0; c < 32; c++)
			{
				builder.Append(c);
			}

			return builder.ToString();
		}

		/// <inheritdoc cref="SkipWhiteSpace(byte[], int, int)"/>
		public static int SkipWhiteSpace(string chars, int start, int length)
		{
			int pos = start;
			int plainEnd = Math.Min(length, start + PlainWhiteSpaceSteps);
			while (pos < plainEnd)
			{
				if (!IsWhiteSpace(chars[pos]))
				{
					return pos;
				}

				++pos;
			}

			if (pos >= length)
			{
				return length;
			}

			int found = chars.AsSpan(pos, length - pos).IndexOfAnyExcept(WhiteSpaceChars);
			return found < 0 ? length : pos + found;
		}

		/// <summary>
		/// Inside a JSON string, get the index of the first quote or backslash at or after
		/// <paramref name="start"/>, or <paramref name="length"/> when there is none. The bytes
		/// before that index are plain text.
		/// </summary>
		/// <param name="bytes">The input.</param>
		/// <param name="start">The index to start looking at.</param>
		/// <param name="length">The index to stop at.</param>
		/// <param name="ascii">Set to false when one of the plain bytes has its high bit set. Never set to true.</param>
		public static int IndexOfQuoteOrBackslash(byte[] bytes, int start, int length, ref bool ascii)
		{
			int pos = start;
			int plainEnd = Math.Min(length, start + PlainSteps);
			while (pos < plainEnd)
			{
				byte c = bytes[pos];
				if (c == (byte)'"' || c == (byte)'\\')
				{
					return pos;
				}

				if ((c & 0x80) != 0)
				{
					ascii = false;
				}

				++pos;
			}

			if (pos >= length)
			{
				return length;
			}

			var rest = bytes.AsSpan(pos, length - pos);
			int found = rest.IndexOfAny((byte)'"', (byte)'\\');
			if (found < 0)
			{
				found = rest.Length;
			}

			if (ascii && !Ascii.IsValid(rest.Slice(0, found)))
			{
				ascii = false;
			}

			return pos + found;
		}

		/// <summary>
		/// Inside a JSON string, get the index of the first quote or backslash at or after
		/// <paramref name="start"/>, or <paramref name="length"/> when there is none.
		/// </summary>
		public static int IndexOfQuoteOrBackslash(string chars, int start, int length)
		{
			int pos = start;
			int plainEnd = Math.Min(length, start + PlainSteps);
			while (pos < plainEnd)
			{
				char c = chars[pos];
				if (c == '"' || c == '\\')
				{
					return pos;
				}

				++pos;
			}

			if (pos >= length)
			{
				return length;
			}

			int found = chars.AsSpan(pos, length - pos).IndexOfAny('"', '\\');
			return found < 0 ? length : pos + found;
		}

		/// <summary>
		/// Get the index of the first character at or after <paramref name="start"/> that the
		/// serializer must escape inside a JSON string, or the length of the string when there is
		/// none. See <see cref="IsPlainInString"/>.
		/// </summary>
		public static int IndexOfEscapedInString(string value, int start)
		{
			int length = value.Length;
			int pos = start;
			int plainEnd = Math.Min(length, start + PlainSteps);
			while (pos < plainEnd)
			{
				if (!IsPlainInString(value[pos]))
				{
					return pos;
				}

				++pos;
			}

			if (pos >= length)
			{
				return length;
			}

			int found = value.AsSpan(pos).IndexOfAnyExcept(PlainInStringChars);
			return found < 0 ? length : pos + found;
		}

		/// <summary>
		/// Get the index of the first character at or after <paramref name="start"/> that JSON
		/// does not allow as it is inside a string: the quote, the backslash and the control
		/// characters below U+0020. Returns the length of the string when there is none.
		/// </summary>
		public static int IndexOfQuoteBackslashOrControl(string value, int start)
		{
			int length = value.Length;
			int pos = start;
			int plainEnd = Math.Min(length, start + PlainSteps);
			while (pos < plainEnd)
			{
				char c = value[pos];
				if (c < 32 || c == '"' || c == '\\')
				{
					return pos;
				}

				++pos;
			}

			if (pos >= length)
			{
				return length;
			}

			int found = value.AsSpan(pos).IndexOfAny(QuoteBackslashOrControlChars);
			return found < 0 ? length : pos + found;
		}

		/// <summary>
		/// Get the index of the first character at or after <paramref name="start"/> that is not
		/// printable ASCII, or the length of the string when there is none. Raw JSON is written
		/// with those characters escaped, and everything else as it is.
		/// </summary>
		public static int IndexOfNonPrintableAscii(string value, int start)
		{
			int length = value.Length;
			int pos = start;
			int plainEnd = Math.Min(length, start + PlainSteps);
			while (pos < plainEnd)
			{
				char c = value[pos];
				if (c < 32 || c > 126)
				{
					return pos;
				}

				++pos;
			}

			if (pos >= length)
			{
				return length;
			}

			int found = value.AsSpan(pos).IndexOfAnyExceptInRange(' ', '~');
			return found < 0 ? length : pos + found;
		}
	}
}
#endif
