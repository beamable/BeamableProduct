// This file is for runtimes that have .NET 8 or later: the net8.0 build of the package, and Unity
// from the version that runs scripts on CoreCLR. Unity gets every file of this folder as source,
// and an older Unity (C# 9, .NET Standard 2.1) must see nothing in it, so the whole file is
// inside this condition. The shared code leaves out its portable version of each method under the
// opposite condition.
#if NET8_0_OR_GREATER
using System;
using System.Globalization;

namespace Beamable.Serialization.SmallerJSON
{
	internal static partial class JsonNumber
	{
		/// <summary>
		/// Read a number from its text: as a <see cref="long"/> when it has digits only and fits
		/// one, as a <see cref="ulong"/> when it has digits only, no sign, and is too large for a
		/// long, and as a <see cref="double"/> otherwise. Text that is not a number gives zero.
		///
		/// The text is read where it is; the portable version makes a string of it first.
		/// </summary>
		/// <param name="chars">The input.</param>
		/// <param name="start">The index of the first character, after a leading minus sign.</param>
		/// <param name="end">The index after the last character.</param>
		/// <param name="negative">Whether there was a leading minus sign.</param>
		/// <param name="floatingPoint">Whether the text has a character other than a digit.</param>
		public static object ReadSlow(string chars, int start, int end, bool negative, bool floatingPoint)
		{
			ReadOnlySpan<char> text = chars.AsSpan(start, end - start);
			if (!floatingPoint && long.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out long whole))
			{
				return Box(negative ? -whole : whole);
			}

			if (negative && !floatingPoint && text.SequenceEqual(LongMinDigits))
			{
				return long.MinValue;
			}

			// a double holds 15 to 17 digits of these numbers, and an id needs all of them.
			if (!negative && !floatingPoint && ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out ulong large))
			{
				return large;
			}

			double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out double value);
			return negative ? -value : value;
		}

		/// <inheritdoc cref="ReadSlow(string, int, int, bool, bool)"/>
		public static object ReadSlow(byte[] bytes, int start, int end, bool negative, bool floatingPoint)
		{
			ReadOnlySpan<byte> text = bytes.AsSpan(start, end - start);
			if (!floatingPoint && long.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out long whole))
			{
				return Box(negative ? -whole : whole);
			}

			if (negative && !floatingPoint && text.Length == LongMinDigits.Length)
			{
				bool isLongMin = true;
				for (int i = 0; i < text.Length; i++)
				{
					isLongMin &= text[i] == LongMinDigits[i];
				}

				if (isLongMin)
				{
					return long.MinValue;
				}
			}

			if (!negative && !floatingPoint && ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out ulong large))
			{
				return large;
			}

			double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out double value);
			return negative ? -value : value;
		}
	}
}
#endif
