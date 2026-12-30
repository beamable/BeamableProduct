using System;
using System.Globalization;
using System.Text;

namespace Beamable.Serialization.SmallerJSON
{
	/// <summary>
	/// Writes numbers into a <see cref="StringBuilder"/> without a string for each number in
	/// between, and the same way in every culture.
	///
	/// Whole numbers are always written here. A <see cref="double"/> or a <see cref="float"/> is
	/// written here when it has no fraction and is small enough to be written without an exponent;
	/// its text is then the text of the whole number. Every other value goes through
	/// <c>ToString("R")</c>, as it always has.
	/// </summary>
#if UNITY_6000_7_OR_NEWER
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	internal static partial class JsonNumberFormat
	{
		// the longest text is that of long.MinValue: a sign and 19 digits.
		private const int BufferSize = 20;

		// below these, "R" writes a value without a fraction as plain digits on every runtime.
		private const double MaxPlainDouble = 1e15;
		private const float MaxPlainSingle = 1e7f;

		private const string HexDigits = "0123456789abcdef";

		[ThreadStatic]
		private static char[] _buffer;

		public static void Append(StringBuilder builder, long value)
		{
			if (value >= 0)
			{
				Append(builder, (ulong)value);
				return;
			}

			char[] buffer = _buffer ?? (_buffer = new char[BufferSize]);

			// -(value + 1) + 1 instead of -value, which long.MinValue does not have.
			int pos = Write(buffer, (ulong)(-(value + 1)) + 1);
			buffer[--pos] = '-';
			builder.Append(buffer, pos, BufferSize - pos);
		}

		public static void Append(StringBuilder builder, ulong value)
		{
			if (value < 10)
			{
				builder.Append((char)('0' + (int)value));
				return;
			}

			char[] buffer = _buffer ?? (_buffer = new char[BufferSize]);
			int pos = Write(buffer, value);
			builder.Append(buffer, pos, BufferSize - pos);
		}

		public static void Append(StringBuilder builder, double value)
		{
			// zero is left out because of negative zero, which is written as "-0".
			if (value > -MaxPlainDouble && value < MaxPlainDouble && value != 0)
			{
				long whole = (long)value;
				if (whole == value)
				{
					Append(builder, whole);
					return;
				}
			}

			AppendRoundTrip(builder, value);
		}

		public static void Append(StringBuilder builder, float value)
		{
			if (value > -MaxPlainSingle && value < MaxPlainSingle && value != 0)
			{
				int whole = (int)value;
				if (whole == value)
				{
					Append(builder, (long)whole);
					return;
				}
			}

			AppendRoundTrip(builder, value);
		}

#if !NET8_0_OR_GREATER
		/// <summary>
		/// Append a number in the round-trip format. This version makes a string of it first.
		/// Modern .NET has its own version, in the <c>Modern</c> folder, which does not.
		/// </summary>
		private static void AppendRoundTrip(StringBuilder builder, double value)
		{
			builder.Append(value.ToString("R", CultureInfo.InvariantCulture));
		}

		/// <inheritdoc cref="AppendRoundTrip(StringBuilder, double)"/>
		private static void AppendRoundTrip(StringBuilder builder, float value)
		{
			builder.Append(value.ToString("R", CultureInfo.InvariantCulture));
		}
#endif

		/// <summary>
		/// Append <paramref name="c"/> as <c>\uXXXX</c>, with lower case hex digits.
		/// </summary>
		public static void AppendUnicodeEscape(StringBuilder builder, char c)
		{
			builder.Append('\\');
			builder.Append('u');
			builder.Append(HexDigits[(c >> 12) & 0xF]);
			builder.Append(HexDigits[(c >> 8) & 0xF]);
			builder.Append(HexDigits[(c >> 4) & 0xF]);
			builder.Append(HexDigits[c & 0xF]);
		}

		/// <summary>
		/// Write the digits of <paramref name="value"/> at the end of <paramref name="buffer"/>.
		/// </summary>
		/// <returns>the index of the first digit</returns>
		private static int Write(char[] buffer, ulong value)
		{
			int pos = buffer.Length;
			do
			{
				ulong rest = value / 10;
				buffer[--pos] = (char)('0' + (int)(value - rest * 10));
				value = rest;
			} while (value != 0);

			return pos;
		}
	}
}
