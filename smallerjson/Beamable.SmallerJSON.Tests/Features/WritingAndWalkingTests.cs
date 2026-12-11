using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using Beamable.SmallerJSON.Tests.Streams;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace Beamable.SmallerJSON.Tests.Features;

/// <summary>
/// <see cref="JsonStringWriter"/>, <see cref="Json.EscapeString"/>, <see cref="Json.AppendString"/>,
/// <see cref="Json.Walk"/>, the typed accessors of <see cref="ArrayDict"/>, and
/// <c>JsonSerializable.FromJsonArray</c>.
/// </summary>
[SetCulture("")]
public class WritingAndWalkingTests
{
	// ---- escaping

	[TestCase("", "")]
	[TestCase("plain text", "plain text")]
	[TestCase("say \"hi\"", "say \\\"hi\\\"")]
	[TestCase("back\\slash", "back\\\\slash")]
	[TestCase("a\nb\rc\td\be\ff", "a\\nb\\rc\\td\\be\\ff")]
	[TestCase("a\u0001b\u001fc", "a\\u0001b\\u001fc")]
	[TestCase("slash/stays", "slash/stays")]
	public void EscapeString_escapes_what_json_requires(string text, string expected)
	{
		Assert.That(Json.EscapeString(text), Is.EqualTo(expected));
		Assert.That(Json.EscapeString(text, escapeNonAscii: false), Is.EqualTo(expected));
	}

	[Test]
	public void EscapeString_writes_non_ascii_as_escapes_unless_told_not_to()
	{
		const string text = "café 😀";

		Assert.That(Json.EscapeString(text), Is.EqualTo("caf\\u00e9 \\ud83d\\ude00"));
		Assert.That(Json.EscapeString(text, escapeNonAscii: false), Is.EqualTo(text));
	}

	[Test]
	public void EscapeString_gives_back_the_same_string_when_there_is_nothing_to_escape()
	{
		const string text = "nothing to do";

		Assert.That(Json.EscapeString(text), Is.SameAs(text));
		Assert.That(Json.EscapeString(null), Is.EqualTo(""));
	}

	[TestCase("plain")]
	[TestCase("say \"hi\" \\ \n \t \u0001 café 😀")]
	[TestCase("")]
	public void An_escaped_string_reads_back_as_the_original(string text)
	{
		foreach (var escapeNonAscii in new[] { true, false })
		{
			var json = "\"" + Json.EscapeString(text, escapeNonAscii) + "\"";

			Assert.That(Json.Deserialize(json), Is.EqualTo(text));
		}
	}

	[Test]
	public void EscapeString_matches_what_Serialize_writes()
	{
		const string text = "say \"hi\" \\ \n café";

		Assert.That("\"" + Json.EscapeString(text) + "\"", Is.EqualTo(Json.Serialize(text, null)));
	}

	[Test]
	public void AppendString_adds_the_quotes_and_keeps_what_the_builder_holds()
	{
		var builder = new StringBuilder("{\"k\":");

		Json.AppendString(builder, "a\"b");
		builder.Append(',');
		Json.AppendString(builder, null);

		Assert.That(builder.ToString(), Is.EqualTo("{\"k\":\"a\\\"b\",null"));
		Assert.Throws<ArgumentNullException>(() => Json.AppendString(null, "x"));
	}

	// ---- JsonStringWriter

	[Test]
	public void JsonWriter_writes_objects_arrays_and_values_with_the_commas_in_place()
	{
		var writer = new JsonStringWriter();

		writer.BeginObject()
		      .Key("id").Value("sword")
		      .Key("count").Value(3)
		      .Key("big").Value(long.MaxValue)
		      .Key("huge").Value(ulong.MaxValue)
		      .Key("ratio").Value(0.5d)
		      .Key("single").Value(1.5f)
		      .Key("flag").Value(true)
		      .Key("nothing").Null()
		      .Key("text").Value((string)null)
		      .Key("tags").BeginArray().Value("a").Value("b").BeginArray().EndArray().BeginObject().EndObject().EndArray()
		      .Key("nested").BeginObject().Key("x").Value(1).EndObject()
		      .EndObject();

		Assert.That(writer.ToString(), Is.EqualTo(
			"{\"id\":\"sword\",\"count\":3,\"big\":9223372036854775807,\"huge\":18446744073709551615,\"ratio\":0.5,\"single\":1.5," +
			"\"flag\":true,\"nothing\":null,\"text\":null,\"tags\":[\"a\",\"b\",[],{}],\"nested\":{\"x\":1}}"));
		Assert.That(writer.Depth, Is.EqualTo(0));
	}

	[Test]
	public void What_JsonWriter_writes_parses()
	{
		var writer = new JsonStringWriter();
		writer.BeginArray();
		for (var i = 0; i < 40; i++)
		{
			writer.BeginObject().Key("k\"" + i).Value("v\n" + i).Key("deep").BeginArray();
		}

		for (var i = 0; i < 40; i++)
		{
			writer.EndArray().EndObject();
		}

		writer.EndArray();

		var tree = Json.Deserialize(writer.ToString());

		Assert.That(tree, Is.InstanceOf<IList>());
		Assert.That(((ArrayDict)((IList)tree)[0])["k\"0"], Is.EqualTo("v\n0"));
	}

	[Test]
	public void JsonWriter_escapes_keys_and_strings()
	{
		var writer = new JsonStringWriter();

		writer.BeginObject().Key("a\"b\\c").Value("line\nbreak café").EndObject();

		Assert.That(writer.ToString(), Is.EqualTo("{\"a\\\"b\\\\c\":\"line\\nbreak caf\\u00e9\"}"));
	}

	[Test]
	public void JsonWriter_can_keep_non_ascii_characters()
	{
		var writer = new JsonStringWriter { EscapeNonAscii = false };

		writer.BeginObject().Key("clé").Value("café\n").EndObject();

		Assert.That(writer.ToString(), Is.EqualTo("{\"clé\":\"café\\n\"}"));
	}

	[Test]
	public void JsonWriter_writes_any_value_the_serializer_can()
	{
		var writer = new JsonStringWriter();

		writer.BeginObject()
		      .Key("tree").Value((object)new ArrayDict { { "a", 1L }, { "b", new List<object> { true, null } } })
		      .Key("object").Value((object)new Child("kid", 3))
		      .Key("raw").Raw("{\"already\":\"json\"}")
		      .Key("none").Raw(null)
		      .EndObject();

		Assert.That(writer.ToString(), Is.EqualTo(
			"{\"tree\":{\"a\":1,\"b\":[true,null]},\"object\":{\"name\":\"kid\",\"count\":3},\"raw\":{\"already\":\"json\"},\"none\":null}"));
	}

	[Test]
	public void JsonWriter_writes_a_single_value_as_a_document()
	{
		Assert.That(new JsonStringWriter().Value("x").ToString(), Is.EqualTo("\"x\""));
		Assert.That(new JsonStringWriter().Value(12).ToString(), Is.EqualTo("12"));
		Assert.That(new JsonStringWriter().Null().ToString(), Is.EqualTo("null"));
	}

	[Test]
	public void JsonWriter_appends_to_a_builder_and_can_start_over()
	{
		var builder = new StringBuilder("prefix:");
		var writer = new JsonStringWriter(builder);

		writer.BeginArray().Value(1).EndArray();
		Assert.That(builder.ToString(), Is.EqualTo("prefix:[1]"));
		Assert.That(writer.Builder, Is.SameAs(builder));

		writer.Reset().BeginArray().Value(2).EndArray();
		Assert.That(writer.ToString(), Is.EqualTo("[2]"));
	}

	[Test]
	public void JsonWriter_refuses_a_document_that_cannot_be_json()
	{
		Assert.Throws<InvalidOperationException>(() => new JsonStringWriter().EndObject());
		Assert.Throws<InvalidOperationException>(() => new JsonStringWriter().EndArray());
		Assert.Throws<InvalidOperationException>(() => new JsonStringWriter().BeginArray().EndObject());
		Assert.Throws<InvalidOperationException>(() => new JsonStringWriter().BeginObject().EndArray());
		Assert.Throws<InvalidOperationException>(() => new JsonStringWriter().Key("k"), "a key outside an object");
		Assert.Throws<InvalidOperationException>(() => new JsonStringWriter().BeginArray().Key("k"), "a key inside an array");
		Assert.Throws<InvalidOperationException>(() => new JsonStringWriter().BeginObject().Key("a").Key("b"), "two keys in a row");
		Assert.Throws<InvalidOperationException>(() => new JsonStringWriter().BeginObject().Value(1), "a value without a key");
		Assert.Throws<InvalidOperationException>(() => new JsonStringWriter().BeginObject().Key("a").EndObject(), "a key without a value");
		Assert.Throws<InvalidOperationException>(() => new JsonStringWriter().Value(1).Value(2), "two values at the top");
		Assert.Throws<ArgumentNullException>(() => new JsonStringWriter().BeginObject().Key(null));
		Assert.Throws<ArgumentNullException>(() => new JsonStringWriter(null));
	}

	[Test]
	public void JsonWriter_refuses_numbers_that_json_cannot_hold()
	{
		Assert.Throws<CannotSerializeException>(() => new JsonStringWriter().Value(double.NaN));
		Assert.Throws<CannotSerializeException>(() => new JsonStringWriter().Value(double.PositiveInfinity));
		Assert.Throws<CannotSerializeException>(() => new JsonStringWriter().Value(float.NaN));
		Assert.Throws<CannotSerializeException>(() => new JsonStringWriter().Value(float.NegativeInfinity));
	}

	[Test]
	[SetCulture("pl-PL")]
	public void JsonWriter_writes_numbers_the_same_in_every_culture()
	{
		Assert.That(new JsonStringWriter().BeginArray().Value(1.5d).Value(2.25f).EndArray().ToString(), Is.EqualTo("[1.5,2.25]"));
	}

	// ---- Walk

	private class Recorder : IJsonTreeVisitor
	{
		public readonly StringBuilder log = new StringBuilder();

		public void BeginObject(int count) => log.Append("{").Append(count).Append(' ');
		public void Key(string key, int index) => log.Append(index).Append(':').Append(key).Append('=');
		public void EndObject(int count) => log.Append("}").Append(count).Append(' ');
		public void BeginArray(int count) => log.Append("[").Append(count).Append(' ');
		public void Element(int index) => log.Append('#').Append(index).Append('=');
		public void EndArray(int count) => log.Append("]").Append(count).Append(' ');
		public void Value(object value) => log.Append(value == null ? "null" : value.GetType().Name + "(" + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) + ")").Append(' ');
	}

	[Test]
	public void Walk_visits_every_part_in_document_order()
	{
		var tree = Json.Deserialize("{\"a\":1,\"b\":[true,null,{\"c\":\"x\"}],\"d\":{},\"e\":[],\"f\":1.5}");
		var recorder = new Recorder();

		Json.Walk(tree, recorder);

		Assert.That(recorder.log.ToString(), Is.EqualTo(
			"{5 0:a=Int64(1) 1:b=[3 #0=Boolean(True) #1=null #2={1 0:c=String(x) }1 ]3 2:d={0 }0 3:e=[0 ]0 4:f=Double(1.5) }5 "));
	}

	[Test]
	public void Walk_accepts_a_single_value_and_trees_built_by_hand()
	{
		var single = new Recorder();
		Json.Walk("text", single);
		Assert.That(single.log.ToString(), Is.EqualTo("String(text) "));

		var nothing = new Recorder();
		Json.Walk(null, nothing);
		Assert.That(nothing.log.ToString(), Is.EqualTo("null "));

		var byHand = new Recorder();
		Json.Walk(new Dictionary<string, object> { { "list", new[] { 1, 2 } } }, byHand);
		Assert.That(byHand.log.ToString(), Is.EqualTo("{1 0:list=[2 #0=Int32(1) #1=Int32(2) ]2 }1 "));

		Assert.Throws<ArgumentNullException>(() => Json.Walk(new ArrayDict(), null));
	}

	/// <summary>A visitor that prints the tree again, to show that the walk loses nothing.</summary>
	private class Printer : IJsonTreeVisitor
	{
		public readonly JsonStringWriter writer = new JsonStringWriter();

		public void BeginObject(int count) => writer.BeginObject();
		public void Key(string key, int index) => writer.Key(key);
		public void EndObject(int count) => writer.EndObject();
		public void BeginArray(int count) => writer.BeginArray();
		public void Element(int index) { }
		public void EndArray(int count) => writer.EndArray();
		public void Value(object value) => writer.Value(value);
	}

	[Test]
	public void A_walk_into_a_writer_gives_the_document_back()
	{
		const string json = "{\"a\":1,\"b\":[true,null,{\"c\":\"x\\ny\"}],\"d\":{},\"e\":[],\"f\":1.5,\"g\":\"caf\\u00e9\"}";
		var printer = new Printer();

		Json.Walk(Json.Deserialize(json), printer);

		Assert.That(printer.writer.ToString(), Is.EqualTo(json));
		Assert.That(printer.writer.ToString(), Is.EqualTo(Json.Serialize(Json.Deserialize(json), null)));
	}

	// ---- ArrayDict accessors

	private static ArrayDict Sample() => (ArrayDict)Json.Deserialize(
		"{\"text\":\"hello\",\"whole\":12,\"fraction\":1.5,\"wholeAsFraction\":3.0,\"numberText\":\"42\",\"fractionText\":\"2.5\"," +
		"\"flag\":true,\"nothing\":null,\"object\":{\"a\":1},\"list\":[1,2],\"huge\":1e30}");

	[Test]
	public void TryGetString_gives_text_and_the_text_of_numbers_and_bools()
	{
		var dict = Sample();

		Assert.That(dict.TryGetString("text", out var text), Is.True);
		Assert.That(text, Is.EqualTo("hello"));
		Assert.That(dict.TryGetString("whole", out var whole), Is.True);
		Assert.That(whole, Is.EqualTo("12"));
		Assert.That(dict.TryGetString("fraction", out var fraction), Is.True);
		Assert.That(fraction, Is.EqualTo("1.5"));
		Assert.That(dict.TryGetString("flag", out var flag), Is.True);
		Assert.That(flag, Is.EqualTo("true"));

		foreach (var key in new[] { "nothing", "object", "list", "missing" })
		{
			Assert.That(dict.TryGetString(key, out var value), Is.False, key);
			Assert.That(value, Is.Null, key);
		}
	}

	[Test]
	[SetCulture("pl-PL")]
	public void TryGetString_and_the_number_accessors_do_not_depend_on_the_culture()
	{
		var dict = Sample();

		Assert.That(dict.TryGetString("fraction", out var text), Is.True);
		Assert.That(text, Is.EqualTo("1.5"));
		Assert.That(dict.TryGetDouble("fractionText", out var number), Is.True);
		Assert.That(number, Is.EqualTo(2.5d));
	}

	[Test]
	public void TryGetLong_gives_whole_numbers()
	{
		var dict = Sample();

		Assert.That(dict.TryGetLong("whole", out var whole), Is.True);
		Assert.That(whole, Is.EqualTo(12L));
		Assert.That(dict.TryGetLong("wholeAsFraction", out var wholeAsFraction), Is.True);
		Assert.That(wholeAsFraction, Is.EqualTo(3L));
		Assert.That(dict.TryGetLong("numberText", out var numberText), Is.True);
		Assert.That(numberText, Is.EqualTo(42L));

		foreach (var key in new[] { "fraction", "fractionText", "text", "flag", "nothing", "object", "list", "huge", "missing" })
		{
			Assert.That(dict.TryGetLong(key, out var value), Is.False, key);
			Assert.That(value, Is.EqualTo(0L), key);
		}
	}

	[Test]
	public void TryGetDouble_gives_numbers()
	{
		var dict = Sample();

		Assert.That(dict.TryGetDouble("fraction", out var fraction), Is.True);
		Assert.That(fraction, Is.EqualTo(1.5d));
		Assert.That(dict.TryGetDouble("whole", out var whole), Is.True);
		Assert.That(whole, Is.EqualTo(12d));
		Assert.That(dict.TryGetDouble("numberText", out var numberText), Is.True);
		Assert.That(numberText, Is.EqualTo(42d));
		Assert.That(dict.TryGetDouble("huge", out var huge), Is.True);
		Assert.That(huge, Is.EqualTo(1e30));

		foreach (var key in new[] { "text", "flag", "nothing", "object", "list", "missing" })
		{
			Assert.That(dict.TryGetDouble(key, out _), Is.False, key);
		}
	}

	[Test]
	public void TryGetBool_TryGetObject_and_TryGetList_give_only_their_own_kind()
	{
		var dict = Sample();

		Assert.That(dict.TryGetBool("flag", out var flag), Is.True);
		Assert.That(flag, Is.True);
		Assert.That(dict.TryGetObject("object", out var obj), Is.True);
		Assert.That(obj["a"], Is.EqualTo(1L));
		Assert.That(dict.TryGetList("list", out var list), Is.True);
		Assert.That(list, Has.Count.EqualTo(2));

		foreach (var key in new[] { "text", "whole", "nothing", "missing" })
		{
			Assert.That(dict.TryGetBool(key, out _), Is.False, key);
			Assert.That(dict.TryGetObject(key, out var noObject), Is.False, key);
			Assert.That(noObject, Is.Null, key);
			Assert.That(dict.TryGetList(key, out var noList), Is.False, key);
			Assert.That(noList, Is.Null, key);
		}

		Assert.That(dict.TryGetObject("list", out _), Is.False);
		Assert.That(dict.TryGetList("object", out _), Is.False);
		Assert.That(dict.TryGetList("text", out _), Is.False, "a string is not a list of characters");
	}

	// ---- FromJsonArray

	[Test]
	public void FromJsonArray_reads_a_list_of_objects()
	{
		var children = JsonSerializable.FromJsonArray<Child>("[{\"name\":\"a\",\"count\":1},{\"name\":\"b\",\"count\":2}]");

		Assert.That(children, Has.Count.EqualTo(2));
		Assert.That(children[1].name, Is.EqualTo("b"));
		Assert.That(children[1].count, Is.EqualTo(2));
	}

	[Test]
	public void FromJsonArray_reads_lists_of_values()
	{
		Assert.That(JsonSerializable.FromJsonArray<string>("[\"a\",\"b\"]"), Is.EqualTo(new[] { "a", "b" }));
		Assert.That(JsonSerializable.FromJsonArray<long>("[1,2]"), Is.EqualTo(new[] { 1L, 2L }));
		Assert.That(JsonSerializable.FromJsonArray<int>("[1,2]"), Is.EqualTo(new[] { 1, 2 }));
		Assert.That(JsonSerializable.FromJsonArray<Suit>("[\"Hearts\",2]"), Is.EqualTo(new[] { Suit.Hearts, Suit.Spades }));
		Assert.That(JsonSerializable.FromJsonArray<Child>("[]"), Is.Empty);
	}

	[Test]
	public void FromJsonArray_gives_the_same_as_wrapping_the_array_in_an_object()
	{
		const string array = "[{\"name\":\"a\",\"count\":1},null,{\"name\":\"c\"}]";

		var direct = JsonSerializable.FromJsonArray<Child>(array);
		var wrapped = JsonSerializable.FromJson<ArrayWrapper>("{\"data\":" + array + "}");

		Assert.That(Describe.Value(direct), Is.EqualTo(Describe.Value(new List<Child>(wrapped.data))));
	}

	private class ArrayWrapper : JsonSerializable.ISerializable
	{
		public Child[] data;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.SerializeArray("data", ref data);
		}
	}

	[Test]
	public void FromJsonArray_uses_the_factories()
	{
		var factory = new JsonSerializable.TypeLookupFactory<Shape>().Add<Circle>("circle").Add<Square>("square");

		var shapes = JsonSerializable.FromJsonArray<Shape>(
			"[{\"type\":\"circle\",\"radius\":2},{\"type\":\"square\",\"side\":3}]",
			new List<JsonSerializable.ISerializableFactory> { factory });

		Assert.That(shapes[0], Is.TypeOf<Circle>());
		Assert.That(((Square)shapes[1]).side, Is.EqualTo(3));
	}

	[Test]
	public void FromJsonArray_reports_a_document_that_is_not_an_array()
	{
		using var log = new LogCapture();

		Assert.That(JsonSerializable.FromJsonArray<Child>("{\"name\":\"a\"}"), Is.Null);
		Assert.That(log.messages, Has.Count.EqualTo(1));
		Assert.That(log.messages[0], Does.StartWith("error: Could not deserialize json into a list of type"));
		Assert.Throws<ArgumentException>(() => JsonSerializable.FromJsonArray<Child>("{\"name\":\"a\"}", throwOnInvalidJson: true));
	}

	// ---- the fixes in the streams

	private class GradientHolder : JsonSerializable.ISerializable
	{
		public UnityEngine.Gradient gradient;
		public UnityEngine.Color color = new UnityEngine.Color(1f, 1f, 1f, 1f);

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("gradient", ref gradient);
			s.Serialize("color", ref color);
		}
	}

	[Test]
	public void A_gradient_goes_through_json_and_back()
	{
		var original = new GradientHolder
		{
			gradient = new UnityEngine.Gradient
			{
				alphaKeys = new[]
				{
					new UnityEngine.GradientAlphaKey { time = 0f, alpha = 1f },
					new UnityEngine.GradientAlphaKey { time = 1f, alpha = 0.5f }
				},
				colorKeys = new[]
				{
					new UnityEngine.GradientColorKey { time = 0f, color = new UnityEngine.Color(1f, 0f, 0f, 1f) },
					new UnityEngine.GradientColorKey { time = 0.5f, color = new UnityEngine.Color(0f, 1f, 0f, 1f) },
					new UnityEngine.GradientColorKey { time = 1f, color = new UnityEngine.Color(0f, 0f, 1f, 1f) }
				}
			}
		};

		foreach (var json in new[] { JsonSerializable.ToJson(original), JsonSerializable.ToSmallerJson(original) })
		{
			var copy = JsonSerializable.FromJson<GradientHolder>(json);

			Assert.That(copy.gradient.alphaKeys, Has.Length.EqualTo(2), json);
			Assert.That(copy.gradient.alphaKeys[1].alpha, Is.EqualTo(0.5f), json);
			Assert.That(copy.gradient.colorKeys, Has.Length.EqualTo(3), json);
			Assert.That(copy.gradient.colorKeys[1].time, Is.EqualTo(0.5f), json);
			Assert.That(copy.gradient.colorKeys[1].color.g, Is.EqualTo(1f), json);
		}
	}

	[Test]
	public void A_color_that_is_not_four_numbers_is_left_alone()
	{
		foreach (var json in new[] { "{\"color\":[0.1,0.2,0.3]}", "{\"color\":12}", "{\"color\":null}", "{}" })
		{
			var holder = JsonSerializable.FromJson<GradientHolder>(json);

			Assert.That(holder.color.r, Is.EqualTo(1f), json);
		}

		Assert.That(JsonSerializable.FromJson<GradientHolder>("{\"color\":[0.1,0.2,0.3,0.4]}").color.a, Is.EqualTo(0.4f));
	}

	private class KeyHolder : JsonSerializable.ISerializable
	{
		public Dictionary<string, string> values = new Dictionary<string, string>();

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.SerializeDictionary("values", ref values);
		}
	}

	[Test]
	public void ToJson_writes_a_document_that_parses_for_any_key_and_any_text()
	{
		var original = new KeyHolder();
		original.values["plain"] = "text";
		original.values["quote\"in key"] = "quote\"in value";
		original.values["back\\slash"] = "back\\slash";
		original.values["control\u0001key"] = "control\u0001value\u001f";
		original.values["café"] = "😀";

		var json = JsonSerializable.ToJson(original);
		var copy = JsonSerializable.FromJson<KeyHolder>(json);

		Assert.That(copy.values, Is.EquivalentTo(original.values));
		Assert.That(json, Does.Contain("café"), "characters outside ASCII are still written as they are");
	}

	[Test]
	public void A_null_in_a_list_is_read_as_null_or_as_zero()
	{
		Assert.That(JsonSerializable.FromJsonArray<string>("[\"a\",null]"), Is.EqualTo(new[] { "a", null }));
		Assert.That(JsonSerializable.FromJsonArray<int>("[1,null,3]"), Is.EqualTo(new[] { 1, 0, 3 }));
		Assert.That(JsonSerializable.FromJsonArray<Child>("[null]")[0], Is.Null);
	}
}
