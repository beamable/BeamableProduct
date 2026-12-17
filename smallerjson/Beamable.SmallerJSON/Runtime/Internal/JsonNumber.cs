using System.Globalization;
using System.Text;

namespace Beamable.Serialization.SmallerJSON
{
	/// <summary>
	/// Reads the numbers the parsers meet most often straight from the input, without a string for
	/// the text of the number in between, and gives out shared boxes for the values that repeat.
	///
	/// Only numbers whose value can be worked out exactly here are taken:
	/// <list type="bullet">
	/// <item>whole numbers of up to 18 digits, which always fit a <see cref="long"/>;</item>
	/// <item>numbers with a fraction or an exponent that have up to 15 digits and a power of ten
	/// between -22 and 22. Both the digits and the power of ten are then exact as a
	/// <see cref="double"/>, so one multiplication or division gives the correctly rounded
	/// result, the same one <see cref="double.Parse(string)"/> gives.</item>
	/// </list>
	/// For everything else these methods return false, and the parser reads the number the way it
	/// always has.
	/// </summary>
	internal static partial class JsonNumber
	{
		/// <summary>
		/// The two values of a JSON boolean, boxed once.
		/// </summary>
		public static readonly object True = true;

		/// <inheritdoc cref="True"/>
		public static readonly object False = false;

		private const int SmallBoxMin = -1;
		private const int SmallBoxMax = 255;
		private static readonly object[] SmallBoxes = CreateSmallBoxes();

		private static readonly double[] PowersOfTen =
		{
			1e0, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9, 1e10, 1e11,
			1e12, 1e13, 1e14, 1e15, 1e16, 1e17, 1e18, 1e19, 1e20, 1e21, 1e22
		};

		private const int MaxWholeDigits = 18;
		private const int MaxFractionalDigits = 15;
		private const int MaxPowerOfTen = 22;
		private const int MaxExponentDigits = 3;

		// the digits of the smallest long. Without its sign the number does not fit a long, so
		// it used to be read as a double, which does not hold it exactly.
		private const string LongMinDigits = "9223372036854775808";

		private static object[] CreateSmallBoxes()
		{
			var boxes = new object[SmallBoxMax - SmallBoxMin + 1];
			for (int i = 0; i < boxes.Length; i++)
			{
				boxes[i] = (long)(i + SmallBoxMin);
			}

			return boxes;
		}

		/// <summary>
		/// Box a whole number. The small values that fill most documents (counts, flags, enum
		/// values) share one box each.
		/// </summary>
		public static object Box(long value)
		{
			if (value >= SmallBoxMin && value <= SmallBoxMax)
			{
				return SmallBoxes[(int)value - SmallBoxMin];
			}

			return value;
		}

		/// <summary>
		/// Read the number in <paramref name="chars"/> from <paramref name="start"/> up to, and not
		/// including, <paramref name="end"/>. A leading minus sign is not part of that range; it is
		/// given as <paramref name="negative"/>.
		/// </summary>
		/// <returns>false when the number is not one of the simple kinds; <paramref name="boxed"/> is then null</returns>
		public static bool TryRead(string chars, int start, int end, bool negative, out object boxed)
		{
			if (!TryRead(chars, start, end, negative, out bool isWhole, out long whole, out double real))
			{
				boxed = null;
				return false;
			}

			boxed = isWhole ? Box(whole) : real;
			return true;
		}

		/// <summary>
		/// <see cref="TryRead(string, int, int, bool, out object)"/> without the box: the number is
		/// given as <paramref name="whole"/> when <paramref name="isWhole"/> is set, and as
		/// <paramref name="real"/> otherwise.
		/// </summary>
		public static bool TryRead(string chars, int start, int end, bool negative, out bool isWhole, out long whole, out double real)
		{
			isWhole = false;
			whole = 0;
			real = 0;
			int pos = start;
			ulong digits = 0;
			while (pos < end)
			{
				uint digit = (uint)(chars[pos] - '0');
				if (digit > 9)
				{
					break;
				}

				if (pos - start >= MaxWholeDigits)
				{
					return false;
				}

				digits = digits * 10 + digit;
				++pos;
			}

			int wholeDigits = pos - start;
			if (wholeDigits == 0)
			{
				return false;
			}

			if (pos == end)
			{
				isWhole = true;
				whole = negative ? -(long)digits : (long)digits;
				return true;
			}

			int fractionDigits = 0;
			if (chars[pos] == '.')
			{
				++pos;
				int fractionStart = pos;
				while (pos < end)
				{
					uint digit = (uint)(chars[pos] - '0');
					if (digit > 9)
					{
						break;
					}

					if (pos - fractionStart >= MaxFractionalDigits)
					{
						return false;
					}

					digits = digits * 10 + digit;
					++pos;
				}

				fractionDigits = pos - fractionStart;
				if (fractionDigits == 0)
				{
					return false;
				}
			}

			int exponent = 0;
			if (pos < end && (chars[pos] == 'e' || chars[pos] == 'E'))
			{
				++pos;
				bool negativeExponent = false;
				if (pos < end && (chars[pos] == '+' || chars[pos] == '-'))
				{
					negativeExponent = chars[pos] == '-';
					++pos;
				}

				int exponentStart = pos;
				while (pos < end)
				{
					uint digit = (uint)(chars[pos] - '0');
					if (digit > 9)
					{
						break;
					}

					if (pos - exponentStart >= MaxExponentDigits)
					{
						return false;
					}

					exponent = exponent * 10 + (int)digit;
					++pos;
				}

				if (pos == exponentStart)
				{
					return false;
				}

				if (negativeExponent)
				{
					exponent = -exponent;
				}
			}

			if (pos != end)
			{
				return false;
			}

			return TryScale(digits, wholeDigits + fractionDigits, exponent - fractionDigits, negative, out real);
		}

		/// <inheritdoc cref="TryRead(string, int, int, bool, out object)"/>
		public static bool TryRead(byte[] bytes, int start, int end, bool negative, out object boxed)
		{
			boxed = null;
			int pos = start;
			ulong digits = 0;
			while (pos < end)
			{
				uint digit = (uint)(bytes[pos] - (byte)'0');
				if (digit > 9)
				{
					break;
				}

				if (pos - start >= MaxWholeDigits)
				{
					return false;
				}

				digits = digits * 10 + digit;
				++pos;
			}

			int wholeDigits = pos - start;
			if (wholeDigits == 0)
			{
				return false;
			}

			if (pos == end)
			{
				long whole = (long)digits;
				boxed = Box(negative ? -whole : whole);
				return true;
			}

			int fractionDigits = 0;
			if (bytes[pos] == (byte)'.')
			{
				++pos;
				int fractionStart = pos;
				while (pos < end)
				{
					uint digit = (uint)(bytes[pos] - (byte)'0');
					if (digit > 9)
					{
						break;
					}

					if (pos - fractionStart >= MaxFractionalDigits)
					{
						return false;
					}

					digits = digits * 10 + digit;
					++pos;
				}

				fractionDigits = pos - fractionStart;
				if (fractionDigits == 0)
				{
					return false;
				}
			}

			int exponent = 0;
			if (pos < end && (bytes[pos] == (byte)'e' || bytes[pos] == (byte)'E'))
			{
				++pos;
				bool negativeExponent = false;
				if (pos < end && (bytes[pos] == (byte)'+' || bytes[pos] == (byte)'-'))
				{
					negativeExponent = bytes[pos] == (byte)'-';
					++pos;
				}

				int exponentStart = pos;
				while (pos < end)
				{
					uint digit = (uint)(bytes[pos] - (byte)'0');
					if (digit > 9)
					{
						break;
					}

					if (pos - exponentStart >= MaxExponentDigits)
					{
						return false;
					}

					exponent = exponent * 10 + (int)digit;
					++pos;
				}

				if (pos == exponentStart)
				{
					return false;
				}

				if (negativeExponent)
				{
					exponent = -exponent;
				}
			}

			if (pos != end)
			{
				return false;
			}

			return TryScale(digits, wholeDigits + fractionDigits, exponent - fractionDigits, negative, out boxed);
		}

#if !NET8_0_OR_GREATER
		/// <summary>
		/// Read a number from its text: as a <see cref="long"/> when it has digits only and fits
		/// one, as a <see cref="ulong"/> when it has digits only, no sign, and is too large for a
		/// long, and as a <see cref="double"/> otherwise. Text that is not a number gives zero.
		///
		/// This version makes a string of the text first. Modern .NET has its own version, in the
		/// <c>Modern</c> folder, which does not.
		/// </summary>
		/// <param name="chars">The input.</param>
		/// <param name="start">The index of the first character, after a leading minus sign.</param>
		/// <param name="end">The index after the last character.</param>
		/// <param name="negative">Whether there was a leading minus sign.</param>
		/// <param name="floatingPoint">Whether the text has a character other than a digit.</param>
		public static object ReadSlow(string chars, int start, int end, bool negative, bool floatingPoint)
		{
			return ReadSlow(chars.Substring(start, end - start), negative, floatingPoint);
		}

		/// <inheritdoc cref="ReadSlow(string, int, int, bool, bool)"/>
		public static object ReadSlow(byte[] bytes, int start, int end, bool negative, bool floatingPoint)
		{
			return ReadSlow(Encoding.ASCII.GetString(bytes, start, end - start), negative, floatingPoint);
		}

		private static object ReadSlow(string text, bool negative, bool floatingPoint)
		{
			if (!floatingPoint && long.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out long whole))
			{
				return Box(negative ? -whole : whole);
			}

			if (negative && !floatingPoint && text == LongMinDigits)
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
#endif

		/// <summary>
		/// The number an enum is made of with <see cref="Enum.ToObject(Type, object)"/>. A whole number above
		/// <see cref="long.MaxValue"/> is a value of an enum of ulongs only. For any other enum it is given
		/// as the double it was before the parsers kept it whole, which <c>Enum.ToObject</c> refuses: given
		/// the ulong, it would cut the number to another value of the enum and say nothing.
		/// </summary>
		public static object ForEnum(System.Type enumType, object number)
		{
			if (number is ulong large && System.Enum.GetUnderlyingType(enumType) != typeof(ulong))
			{
				return (double)large;
			}

			return number;
		}

		/// <summary>
		/// <paramref name="digits"/> times ten to the power of <paramref name="powerOfTen"/>, when
		/// that can be worked out without a rounding error on the way.
		/// </summary>
		private static bool TryScale(ulong digits, int digitCount, int powerOfTen, bool negative, out double scaled)
		{
			scaled = 0;
			if (digitCount > MaxFractionalDigits)
			{
				return false;
			}

			double value = digits;
			if (powerOfTen < 0)
			{
				if (powerOfTen < -MaxPowerOfTen)
				{
					return false;
				}

				value /= PowersOfTen[-powerOfTen];
			}
			else if (powerOfTen > 0)
			{
				if (powerOfTen > MaxPowerOfTen)
				{
					return false;
				}

				value *= PowersOfTen[powerOfTen];
			}

			scaled = negative ? -value : value;
			return true;
		}

		private static bool TryScale(ulong digits, int digitCount, int powerOfTen, bool negative, out object boxed)
		{
			if (!TryScale(digits, digitCount, powerOfTen, negative, out double scaled))
			{
				boxed = null;
				return false;
			}

			boxed = scaled;
			return true;
		}
	}
}
