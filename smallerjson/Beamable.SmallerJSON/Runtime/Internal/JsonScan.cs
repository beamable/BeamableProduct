namespace Beamable.Serialization.SmallerJSON
{
	/// <summary>
	/// The loops of the parsers and the serializer that look at one byte or character after
	/// another: skip whitespace, find the end of a run of plain text, find the next character
	/// that must be escaped.
	///
	/// They are kept here, apart from the code that decides what the input means, for two reasons.
	/// Most of the time is spent in them. And each has a simple contract (a start index in, an
	/// index out), so one of them can be given a faster body without a change to its callers.
	///
	/// This file is the portable version: plain C#, one element at a time. It is the only version
	/// that Unity compiles. To give a method a vectorized body for modern .NET:
	/// <list type="number">
	/// <item>wrap the method here in <c>#if !NET8_0_OR_GREATER</c>;</item>
	/// <item>add a method with the same signature to the partial class in the <c>Modern</c>
	/// folder, which is compiled only for net8.0 and later and is never copied to Unity;</item>
	/// <item>run the tests in both modes (see the README). The golden files must not change.</item>
	/// </list>
	/// </summary>
	internal static partial class JsonScan
	{
#if !NET8_0_OR_GREATER
		/// <summary>
		/// Which version of this class was compiled: "portable" without the <c>Modern</c> folder,
		/// "modern" with it. The tests use it to check which build they are running against.
		/// </summary>
		public const string Build = "portable";
#endif

		/// <summary>
		/// The four characters JSON allows between tokens.
		/// </summary>
		public static bool IsWhiteSpace(byte c)
		{
			switch (c)
			{
				case (byte)' ':
				case (byte)'\t':
				case (byte)'\n':
				case (byte)'\r':
					return true;
				default:
					return false;
			}
		}

		/// <inheritdoc cref="IsWhiteSpace(byte)"/>
		public static bool IsWhiteSpace(char c)
		{
			switch (c)
			{
				case ' ':
				case '\t':
				case '\n':
				case '\r':
					return true;
				default:
					return false;
			}
		}

		/// <summary>
		/// Get the index of the first byte at or after <paramref name="start"/> that is not
		/// whitespace, or <paramref name="length"/> when there is none.
		/// </summary>
		public static int SkipWhiteSpace(byte[] bytes, int start, int length)
		{
			int pos = start;
			while (pos < length && IsWhiteSpace(bytes[pos]))
			{
				++pos;
			}

			return pos;
		}

		/// <inheritdoc cref="SkipWhiteSpace(byte[], int, int)"/>
		public static int SkipWhiteSpace(string chars, int start, int length)
		{
			int pos = start;
			while (pos < length && IsWhiteSpace(chars[pos]))
			{
				++pos;
			}

			return pos;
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
			for (int pos = start; pos < length; ++pos)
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
			}

			return length;
		}

		/// <summary>
		/// Inside a JSON string, get the index of the first quote or backslash at or after
		/// <paramref name="start"/>, or <paramref name="length"/> when there is none.
		/// </summary>
		public static int IndexOfQuoteOrBackslash(string chars, int start, int length)
		{
			for (int pos = start; pos < length; ++pos)
			{
				char c = chars[pos];
				if (c == '"' || c == '\\')
				{
					return pos;
				}
			}

			return length;
		}

		/// <summary>
		/// Get the index after the last character of the number that starts at
		/// <paramref name="start"/>. Digits, '.', 'e', 'E', '+' and '-' are taken as part of the
		/// number, in any order; whether the text is a valid number is decided by the caller.
		/// </summary>
		/// <param name="bytes">The input.</param>
		/// <param name="start">The index of the first character of the number, after a leading minus sign.</param>
		/// <param name="length">The index to stop at.</param>
		/// <param name="floatingPoint">Set to true when a character other than a digit was taken. Never set to false.</param>
		public static int ScanNumber(byte[] bytes, int start, int length, ref bool floatingPoint)
		{
			int pos = start;
			while (pos < length)
			{
				byte current = bytes[pos];
				if (current >= (byte)'0' && current <= (byte)'9')
				{
					++pos;
					continue;
				}

				if (current == (byte)'.' ||
				    current == (byte)'e' ||
				    current == (byte)'E' ||
				    current == (byte)'+' ||
				    current == (byte)'-')
				{
					floatingPoint = true;
					++pos;
					continue;
				}

				break;
			}

			return pos;
		}

		/// <inheritdoc cref="ScanNumber(byte[], int, int, ref bool)"/>
		public static int ScanNumber(string chars, int start, int length, ref bool floatingPoint)
		{
			int pos = start;
			while (pos < length)
			{
				char current = chars[pos];
				if (current >= '0' && current <= '9')
				{
					++pos;
					continue;
				}

				if (current == '.' ||
				    current == 'e' ||
				    current == 'E' ||
				    current == '+' ||
				    current == '-')
				{
					floatingPoint = true;
					++pos;
					continue;
				}

				break;
			}

			return pos;
		}

		/// <summary>
		/// Check if the serializer writes <paramref name="c"/> as it is inside a JSON string.
		/// That is so for printable ASCII, except the quote and the backslash. Everything else is
		/// written as an escape.
		/// </summary>
		public static bool IsPlainInString(char c)
		{
			return c >= 32 && c <= 126 && c != '"' && c != '\\';
		}

		/// <summary>
		/// Get the index of the first character at or after <paramref name="start"/> that the
		/// serializer must escape inside a JSON string, or the length of the string when there is
		/// none. See <see cref="IsPlainInString"/>.
		/// </summary>
		public static int IndexOfEscapedInString(string value, int start)
		{
			int length = value.Length;
			for (int pos = start; pos < length; ++pos)
			{
				if (!IsPlainInString(value[pos]))
				{
					return pos;
				}
			}

			return length;
		}

		/// <summary>
		/// Get the index of the first character at or after <paramref name="start"/> that JSON
		/// does not allow as it is inside a string: the quote, the backslash and the control
		/// characters below U+0020. Returns the length of the string when there is none.
		/// </summary>
		public static int IndexOfQuoteBackslashOrControl(string value, int start)
		{
			int length = value.Length;
			for (int pos = start; pos < length; ++pos)
			{
				char c = value[pos];
				if (c < 32 || c == '"' || c == '\\')
				{
					return pos;
				}
			}

			return length;
		}

		/// <summary>
		/// Get the index of the first character at or after <paramref name="start"/> that is not
		/// printable ASCII, or the length of the string when there is none. Raw JSON is written
		/// with those characters escaped, and everything else as it is.
		/// </summary>
		public static int IndexOfNonPrintableAscii(string value, int start)
		{
			int length = value.Length;
			for (int pos = start; pos < length; ++pos)
			{
				char c = value[pos];
				if (c < 32 || c > 126)
				{
					return pos;
				}
			}

			return length;
		}
	}
}
