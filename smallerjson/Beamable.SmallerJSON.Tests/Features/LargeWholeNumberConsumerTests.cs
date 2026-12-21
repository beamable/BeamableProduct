using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Beamable.SmallerJSON.Tests.Features;

/// <summary>
/// A whole number above <see cref="long.MaxValue"/> is a <see cref="ulong"/> in the tree, where it was a
/// <see cref="double"/> before. Everything that reads a number of a tree is held to one rule here: given
/// the ulong, it gives what it gave for the double that stood in its place, or the number itself where the
/// target can hold it. Nothing may refuse the ulong, or read it as nothing.
///
/// A reader that tells numbers apart by their type (<c>case long</c>, <c>is double</c>) breaks this rule
/// until it knows the ulong; this is where such a reader is caught.
/// </summary>
[SetCulture("")]
public class LargeWholeNumberConsumerTests
{
	private static readonly ulong[] Numbers =
	{
		9223372036854775808UL, 9223372036854775809UL, 12345678901234567890UL, 15000000000000000000UL, 18446744073709551615UL
	};

	private static string Outcome(Func<object> read)
	{
		try
		{
			object value = read();
			return value == null ? "null" : value.GetType().Name + " " + Convert.ToString(value, CultureInfo.InvariantCulture);
		}
		catch (Exception e)
		{
			return "throws " + e.GetType().Name;
		}
	}

	private static string Digits(ulong number) => number.ToString(CultureInfo.InvariantCulture);

	/// <summary>A reader of one number of a tree.</summary>
	private sealed class Reader
	{
		public string Name;
		public Func<object, object> Read;

		/// <summary>What the reader gives for the ulong when that is not what it gives for the double; null when it is.</summary>
		public Func<ulong, string> Exact;
	}

	private static Reader Same(string name, Func<object, object> read) => new Reader { Name = name, Read = read };

	private static Reader Exactly(string name, Func<object, object> read, Func<ulong, string> exact) =>
		new Reader { Name = name, Read = read, Exact = exact };

	private static ArrayDict Holding(object node) => new ArrayDict { { "v", node } };

	private static object Into<T>(object node) => Json.ConvertToType<T>(node);

	private static object InAField<T>(object node) => Json.ConvertToType<Field<T>>(Holding(node)).v;

	private static object ThroughAStream(string kind, object node)
	{
		TypedMappingTests.OneNumber.which = kind;
		var model = new TypedMappingTests.OneNumber();
		JsonSerializable.Deserialize(model, Holding(node));
		return model.read;
	}

	/// <summary>From text, which is how the number gets into a tree: the ulong from its digits, the double from digits with a fraction.</summary>
	private static object ThroughAStreamFromText(string kind, object node)
	{
		TypedMappingTests.OneNumber.which = kind;
		string text = node is ulong whole ? Digits(whole) : ((double)node).ToString("R", CultureInfo.InvariantCulture);
		return JsonSerializable.FromJson<TypedMappingTests.OneNumber>("{\"v\":" + text + "}").read;
	}

	[Serializable]
	public class Field<T>
	{
		public T v;
	}

	public sealed class Setter : JsonSerializable.ISerializable
	{
		public object v;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			if (s.isSaving)
			{
				s.SetValue("v", v);
			}
		}
	}

	/// <summary>Reads the member "v" as an enum, or as the first of a list, an array or a dictionary of enums.</summary>
	public sealed class EnumReader : JsonSerializable.ISerializable
	{
		[ThreadStatic] public static string which;
		public object read;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			switch (which)
			{
				case "enum": { DayOfWeek v = DayOfWeek.Friday; s.SerializeEnum("v", ref v); read = v; break; }
				case "enum of ulongs": { var v = TypedMappingTests.Huge.None; s.SerializeEnum("v", ref v); read = v; break; }
				case "list of enums": { List<DayOfWeek> v = null; s.SerializeList("v", ref v); read = v[0]; break; }
				case "list of enums of ulongs": { List<TypedMappingTests.Huge> v = null; s.SerializeList("v", ref v); read = v[0]; break; }
				case "array of enums": { DayOfWeek[] v = null; s.SerializeArray("v", ref v); read = v[0]; break; }
				case "array of enums of ulongs": { TypedMappingTests.Huge[] v = null; s.SerializeArray("v", ref v); read = v[0]; break; }
				case "dictionary of enums": { Dictionary<string, DayOfWeek> v = null; s.SerializeDictionary("v", ref v); read = v["a"]; break; }
				case "dictionary of enums of ulongs": { Dictionary<string, TypedMappingTests.Huge> v = null; s.SerializeDictionary("v", ref v); read = v["a"]; break; }
				case "list of doubles": { List<double> v = null; s.SerializeList("v", ref v); read = v[0]; break; }
				case "list of longs": { List<long> v = null; s.SerializeList("v", ref v); read = v[0]; break; }
				case "list of ulongs": { List<ulong> v = null; s.SerializeList("v", ref v); read = v[0]; break; }
				case "array of doubles": { double[] v = null; s.SerializeArray("v", ref v); read = v[0]; break; }
				case "array of ulongs": { ulong[] v = null; s.SerializeArray("v", ref v); read = v[0]; break; }
				case "dictionary of doubles": { Dictionary<string, double> v = null; s.SerializeDictionary("v", ref v); read = v["a"]; break; }
				case "dictionary of ulongs": { Dictionary<string, ulong> v = null; s.SerializeDictionary("v", ref v); read = v["a"]; break; }
				case "dictionary of objects": { Dictionary<string, object> v = null; s.SerializeDictionary("v", ref v); read = v["a"]; break; }
				case "list of strings": { List<string> v = null; s.SerializeList("v", ref v); read = v[0]; break; }
				default: throw new InvalidOperationException(which);
			}
		}
	}

	/// <summary>The number where <see cref="EnumReader"/> looks for it: alone, first in a list, or under "a" in a dictionary.</summary>
	private static object Placed(string kind, object node)
	{
		if (kind.StartsWith("list") || kind.StartsWith("array"))
		{
			return new List<object> { node };
		}

		return kind.StartsWith("dictionary") ? new ArrayDict { { "a", node } } : node;
	}

	private static object ThroughAnEnumReader(string kind, object node, bool fromText)
	{
		EnumReader.which = kind;
		var tree = Holding(Placed(kind, node));
		if (fromText)
		{
			// a double is written with a fraction, so that it is a double again when it is read.
			string number = node is ulong whole ? Digits(whole) : ((double)node).ToString("R", CultureInfo.InvariantCulture);
			string placed = kind.StartsWith("list") || kind.StartsWith("array") ? "[" + number + "]" : kind.StartsWith("dictionary") ? "{\"a\":" + number + "}" : number;
			return JsonSerializable.FromJson<EnumReader>("{\"v\":" + placed + "}").read;
		}

		var model = new EnumReader();
		JsonSerializable.Deserialize(model, tree);
		return model.read;
	}

	private static List<Reader> Readers()
	{
		var readers = new List<Reader>
		{
			// the getters of the dictionary.
			Same("ArrayDict.TryGetDouble", node => Holding(node).TryGetDouble("v", out double value) ? (object)value : "no"),
			Same("ArrayDict.TryGetLong", node => Holding(node).TryGetLong("v", out long value) ? (object)value : "no"),
			Same("ArrayDict.TryGetBool", node => Holding(node).TryGetBool("v", out bool value) ? (object)value : "no"),
			Exactly("ArrayDict.TryGetString", node => Holding(node).TryGetString("v", out string value) ? value : "no", n => "String " + Digits(n)),

			// into every type a number is read into.
			Same("sbyte", Into<sbyte>),
			Same("byte", Into<byte>),
			Same("short", Into<short>),
			Same("ushort", Into<ushort>),
			Same("int", Into<int>),
			Same("uint", Into<uint>),
			Same("long", Into<long>),
			Same("float", Into<float>),
			Same("double", Into<double>),
			Same("bool", Into<bool>),
			Same("int?", Into<int?>),
			Same("long?", Into<long?>),
			Same("double?", Into<double?>),
			Same("an enum of ints", Into<DayOfWeek>),
			Exactly("ulong", Into<ulong>, n => "UInt64 " + Digits(n)),
			Exactly("ulong?", Into<ulong?>, n => "UInt64 " + Digits(n)),
			Exactly("decimal", Into<decimal>, n => "Decimal " + Digits(n)),
			Exactly("string", Into<string>, n => "String " + Digits(n)),
			Exactly("object", Into<object>, n => "UInt64 " + Digits(n)),
			Exactly("an enum of ulongs", Into<TypedMappingTests.Huge>, n => "Huge " + ((TypedMappingTests.Huge)n).ToString()),

			// the same as a field of a class, which is where a number usually is.
			Same("field double", InAField<double>),
			Same("field float", InAField<float>),
			Same("field long", InAField<long>),
			Same("field int", InAField<int>),
			Exactly("field ulong", InAField<ulong>, n => "UInt64 " + Digits(n)),
			Exactly("field decimal", InAField<decimal>, n => "Decimal " + Digits(n)),
			Exactly("field string", InAField<string>, n => "String " + Digits(n)),
			Exactly("field object", InAField<object>, n => "UInt64 " + Digits(n)),

			// written back.
			Exactly("Json.Serialize", node => Json.Serialize(node, new StringBuilder()), n => "String " + Digits(n)),
			Exactly("Json.Serialize in a dictionary", node => Json.Serialize(Holding(node), new StringBuilder()), n => "String {\"v\":" + Digits(n) + "}"),
			Exactly("JsonSerializable.ToJson of a value that was set", node => JsonSerializable.ToJson(new Setter { v = node }), n => "String {\"v\":" + Digits(n) + "}"),
		};

		// a stream, from a tree and from text, with every overload that reads a number.
		foreach (string kind in new[] { "int", "int?", "long", "long?", "float", "float?", "double", "double?", "bool" })
		{
			string overload = kind;
			readers.Add(Same("stream " + overload, node => ThroughAStream(overload, node)));
			readers.Add(Same("stream from text " + overload, node => ThroughAStreamFromText(overload, node)));
		}

		foreach (string kind in new[] { "ulong", "ulong?", "value" })
		{
			string overload = kind;
			readers.Add(Exactly("stream " + overload, node => ThroughAStream(overload, node), n => "UInt64 " + Digits(n)));
			readers.Add(Exactly("stream from text " + overload, node => ThroughAStreamFromText(overload, node), n => "UInt64 " + Digits(n)));
		}

		// enums and containers of a stream.
		foreach (bool fromText in new[] { false, true })
		{
			bool text = fromText;
			string prefix = text ? "stream from text " : "stream ";
			foreach (string kind in new[] { "enum", "list of enums", "array of enums", "dictionary of enums", "list of doubles", "list of longs", "array of doubles", "dictionary of doubles" })
			{
				string overload = kind;
				readers.Add(Same(prefix + overload, node => ThroughAnEnumReader(overload, node, text)));
			}

			foreach (string kind in new[] { "enum of ulongs", "list of enums of ulongs", "array of enums of ulongs", "dictionary of enums of ulongs" })
			{
				string overload = kind;
				readers.Add(Exactly(prefix + overload, node => ThroughAnEnumReader(overload, node, text), n => "Huge " + ((TypedMappingTests.Huge)n).ToString()));
			}

			foreach (string kind in new[] { "list of ulongs", "array of ulongs", "dictionary of ulongs", "dictionary of objects" })
			{
				string overload = kind;
				readers.Add(Exactly(prefix + overload, node => ThroughAnEnumReader(overload, node, text), n => "UInt64 " + Digits(n)));
			}

			// a number is not an element of a list of strings: it is left out, as it was.
			readers.Add(Same(prefix + "list of strings", node => ThroughAnEnumReader("list of strings", node, text)));
		}

		readers.Add(Exactly("stream string", node => ThroughAStream("string", node), n => "String " + Digits(n)));
		readers.Add(Exactly("stream from text string", node => ThroughAStreamFromText("string", node), n => "String " + Digits(n)));
		return readers;
	}

	[Test]
	public void A_reader_of_a_tree_gives_for_a_ulong_what_it_gave_for_the_double_or_the_number_itself()
	{
		var wrong = new List<string>();
		foreach (ulong number in Numbers)
		{
			foreach (var reader in Readers())
			{
				string forUlong = Outcome(() => reader.Read(number));
				string forDouble = Outcome(() => reader.Read((double)number));
				string expected = reader.Exact != null ? reader.Exact(number) : forDouble;
				if (forUlong != expected)
				{
					wrong.Add(reader.Name + " of " + Digits(number) + ": " + forUlong + ", expected " + expected + " (for the double: " + forDouble + ")");
				}

				if (forUlong == "null" || forUlong == "String no" && forDouble != "String no")
				{
					wrong.Add(reader.Name + " of " + Digits(number) + " reads the number as nothing");
				}
			}
		}

		Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
	}

	// 2^53 + 1 is the first whole number that a double cannot hold: a reader that takes a ulong through a
	// double gives 2^53 for it.
	private static readonly long[] NumbersThatFitALong =
	{
		0L, 1L, 5L, 9007199254740992L, 9007199254740993L, 4611686018427387905L, long.MaxValue
	};

	/// <summary>The outcome without the type of a number that is given back as it came: the number is what counts.</summary>
	private static string WithoutTheTypeItCameAs(string outcome)
	{
		return outcome.StartsWith("UInt64 ") ? outcome.Substring(7) : outcome.StartsWith("Int64 ") ? outcome.Substring(6) : outcome;
	}

	/// <summary>
	/// The parsers make a ulong only for a number above <see cref="long.MaxValue"/>, but a caller can put
	/// any ulong into a dictionary or pass it to a reader. One that fits a long is the same number as that
	/// long, and every reader gives the same for both: what is done for the large ones is not done to it.
	/// </summary>
	[Test]
	public void A_reader_of_a_tree_gives_for_a_ulong_that_fits_a_long_what_it_gives_for_the_long()
	{
		var wrong = new List<string>();
		int compared = 0;
		foreach (long number in NumbersThatFitALong)
		{
			foreach (var reader in Readers())
			{
				if (reader.Name.Contains("from text"))
				{
					// the text of the number is the same, whatever type it had.
					continue;
				}

				string forUlong = WithoutTheTypeItCameAs(Outcome(() => reader.Read((ulong)number)));
				string forLong = WithoutTheTypeItCameAs(Outcome(() => reader.Read(number)));
				++compared;
				if (forUlong != forLong)
				{
					wrong.Add(reader.Name + " of " + number.ToString(CultureInfo.InvariantCulture) + ": " + forUlong + " for the ulong, " + forLong + " for the long");
				}
			}
		}

		Assert.That(compared, Is.GreaterThan(300), "the comparison ran");
		Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
	}

	[Test]
	public void A_ulong_that_fits_a_long_is_a_whole_number_to_the_getters_of_a_dictionary()
	{
		var held = new ArrayDict { { "num", 9007199254740993UL }, { "most", 9223372036854775807UL }, { "more", 9223372036854775808UL } };

		Assert.That(held.TryGetLong("num", out long value), Is.True);
		Assert.That(value, Is.EqualTo(9007199254740993L));
		Assert.That(held.TryGetLong("most", out value), Is.True);
		Assert.That(value, Is.EqualTo(long.MaxValue));
		Assert.That(held.TryGetLong("more", out _), Is.False, "one more does not fit");
		Assert.That(held.TryGetString("num", out string text), Is.True);
		Assert.That(text, Is.EqualTo("9007199254740993"));
	}

	[Test]
	public void The_case_of_the_review()
	{
		var parsed = (ArrayDict)Json.Deserialize("{\"num\":9223372036854775808}");

		Assert.That(parsed["num"], Is.TypeOf<ulong>());
		Assert.That(parsed.TryGetDouble("num", out double value), Is.True);
		Assert.That(value, Is.EqualTo(9223372036854775808d));
		Assert.That(parsed.TryGetString("num", out string text), Is.True);
		Assert.That(text, Is.EqualTo("9223372036854775808"));
		// it does not fit a long, and did not as a double.
		Assert.That(parsed.TryGetLong("num", out _), Is.False);
	}
}
