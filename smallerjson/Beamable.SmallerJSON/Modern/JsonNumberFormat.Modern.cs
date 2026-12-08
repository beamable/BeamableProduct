using System;
using System.Globalization;
using System.Text;

namespace Beamable.Serialization.SmallerJSON
{
	internal static partial class JsonNumberFormat
	{
		// the longest text of a double in the round-trip format has 24 characters.
		private const int RoundTripBufferSize = 32;

		/// <summary>
		/// Append a number in the round-trip format. The text is written to the stack and copied
		/// from there; the portable version makes a string of it first.
		/// </summary>
		private static void AppendRoundTrip(StringBuilder builder, double value)
		{
			Span<char> text = stackalloc char[RoundTripBufferSize];
			if (value.TryFormat(text, out int written, "R", CultureInfo.InvariantCulture))
			{
				builder.Append(text.Slice(0, written));
			}
			else
			{
				builder.Append(value.ToString("R", CultureInfo.InvariantCulture));
			}
		}

		/// <inheritdoc cref="AppendRoundTrip(StringBuilder, double)"/>
		private static void AppendRoundTrip(StringBuilder builder, float value)
		{
			Span<char> text = stackalloc char[RoundTripBufferSize];
			if (value.TryFormat(text, out int written, "R", CultureInfo.InvariantCulture))
			{
				builder.Append(text.Slice(0, written));
			}
			else
			{
				builder.Append(value.ToString("R", CultureInfo.InvariantCulture));
			}
		}
	}
}
