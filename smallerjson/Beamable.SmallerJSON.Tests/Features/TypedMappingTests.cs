using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace Beamable.SmallerJSON.Tests.Features;

/// <summary>
/// What <see cref="Json.Populate(string, object)"/> keeps, and what
/// <see cref="Json.Deserialize{T}"/> reads of the things <see cref="Json.Serialize"/> writes.
/// Every case is read from a tape and by way of the tree.
/// </summary>
[SetCulture("")]
public class TypedMappingTests
{
	[Serializable]
	public class Chain
	{
		public int kept;
		public int set;
		public Chain next;
	}

	[TestCase(1)]
	[TestCase(9)]
	[TestCase(10)]
	[TestCase(11)]
	[TestCase(64)]
	[TestCase(200)]
	public void Populate_fills_the_objects_that_are_there_at_every_depth(int depth)
	{
		// a chain of objects, each with a value the JSON does not mention,
		var links = new List<Chain>();
		var root = new Chain { kept = 100 };
		links.Add(root);
		for (int i = 1; i <= depth; i++)
		{
			var link = new Chain { kept = 100 + i };
			links[i - 1].next = link;
			links.Add(link);
		}

		// and JSON that sets one field of the last one.
		var json = new StringBuilder();
		for (int i = 0; i < depth; i++)
		{
			json.Append("{\"next\":");
		}

		json.Append("{\"set\":1}").Append('}', depth);

		Json.Populate(json.ToString(), root);

		var at = root;
		for (int i = 0; i <= depth; i++)
		{
			Assert.That(at, Is.SameAs(links[i]), "the object at depth " + i + " was replaced");
			Assert.That(at.kept, Is.EqualTo(100 + i), "the field at depth " + i + " was reset");
			Assert.That(at.set, Is.EqualTo(i == depth ? 1 : 0));
			at = at.next;
		}
	}

	[Serializable]
	public struct Point
	{
		public int x;
		public int y;
	}

	[Serializable]
	public class HasPoints
	{
		public Point pos;
		public Point? maybe;
		public string name = "before";
	}

	[Test]
	public void Populate_fills_a_struct_and_keeps_what_the_json_does_not_mention()
	{
		var target = new HasPoints { pos = new Point { x = 1, y = 2 }, maybe = new Point { x = 3, y = 4 } };

		Json.Populate("{\"pos\":{\"x\":5},\"maybe\":{\"y\":9}}", target);

		Assert.That(target.pos.x, Is.EqualTo(5));
		Assert.That(target.pos.y, Is.EqualTo(2));
		Assert.That(target.maybe.Value.x, Is.EqualTo(3));
		Assert.That(target.maybe.Value.y, Is.EqualTo(9));

		// a nullable that holds nothing gets a new value.
		target.maybe = null;
		Json.Populate("{\"maybe\":{\"y\":7}}", target);
		Assert.That(target.maybe.Value.x, Is.EqualTo(0));
		Assert.That(target.maybe.Value.y, Is.EqualTo(7));
	}

	[Test]
	public void Populate_sets_the_value_of_a_null_as_Deserialize_does()
	{
		var target = new HasPoints { pos = new Point { x = 1, y = 2 } };

		Json.Populate("{\"name\":null,\"pos\":null}", target);

		Assert.That(target.name, Is.EqualTo(""));
		Assert.That(target.pos.x, Is.EqualTo(0));
	}

	[Serializable]
	public abstract class Shape
	{
		public string label = "shape";
	}

	[Serializable]
	public class Circle : Shape
	{
		public int radius = 1;
	}

	[Serializable]
	public class HasShape
	{
		public Shape shape = new Circle { label = "mine", radius = 3 };
	}

	[Test]
	public void Populate_fills_what_the_field_holds_and_not_what_it_is_declared_as()
	{
		var target = new HasShape();
		var before = target.shape;

		Json.Populate("{\"shape\":{\"radius\":8}}", target);

		Assert.That(target.shape, Is.SameAs(before));
		Assert.That(((Circle)target.shape).radius, Is.EqualTo(8));
		Assert.That(target.shape.label, Is.EqualTo("mine"));
	}

	[Test]
	public void Populate_refuses_a_target_that_is_not_read_field_by_field()
	{
		Assert.Throws<ArgumentException>(() => Json.Populate("{\"Capacity\":8}", new List<int> { 1, 2 }));
		Assert.Throws<ArgumentException>(() => Json.Populate("{\"a\":1}", new Dictionary<string, int>()));
		Assert.Throws<ArgumentException>(() => Json.Populate("{\"Length\":1}", "text"));
		Assert.Throws<ArgumentException>(() => Json.Populate("{\"x\":1}", new Point()));
	}

	[Test]
	public void A_tree_of_plain_dictionaries_is_read_like_a_tree_of_the_parser()
	{
		var tree = new Dictionary<string, object>
		{
			{ "kept", 5L },
			{ "next", new Dictionary<string, object> { { "set", 3L } } }
		};

		var made = Json.ConvertToType<Chain>(tree);
		Assert.That(made.kept, Is.EqualTo(5));
		Assert.That(made.next.set, Is.EqualTo(3));

		var numbers = Json.ConvertToType<Dictionary<string, int>>(new Dictionary<string, object> { { "a", 1L } });
		Assert.That(numbers["a"], Is.EqualTo(1));

		var existing = new Chain { next = new Chain { kept = 9 } };
		Json.Populate(tree, existing);
		Assert.That(existing.kept, Is.EqualTo(5));
		Assert.That(existing.next.kept, Is.EqualTo(9));
		Assert.That(existing.next.set, Is.EqualTo(3));
	}

	public enum Wide : long
	{
		None = 0,
		Large = 5000000000
	}

	public enum Tiny : byte
	{
		Zero,
		One,
		Top = 255
	}

	[Serializable]
	public class Numbers
	{
		public short int16;
		public ushort uint16;
		public byte uint8;
		public sbyte int8;
		public uint uint32;
		public ulong uint64;
		public char letter;
		public Tiny tiny;
		public short? maybe;
	}

	private static T ReadBothWays<T>(string json)
	{
		var fromTape = Json.Deserialize<T>(json);
		var fromTree = Json.ConvertToType<T>(Json.Deserialize(json));
		Assert.That(Json.Serialize(fromTree, new StringBuilder()), Is.EqualTo(Json.Serialize(fromTape, new StringBuilder())),
			"the tape and the tree read " + json + " differently");
		return fromTape;
	}

	[Test]
	public void Every_number_type_that_is_written_is_read_back()
	{
		var written = new Numbers
		{
			int16 = short.MinValue,
			uint16 = ushort.MaxValue,
			uint8 = byte.MaxValue,
			int8 = sbyte.MinValue,
			uint32 = uint.MaxValue,
			uint64 = long.MaxValue,
			letter = 'q',
			tiny = Tiny.Top,
			maybe = -3
		};

		string json = Json.Serialize(written, new StringBuilder());
		var read = ReadBothWays<Numbers>(json);

		Assert.That(read.int16, Is.EqualTo(short.MinValue));
		Assert.That(read.uint16, Is.EqualTo(ushort.MaxValue));
		Assert.That(read.uint8, Is.EqualTo(byte.MaxValue));
		Assert.That(read.int8, Is.EqualTo(sbyte.MinValue));
		Assert.That(read.uint32, Is.EqualTo(uint.MaxValue));
		Assert.That(read.uint64, Is.EqualTo((ulong)long.MaxValue));
		Assert.That(read.letter, Is.EqualTo('q'));
		Assert.That(read.tiny, Is.EqualTo(Tiny.Top));
		Assert.That(read.maybe, Is.EqualTo((short)-3));

		Assert.That(ReadBothWays<short>("7"), Is.EqualTo((short)7));
		Assert.That(ReadBothWays<char>("\"x\""), Is.EqualTo('x'));
		Assert.That(ReadBothWays<List<byte>>("[1,2,255]"), Is.EqualTo(new List<byte> { 1, 2, 255 }));
	}

	[Test]
	public void A_number_that_does_not_fit_the_type_is_refused()
	{
		Assert.Throws<OverflowException>(() => Json.Deserialize<byte>("256"));
		Assert.Throws<OverflowException>(() => Json.Deserialize<ushort>("-1"));
		Assert.Throws<OverflowException>(() => Json.Deserialize<Numbers>("{\"int8\":128}"));
	}

	[Test]
	public void An_enum_of_longs_keeps_a_large_value()
	{
		// read only: the writer writes an enum as an int, and refuses a value that does not fit one.
		Assert.That(Json.Deserialize<Wide>("5000000000"), Is.EqualTo(Wide.Large));
		Assert.That(Json.ConvertToType<Wide>(Json.Deserialize("5000000000")), Is.EqualTo(Wide.Large));
		Assert.That(Json.Deserialize<Wide>("\"Large\""), Is.EqualTo(Wide.Large));
		Assert.That(ReadBothWays<Tiny>("255"), Is.EqualTo(Tiny.Top));
	}

	public class Ints : List<int> { }

	public class Scores : Dictionary<string, int> { }

	public class Renamed<TUnused, TItem> : List<TItem> { }

	[Serializable]
	public class Collections
	{
		public Ints ints;
		public Scores scores;
		public Dictionary<int, string> byNumber;
		public Dictionary<Tiny, int> byEnum;
		public Dictionary<Guid, int> byGuid;
	}

	[Test]
	public void A_class_that_is_derived_from_a_collection_is_filled()
	{
		Assert.That(ReadBothWays<Ints>("[1,2,3]"), Is.EqualTo(new[] { 1, 2, 3 }));
		Assert.That(ReadBothWays<Renamed<string, int>>("[4,5]"), Is.EqualTo(new[] { 4, 5 }));

		var scores = ReadBothWays<Scores>("{\"a\":1,\"b\":2}");
		Assert.That(scores["a"], Is.EqualTo(1));
		Assert.That(scores["b"], Is.EqualTo(2));
	}

	[Test]
	public void A_dictionary_with_number_or_enum_keys_is_filled_from_the_names()
	{
		var read = ReadBothWays<Collections>(
			"{\"ints\":[7],\"scores\":{\"s\":1},\"byNumber\":{\"1\":\"a\",\"-2\":\"b\"},\"byEnum\":{\"One\":1,\"255\":2},\"byGuid\":{\"x\":1}}");

		Assert.That(read.ints, Is.EqualTo(new[] { 7 }));
		Assert.That(read.scores["s"], Is.EqualTo(1));
		Assert.That(read.byNumber[1], Is.EqualTo("a"));
		Assert.That(read.byNumber[-2], Is.EqualTo("b"));
		Assert.That(read.byEnum[Tiny.One], Is.EqualTo(1));
		Assert.That(read.byEnum[Tiny.Top], Is.EqualTo(2));

		// keys of any other type are not read, as before: the dictionary stays empty.
		Assert.That(read.byGuid, Is.Empty);

		// and what was read is what is written.
		var again = ReadBothWays<Collections>(Json.Serialize(read, new StringBuilder()));
		Assert.That(again.byNumber[-2], Is.EqualTo("b"));
		Assert.That(again.byEnum[Tiny.Top], Is.EqualTo(2));

		Assert.Throws<FormatException>(() => Json.Deserialize<Dictionary<int, string>>("{\"x\":\"a\"}"));
	}

	private sealed class Marker { }

	private sealed class MarkerConverter : IJsonTypeConverter
	{
		public bool CanConvert(Type type) => type == typeof(Marker);
		public object FromJson(object node, Type type) => new Marker();
		public object ToJson(object value) => "marker";
	}

	private sealed class OtherConverter : IJsonTypeConverter
	{
		public bool CanConvert(Type type) => type == typeof(OtherConverter);
		public object FromJson(object node, Type type) => null;
		public object ToJson(object value) => null;
	}

	[Test]
	public void A_converter_that_was_removed_is_not_found_again_while_others_look_it_up()
	{
		// a registry of its own: the one of Json belongs to the other tests too.
		var registry = new JsonConverterRegistry();
		registry.Add(new OtherConverter());
		var converter = new MarkerConverter();

		bool stop = false;
		var readers = new Thread[4];
		for (int i = 0; i < readers.Length; i++)
		{
			readers[i] = new Thread(() =>
			{
				while (!Volatile.Read(ref stop))
				{
					registry.TryGetConverter(typeof(Marker), out _);
				}
			});
			readers[i].Start();
		}

		try
		{
			for (int round = 0; round < 20000; round++)
			{
				registry.Add(converter);
				Assert.That(registry.TryGetConverter(typeof(Marker), out var found), Is.True, "round " + round);
				Assert.That(found, Is.SameAs(converter));

				registry.Remove(converter);
				Assert.That(registry.TryGetConverter(typeof(Marker), out _), Is.False, "round " + round);
			}
		}
		finally
		{
			Volatile.Write(ref stop, true);
			foreach (var reader in readers)
			{
				reader.Join();
			}
		}
	}

	public enum Huge : ulong
	{
		None = 0,
		AboveLong = 9223372036854775809,
		Top = ulong.MaxValue
	}

	[Serializable]
	public class BigNumbers
	{
		public ulong id;
		public ulong? maybe;
		public List<ulong> list;
		public Dictionary<string, ulong> map;
		public Huge huge;
		public object anything;
		public double asDouble;
		public string asText;
		public decimal asDecimal;
	}

	public sealed class BigNumbersStream : Beamable.Serialization.JsonSerializable.ISerializable
	{
		public ulong id;
		public ulong? maybe;
		public object anything;

		public void Serialize(Beamable.Serialization.JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("id", ref id);
			s.Serialize("maybe", ref maybe);
			if (s.isLoading)
			{
				anything = s.GetValue("anything");
			}
		}
	}

	[TestCase(9223372036854775807UL)]
	[TestCase(9223372036854775808UL)]
	[TestCase(9223372036854775809UL)]
	[TestCase(12345678901234567890UL)]
	[TestCase(18446744073709551615UL)]
	public void A_whole_number_above_the_largest_long_is_read_exactly(ulong value)
	{
		string text = Json.Serialize(value, new StringBuilder());
		Assert.That(text, Is.EqualTo(value.ToString(System.Globalization.CultureInfo.InvariantCulture)));

		// read into the type, from the text and from the tree.
		Assert.That(Json.Deserialize<ulong>(text), Is.EqualTo(value));
		Assert.That(Json.Deserialize<ulong?>(text), Is.EqualTo(value));
		Assert.That(Json.ConvertToType<ulong>(Json.Deserialize(text)), Is.EqualTo(value));

		// the tree holds the number itself, from text and from bytes, and writes its digits back.
		object untyped = Json.Deserialize(text);
		Assert.That(untyped, Is.TypeOf(value > long.MaxValue ? typeof(ulong) : typeof(long)));
		Assert.That(Convert.ToUInt64(untyped), Is.EqualTo(value));
		object fromBytes = Json.Deserialize(Encoding.UTF8.GetBytes(text));
		Assert.That(fromBytes, Is.TypeOf(untyped.GetType()).And.EqualTo(untyped));
		Assert.That(Json.Serialize(untyped, new StringBuilder()), Is.EqualTo(text));
		using (var tape = JsonTape.Parse(text))
		{
			Assert.That(tape.ToObject(JsonTape.Root), Is.TypeOf(untyped.GetType()).And.EqualTo(untyped));
			Assert.That(tape.TryGetNumber(JsonTape.Root, out bool isWhole, out long whole, out double real), Is.True);
			Assert.That(isWhole, Is.EqualTo(value <= long.MaxValue));
			Assert.That(isWhole ? (double)whole : real, Is.EqualTo((double)value));
		}

		// as a field, in a list, in a dictionary, and into the fields that take any number.
		string json = "{\"id\":" + text + ",\"maybe\":" + text + ",\"list\":[" + text + "],\"map\":{\"a\":" + text + "},\"anything\":" + text
		              + ",\"asDouble\":" + text + ",\"asText\":" + text + ",\"asDecimal\":" + text + "}";
		var populated = new BigNumbers();
		Json.Populate(json, populated);
		var populatedFromTree = new BigNumbers();
		Json.Populate((IDictionary<string, object>)Json.Deserialize(json), populatedFromTree);
		foreach (var read in new[] { Json.Deserialize<BigNumbers>(json), Json.ConvertToType<BigNumbers>(Json.Deserialize(json)), populated, populatedFromTree })
		{
			Assert.That(read.id, Is.EqualTo(value));
			Assert.That(read.maybe, Is.EqualTo(value));
			Assert.That(read.list, Is.EqualTo(new[] { value }));
			Assert.That(read.map["a"], Is.EqualTo(value));
			Assert.That(Convert.ToUInt64(read.anything), Is.EqualTo(value));
			Assert.That(read.asDouble, Is.EqualTo((double)value));
			Assert.That(read.asText, Is.EqualTo(text));
			Assert.That(read.asDecimal, Is.EqualTo((decimal)value));
		}

		// and through a stream, from the tape and from the tree.
		foreach (var read in new[]
		         {
			         Beamable.Serialization.JsonSerializable.FromJson<BigNumbersStream>(json),
			         Beamable.Serialization.JsonSerializable.FromJsonViaTree<BigNumbersStream>(json)
		         })
		{
			Assert.That(read.id, Is.EqualTo(value));
			Assert.That(read.maybe, Is.EqualTo(value));
			Assert.That(Convert.ToUInt64(read.anything), Is.EqualTo(value));
			Assert.That(Beamable.Serialization.JsonSerializable.ToJson(read), Does.Contain("\"id\":" + text));
		}
	}

	[Test]
	public void An_enum_of_ulongs_keeps_a_value_above_the_largest_long()
	{
		Assert.That(Json.Deserialize<Huge>("9223372036854775809"), Is.EqualTo(Huge.AboveLong));
		Assert.That(Json.ConvertToType<Huge>(Json.Deserialize("9223372036854775809")), Is.EqualTo(Huge.AboveLong));
		Assert.That(Json.Deserialize<Huge>("18446744073709551615"), Is.EqualTo(Huge.Top));
		Assert.That(Json.ConvertToType<Huge>(Json.Deserialize("18446744073709551615")), Is.EqualTo(Huge.Top));
		Assert.That(Json.Deserialize<BigNumbers>("{\"huge\":18446744073709551615}").huge, Is.EqualTo(Huge.Top));
		Assert.That(Json.ConvertToType<BigNumbers>(Json.Deserialize("{\"huge\":18446744073709551615}")).huge, Is.EqualTo(Huge.Top));
	}

	[Test]
	public void A_number_that_no_whole_number_type_holds_is_still_a_double()
	{
		// one above the largest ulong, one below the smallest long, and digits with an exponent.
		Assert.That(Json.Deserialize("18446744073709551616"), Is.TypeOf<double>().And.EqualTo(18446744073709551616d));
		Assert.That(Json.Deserialize("-9223372036854775809"), Is.TypeOf<double>().And.EqualTo(-9223372036854775809d));
		Assert.That(Json.Deserialize("1e19"), Is.TypeOf<double>().And.EqualTo(1e19));
		Assert.That(Json.Deserialize("9223372036854775809.0"), Is.TypeOf<double>());

		// and it is refused by a type it does not fit, as before, not changed to fit.
		Assert.Throws<OverflowException>(() => Json.Deserialize<ulong>("18446744073709551616"));
		Assert.Throws<OverflowException>(() => Json.ConvertToType<ulong>(Json.Deserialize("18446744073709551616")));
		Assert.Throws<OverflowException>(() => Json.Deserialize<long>("9223372036854775809"));
		Assert.Throws<OverflowException>(() => Json.ConvertToType<long>(Json.Deserialize("9223372036854775809")));
		Assert.Throws<OverflowException>(() => Json.Deserialize<ulong>("-1"));
	}

	[TestCase("79228162514264337593543950335")]
	[TestCase("-79228162514264337593543950335")]
	[TestCase("0.1234567890123456789012345678")]
	[TestCase("1234567890123456789.123456789")]
	[TestCase("12345678901234567890")]
	public void A_decimal_is_read_from_its_text_with_every_digit(string text)
	{
		decimal expected = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

		Assert.That(Json.Deserialize<decimal>(text), Is.EqualTo(expected));
		Assert.That(Json.Deserialize<decimal?>(text), Is.EqualTo(expected));
		Assert.That(Json.Deserialize<BigNumbers>("{\"asDecimal\":" + text + "}").asDecimal, Is.EqualTo(expected));
		Assert.That(Json.Deserialize<List<decimal>>("[" + text + "]")[0], Is.EqualTo(expected));

		// and written with every digit, so what is written is read back.
		Assert.That(Json.Serialize(expected, new StringBuilder()), Is.EqualTo(text));
		Assert.That(Json.Deserialize<decimal>(Json.Serialize(expected, new StringBuilder())), Is.EqualTo(expected));
	}

	[TestCase("0")]
	[TestCase("-0")]
	[TestCase("-0.0")]
	[TestCase("0.000")]
	[TestCase("1")]
	[TestCase("-1")]
	[TestCase("1.0")]
	[TestCase("1.50")]
	[TestCase("0.1")]
	[TestCase("-0.001")]
	[TestCase("123456.789")]
	[TestCase("1e2")]
	[TestCase("1.5E-3")]
	[TestCase("100")]
	[TestCase("123456789012345")]
	public void A_short_decimal_is_what_it_was_when_it_was_read_through_a_double(string text)
	{
		// the value and how it is written: the zeros at the end of the text are not kept.
		decimal before = Convert.ToDecimal(double.Parse(text, System.Globalization.CultureInfo.InvariantCulture));
		decimal read = Json.Deserialize<decimal>(text);

		Assert.That(read, Is.EqualTo(before));
		Assert.That(read.ToString(System.Globalization.CultureInfo.InvariantCulture), Is.EqualTo(before.ToString(System.Globalization.CultureInfo.InvariantCulture)));
		Assert.That(Json.ConvertToType<decimal>(Json.Deserialize(text)), Is.EqualTo(before));

		// a decimal that a double holds is written as it always was.
		Assert.That(Json.Serialize(read, new StringBuilder()),
			Is.EqualTo(Convert.ToDouble(read).ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
	}

	[Test]
	public void Every_decimal_that_is_written_is_read_back()
	{
		var random = new Random(7);
		var bits = new int[3];
		for (int i = 0; i < 20000; i++)
		{
			// from a few digits to all 28, with every scale.
			int digits = random.Next(1, 4);
			for (int part = 0; part < 3; part++)
			{
				bits[part] = part < digits ? random.Next(int.MinValue, int.MaxValue) : 0;
			}

			if (i % 3 == 0)
			{
				bits[0] = random.Next(0, 100000);
				bits[1] = 0;
				bits[2] = 0;
			}

			var value = new decimal(bits[0], bits[1], bits[2], random.Next(2) == 0, (byte)random.Next(0, 29));
			string written = Json.Serialize(value, new StringBuilder());

			Assert.That(Json.Deserialize<decimal>(written), Is.EqualTo(value), written);
			Assert.That(Json.Deserialize<BigNumbers>("{\"asDecimal\":" + written + "}").asDecimal, Is.EqualTo(value), written);
		}

		Assert.That(Json.Deserialize<decimal>(Json.Serialize(decimal.MaxValue, new StringBuilder())), Is.EqualTo(decimal.MaxValue));
		Assert.That(Json.Deserialize<decimal>(Json.Serialize(decimal.MinValue, new StringBuilder())), Is.EqualTo(decimal.MinValue));
	}

	[Test]
	public void A_decimal_that_is_too_large_or_not_a_number_is_refused_as_before()
	{
		Assert.Throws<OverflowException>(() => Json.Deserialize<decimal>("1e30"));
		Assert.Throws<OverflowException>(() => Json.ConvertToType<decimal>(Json.Deserialize("1e30")));
		Assert.That(Json.Deserialize<decimal>("true"), Is.EqualTo(1m));
		Assert.That(Json.Deserialize<decimal>("1e-30"), Is.EqualTo(0m));
	}

	/// <summary>
	/// Reads the member "v" with the overload that <see cref="which"/> names, and keeps what came of it.
	/// </summary>
	public sealed class OneNumber : Beamable.Serialization.JsonSerializable.ISerializable
	{
		[ThreadStatic] public static string which;
		public object read;

		public void Serialize(Beamable.Serialization.JsonSerializable.IStreamSerializer s)
		{
			switch (which)
			{
				case "int": { int v = -1; s.Serialize("v", ref v); read = v; break; }
				case "int?": { int? v = -1; s.Serialize("v", ref v); read = v; break; }
				case "long": { long v = -1; s.Serialize("v", ref v); read = v; break; }
				case "long?": { long? v = -1; s.Serialize("v", ref v); read = v; break; }
				case "ulong": { ulong v = 1; s.Serialize("v", ref v); read = v; break; }
				case "ulong?": { ulong? v = 1; s.Serialize("v", ref v); read = v; break; }
				case "float": { float v = -1; s.Serialize("v", ref v); read = v; break; }
				case "float?": { float? v = -1; s.Serialize("v", ref v); read = v; break; }
				case "double": { double v = -1; s.Serialize("v", ref v); read = v; break; }
				case "double?": { double? v = -1; s.Serialize("v", ref v); read = v; break; }
				case "string": { string v = "unset"; s.Serialize("v", ref v); read = v; break; }
				case "bool": { bool v = false; s.Serialize("v", ref v); read = v; break; }
				case "value": { read = s.GetValue("v"); break; }
				default: throw new InvalidOperationException(which);
			}
		}
	}

	private static string Outcome(Func<object> read)
	{
		try
		{
			object value = read();
			return value == null ? "null" : value.GetType().Name + " " + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
		}
		catch (Exception e)
		{
			return "throws " + e.GetType().Name;
		}
	}

	private static readonly string[] NumbersAroundTheLimits =
	{
		"9223372036854775806", "9223372036854775807", "9223372036854775808", "9223372036854775809", "12345678901234567890",
		"18446744073709551614", "18446744073709551615", "18446744073709551616", "99999999999999999999", "184467440737095516150",
		"-9223372036854775808", "-9223372036854775809", "09223372036854775808", "9223372036854775808.0", "9223372036854775808e0",
		"1e19", "1.8446744073709551615e19", "0", "-0", "4294967296", "2147483648",
	};

	[Test]
	public void A_stream_reads_a_number_around_the_limits_the_same_from_the_tape_and_from_the_tree()
	{
		var kinds = new[] { "int", "int?", "long", "long?", "ulong", "ulong?", "float", "float?", "double", "double?", "string", "bool", "value" };
		foreach (string kind in kinds)
		{
			foreach (string number in NumbersAroundTheLimits)
			{
				if (number.StartsWith("0") && number.Length > 1)
				{
					// not JSON; the byte and string parsers are held to each other on it elsewhere.
					continue;
				}

				OneNumber.which = kind;
				string json = "{\"v\":" + number + "}";
				string fromTape = Outcome(() => Beamable.Serialization.JsonSerializable.FromJson<OneNumber>(json).read);
				string fromTree = Outcome(() => Beamable.Serialization.JsonSerializable.FromJsonViaTree<OneNumber>(json).read);
				Assert.That(fromTape, Is.EqualTo(fromTree), kind + " from " + number);

				// and inside a list, where the stream reads the tape another way.
				string nested = "{\"list\":[{\"v\":" + number + "}]}";
				Assert.That(
					Outcome(() => Json.Deserialize<Dictionary<string, List<Dictionary<string, object>>>>(nested)["list"][0]["v"]),
					Is.EqualTo(Outcome(() => Json.ConvertToType<Dictionary<string, List<Dictionary<string, object>>>>(Json.Deserialize(nested))["list"][0]["v"])),
					"object in a list from " + number);
			}
		}
	}

	private static string BothWays<T>(string number, out string fromTree)
	{
		fromTree = Outcome(() => Json.ConvertToType<T>(Json.Deserialize(number)));
		return Outcome(() => Json.Deserialize<T>(number));
	}

	[Test]
	public void A_number_around_the_limits_is_read_the_same_from_the_text_and_from_the_tree_into_every_type()
	{
		foreach (string number in NumbersAroundTheLimits)
		{
			if (number.StartsWith("0") && number.Length > 1)
			{
				continue;
			}

			string tree;
			Assert.That(BothWays<sbyte>(number, out tree), Is.EqualTo(tree), "sbyte " + number);
			Assert.That(BothWays<byte>(number, out tree), Is.EqualTo(tree), "byte " + number);
			Assert.That(BothWays<short>(number, out tree), Is.EqualTo(tree), "short " + number);
			Assert.That(BothWays<ushort>(number, out tree), Is.EqualTo(tree), "ushort " + number);
			Assert.That(BothWays<int>(number, out tree), Is.EqualTo(tree), "int " + number);
			Assert.That(BothWays<uint>(number, out tree), Is.EqualTo(tree), "uint " + number);
			Assert.That(BothWays<long>(number, out tree), Is.EqualTo(tree), "long " + number);
			Assert.That(BothWays<ulong>(number, out tree), Is.EqualTo(tree), "ulong " + number);
			Assert.That(BothWays<float>(number, out tree), Is.EqualTo(tree), "float " + number);
			Assert.That(BothWays<double>(number, out tree), Is.EqualTo(tree), "double " + number);
			Assert.That(BothWays<int?>(number, out tree), Is.EqualTo(tree), "int? " + number);
			Assert.That(BothWays<long?>(number, out tree), Is.EqualTo(tree), "long? " + number);
			Assert.That(BothWays<ulong?>(number, out tree), Is.EqualTo(tree), "ulong? " + number);
			Assert.That(BothWays<double?>(number, out tree), Is.EqualTo(tree), "double? " + number);
			Assert.That(BothWays<string>(number, out tree), Is.EqualTo(tree), "string " + number);
			Assert.That(BothWays<object>(number, out tree), Is.EqualTo(tree), "object " + number);
			Assert.That(BothWays<bool>(number, out tree), Is.EqualTo(tree), "bool " + number);
			Assert.That(BothWays<char>(number, out tree), Is.EqualTo(tree), "char " + number);
			Assert.That(BothWays<Huge>(number, out tree), Is.EqualTo(tree), "an enum of ulongs " + number);
			Assert.That(BothWays<DayOfWeek>(number, out tree), Is.EqualTo(tree), "an enum of ints " + number);
			Assert.That(BothWays<List<ulong>>("[" + number + "]", out tree), Is.EqualTo(tree), "a list " + number);
			Assert.That(BothWays<Dictionary<string, long>>("{\"a\":" + number + "}", out tree), Is.EqualTo(tree), "a dictionary " + number);

			// what the tree holds is what the bytes give, and it is written back as it was read.
			object fromText = Json.Deserialize(number);
			object fromBytes = Json.Deserialize(Encoding.UTF8.GetBytes(number));
			Assert.That(fromBytes, Is.TypeOf(fromText.GetType()).And.EqualTo(fromText), number);
			Assert.That(Json.Deserialize(Json.Serialize(fromText, new StringBuilder())), Is.TypeOf(fromText.GetType()).And.EqualTo(fromText), number);
		}

		// which type the tree holds, at each limit.
		Assert.That(Json.Deserialize("9223372036854775807"), Is.TypeOf<long>());
		Assert.That(Json.Deserialize("9223372036854775808"), Is.TypeOf<ulong>());
		Assert.That(Json.Deserialize("18446744073709551615"), Is.TypeOf<ulong>());
		Assert.That(Json.Deserialize("18446744073709551616"), Is.TypeOf<double>());
		Assert.That(Json.Deserialize("-9223372036854775808"), Is.TypeOf<long>());
		Assert.That(Json.Deserialize("-9223372036854775809"), Is.TypeOf<double>());
		Assert.That(Json.Deserialize("9223372036854775808.0"), Is.TypeOf<double>());
		Assert.That(Json.Deserialize("9223372036854775808e0"), Is.TypeOf<double>());
	}
}
