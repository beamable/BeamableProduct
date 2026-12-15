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
}
