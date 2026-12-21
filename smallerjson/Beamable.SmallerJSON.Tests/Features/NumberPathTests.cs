using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Beamable.SmallerJSON.Tests.Features;

/// <summary>
/// The parsers read simple numbers straight from the input, and the writers write whole numbers
/// without a string in between. Both must give exactly what the slow way gives, which is what
/// these tests compare against.
/// </summary>
public class NumberPathTests
{
	[Test]
	public void ArrayDict_exposes_the_original_enumerator_signature()
	{
		var method = typeof(ArrayDict).GetMethod(nameof(ArrayDict.GetEnumerator), Type.EmptyTypes);
		Assert.That(method.ReturnType, Is.EqualTo(typeof(IEnumerator<KeyValuePair<string, object>>)));
	}

	/// <summary>
	/// What the parsers did for every number before the fast path, and still do for the numbers
	/// the fast path leaves alone.
	/// </summary>
	private static object ReadTheSlowWay(string text)
	{
		bool negative = text.StartsWith("-");
		string digits = negative ? text.Substring(1) : text;
		bool floatingPoint = digits.IndexOfAny(new[] { '.', 'e', 'E', '+', '-' }) >= 0;
		if (!floatingPoint && long.TryParse(digits, NumberStyles.Any, CultureInfo.InvariantCulture, out var whole))
		{
			return negative ? -whole : whole;
		}

		// the smallest long has digits that do not fit one without the sign.
		if (text == "-9223372036854775808")
		{
			return long.MinValue;
		}

		// a whole number that is too large for a long and fits a ulong is that number.
		if (!negative && !floatingPoint && ulong.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var large))
		{
			return large;
		}

		double.TryParse(digits, NumberStyles.Any, CultureInfo.InvariantCulture, out var fraction);
		return negative ? -fraction : fraction;
	}

	private static IEnumerable<string> NumberTexts()
	{
		// the edges of what is read directly, and what lies just past them.
		yield return "0";
		yield return "-0";
		yield return "7";
		yield return "-1";
		yield return "255";
		yield return "256";
		yield return "007";
		yield return "999999999999999999";
		yield return "-999999999999999999";
		yield return "1000000000000000000";
		yield return "9223372036854775807";
		yield return "-9223372036854775808";
		yield return "9223372036854775808";
		yield return "123456789012345678901234567890";
		yield return "0.0";
		yield return "-0.0";
		yield return "0.1";
		yield return "0.3";
		yield return "1.5";
		yield return "3.14159";
		yield return "123456789.012345";
		yield return "999999999999999";
		yield return "9007199254740993";
		yield return "0.000001234";
		yield return "1.2345678901234567";
		yield return "1e5";
		yield return "1E5";
		yield return "1e+5";
		yield return "1e-5";
		yield return "1e22";
		yield return "1e23";
		yield return "1e-22";
		yield return "1e-23";
		yield return "123456789012345e22";
		yield return "0.123456789012345e-7";
		yield return "1.7976931348623157e308";
		yield return "4.9e-324";
		yield return "1e999";
		yield return "1e-999";
		yield return "1.";
		yield return "1.e5";
		yield return "1e";
		yield return "1e+";
		yield return "1.2.3";
		yield return "1-2";
		yield return "1e5e5";
		yield return "-";
		yield return "--1";

		// and a spread of ordinary values.
		var random = new Random(20261208);
		for (int i = 0; i < 2000; i++)
		{
			long whole = random.NextInt64(long.MinValue, long.MaxValue) >> random.Next(0, 63);
			yield return whole.ToString(CultureInfo.InvariantCulture);

			double fraction = (random.NextDouble() - 0.5) * Math.Pow(10, random.Next(-25, 25));
			yield return fraction.ToString("R", CultureInfo.InvariantCulture);
			yield return Math.Round(fraction, random.Next(0, 10)).ToString("R", CultureInfo.InvariantCulture);
			yield return fraction.ToString("E" + random.Next(0, 17), CultureInfo.InvariantCulture);
			yield return random.Next(0, 100000) + "." + random.Next(0, 1000).ToString("D3");
		}
	}

	[Test]
	[SetCulture("")]
	public void Parsers_read_numbers_as_the_slow_way_does()
	{
		foreach (string text in NumberTexts())
		{
			object expected = ReadTheSlowWay(text);

			var fromString = (List<object>)Json.Deserialize("[" + text + "]");
			AssertSameNumber(expected, fromString[0], text, "string parser");

			var fromBytes = (List<object>)Json.Deserialize(Encoding.UTF8.GetBytes("[" + text + "]"));
			AssertSameNumber(expected, fromBytes[0], text, "byte parser");
		}
	}

	private static void AssertSameNumber(object expected, object actual, string text, string parser)
	{
		Assert.That(actual, Is.Not.Null, $"{parser}: {text}");
		Assert.That(actual.GetType(), Is.EqualTo(expected.GetType()), $"{parser}: {text}");
		if (expected is double expectedDouble)
		{
			// the bits, so that -0 and 0, and two values one step apart, are told from each other.
			Assert.That(BitConverter.DoubleToInt64Bits((double)actual), Is.EqualTo(BitConverter.DoubleToInt64Bits(expectedDouble)), $"{parser}: {text}");
		}
		else
		{
			Assert.That(actual, Is.EqualTo(expected), $"{parser}: {text}");
		}
	}

	[Test]
	[SetCulture("")]
	public void Whole_numbers_are_written_as_ToString_writes_them()
	{
		var values = new List<long> { 0, 1, -1, 9, 10, -10, 99, 100, int.MaxValue, int.MinValue, long.MaxValue, long.MinValue };
		var random = new Random(77);
		for (int i = 0; i < 2000; i++)
		{
			values.Add(random.NextInt64(long.MinValue, long.MaxValue) >> random.Next(0, 63));
		}

		var builder = new StringBuilder();
		foreach (long value in values)
		{
			Assert.That(Json.Serialize(value, builder), Is.EqualTo(value.ToString(CultureInfo.InvariantCulture)));
			if (value >= 0)
			{
				Assert.That(Json.Serialize((ulong)value, builder), Is.EqualTo(value.ToString(CultureInfo.InvariantCulture)));
			}
		}

		Assert.That(Json.Serialize(ulong.MaxValue, builder), Is.EqualTo("18446744073709551615"));
		Assert.That(Json.Serialize((byte)255, builder), Is.EqualTo("255"));
		Assert.That(Json.Serialize((sbyte)-128, builder), Is.EqualTo("-128"));
		Assert.That(Json.Serialize((short)-32768, builder), Is.EqualTo("-32768"));
		Assert.That(Json.Serialize((ushort)65535, builder), Is.EqualTo("65535"));
		Assert.That(Json.Serialize(uint.MaxValue, builder), Is.EqualTo("4294967295"));
	}

	[Test]
	[SetCulture("")]
	public void Doubles_and_floats_are_written_as_the_round_trip_format_writes_them()
	{
		var doubles = new List<double>
		{
			0d, -0d, 1d, -1d, 0.5, 100d, 1e14, 999999999999999d, 1e15, -1e15, 1e16, 123456789012345678d,
			double.MaxValue, double.MinValue, double.Epsilon, 1.5, -2.25, 9007199254740992d
		};
		var floats = new List<float>
		{
			0f, -0f, 1f, -1f, 0.5f, 100f, 999999f, 9999999f, 1e7f, -1e7f, 16777216f, 1e8f,
			float.MaxValue, float.MinValue, float.Epsilon, 1.5f
		};
		var random = new Random(99);
		for (int i = 0; i < 2000; i++)
		{
			doubles.Add(Math.Round((random.NextDouble() - 0.5) * Math.Pow(10, random.Next(0, 20))));
			doubles.Add((random.NextDouble() - 0.5) * Math.Pow(10, random.Next(-5, 20)));
			floats.Add((float)Math.Round((random.NextDouble() - 0.5) * Math.Pow(10, random.Next(0, 12))));
			floats.Add((float)((random.NextDouble() - 0.5) * Math.Pow(10, random.Next(-5, 12))));
		}

		var builder = new StringBuilder();
		foreach (double value in doubles)
		{
			Assert.That(Json.Serialize(value, builder), Is.EqualTo(value.ToString("R", CultureInfo.InvariantCulture)));
			builder.Length = 0;
			Json.AppendNumber(builder, value);
			Assert.That(builder.ToString(), Is.EqualTo(value.ToString("R", CultureInfo.InvariantCulture)));
		}

		foreach (float value in floats)
		{
			Assert.That(Json.Serialize(value, builder), Is.EqualTo(value.ToString("R", CultureInfo.InvariantCulture)));
			Assert.That(new JsonStringWriter().Value(value).ToString(), Is.EqualTo(value.ToString("R", CultureInfo.InvariantCulture)));
		}
	}

	// U+2212 is the minus sign of these cultures. JSON knows only the ASCII one.
	[TestCase("sv-SE")]
	[TestCase("nb-NO")]
	[TestCase("fa-IR")]
	[TestCase("pl-PL")]
	public void Whole_numbers_are_written_the_same_in_every_culture(string culture)
	{
		var previous = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = new CultureInfo(culture);
			var tree = new ArrayDict { { "a", -5 }, { "b", -6L }, { "c", (short)-7 }, { "d", -1.5 }, { "e", -2f } };
			Assert.That(Json.Serialize(tree, new StringBuilder()), Is.EqualTo("{\"a\":-5,\"b\":-6,\"c\":-7,\"d\":-1.5,\"e\":-2}"));
			Assert.That(new JsonStringWriter().Value(-5).ToString(), Is.EqualTo("-5"));
		}
		finally
		{
			CultureInfo.CurrentCulture = previous;
		}
	}

	[Test]
	public void Booleans_and_small_numbers_share_their_boxes()
	{
		var first = (List<object>)Json.Deserialize("[true,false,0,255,-1]");
		var second = (List<object>)Json.Deserialize("[true,false,0,255,-1]");
		for (int i = 0; i < first.Count; i++)
		{
			Assert.That(first[i], Is.SameAs(second[i]));
		}

		Assert.That(first[0], Is.EqualTo(true));
		Assert.That(first[1], Is.EqualTo(false));
		Assert.That(first[2], Is.EqualTo(0L));
		Assert.That(first[3], Is.EqualTo(255L));
		Assert.That(first[4], Is.EqualTo(-1L));
	}

	[Test]
	public void An_object_is_as_large_as_its_members()
	{
		var tree = (ArrayDict)Json.Deserialize("{\"a\":1,\"b\":[1,2,3],\"c\":{},\"d\":[]}");
		Assert.That(tree.Count, Is.EqualTo(4));
		Assert.That(((List<object>)tree["b"]).Capacity, Is.EqualTo(3));

		// an object made by the parser can still be added to.
		var empty = (ArrayDict)tree["c"];
		empty.Add("x", 1L);
		empty.AddUnchecked("y", 2L);
		Assert.That(Json.Serialize(tree, new StringBuilder()), Is.EqualTo("{\"a\":1,\"b\":[1,2,3],\"c\":{\"x\":1,\"y\":2},\"d\":[]}"));
	}

	[Test]
	public void A_failed_parse_leaves_nothing_behind_for_the_next_one()
	{
		Assert.That(Json.Deserialize("{\"a\":[1,2,{\"b\":3"), Is.Null);
		Assert.That(Json.Serialize(Json.Deserialize("{\"c\":[4]}"), new StringBuilder()), Is.EqualTo("{\"c\":[4]}"));
	}

	[Test]
	public void A_repeated_key_is_written_as_before_and_is_found_again_after_a_change()
	{
		var tree = (ArrayDict)Json.Deserialize("{\"a\":1,\"a\":2,\"b\":3}");
		var builder = new StringBuilder();
		Assert.That(Json.Serialize(tree, builder), Is.EqualTo("{\"a\":1,\"a\":1,\"b\":3}"));

		tree.Remove("a");
		Assert.That(Json.Serialize(tree, builder), Is.EqualTo("{\"b\":3,\"a\":2}"));

		tree.AddUnchecked("b", 4L);
		Assert.That(Json.Serialize(tree, builder), Is.EqualTo("{\"b\":3,\"a\":2,\"b\":3}"));
	}

	[Test]
	public void ArrayDict_is_walked_by_index_and_by_foreach()
	{
		var tree = new ArrayDict { { "a", 1L }, { "b", "two" } };
		Assert.That(tree.KeyAt(1), Is.EqualTo("b"));
		Assert.That(tree.ValueAt(1), Is.EqualTo("two"));
		Assert.Throws<ArgumentOutOfRangeException>(() => tree.KeyAt(2));
		Assert.Throws<ArgumentOutOfRangeException>(() => tree.ValueAt(-1));

		var keys = new List<string>();
		foreach (var entry in tree)
		{
			keys.Add(entry.Key);
		}

		Assert.That(keys, Is.EqualTo(new[] { "a", "b" }));

		// through the interfaces, as before.
		var viaInterface = new List<string>();
		foreach (KeyValuePair<string, object> entry in (IEnumerable<KeyValuePair<string, object>>)tree)
		{
			viaInterface.Add(entry.Key);
		}

		Assert.That(viaInterface, Is.EqualTo(keys));
	}

	[Test]
	public void Keys_are_the_same_string_from_one_parse_to_the_next()
	{
		var first = (ArrayDict)Json.Deserialize("{\"contentId\":1}");
		var second = (ArrayDict)Json.Deserialize("{\"contentId\":2}");
		Assert.That(first.KeyAt(0), Is.SameAs(second.KeyAt(0)));
		Assert.That(first.KeyAt(0), Is.EqualTo("contentId"));
	}
}
