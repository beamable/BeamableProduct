using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using Beamable.Serialization.SmallerJSON.TypeModel;
using Beamable.SmallerJSON.Tests.Streams;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace Beamable.SmallerJSON.Tests.Features;

/// <summary>
/// Documents that were read as something else than they say, and values that were written as
/// something that is not JSON.
/// </summary>
public class ParserAndWriterFixTests
{
	[Test]
	public void The_byte_parser_reads_an_escaped_surrogate_pair_as_one_character()
	{
		const string json = "[\"\\ud83d\\ude00\",\"a\\ud83d\\ude00b\\u00e9\\ud83c\\udf89\",\"\\ud83d\"]";

		var fromString = (List<object>)Json.Deserialize(json);
		var fromBytes = (List<object>)Json.Deserialize(Encoding.UTF8.GetBytes(json));

		Assert.That(fromString[0], Is.EqualTo("\ud83d\ude00"));
		Assert.That(fromBytes[0], Is.EqualTo("\ud83d\ude00"));
		Assert.That(fromBytes[1], Is.EqualTo("a\ud83d\ude00b\u00e9\ud83c\udf89"));
		Assert.That(fromBytes[1], Is.EqualTo(fromString[1]));

		// half a pair is not a character. It does not take what comes after it along.
		Assert.That(((string)fromBytes[2]).Length, Is.GreaterThan(0));
	}

	[Test]
	public void What_is_written_for_a_character_outside_the_first_plane_is_read_back_from_bytes()
	{
		var written = new ArrayDict { { "emoji", "smile \ud83d\ude00 party \ud83c\udf89" } };
		string json = Json.Serialize(written, new StringBuilder());

		var read = (ArrayDict)Json.Deserialize(Encoding.UTF8.GetBytes(json));

		Assert.That(read["emoji"], Is.EqualTo(written["emoji"]));
	}

	[Test]
	public void The_smallest_long_is_read_as_a_long()
	{
		const string json = "[-9223372036854775808,-9223372036854775807,9223372036854775807]";
		var expected = new object[] { long.MinValue, long.MinValue + 1, long.MaxValue };

		Assert.That((List<object>)Json.Deserialize(json), Is.EqualTo(expected));
		Assert.That((List<object>)Json.Deserialize(Encoding.UTF8.GetBytes(json)), Is.EqualTo(expected));
		Assert.That(Json.Deserialize<long[]>(json), Is.EqualTo(new[] { long.MinValue, long.MinValue + 1, long.MaxValue }));
		Assert.That(Json.Serialize(Json.Deserialize(json), new StringBuilder()), Is.EqualTo(json));

		using var tape = JsonTape.Parse(json);
		Assert.That(tape.ToObject(tape.FirstChild(JsonTape.Root)), Is.EqualTo(long.MinValue));
	}

	[Test]
	public void A_byte_order_mark_is_not_part_of_the_document()
	{
		const string json = "\uFEFF{\"a\":[1,2]}";

		var fromString = (ArrayDict)Json.Deserialize(json);
		Assert.That(fromString["a"], Is.EqualTo(new List<object> { 1L, 2L }));

		byte[] bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes("{\"a\":[1,2]}")).ToArray();
		var fromBytes = (ArrayDict)Json.Deserialize(bytes);
		Assert.That(fromBytes["a"], Is.EqualTo(new List<object> { 1L, 2L }));

		Assert.That(JsonSerializable.FromJson<Child>("\uFEFF{\"name\":\"n\",\"count\":3}").count, Is.EqualTo(3));
		Assert.That(Json.Deserialize<Dictionary<string, int>>("\uFEFF{\"a\":1}")["a"], Is.EqualTo(1));

		// a mark anywhere else is not skipped.
		Assert.That(Json.Deserialize("{\"a\":\uFEFF1}"), Is.Not.EqualTo(Json.Deserialize("{\"a\":1}")));
	}

	[Test]
	public void Parsing_bytes_uses_the_array_to_work_in()
	{
		// this is how it always was, and it is why no copy is made. The caller is told.
		byte[] bytes = Encoding.UTF8.GetBytes("{\"a\":\"line\\nbreak\"}");
		byte[] before = (byte[])bytes.Clone();

		var read = (ArrayDict)Json.Deserialize(bytes);

		Assert.That(read["a"], Is.EqualTo("line\nbreak"));
		Assert.That(bytes, Is.Not.EqualTo(before));
	}

	[Test]
	public void An_object_with_many_keys_is_checked_for_a_repeated_key_in_time()
	{
		const int keys = 60000;
		var dictionary = new ArrayDict();
		for (int i = 0; i < keys; i++)
		{
			dictionary.AddUnchecked("key" + i, (long)i);
		}

		// comparing every key with every other one takes minutes for this many.
		var watch = Stopwatch.StartNew();
		string json = Json.Serialize(dictionary, new StringBuilder());
		watch.Stop();

		Assert.That(watch.ElapsedMilliseconds, Is.LessThan(5000));
		Assert.That(json, Does.StartWith("{\"key0\":0,\"key1\":1,"));
		Assert.That(json, Does.EndWith(",\"key" + (keys - 1) + "\":" + (keys - 1) + "}"));
	}

	[TestCase(3)]
	[TestCase(16)]
	[TestCase(17)]
	[TestCase(500)]
	public void A_repeated_key_is_found_in_an_object_of_any_size(int size)
	{
		var dictionary = new ArrayDict();
		for (int i = 0; i < size; i++)
		{
			dictionary.AddUnchecked("key" + i, (long)i);
		}

		Assert.That(dictionary.HasRepeatedKeys(), Is.False);

		dictionary.AddUnchecked("key1", "again");
		Assert.That(dictionary.HasRepeatedKeys(), Is.True);

		// the first of the two is the one that is found and written, as before.
		Assert.That(dictionary["key1"], Is.EqualTo(1L));
		string json = Json.Serialize(dictionary, new StringBuilder());
		Assert.That(json, Does.Contain("\"key1\":1"));
		Assert.That(json, Does.Not.Contain("again"));

		// taking one of them away leaves keys that are all different again.
		Assert.That(dictionary.Remove("key1"), Is.True);
		Assert.That(dictionary.HasRepeatedKeys(), Is.False);
		Assert.That(dictionary.Remove("key2"), Is.True);
		Assert.That(dictionary.HasRepeatedKeys(), Is.False);
	}

	[Test]
	public void A_tree_from_a_tape_knows_whether_a_name_is_there_twice()
	{
		using var tape = JsonTape.Parse("{\"plain\":{\"a\":1,\"b\":2},\"twice\":{\"a\":1,\"a\":2}}");
		var tree = (ArrayDict)tape.ToObject(JsonTape.Root);

		Assert.That(((ArrayDict)tree["plain"]).HasRepeatedKeys(), Is.False);
		Assert.That(((ArrayDict)tree["twice"]).HasRepeatedKeys(), Is.True);

		// a name that is there twice is written twice, with the value of the first, as before.
		Assert.That(Json.Serialize(tree, new StringBuilder()), Is.EqualTo("{\"plain\":{\"a\":1,\"b\":2},\"twice\":{\"a\":1,\"a\":1}}"));
	}

	private sealed class Named
	{
		public int plain = 1;
	}

	[Test]
	public void A_field_name_with_a_quote_does_not_break_the_document()
	{
		var field = typeof(Named).GetField(nameof(Named.plain));

		Assert.That(new SerializedFieldModel(new SerializedFieldDescription(field)).JsonNamePrefix, Is.EqualTo("\"plain\":"));
		Assert.That(new SerializedFieldModel(new SerializedFieldDescription(field, "we\"ird\\name")).JsonNamePrefix,
			Is.EqualTo("\"we\\\"ird\\\\name\":"));

		// a name outside ASCII is written as it is, as before.
		Assert.That(new SerializedFieldModel(new SerializedFieldDescription(field, "\u017c\u00f3\u0142w")).JsonNamePrefix,
			Is.EqualTo("\"\u017c\u00f3\u0142w\":"));
	}

	private sealed class Loose : JsonSerializable.ISerializable
	{
		public Dictionary<string, object> values = new Dictionary<string, object>();
		public List<int?> numbers = new List<int?>();
		public List<decimal> money = new List<decimal>();
		public IDictionary<string, object> tree;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.SerializeDictionary("values", ref values);
			s.SerializeList("numbers", ref numbers);
			s.SerializeList("money", ref money);
			s.Serialize("tree", ref tree);
		}
	}

	[Test]
	[SetCulture("pl-PL")]
	public void ToJson_writes_json_for_every_value_it_is_given()
	{
		var guid = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");
		var loose = new Loose
		{
			values =
			{
				{ "decimal", 1.5m },
				{ "guid", guid },
				{ "char", 'c' },
				{ "quote", '"' },
				{ "span", TimeSpan.FromSeconds(90) },
				{ "sbyte", (sbyte)-5 },
				{ "null", null }
			},
			numbers = { null, 1, null },
			money = { 2.25m },
			tree = (ArrayDict)Json.Deserialize("{\"a\":{\"b\":[1,null]}}")
		};

		string json = JsonSerializable.ToJson(loose);
		var read = (ArrayDict)Json.Deserialize(json);

		Assert.That(read, Is.Not.Null, json);
		var values = (ArrayDict)read["values"];
		Assert.That(values["decimal"], Is.EqualTo(1.5));
		Assert.That(values["guid"], Is.EqualTo(guid.ToString()));
		Assert.That(values["char"], Is.EqualTo("c"));
		Assert.That(values["quote"], Is.EqualTo("\""));
		Assert.That(values["span"], Is.EqualTo("00:01:30"));
		Assert.That(values["sbyte"], Is.EqualTo(-5L));
		Assert.That(values["null"], Is.Null);
		Assert.That(read["numbers"], Is.EqualTo(new List<object> { null, 1L, null }));
		Assert.That(read["money"], Is.EqualTo(new List<object> { 2.25 }));
		Assert.That(Json.Serialize(read["tree"], new StringBuilder()), Is.EqualTo("{\"a\":{\"b\":[1,null]}}"));

		// and what a load stream reads can be written again.
		var again = JsonSerializable.FromJson<Loose>(json);
		Assert.That(again.numbers, Is.EqualTo(new int?[] { null, 1, null }));
		Assert.That(JsonSerializable.ToJson(again), Does.Contain("\"tree\":{\"a\":{\"b\":[1,null]}}"));
	}
}
