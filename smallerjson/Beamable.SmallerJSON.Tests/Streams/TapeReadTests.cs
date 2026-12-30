using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Beamable.SmallerJSON.Tests.Streams;

/// <summary>
/// <see cref="JsonTape"/> reads a document the way the parser does, and
/// <see cref="JsonSerializable.FromJson{T}(string,bool)"/> gives the same object whether it reads
/// from a tape or from the tree. Both are checked on whole, cut off and broken documents.
/// </summary>
public class TapeReadTests
{
	private sealed class DictionaryReader : JsonSerializable.ISerializable
	{
		public IDictionary<string, object> dictionary;
		public int count;
		public DictionaryReader child;

		public void Serialize(JsonSerializable.IStreamSerializer stream)
		{
			var load = (JsonSerializable.LoadStream)stream;
			dictionary = load.curDict;
			if (stream.HasKey("child"))
			{
				stream.Serialize("child", ref child);
				dictionary["count"] = 42L;
			}
			stream.Serialize("count", ref count);
		}
	}

	[Test]
	public void CurDict_is_mutable_and_can_outlive_the_tape()
	{
		var result = JsonSerializable.FromJson<DictionaryReader>("{\"child\":{\"count\":12},\"count\":10}");
		JsonSerializable.FromJson<DictionaryReader>("{\"count\":3}");

		Assert.That(result.count, Is.EqualTo(42));
		Assert.That(result.dictionary, Is.TypeOf<ArrayDict>());
		Assert.That(result.child.count, Is.EqualTo(12));
		Assert.That(result.child.dictionary["count"], Is.EqualTo(12L));

		// the object has one dictionary, whoever asks for it: the stream that read the child
		// from it, and the dictionary of the document that was changed before the child's was read.
		Assert.That(result.dictionary["child"], Is.SameAs(result.child.dictionary));
	}

	[Test]
	public void Wide_objects_keep_the_first_duplicate_even_when_looking_up_in_a_different_order()
	{
		var json = new StringBuilder("{\"early\":1");
		for (int i = 0; i < 128; i++) json.Append(",\"field").Append(i).Append("\":0");
		json.Append(",\"early\":2,\"late\":3}");

		using var tape = JsonTape.Parse(json.ToString());
		int hint = 0;
		Assert.That(tape.ToObject(tape.FindMember(JsonTape.Root, "field110", ref hint)), Is.EqualTo(0L));
		Assert.That(tape.ToObject(tape.FindMember(JsonTape.Root, "early", ref hint)), Is.EqualTo(1L));
		Assert.That(tape.ToObject(tape.FindMember(JsonTape.Root, "late", ref hint)), Is.EqualTo(3L));
	}

	private sealed class ChildMap : Dictionary<string, Child>
	{
		public ChildMap() { Add("default", new Child("default", 1)); }
	}

	private sealed class GeneratedDictionaryReader : JsonSerializable.ISerializable
	{
		public ChildMap properties;

		public void Serialize(JsonSerializable.IStreamSerializer stream)
		{
			stream.SerializeDictionary<ChildMap, Child>("properties", ref properties);
		}
	}

	[Test]
	public void Typed_dictionary_replaces_constructor_entries_and_preserves_duplicate_and_partial_behavior()
	{
		const string json = "{\"properties\":{\"duplicate\":{\"name\":\"first\",\"count\":42},"
		                  + "\"partial\":{\"partial\":true},\"duplicate\":{\"count\":21}}}";
		AssertSame(json, (input, tape) => tape
			? JsonSerializable.FromJson<GeneratedDictionaryReader>(input)
			: JsonSerializable.FromJsonViaTree<GeneratedDictionaryReader>(input));

		var result = JsonSerializable.FromJson<GeneratedDictionaryReader>(json);
		Assert.That(result.properties.Keys, Is.EquivalentTo(new[] { "duplicate" }));
		Assert.That(result.properties["duplicate"].count, Is.EqualTo(42));
	}

	/// <summary>
	/// Makes every kind of call on the stream, and notes what each one returned.
	/// </summary>
	public class Everything : JsonSerializable.ISerializable
	{
		public int i;
		public int? ni;
		public long l;
		public long? nl;
		public ulong ul;
		public ulong? nul;
		public float f;
		public float? nf;
		public double d;
		public double? nd;
		public bool b;
		public bool? nb;
		public string s;
		public Guid guid;
		public DateTime date;
		public StringBuilder builder = new StringBuilder();
		public Vector2 vector;
		public Suit suit;
		public Child child;
		public Child kept = new Child("kept", 1);
		public Child inline = new Child("inline", 2);
		public List<Child> children;
		public List<Child> known;
		public Child[] childArray;
		public int[] ints;
		public double[] doubles;
		public string[] words;
		public List<string> wordList;
		public List<object> loose;
		public Suit[] suits;
		public List<Entry> entries = new List<Entry> { new Entry(1, "old", 1) };
		public Dictionary<string, int> scores;
		public Dictionary<string, Child> byName;
		public IDictionary<string, object> raw;
		public JsonString nestedJson;
		public Everything nested;
		public bool hasI;
		public string valueOfS;

		[NonSerialized]
		public readonly StringBuilder returned = new StringBuilder();

		public void Serialize(JsonSerializable.IStreamSerializer st)
		{
			Note(st.Serialize("i", ref i));
			Note(st.Serialize("ni", ref ni));
			Note(st.Serialize("l", ref l));
			Note(st.Serialize("nl", ref nl));
			Note(st.Serialize("ul", ref ul));
			Note(st.Serialize("nul", ref nul));
			Note(st.Serialize("f", ref f));
			Note(st.Serialize("nf", ref nf));
			Note(st.Serialize("d", ref d));
			Note(st.Serialize("nd", ref nd));
			Note(st.Serialize("b", ref b));
			Note(st.Serialize("nb", ref nb));
			Note(st.Serialize("s", ref s));
			Note(st.Serialize("guid", ref guid));
			Note(st.Serialize("date", ref date));
			Note(st.Serialize("builder", ref builder));
			Note(st.Serialize("vector", ref vector));
			Note(st.SerializeEnum("suit", ref suit));
			Note(st.Serialize("child", ref child));
			Note(st.Serialize("kept", ref kept));
			Note(st.SerializeInline("inline", ref inline));
			Note(st.SerializeList("children", ref children));
			Note(st.SerializeKnownList("known", ref known));
			Note(st.SerializeArray("childArray", ref childArray));
			Note(st.SerializeArray("ints", ref ints));
			Note(st.SerializeArray("doubles", ref doubles));
			Note(st.SerializeArray("words", ref words));
			Note(st.SerializeList("wordList", ref wordList));
			Note(st.SerializeList("loose", ref loose));
			Note(st.SerializeArray("suits", ref suits));
			Note(st.SerializeList("entries", ref entries));
			Note(st.SerializeDictionary("scores", ref scores));
			Note(st.SerializeDictionary("byName", ref byName));
			Note(st.Serialize("raw", ref raw));
			Note(st.SerializeNestedJson("nestedJson", ref nestedJson));
			Note(st.Serialize("nested", ref nested));
			if (st.isLoading)
			{
				hasI = st.HasKey("i");
				if (st.HasKey("s"))
				{
					valueOfS = Describe(st.GetValue("s"));
				}
			}
		}

		private void Note(bool result)
		{
			returned.Append(result ? '1' : '0');
		}
	}

	private static string Describe(object value)
	{
		var sb = new StringBuilder();
		Describe(value, sb, 0);
		return sb.ToString();
	}

	private static void Describe(object value, StringBuilder sb, int depth)
	{
		if (depth > 8)
		{
			sb.Append("...");
			return;
		}

		switch (value)
		{
			case null:
				sb.Append("null");
				break;
			case string text:
				sb.Append('"').Append(text).Append('"');
				break;
			case StringBuilder builder:
				sb.Append("sb\"").Append(builder).Append('"');
				break;
			case JsonString json:
				sb.Append("json ").Append(json.Json);
				break;
			case IFormattable formattable:
				sb.Append(value.GetType().Name).Append(' ').Append(formattable.ToString(value is double || value is float ? "R" : null, CultureInfo.InvariantCulture));
				break;
			case bool flag:
				sb.Append(flag ? "true" : "false");
				break;
			case IDictionary<string, object> dictionary:
				sb.Append('{');
				foreach (var pair in dictionary)
				{
					sb.Append(pair.Key).Append(':');
					Describe(pair.Value, sb, depth + 1);
					sb.Append(',');
				}

				sb.Append('}');
				break;
			case IDictionary dictionary:
				sb.Append('{');
				foreach (DictionaryEntry pair in dictionary)
				{
					sb.Append(pair.Key).Append(':');
					Describe(pair.Value, sb, depth + 1);
					sb.Append(',');
				}

				sb.Append('}');
				break;
			case IEnumerable list:
				sb.Append(value.GetType().IsArray ? "array[" : "[");
				foreach (object element in list)
				{
					Describe(element, sb, depth + 1);
					sb.Append(',');
				}

				sb.Append(']');
				break;
			default:
				sb.Append(value.GetType().Name).Append('(');
				foreach (var field in value.GetType().GetFields())
				{
					if (field.IsStatic)
					{
						continue;
					}

					sb.Append(field.Name).Append('=');
					Describe(field.GetValue(value), sb, depth + 1);
					sb.Append(' ');
				}

				sb.Append(')');
				break;
		}
	}

	private const string Full =
		"{\"i\":7,\"ni\":8,\"l\":9000000001,\"nl\":-3,\"ul\":9223372036854775807,\"nul\":4,\"f\":1.5,\"nf\":2.25,\"d\":0.1,\"nd\":1e3," +
		"\"b\":true,\"nb\":false,\"s\":\"a \\\"quoted\\\" text\",\"guid\":\"0f8fad5b-d9cb-469f-a165-70867728950e\"," +
		"\"date\":\"2024-01-02T03:04:05.0000000Z\",\"builder\":\"built\",\"vector\":[1,2.5],\"suit\":\"Hearts\"," +
		"\"child\":{\"name\":\"c\",\"count\":1},\"kept\":{\"count\":5},\"inline\":{\"name\":\"in\"}," +
		"\"children\":[{\"name\":\"a\",\"count\":1},null,{\"count\":2,\"name\":\"b\"},{}],\"known\":[{\"name\":\"k\"}]," +
		"\"childArray\":[{\"name\":\"x\"}],\"ints\":[1,2,3],\"doubles\":[1,2.5,1e2],\"words\":[\"x\",\"\",\"y\\n\"],\"wordList\":[\"p\",\"q\"]," +
		"\"loose\":[1,\"two\",null,[3],{\"four\":4}],\"suits\":[1,\"Spades\"],\"entries\":[{\"id\":1,\"label\":\"new\"},{\"id\":2,\"label\":\"two\"}]," +
		"\"scores\":{\"a\":1,\"b\":2},\"byName\":{\"n\":{\"name\":\"d\",\"count\":4}},\"raw\":{\"free\":[1,\"two\",null]}," +
		"\"nestedJson\":{\"any\":[1,2]},\"nested\":{\"i\":1,\"child\":{\"name\":\"deep\"},\"nested\":{\"s\":\"deeper\"}}}";

	private static readonly string[] Documents =
	{
		Full,
		"{}",
		"[]",
		"null",
		"",
		"  ",
		"5",
		"\"text\"",
		"{\"unknown\":{\"a\":[1,2,{\"b\":3}]},\"i\":4,\"alsoUnknown\":[],\"l\":5}",
		"{\"i\":1,\"i\":2,\"s\":\"first\",\"s\":\"second\",\"child\":{\"name\":\"a\",\"name\":\"b\"}}",
		"{\"s\":\"x\",\"i\":3,\"l\":4,\"b\":true,\"d\":1.5}",
		"{\"d\":1.5,\"b\":true,\"l\":4,\"i\":3,\"s\":\"x\"}",
		"{ \"i\" : 1 ,\n\t\"child\" : { \"name\" : \"spaced\" } , \"ints\" : [ 1 , 2 ] }",
		"{\"children\":[{\"name\":\"a\"},,{\"name\":\"b\"}],,\"i\":3,}",
		"{\"children\":[{\"partial\":true,\"id\":1,\"name\":\"p\"},{\"name\":\"q\"}]}",
		"{\"children\":[{\"partial\":false,\"name\":\"p\"}],\"child\":{\"partial\":true,\"id\":2}}",
		"{\"children\":[{\"partial\":true}]}",
		"{\"s\\u0041\":1,\"i\":2,\"\\u0069\":3}",
		"{\"i\":\"12\",\"s\":5,\"b\":\"true\",\"d\":\"1.5\",\"f\":true,\"l\":2.5,\"ul\":3.5}",
		"{\"ints\":[1:2],\"i\":3}",
		"{\"i\":1e400,\"l\":99999999999999999999,\"d\":123456789012345678901234567890,\"f\":-0,\"ul\":-0.0}",
		"{\"i\":99999999999}",
		"{\"ul\":-1}",
		"{\"s\":\"unterminated",
		"{\"s\":\"ends in a backslash\\",
		"{\"s\":\"half an escape \\u12",
		"{\"\":1,\"i\":2}",
		"{\"entries\":[{\"id\":7,\"label\":\"seven\"}],\"byName\":{\"k\":{\"name\":\"a\"},\"k\":{\"count\":2}}}",
	};

	private static readonly string[] FieldNames =
	{
		"i", "ni", "l", "nl", "ul", "nul", "f", "nf", "d", "nd", "b", "nb", "s", "guid", "date", "builder", "vector", "suit",
		"child", "kept", "inline", "children", "known", "childArray", "ints", "doubles", "words", "wordList", "loose", "suits",
		"entries", "scores", "byName", "raw", "nestedJson", "nested"
	};

	private static readonly string[] Values =
	{
		"null", "true", "false", "5", "-2.5", "\"7\"", "\"x\"", "\"\"", "[]", "[1]", "[\"a\",null]", "[{}]", "[[1]]", "{}",
		"{\"name\":\"n\"}", "{\"a\":1}", "1e400", "99999999999999999999", "-9223372036854775808", "0.5e-3"
	};

	private static string Outcome(string json, bool fromTape, Func<string, bool, object> read)
	{
		using var log = new LogCapture();
		try
		{
			object result = read(json, fromTape);
			string text = Describe(result);
			if (result is Everything everything)
			{
				text += " returned=" + everything.returned;
			}

			return text + log.Suffix();
		}
		catch (Exception exception)
		{
			return "throws " + exception.GetType().Name + log.Suffix();
		}
	}

	// each one reads from the tape, or the old way by the tree.
	private static readonly Func<string, bool, object>[] Readers =
	{
		(json, tape) => tape ? JsonSerializable.FromJson<Everything>(json) : JsonSerializable.FromJsonViaTree<Everything>(json),
		(json, tape) => tape ? JsonSerializable.FromJsonArray<Child>(json) : JsonSerializable.FromJsonArrayViaTree<Child>(json),
		(json, tape) => tape ? JsonSerializable.FromJsonArray<int>(json) : JsonSerializable.FromJsonArrayViaTree<int>(json),
		(json, tape) => tape ? JsonSerializable.FromJsonArray<string>(json) : JsonSerializable.FromJsonArrayViaTree<string>(json),
	};

	private static void AssertSame(string json, Func<string, bool, object> read)
	{
		string expected = Outcome(json, false, read);
		string actual = Outcome(json, true, read);
		if (expected != actual)
		{
			Assert.Fail($"{json}\nfrom the tree: {expected}\nfrom the tape: {actual}");
		}
	}

	[Test]
	public void Whole_documents_read_the_same_from_the_tape()
	{
		foreach (string document in Documents)
		{
			foreach (var read in Readers)
			{
				AssertSame(document, read);
				AssertSame("[" + document + "," + document + "]", read);
			}
		}

		AssertSame(null, Readers[0]);
		AssertSame(null, Readers[1]);

		// and the reading did happen: this is not two failures that look alike.
		var everything = JsonSerializable.FromJson<Everything>(Full);
		Assert.That(everything.returned.ToString(), Does.Not.Contain("0"));
		Assert.That(everything.l, Is.EqualTo(9000000001));
		Assert.That(everything.ul, Is.EqualTo((ulong)long.MaxValue));
		Assert.That(everything.s, Is.EqualTo("a \"quoted\" text"));
		Assert.That(everything.children.Count, Is.EqualTo(4));
		Assert.That(everything.children[2].name, Is.EqualTo("b"));
		Assert.That(everything.kept.name, Is.EqualTo("kept"));
		Assert.That(everything.kept.count, Is.EqualTo(5));
		Assert.That(everything.words[2], Is.EqualTo("y\n"));
		Assert.That(everything.byName["n"].count, Is.EqualTo(4));
		Assert.That(everything.nested.nested.s, Is.EqualTo("deeper"));
		Assert.That(everything.raw["free"], Is.InstanceOf<List<object>>());
	}

	[Test]
	public void Every_field_reads_every_kind_of_value_the_same_from_the_tape()
	{
		foreach (string name in FieldNames)
		{
			foreach (string value in Values)
			{
				AssertSame("{\"" + name + "\":" + value + "}", Readers[0]);
			}
		}
	}

	[Test]
	public void Documents_that_are_cut_off_read_the_same_from_the_tape()
	{
		foreach (string document in Documents)
		{
			for (int length = 0; length < document.Length; length++)
			{
				string cut = document.Substring(0, length);
				AssertSame(cut, Readers[0]);
				AssertSame("[" + cut, Readers[1]);
			}
		}
	}

	[Test]
	public void Documents_with_a_wrong_character_read_the_same_from_the_tape()
	{
		char[] wrong = { ',', ':', '}', ']', '"', 'x', '\\', '-', '{', '[' };
		foreach (string document in Documents)
		{
			for (int place = 0; place < document.Length; place++)
			{
				foreach (char c in wrong)
				{
					if (document[place] == c)
					{
						continue;
					}

					string broken = document.Substring(0, place) + c + document.Substring(place + 1);
					AssertSame(broken, Readers[0]);
				}
			}
		}
	}

	/// <summary>
	/// Every node of the tape against the value the tree has in the same place.
	/// </summary>
	private static void AssertNode(JsonTape tape, int node, object expected, string json)
	{
		Assert.That(Describe(tape.ToObject(node)), Is.EqualTo(Describe(expected)), json);
		switch (expected)
		{
			case null:
				Assert.That(tape.KindOf(node), Is.EqualTo(JsonTapeKind.Null), json);
				break;
			case bool flag:
				Assert.That(tape.KindOf(node), Is.EqualTo(flag ? JsonTapeKind.True : JsonTapeKind.False), json);
				break;
			case string text:
				Assert.That(tape.KindOf(node), Is.EqualTo(JsonTapeKind.String), json);
				Assert.That(tape.GetString(node), Is.EqualTo(text), json);
				break;
			case long whole:
				Assert.That(tape.TryGetNumber(node, out bool isWhole, out long asLong, out _), Is.True, json);
				Assert.That(isWhole, Is.True, json);
				Assert.That(asLong, Is.EqualTo(whole), json);
				break;
			case double real:
				Assert.That(tape.TryGetNumber(node, out bool isWholeToo, out _, out double asDouble), Is.True, json);
				Assert.That(isWholeToo, Is.False, json);
				Assert.That(BitConverter.DoubleToInt64Bits(asDouble), Is.EqualTo(BitConverter.DoubleToInt64Bits(real)), json);
				break;
			case ulong large:
				// a whole number too large for a long: the tape gives it as it is, and its
				// nearest double where a double is asked for.
				Assert.That(tape.ToObject(node), Is.TypeOf<ulong>().And.EqualTo(large), json);
				Assert.That(tape.TryGetNumber(node, out bool isWholeHere, out _, out double nearest), Is.True, json);
				Assert.That(isWholeHere, Is.False, json);
				Assert.That(nearest, Is.EqualTo((double)large), json);
				break;
			case ArrayDict dictionary:
				Assert.That(tape.KindOf(node), Is.EqualTo(JsonTapeKind.Object), json);
				Assert.That(tape.CountOf(node), Is.EqualTo(dictionary.Count), json);
				int child = tape.FirstChild(node);
				for (int i = 0; i < dictionary.Count; i++)
				{
					Assert.That(tape.GetString(child), Is.EqualTo(dictionary.KeyAt(i)), json);
					child = tape.Next(child);
					AssertNode(tape, child, dictionary.ValueAt(i), json);
					child = tape.Next(child);
				}

				// by name, in the order of the text, backwards, and without a hint.
				int hint = 0;
				for (int i = 0; i < dictionary.Count; i++)
				{
					int found = tape.FindMember(node, dictionary.KeyAt(i), ref hint);
					Assert.That(Describe(tape.ToObject(found)), Is.EqualTo(Describe(dictionary[dictionary.KeyAt(i)])), json);
				}

				for (int i = dictionary.Count - 1; i >= 0; i--)
				{
					int found = tape.FindMember(node, dictionary.KeyAt(i), ref hint);
					Assert.That(Describe(tape.ToObject(found)), Is.EqualTo(Describe(dictionary[dictionary.KeyAt(i)])), json);
					int fresh = 0;
					Assert.That(tape.FindMember(node, dictionary.KeyAt(i), ref fresh), Is.EqualTo(found), json);
				}

				Assert.That(tape.FindMember(node, "no such name", ref hint), Is.EqualTo(-1), json);
				break;
			case List<object> list:
				Assert.That(tape.KindOf(node), Is.EqualTo(JsonTapeKind.Array), json);
				Assert.That(tape.CountOf(node), Is.EqualTo(list.Count), json);
				int element = tape.FirstChild(node);
				for (int i = 0; i < list.Count; i++)
				{
					AssertNode(tape, element, list[i], json);
					element = tape.Next(element);
				}

				break;
			default:
				Assert.Fail("a value of the tree that is not expected: " + expected.GetType());
				break;
		}
	}

	private static void AssertTape(string json)
	{
		using (var tape = JsonTape.Parse(json))
		{
			AssertNode(tape, JsonTape.Root, Json.Deserialize(json), json);
		}
	}

	[Test]
	public void The_tape_holds_what_the_tree_holds()
	{
		char[] wrong = { ',', ':', '}', ']', '"', 'x', '\\', '-', '{', '[', '5', ' ' };
		AssertTape(null);
		foreach (string document in Documents)
		{
			AssertTape(document);
			for (int length = 0; length < document.Length; length++)
			{
				AssertTape(document.Substring(0, length));
			}

			for (int place = 0; place < document.Length; place++)
			{
				foreach (char c in wrong)
				{
					AssertTape(document.Substring(0, place) + c + document.Substring(place + 1));
				}
			}
		}

		// numbers that are not read the short way.
		foreach (string number in new[] { "0", "-0", "-0.0", "1e400", "-1e400", "9223372036854775807", "9223372036854775808", "-9223372036854775808",
			         "123456789012345678", "1234567890123456789", "0.1234567890123456789", "1e22", "1e23", "1E-22", "1e-23", "5e", "1.", "-", "--1", "1-2", "1e+", "0x10" })
		{
			AssertTape(number);
			AssertTape("[" + number + "," + number + "]");
		}
	}

	[Test]
	public void A_tape_is_used_again_and_a_second_one_can_be_open_at_the_same_time()
	{
		var first = JsonTape.Parse("{\"a\":[1,2,3]}");
		var second = JsonTape.Parse("[true]");
		int hint = 0;
		Assert.That(first.CountOf(first.FindMember(JsonTape.Root, "a", ref hint)), Is.EqualTo(3));
		Assert.That(second.KindOf(second.FirstChild(JsonTape.Root)), Is.EqualTo(JsonTapeKind.True));
		first.Dispose();
		first.Dispose();
		second.Dispose();

		using (var third = JsonTape.Parse("\"again\""))
		{
			Assert.That(third.GetString(JsonTape.Root), Is.EqualTo("again"));
		}

		// a document large enough to make the tape grow.
		var sb = new StringBuilder("[");
		for (int i = 0; i < 5000; i++)
		{
			sb.Append("{\"n\":").Append(i).Append("},");
		}

		sb.Append("]");
		AssertTape(sb.ToString());
	}
}
