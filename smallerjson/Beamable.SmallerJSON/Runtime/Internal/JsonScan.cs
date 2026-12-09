using System;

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
	/// This file is the portable version. It is the version that Unity compiles, up to the Unity
	/// that runs scripts on .NET (see below). The searches
	/// inside strings look at eight bytes, or four characters, in one step: they read them as one
	/// 64-bit number and test all of them with a few operations on that number. That needs
	/// pointers, and nothing else that Unity lacks.
	///
	/// On modern .NET the methods wrapped in <c>#if !NET8_0_OR_GREATER</c> have a vectorized body
	/// in the partial class in the <c>Modern</c> folder. That folder is copied to Unity with the
	/// rest, and each of its files is wrapped in <c>#if NET8_0_OR_GREATER</c> as a whole: an older
	/// Unity sees nothing in it and uses the methods here, and a Unity that defines
	/// <c>NET8_0_OR_GREATER</c> (version 7, on CoreCLR) gets the same split as the net8.0 build.
	/// To move another method over:
	/// <list type="number">
	/// <item>wrap the method here in <c>#if !NET8_0_OR_GREATER</c>;</item>
	/// <item>add a method with the same signature to the partial class in the <c>Modern</c> folder,
	/// inside the <c>#if NET8_0_OR_GREATER</c> of its file;</item>
	/// <item>run the tests in both modes (see the README). The golden files must not change.</item>
	/// </list>
	/// </summary>
	internal static partial class JsonScan
	{
		// one bit pattern repeated in each of the four characters, or the eight bytes, of a word.
		private const ulong Ones16 = 0x0001000100010001UL;
		private const ulong Highs16 = 0x8000800080008000UL;
		private const ulong Ones8 = 0x0101010101010101UL;
		private const ulong Highs8 = 0x8080808080808080UL;

		// the bits a character has when it is not ASCII.
		private const ulong NonAscii16 = 0xFF80FF80FF80FF80UL;

		private const ulong Quotes16 = '"' * Ones16;
		private const ulong Backslashes16 = '\\' * Ones16;
		private const ulong Spaces16 = ' ' * Ones16;
		private const ulong Quotes8 = '"' * Ones8;
		private const ulong Backslashes8 = '\\' * Ones8;

		// added to an ASCII character, this sets the top bit of its 16 from 127 (DEL) up.
		private const ulong FromDelUp16 = (0x8000 - 127) * Ones16;

		private const int CharsPerWord = 4;
		private const int BytesPerWord = 8;

#if !NET8_0_OR_GREATER
		// how many characters are looked at one by one before the searches start to read words.
		private const int PlainSteps = 8;

		/// <summary>
		/// The index, among the four characters of a word, of the first one a test has marked.
		/// A test marks a character by setting bits in its 16; <paramref name="found"/> must not
		/// be zero. A test may also mark a character after the first one it should mark, wrongly,
		/// which is why only the first is asked for.
		///
		/// This holds only where the first character is in the lowest bits of the word. Elsewhere
		/// the caller looks at the characters one by one.
		/// </summary>
		private static int FirstMarked16(ulong found)
		{
			int index = 0;
			while ((found & 0xFFFF) == 0)
			{
				found >>= 16;
				++index;
			}

			return index;
		}
#endif

#if !NET8_0_OR_GREATER
		/// <summary>
		/// Which version of this class was compiled: "portable" before .NET 8,
		/// "modern" from there on (the one in the <c>Modern</c> folder). The tests use it to check which build they are running against.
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

#if !NET8_0_OR_GREATER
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
#endif

#if !NET8_0_OR_GREATER
		/// <summary>
		/// Inside a JSON string, get the index of the first quote or backslash at or after
		/// <paramref name="start"/>, or <paramref name="length"/> when there is none. The bytes
		/// before that index are plain text.
		/// </summary>
		/// <param name="bytes">The input.</param>
		/// <param name="start">The index to start looking at.</param>
		/// <param name="length">The index to stop at.</param>
		/// <param name="ascii">Set to false when one of the plain bytes has its high bit set. Never set to true.</param>
		public static unsafe int IndexOfQuoteOrBackslash(byte[] bytes, int start, int length, ref bool ascii)
		{
			int pos = start;
			if (length - pos >= 2 * BytesPerWord)
			{
				fixed (byte* first = bytes)
				{
					// one byte at a time up to an address a word can be read from.
					while (((long)(first + pos) & (BytesPerWord - 1)) != 0)
					{
						byte c = first[pos];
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

					ulong highBits = 0;
					for (int last = length - BytesPerWord; pos <= last; pos += BytesPerWord)
					{
						ulong word = *(ulong*)(first + pos);
						ulong quote = word ^ Quotes8;
						ulong backslash = word ^ Backslashes8;

						// a byte that is zero gets its top bit set by this. So may a byte above
						// such a byte, which does no harm: the plain loop looks at the word again.
						if (((((quote - Ones8) & ~quote) | ((backslash - Ones8) & ~backslash)) & Highs8) != 0)
						{
							break;
						}

						highBits |= word;
					}

					if ((highBits & Highs8) != 0)
					{
						ascii = false;
					}
				}
			}

			for (; pos < length; ++pos)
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
		public static unsafe int IndexOfQuoteOrBackslash(string chars, int start, int length)
		{
			int pos = start;
			if (length - pos >= PlainSteps + 2 * CharsPerWord)
			{
				// most strings are short, or have something to find early on. Those are done
				// before a word is read.
				for (int plainEnd = pos + PlainSteps; pos < plainEnd; ++pos)
				{
					char c = chars[pos];
					if (c == '"' || c == '\\')
					{
						return pos;
					}
				}

				fixed (char* first = chars)
				{
					// one character at a time up to an address a word can be read from.
					while (((long)(first + pos) & (BytesPerWord - 1)) != 0)
					{
						char c = first[pos];
						if (c == '"' || c == '\\')
						{
							return pos;
						}

						++pos;
					}

					for (int last = length - CharsPerWord; pos <= last; pos += CharsPerWord)
					{
						ulong word = *(ulong*)(first + pos);
						ulong quote = word ^ Quotes16;
						ulong backslash = word ^ Backslashes16;
						ulong found = (((quote - Ones16) & ~quote) | ((backslash - Ones16) & ~backslash)) & Highs16;
						if (found != 0)
						{
							if (BitConverter.IsLittleEndian)
							{
								return pos + FirstMarked16(found);
							}

							break;
						}
					}
				}
			}

			for (; pos < length; ++pos)
			{
				char c = chars[pos];
				if (c == '"' || c == '\\')
				{
					return pos;
				}
			}

			return length;
		}

#endif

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

#if !NET8_0_OR_GREATER
		/// <summary>
		/// Get the index of the first character at or after <paramref name="start"/> that the
		/// serializer must escape inside a JSON string, or the length of the string when there is
		/// none. See <see cref="IsPlainInString"/>.
		/// </summary>
		public static unsafe int IndexOfEscapedInString(string value, int start)
		{
			int length = value.Length;
			int pos = start;
			if (length - pos >= PlainSteps + 2 * CharsPerWord)
			{
				// most strings are short, or have something to find early on. Those are done
				// before a word is read.
				for (int plainEnd = pos + PlainSteps; pos < plainEnd; ++pos)
				{
					char c = value[pos];
					if (!IsPlainInString(c))
					{
						return pos;
					}
				}

				fixed (char* first = value)
				{
					while (((long)(first + pos) & (BytesPerWord - 1)) != 0)
					{
						if (!IsPlainInString(first[pos]))
						{
							return pos;
						}

						++pos;
					}

					for (int last = length - CharsPerWord; pos <= last; pos += CharsPerWord)
					{
						ulong word = *(ulong*)(first + pos);
						ulong quote = word ^ Quotes16;
						ulong backslash = word ^ Backslashes16;

						// not ASCII; or, for what is ASCII: below the space, DEL, a quote or a backslash.
						ulong found = (word & NonAscii16)
						              | (((word - Spaces16)
						                  | (word + FromDelUp16)
						                  | ((quote - Ones16) & ~quote)
						                  | ((backslash - Ones16) & ~backslash)) & Highs16);
						if (found != 0)
						{
							if (BitConverter.IsLittleEndian)
							{
								return pos + FirstMarked16(found);
							}

							break;
						}
					}
				}
			}

			for (; pos < length; ++pos)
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
		public static unsafe int IndexOfQuoteBackslashOrControl(string value, int start)
		{
			int length = value.Length;
			int pos = start;
			if (length - pos >= PlainSteps + 2 * CharsPerWord)
			{
				// most strings are short, or have something to find early on. Those are done
				// before a word is read.
				for (int plainEnd = pos + PlainSteps; pos < plainEnd; ++pos)
				{
					char c = value[pos];
					if (c < 32 || c == '"' || c == '\\')
					{
						return pos;
					}
				}

				fixed (char* first = value)
				{
					while (((long)(first + pos) & (BytesPerWord - 1)) != 0)
					{
						char c = first[pos];
						if (c < 32 || c == '"' || c == '\\')
						{
							return pos;
						}

						++pos;
					}

					for (int last = length - CharsPerWord; pos <= last; pos += CharsPerWord)
					{
						ulong word = *(ulong*)(first + pos);
						ulong quote = word ^ Quotes16;
						ulong backslash = word ^ Backslashes16;

						// below the space (a character from 0x8000 up is not: "& ~word" drops it),
						// a quote or a backslash.
						ulong found = (((word - Spaces16) & ~word)
						               | ((quote - Ones16) & ~quote)
						               | ((backslash - Ones16) & ~backslash)) & Highs16;
						if (found != 0)
						{
							if (BitConverter.IsLittleEndian)
							{
								return pos + FirstMarked16(found);
							}

							break;
						}
					}
				}
			}

			for (; pos < length; ++pos)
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
		public static unsafe int IndexOfNonPrintableAscii(string value, int start)
		{
			int length = value.Length;
			int pos = start;
			if (length - pos >= PlainSteps + 2 * CharsPerWord)
			{
				// most strings are short, or have something to find early on. Those are done
				// before a word is read.
				for (int plainEnd = pos + PlainSteps; pos < plainEnd; ++pos)
				{
					char c = value[pos];
					if (c < 32 || c > 126)
					{
						return pos;
					}
				}

				fixed (char* first = value)
				{
					while (((long)(first + pos) & (BytesPerWord - 1)) != 0)
					{
						char c = first[pos];
						if (c < 32 || c > 126)
						{
							return pos;
						}

						++pos;
					}

					for (int last = length - CharsPerWord; pos <= last; pos += CharsPerWord)
					{
						ulong word = *(ulong*)(first + pos);
						ulong found = (word & NonAscii16)
						              | (((word - Spaces16) | (word + FromDelUp16)) & Highs16);
						if (found != 0)
						{
							if (BitConverter.IsLittleEndian)
							{
								return pos + FirstMarked16(found);
							}

							break;
						}
					}
				}
			}

			for (; pos < length; ++pos)
			{
				char c = value[pos];
				if (c < 32 || c > 126)
				{
					return pos;
				}
			}

			return length;
		}
#endif
	}
}
