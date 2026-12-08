using System;
using System.Globalization;

namespace Beamable.Serialization.SmallerJSON
{
	internal static partial class JsonNumber
	{
		/// <summary>
		/// Read a number from its text, the way the parsers always have: as a <see cref="long"/>
		/// when it has digits only and fits one, and as a <see cref="double"/> otherwise. Text
		/// that is not a number gives zero.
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

			double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out double value);
			return negative ? -value : value;
		}
	}
}
