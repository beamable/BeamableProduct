using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using Beamable.SmallerJSON.Tests.Golden;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Beamable.SmallerJSON.Tests.Streams;

/// <summary>
/// Records what the stream serializers do for every method of <c>IStreamSerializer</c>, in
/// streams.golden.txt. The recording was made right after the streams moved into this package
/// from Beamable.Common. Apart from the log lines, which Beamable.Common did not expose, the same
/// file passed against the code as it was before the move.
///
/// As in <see cref="CharacterizationTests"/>, some of what is recorded is surprising or wrong.
/// </summary>
[SetCulture("")]
public class StreamCharacterizationTests
{
	private const string EMOJI = "😀";

	private GoldenFile _golden;

	/// <summary>
	/// Run one value through every stream:
	/// write it as JSON, write it as a dictionary, write it through the SmallerJSON serializer,
	/// then read the JSON back into <paramref name="empty"/>.
	/// </summary>
	private void Case<T>(string name, T value, StreamStep<T> step, Func<T> empty = null)
	{
		string json = null;
		_golden.RecordOutcome(name + " / ToJson", () =>
		{
			using var log = new LogCapture();
			var holder = new Holder<T>(value, step);
			json = JsonSerializable.ToJson(holder);
			return Describe.Ascii(json) + "  returned=" + holder.returned + log.Suffix();
		});

		_golden.RecordOutcome(name + " / Serialize", () =>
		{
			using var log = new LogCapture();
			var holder = new Holder<T>(value, step);
			var dict = JsonSerializable.Serialize(holder);
			return Describe.Value(dict) + "  returned=" + holder.returned + log.Suffix();
		});

		_golden.RecordOutcome(name + " / ToSmallerJson", () =>
		{
			using var log = new LogCapture();
			var holder = new Holder<T>(value, step);
			return Describe.Ascii(JsonSerializable.ToSmallerJson(holder)) + log.Suffix();
		});

		_golden.RecordOutcome(name + " / load", () =>
		{
			if (json == null)
			{
				return "nothing to load";
			}

			using var log = new LogCapture();
			var holder = new Holder<T>(empty == null ? default : empty(), step);
			if (!(Json.Deserialize(json) is IDictionary<string, object> data))
			{
				return "the JSON that was written does not parse";
			}

			JsonSerializable.Deserialize(holder, data);
			return Describe.Value(holder.value) + "  returned=" + holder.returned + log.Suffix();
		});
	}

	/// <summary>
	/// Read a JSON document into <paramref name="target"/> through one call on the load stream.
	/// </summary>
	private void Load<T>(string name, string json, T target, StreamStep<T> step, JsonSerializable.ListMode mode = JsonSerializable.ListMode.kReplace)
	{
		_golden.RecordOutcome(name, () =>
		{
			using var log = new LogCapture();
			var holder = new Holder<T>(target, step);
			var data = Json.Deserialize(json) as IDictionary<string, object>;
			JsonSerializable.Deserialize(holder, data, mode);
			return Describe.Value(holder.value) + "  returned=" + holder.returned + log.Suffix();
		});
	}

	[Test]
	public void Streams()
	{
		_golden = new GoldenFile("streams.golden.txt");

		// ---- bool
		Case("bool true", true, (JsonSerializable.IStreamSerializer s, ref bool v) => s.Serialize("v", ref v));
		Case("bool false", false, (JsonSerializable.IStreamSerializer s, ref bool v) => s.Serialize("v", ref v), () => true);
		Case("bool? null", (bool?)null, (JsonSerializable.IStreamSerializer s, ref bool? v) => s.Serialize("v", ref v), () => true);
		Case("bool? true", (bool?)true, (JsonSerializable.IStreamSerializer s, ref bool? v) => s.Serialize("v", ref v));

		// ---- whole numbers
		Case("int zero", 0, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("v", ref v), () => 9);
		Case("int negative", -5, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("v", ref v));
		Case("int max", int.MaxValue, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("v", ref v));
		Case("int min", int.MinValue, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("v", ref v));
		Case("int? null", (int?)null, (JsonSerializable.IStreamSerializer s, ref int? v) => s.Serialize("v", ref v), () => 9);
		Case("int? value", (int?)7, (JsonSerializable.IStreamSerializer s, ref int? v) => s.Serialize("v", ref v));
		Case("long max", long.MaxValue, (JsonSerializable.IStreamSerializer s, ref long v) => s.Serialize("v", ref v));
		Case("long min", long.MinValue, (JsonSerializable.IStreamSerializer s, ref long v) => s.Serialize("v", ref v));
		Case("long? null", (long?)null, (JsonSerializable.IStreamSerializer s, ref long? v) => s.Serialize("v", ref v), () => 9);
		Case("long? value", (long?)-7, (JsonSerializable.IStreamSerializer s, ref long? v) => s.Serialize("v", ref v));
		Case("ulong small", 12UL, (JsonSerializable.IStreamSerializer s, ref ulong v) => s.Serialize("v", ref v));
		Case("ulong above long max", 9223372036854775808UL, (JsonSerializable.IStreamSerializer s, ref ulong v) => s.Serialize("v", ref v));
		Case("ulong max", ulong.MaxValue, (JsonSerializable.IStreamSerializer s, ref ulong v) => s.Serialize("v", ref v));
		Case("ulong? null", (ulong?)null, (JsonSerializable.IStreamSerializer s, ref ulong? v) => s.Serialize("v", ref v), () => 9UL);
		Case("ulong? value", (ulong?)7, (JsonSerializable.IStreamSerializer s, ref ulong? v) => s.Serialize("v", ref v));

		// ---- fractions
		Case("float whole", 2f, (JsonSerializable.IStreamSerializer s, ref float v) => s.Serialize("v", ref v));
		Case("float fraction", 1.5f, (JsonSerializable.IStreamSerializer s, ref float v) => s.Serialize("v", ref v));
		Case("float tenth", 0.1f, (JsonSerializable.IStreamSerializer s, ref float v) => s.Serialize("v", ref v));
		Case("float max", float.MaxValue, (JsonSerializable.IStreamSerializer s, ref float v) => s.Serialize("v", ref v));
		Case("float NaN", float.NaN, (JsonSerializable.IStreamSerializer s, ref float v) => s.Serialize("v", ref v));
		Case("float infinity", float.PositiveInfinity, (JsonSerializable.IStreamSerializer s, ref float v) => s.Serialize("v", ref v));
		Case("float? null", (float?)null, (JsonSerializable.IStreamSerializer s, ref float? v) => s.Serialize("v", ref v), () => 9f);
		Case("float? value", (float?)-0.25f, (JsonSerializable.IStreamSerializer s, ref float? v) => s.Serialize("v", ref v));
		Case("double whole", 2d, (JsonSerializable.IStreamSerializer s, ref double v) => s.Serialize("v", ref v));
		Case("double tenth", 0.1d, (JsonSerializable.IStreamSerializer s, ref double v) => s.Serialize("v", ref v));
		Case("double large", 1e300, (JsonSerializable.IStreamSerializer s, ref double v) => s.Serialize("v", ref v));
		Case("double small", 1e-300, (JsonSerializable.IStreamSerializer s, ref double v) => s.Serialize("v", ref v));
		Case("double NaN", double.NaN, (JsonSerializable.IStreamSerializer s, ref double v) => s.Serialize("v", ref v));
		Case("double negative infinity", double.NegativeInfinity, (JsonSerializable.IStreamSerializer s, ref double v) => s.Serialize("v", ref v));
		Case("double? null", (double?)null, (JsonSerializable.IStreamSerializer s, ref double? v) => s.Serialize("v", ref v), () => 9d);
		Case("double? value", (double?)3.25, (JsonSerializable.IStreamSerializer s, ref double? v) => s.Serialize("v", ref v));

		// ---- text
		Case("string null", (string)null, (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v), () => "before");
		Case("string empty", "", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v), () => "before");
		Case("string plain", "hello world", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Case("string quote and backslash", "say \"hi\" \\ there", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Case("string line breaks and tab", "a\nb\rc\td", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Case("string backspace and form feed", "a\bb\fc", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Case("string control characters", "a\u0001b\u001fc", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Case("string slash", "a/b", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Case("string non ascii", "café 中文", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Case("string emoji", "x" + EMOJI + "y", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Case("string that looks like json", "{\"a\":[1,2]}", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Case("StringBuilder null", (StringBuilder)null, (JsonSerializable.IStreamSerializer s, ref StringBuilder v) => s.Serialize("v", ref v));
		Case("StringBuilder text", new StringBuilder("built \"text\""), (JsonSerializable.IStreamSerializer s, ref StringBuilder v) => s.Serialize("v", ref v));
		Case("StringBuilder into existing", new StringBuilder("new"), (JsonSerializable.IStreamSerializer s, ref StringBuilder v) => s.Serialize("v", ref v), () => new StringBuilder("old"));
		Case("Guid empty", Guid.Empty, (JsonSerializable.IStreamSerializer s, ref Guid v) => s.Serialize("v", ref v));
		Case("Guid value", new Guid("0f8fad5b-d9cb-469f-a165-70867728950e"), (JsonSerializable.IStreamSerializer s, ref Guid v) => s.Serialize("v", ref v));

		// ---- keys
		Case("key with space", 1, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("a key", ref v));
		Case("key with quote", 1, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("a\"key", ref v));
		Case("key with backslash", 1, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("a\\key", ref v));
		Case("key non ascii", 1, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("clé", ref v));
		Case("key empty", 1, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("", ref v));

		// ---- dates
		Case("DateTime utc", new DateTime(2024, 2, 29, 13, 45, 59, 123, DateTimeKind.Utc), (JsonSerializable.IStreamSerializer s, ref DateTime v) => s.Serialize("v", ref v));
		Case("DateTime unspecified", new DateTime(2001, 1, 2, 3, 4, 5, DateTimeKind.Unspecified), (JsonSerializable.IStreamSerializer s, ref DateTime v) => s.Serialize("v", ref v));
		Case("DateTime min", DateTime.MinValue, (JsonSerializable.IStreamSerializer s, ref DateTime v) => s.Serialize("v", ref v));
		Case("DateTime with format", new DateTime(2024, 2, 29, 13, 45, 59, DateTimeKind.Utc), (JsonSerializable.IStreamSerializer s, ref DateTime v) => s.Serialize("v", ref v, "yyyy-MM-dd"));
		Case("DateTime with two formats", new DateTime(2024, 2, 29, 13, 45, 59, DateTimeKind.Utc), (JsonSerializable.IStreamSerializer s, ref DateTime v) => s.Serialize("v", ref v, "yyyy/MM/dd HH:mm", "yyyy-MM-dd"));

		// ---- Unity value types
		Case("Rect", new Rect(1.5f, -2f, 30f, 40.25f), (JsonSerializable.IStreamSerializer s, ref Rect v) => s.Serialize("v", ref v));
		Case("Vector2", new Vector2(1.5f, -2f), (JsonSerializable.IStreamSerializer s, ref Vector2 v) => s.Serialize("v", ref v));
		Case("Vector3", new Vector3(1.5f, -2f, 0.1f), (JsonSerializable.IStreamSerializer s, ref Vector3 v) => s.Serialize("v", ref v));
		Case("Vector4", new Vector4(1.5f, -2f, 0.1f, 4f), (JsonSerializable.IStreamSerializer s, ref Vector4 v) => s.Serialize("v", ref v));
		Case("Color", new Color(0.25f, 0.5f, 0.75f, 1f), (JsonSerializable.IStreamSerializer s, ref Color v) => s.Serialize("v", ref v));
		Case("Quaternion", new Quaternion(0f, 0.5f, -0.5f, 1f), (JsonSerializable.IStreamSerializer s, ref Quaternion v) => s.Serialize("v", ref v));
		Case("Gradient", new Gradient
		{
			alphaKeys = new[] { new GradientAlphaKey { time = 0f, alpha = 1f }, new GradientAlphaKey { time = 1f, alpha = 0.5f } },
			colorKeys = new[] { new GradientColorKey { time = 0f, color = new Color(1f, 0f, 0f, 1f) }, new GradientColorKey { time = 1f, color = new Color(0f, 0f, 1f, 1f) } }
		}, (JsonSerializable.IStreamSerializer s, ref Gradient v) => s.Serialize("v", ref v), () => new Gradient());

		// ---- nested objects
		Case("object", new Child("kid", 3), (JsonSerializable.IStreamSerializer s, ref Child v) => s.Serialize("v", ref v));
		Case("object null", (Child)null, (JsonSerializable.IStreamSerializer s, ref Child v) => s.Serialize("v", ref v), () => new Child("before", 1));
		Case("object into existing", new Child("kid", 3), (JsonSerializable.IStreamSerializer s, ref Child v) => s.Serialize("v", ref v), () => new Child("before", 1));
		Case("object with objects", new Parent
		{
			title = "top",
			child = new Child("only", 1),
			children = new List<Child> { new Child("a", 1), new Child("b", 2) },
			scores = new Dictionary<string, int> { { "x", 1 }, { "y", 2 } }
		}, (JsonSerializable.IStreamSerializer s, ref Parent v) => s.Serialize("v", ref v));
		Case("object with nothing set", new Parent(), (JsonSerializable.IStreamSerializer s, ref Parent v) => s.Serialize("v", ref v));
		Case("inline object", new Child("kid", 3), (JsonSerializable.IStreamSerializer s, ref Child v) => s.SerializeInline("v", ref v), () => new Child("before", 1));
		Case("inline object null", (Child)null, (JsonSerializable.IStreamSerializer s, ref Child v) => s.SerializeInline("v", ref v));

		// ---- lists
		Case("list of int", new List<int> { 1, -2, 3 }, (JsonSerializable.IStreamSerializer s, ref List<int> v) => s.SerializeList("v", ref v));
		Case("list of long", new List<long> { 1, long.MaxValue }, (JsonSerializable.IStreamSerializer s, ref List<long> v) => s.SerializeList("v", ref v));
		Case("list of float", new List<float> { 1f, 0.5f }, (JsonSerializable.IStreamSerializer s, ref List<float> v) => s.SerializeList("v", ref v));
		Case("list of double", new List<double> { 1d, 0.5d }, (JsonSerializable.IStreamSerializer s, ref List<double> v) => s.SerializeList("v", ref v));
		Case("list of bool", new List<bool> { true, false }, (JsonSerializable.IStreamSerializer s, ref List<bool> v) => s.SerializeList("v", ref v));
		Case("list of string", new List<string> { "a", "b \"quoted\"", null }, (JsonSerializable.IStreamSerializer s, ref List<string> v) => s.SerializeList("v", ref v));
		Case("list of enum", new List<Suit> { Suit.Hearts, Suit.Spades }, (JsonSerializable.IStreamSerializer s, ref List<Suit> v) => s.SerializeList("v", ref v));
		Case("list of object", new List<Child> { new Child("a", 1), new Child("b", 2) }, (JsonSerializable.IStreamSerializer s, ref List<Child> v) => s.SerializeList("v", ref v));
		Case("list of list", new List<List<int>> { new List<int> { 1, 2 }, new List<int>() }, (JsonSerializable.IStreamSerializer s, ref List<List<int>> v) => s.SerializeList("v", ref v));
		Case("list empty", new List<int>(), (JsonSerializable.IStreamSerializer s, ref List<int> v) => s.SerializeList("v", ref v), () => new List<int> { 9 });
		Case("list null", (List<int>)null, (JsonSerializable.IStreamSerializer s, ref List<int> v) => s.SerializeList("v", ref v), () => new List<int> { 9 });
		Case("list into existing", new List<int> { 1, 2 }, (JsonSerializable.IStreamSerializer s, ref List<int> v) => s.SerializeList("v", ref v), () => new List<int> { 9 });
		Case("known list", new List<Child> { new Child("a", 1), new Child("b", 2) }, (JsonSerializable.IStreamSerializer s, ref List<Child> v) => s.SerializeKnownList("v", ref v));
		Case("known list empty", new List<Child>(), (JsonSerializable.IStreamSerializer s, ref List<Child> v) => s.SerializeKnownList("v", ref v));
		Case("known list null", (List<Child>)null, (JsonSerializable.IStreamSerializer s, ref List<Child> v) => s.SerializeKnownList("v", ref v), () => new List<Child> { new Child("before", 1) });

		// ---- arrays
		Case("array of int", new[] { 1, -2, 3 }, (JsonSerializable.IStreamSerializer s, ref int[] v) => s.SerializeArray("v", ref v));
		Case("array of long", new[] { 1L, long.MinValue }, (JsonSerializable.IStreamSerializer s, ref long[] v) => s.SerializeArray("v", ref v));
		Case("array of float", new[] { 1f, 0.5f }, (JsonSerializable.IStreamSerializer s, ref float[] v) => s.SerializeArray("v", ref v));
		Case("array of double", new[] { 1d, 0.5d }, (JsonSerializable.IStreamSerializer s, ref double[] v) => s.SerializeArray("v", ref v));
		Case("array of bool", new[] { true, false }, (JsonSerializable.IStreamSerializer s, ref bool[] v) => s.SerializeArray("v", ref v));
		Case("array of string", new[] { "a", "b\nc" }, (JsonSerializable.IStreamSerializer s, ref string[] v) => s.SerializeArray("v", ref v));
		Case("array of object", new[] { new Child("a", 1), new Child("b", 2) }, (JsonSerializable.IStreamSerializer s, ref Child[] v) => s.SerializeArray("v", ref v));
		Case("array of array", new[] { new[] { 1, 2 }, new int[0] }, (JsonSerializable.IStreamSerializer s, ref int[][] v) => s.SerializeArray("v", ref v));
		Case("array empty", new int[0], (JsonSerializable.IStreamSerializer s, ref int[] v) => s.SerializeArray("v", ref v), () => new[] { 9 });
		Case("array null", (int[])null, (JsonSerializable.IStreamSerializer s, ref int[] v) => s.SerializeArray("v", ref v), () => new[] { 9 });

		// ---- dictionaries
		Case("dictionary of int", new Dictionary<string, int> { { "a", 1 }, { "b", -2 } }, (JsonSerializable.IStreamSerializer s, ref Dictionary<string, int> v) => s.SerializeDictionary("v", ref v));
		Case("dictionary of long", new Dictionary<string, long> { { "a", long.MaxValue } }, (JsonSerializable.IStreamSerializer s, ref Dictionary<string, long> v) => s.SerializeDictionary("v", ref v));
		Case("dictionary of float", new Dictionary<string, float> { { "a", 0.5f } }, (JsonSerializable.IStreamSerializer s, ref Dictionary<string, float> v) => s.SerializeDictionary("v", ref v));
		Case("dictionary of double", new Dictionary<string, double> { { "a", 0.5d } }, (JsonSerializable.IStreamSerializer s, ref Dictionary<string, double> v) => s.SerializeDictionary("v", ref v));
		Case("dictionary of bool", new Dictionary<string, bool> { { "a", true }, { "b", false } }, (JsonSerializable.IStreamSerializer s, ref Dictionary<string, bool> v) => s.SerializeDictionary("v", ref v));
		Case("dictionary of string", new Dictionary<string, string> { { "a", "x" }, { "b \"quoted\"", "y\nz" } }, (JsonSerializable.IStreamSerializer s, ref Dictionary<string, string> v) => s.SerializeDictionary("v", ref v));
		Case("dictionary of object", new Dictionary<string, Child> { { "a", new Child("kid", 1) } }, (JsonSerializable.IStreamSerializer s, ref Dictionary<string, Child> v) => s.SerializeDictionary("v", ref v));
		Case("dictionary of list", new Dictionary<string, List<int>> { { "a", new List<int> { 1, 2 } } }, (JsonSerializable.IStreamSerializer s, ref Dictionary<string, List<int>> v) => s.SerializeDictionary("v", ref v));
		Case("dictionary empty", new Dictionary<string, int>(), (JsonSerializable.IStreamSerializer s, ref Dictionary<string, int> v) => s.SerializeDictionary("v", ref v), () => new Dictionary<string, int> { { "before", 9 } });
		Case("dictionary null", (Dictionary<string, int>)null, (JsonSerializable.IStreamSerializer s, ref Dictionary<string, int> v) => s.SerializeDictionary("v", ref v), () => new Dictionary<string, int> { { "before", 9 } });
		Case("dictionary into existing", new Dictionary<string, int> { { "a", 1 } }, (JsonSerializable.IStreamSerializer s, ref Dictionary<string, int> v) => s.SerializeDictionary("v", ref v), () => new Dictionary<string, int> { { "before", 9 } });
		Case("typed dictionary of long", new SortedDictionary<string, long> { { "b", 2 }, { "a", 1 } }, (JsonSerializable.IStreamSerializer s, ref SortedDictionary<string, long> v) => s.SerializeDictionary<SortedDictionary<string, long>, long>("v", ref v));
		Case("typed dictionary of string", new SortedDictionary<string, string> { { "b", "y" }, { "a", "x" } }, (JsonSerializable.IStreamSerializer s, ref SortedDictionary<string, string> v) => s.SerializeDictionary<SortedDictionary<string, string>, string>("v", ref v));
		Case("typed dictionary of object", new SortedDictionary<string, Child> { { "a", new Child("kid", 1) } }, (JsonSerializable.IStreamSerializer s, ref SortedDictionary<string, Child> v) => s.SerializeDictionary<SortedDictionary<string, Child>, Child>("v", ref v));
		Case("typed dictionary null", (SortedDictionary<string, long>)null, (JsonSerializable.IStreamSerializer s, ref SortedDictionary<string, long> v) => s.SerializeDictionary<SortedDictionary<string, long>, long>("v", ref v));

		// ---- untyped data
		Case("untyped dictionary", (IDictionary<string, object>)new Dictionary<string, object>
		{
			{ "text", "x" },
			{ "whole", 1L },
			{ "fraction", 1.5d },
			{ "flag", true },
			{ "nothing", null },
			{ "list", new List<object> { 1L, "two", false } },
			{ "nested", new Dictionary<string, object> { { "inner", "y" } } }
		}, (JsonSerializable.IStreamSerializer s, ref IDictionary<string, object> v) => s.Serialize("v", ref v));
		Case("untyped dictionary as ArrayDict", (IDictionary<string, object>)new ArrayDict { { "b", 2L }, { "a", new ArrayDict { { "inner", 1L } } } },
			(JsonSerializable.IStreamSerializer s, ref IDictionary<string, object> v) => s.Serialize("v", ref v));
		Case("untyped dictionary empty", (IDictionary<string, object>)new Dictionary<string, object>(), (JsonSerializable.IStreamSerializer s, ref IDictionary<string, object> v) => s.Serialize("v", ref v));
		Case("untyped dictionary null", (IDictionary<string, object>)null, (JsonSerializable.IStreamSerializer s, ref IDictionary<string, object> v) => s.Serialize("v", ref v));

		// ---- nested json
		Case("nested json from text", JsonString.FromJson("{\"a\":1,\"b\":[true,null,\"x\"]}"), (JsonSerializable.IStreamSerializer s, ref JsonString v) => s.SerializeNestedJson("v", ref v));
		Case("nested json from text with spaces", JsonString.FromJson("{ \"a\" : 1 }"), (JsonSerializable.IStreamSerializer s, ref JsonString v) => s.SerializeNestedJson("v", ref v));
		Case("nested json array", JsonString.FromJson("[1,2]"), (JsonSerializable.IStreamSerializer s, ref JsonString v) => s.SerializeNestedJson("v", ref v));
		Case("nested json number", JsonString.FromJson("12"), (JsonSerializable.IStreamSerializer s, ref JsonString v) => s.SerializeNestedJson("v", ref v));
		Case("nested json from value", JsonString.FromValue(new ArrayDict { { "a", 1L } }), (JsonSerializable.IStreamSerializer s, ref JsonString v) => s.SerializeNestedJson("v", ref v));
		Case("nested json from serializable", JsonString.FromSerializable(new Child("kid", 3)), (JsonSerializable.IStreamSerializer s, ref JsonString v) => s.SerializeNestedJson("v", ref v));
		Case("nested json null", (JsonString)null, (JsonSerializable.IStreamSerializer s, ref JsonString v) => s.SerializeNestedJson("v", ref v));

		// ---- linked lists of pooled objects
		Case("linked list", new LinkedList<PooledEntry>(new[] { new PooledEntry { id = 1, label = "a" }, new PooledEntry { id = 2, label = "b" } }),
			(JsonSerializable.IStreamSerializer s, ref LinkedList<PooledEntry> v) => s.SerializeILL("v", ref v), () => new LinkedList<PooledEntry>());
		Case("linked list empty", new LinkedList<PooledEntry>(), (JsonSerializable.IStreamSerializer s, ref LinkedList<PooledEntry> v) => s.SerializeILL("v", ref v), () => new LinkedList<PooledEntry>());
		Case("linked list null", (LinkedList<PooledEntry>)null, (JsonSerializable.IStreamSerializer s, ref LinkedList<PooledEntry> v) => s.SerializeILL("v", ref v));

		// ---- enums, through the extension methods
		Case("enum", Suit.Spades, (JsonSerializable.IStreamSerializer s, ref Suit v) => s.SerializeEnum("v", ref v));
		Case("enum default", Suit.Clubs, (JsonSerializable.IStreamSerializer s, ref Suit v) => s.SerializeEnum("v", ref v), () => Suit.Hearts);
		Case("enum flags", Access.Read | Access.Admin, (JsonSerializable.IStreamSerializer s, ref Access v) => s.SerializeEnum("v", ref v));
		Case("enum with converters", Suit.Hearts, (JsonSerializable.IStreamSerializer s, ref Suit v) =>
			s.SerializeEnum("v", ref v, suit => suit.ToString().ToLowerInvariant(), text => (Suit)Enum.Parse(typeof(Suit), text, true)));
		Case("bitfield", Access.Read | Access.Admin, (JsonSerializable.IStreamSerializer s, ref Access v) => s.SerializeBitfield("v", ref v));
		Case("bitfield none", Access.None, (JsonSerializable.IStreamSerializer s, ref Access v) => s.SerializeBitfield("v", ref v), () => Access.Write);

		// ---- SetValue and GetValue
		Case("set value", "text", (JsonSerializable.IStreamSerializer s, ref string v) =>
		{
			if (s.isSaving)
			{
				s.SetValue("v", v);
				return true;
			}

			v = s.HasKey("v") ? s.GetValue("v") as string : null;
			return s.HasKey("v");
		});

		// ---- reading data that does not match the field
		Load("load missing key int", "{}", 9, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("v", ref v));
		Load("load missing key string", "{}", "before", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Load("load missing key object", "{}", new Child("before", 1), (JsonSerializable.IStreamSerializer s, ref Child v) => s.Serialize("v", ref v));
		Load("load missing key list", "{}", new List<int> { 9 }, (JsonSerializable.IStreamSerializer s, ref List<int> v) => s.SerializeList("v", ref v));
		Load("load missing key dictionary", "{}", new Dictionary<string, int> { { "before", 9 } }, (JsonSerializable.IStreamSerializer s, ref Dictionary<string, int> v) => s.SerializeDictionary("v", ref v));
		Load("load null into int", "{\"v\":null}", 9, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("v", ref v));
		Load("load null into string", "{\"v\":null}", "before", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Load("load null into int?", "{\"v\":null}", (int?)9, (JsonSerializable.IStreamSerializer s, ref int? v) => s.Serialize("v", ref v));
		Load("load null into object", "{\"v\":null}", new Child("before", 1), (JsonSerializable.IStreamSerializer s, ref Child v) => s.Serialize("v", ref v));
		Load("load null into list", "{\"v\":null}", new List<int> { 9 }, (JsonSerializable.IStreamSerializer s, ref List<int> v) => s.SerializeList("v", ref v));
		Load("load fraction into int", "{\"v\":1.9}", 9, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("v", ref v));
		Load("load too large into int", "{\"v\":3000000000}", 9, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("v", ref v));
		Load("load text into int", "{\"v\":\"12\"}", 9, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("v", ref v));
		Load("load text into int not a number", "{\"v\":\"twelve\"}", 9, (JsonSerializable.IStreamSerializer s, ref int v) => s.Serialize("v", ref v));
		Load("load text into long", "{\"v\":\"12\"}", 9L, (JsonSerializable.IStreamSerializer s, ref long v) => s.Serialize("v", ref v));
		Load("load text into double", "{\"v\":\"1.5\"}", 9d, (JsonSerializable.IStreamSerializer s, ref double v) => s.Serialize("v", ref v));
		Load("load text into bool", "{\"v\":\"true\"}", false, (JsonSerializable.IStreamSerializer s, ref bool v) => s.Serialize("v", ref v));
		Load("load number into bool", "{\"v\":1}", false, (JsonSerializable.IStreamSerializer s, ref bool v) => s.Serialize("v", ref v));
		Load("load number into string", "{\"v\":12}", "before", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Load("load bool into string", "{\"v\":true}", "before", (JsonSerializable.IStreamSerializer s, ref string v) => s.Serialize("v", ref v));
		Load("load whole into float", "{\"v\":2}", 9f, (JsonSerializable.IStreamSerializer s, ref float v) => s.Serialize("v", ref v));
		Load("load whole into double", "{\"v\":2}", 9d, (JsonSerializable.IStreamSerializer s, ref double v) => s.Serialize("v", ref v));
		Load("load negative into ulong", "{\"v\":-1}", 9UL, (JsonSerializable.IStreamSerializer s, ref ulong v) => s.Serialize("v", ref v));
		Load("load text into Guid not a guid", "{\"v\":\"nope\"}", Guid.Empty, (JsonSerializable.IStreamSerializer s, ref Guid v) => s.Serialize("v", ref v));
		Load("load text into DateTime not a date", "{\"v\":\"nope\"}", new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc), (JsonSerializable.IStreamSerializer s, ref DateTime v) => s.Serialize("v", ref v));
		Load("load number into object", "{\"v\":12}", new Child("before", 1), (JsonSerializable.IStreamSerializer s, ref Child v) => s.Serialize("v", ref v));
		Load("load list into object", "{\"v\":[1]}", new Child("before", 1), (JsonSerializable.IStreamSerializer s, ref Child v) => s.Serialize("v", ref v));
		Load("load object into list", "{\"v\":{\"a\":1}}", new List<int> { 9 }, (JsonSerializable.IStreamSerializer s, ref List<int> v) => s.SerializeList("v", ref v));
		Load("load text list into int list", "{\"v\":[\"a\",\"b\"]}", new List<int> { 9 }, (JsonSerializable.IStreamSerializer s, ref List<int> v) => s.SerializeList("v", ref v));
		Load("load mixed list into int list", "{\"v\":[1,2.5,true]}", new List<int>(), (JsonSerializable.IStreamSerializer s, ref List<int> v) => s.SerializeList("v", ref v));
		Load("load enum by name", "{\"v\":\"hearts\"}", Suit.Clubs, (JsonSerializable.IStreamSerializer s, ref Suit v) => s.SerializeEnum("v", ref v));
		Load("load enum by number", "{\"v\":2}", Suit.Clubs, (JsonSerializable.IStreamSerializer s, ref Suit v) => s.SerializeEnum("v", ref v));
		Load("load enum unknown name", "{\"v\":\"diamonds\"}", Suit.Hearts, (JsonSerializable.IStreamSerializer s, ref Suit v) => s.SerializeEnum("v", ref v));
		Load("load enum list by name", "{\"v\":[\"Hearts\",\"Spades\"]}", new List<Suit>(), (JsonSerializable.IStreamSerializer s, ref List<Suit> v) => s.SerializeList("v", ref v));
		Load("load enum list by number", "{\"v\":[1,2]}", new List<Suit>(), (JsonSerializable.IStreamSerializer s, ref List<Suit> v) => s.SerializeList("v", ref v));
		Load("load Color missing", "{}", new Color(1f, 1f, 1f, 1f), (JsonSerializable.IStreamSerializer s, ref Color v) => s.Serialize("v", ref v));
		Load("load Color three values", "{\"v\":[0.1,0.2,0.3]}", new Color(1f, 1f, 1f, 1f), (JsonSerializable.IStreamSerializer s, ref Color v) => s.Serialize("v", ref v));
		Load("load Vector2 missing", "{}", new Vector2(9f, 9f), (JsonSerializable.IStreamSerializer s, ref Vector2 v) => s.Serialize("v", ref v));
		Load("load Vector3 two values", "{\"v\":[1,2]}", new Vector3(9f, 9f, 9f), (JsonSerializable.IStreamSerializer s, ref Vector3 v) => s.Serialize("v", ref v));
		Load("load Rect whole numbers", "{\"v\":[1,2,3,4]}", new Rect(), (JsonSerializable.IStreamSerializer s, ref Rect v) => s.Serialize("v", ref v));
		Load("load Gradient missing", "{}", new Gradient(), (JsonSerializable.IStreamSerializer s, ref Gradient v) => s.Serialize("v", ref v));
		Load("load partial object into null", "{\"v\":{\"partial\":true,\"id\":4,\"name\":\"x\"}}", (Child)null, (JsonSerializable.IStreamSerializer s, ref Child v) => s.Serialize("v", ref v));
		Load("load nested json from object", "{\"v\":{\"a\":[1,{\"b\":null}]}}", (JsonString)null, (JsonSerializable.IStreamSerializer s, ref JsonString v) => s.SerializeNestedJson("v", ref v));
		Load("load nested json from text", "{\"v\":\"plain\"}", (JsonString)null, (JsonSerializable.IStreamSerializer s, ref JsonString v) => s.SerializeNestedJson("v", ref v));

		// ---- list modes
		const string update = "{\"v\":[{\"id\":2,\"label\":\"two changed\"},{\"id\":3,\"label\":\"three\",\"amount\":30}]}";
		foreach (var mode in new[] { JsonSerializable.ListMode.kReplace, JsonSerializable.ListMode.kMerge, JsonSerializable.ListMode.kSoftReplace, JsonSerializable.ListMode.kRead })
		{
			Load("list mode " + mode + " / identifiable list", update,
				new List<Entry> { new Entry(1, "one", 10), new Entry(2, "two", 20) },
				(JsonSerializable.IStreamSerializer s, ref List<Entry> v) => s.SerializeList("v", ref v), mode);
			Load("list mode " + mode + " / known list", update,
				new List<Entry> { new Entry(1, "one", 10), new Entry(2, "two", 20) },
				(JsonSerializable.IStreamSerializer s, ref List<Entry> v) => s.SerializeKnownList("v", ref v), mode);
			Load("list mode " + mode + " / array", update,
				new[] { new Entry(1, "one", 10), new Entry(2, "two", 20) },
				(JsonSerializable.IStreamSerializer s, ref Entry[] v) => s.SerializeArray("v", ref v), mode);
			Load("list mode " + mode + " / linked list", "{\"v\":[{\"id\":2,\"label\":\"two changed\"},{\"id\":3,\"label\":\"three\"}]}",
				new LinkedList<PooledEntry>(new[] { new PooledEntry { id = 1, label = "one" }, new PooledEntry { id = 2, label = "two" } }),
				(JsonSerializable.IStreamSerializer s, ref LinkedList<PooledEntry> v) => s.SerializeILL("v", ref v), mode);
			Load("list mode " + mode + " / plain list", "{\"v\":[2,3]}", new List<int> { 1, 2 },
				(JsonSerializable.IStreamSerializer s, ref List<int> v) => s.SerializeList("v", ref v), mode);
			Load("list mode " + mode + " / list of objects without id", "{\"v\":[{\"name\":\"b\",\"count\":2}]}",
				new List<Child> { new Child("a", 1) },
				(JsonSerializable.IStreamSerializer s, ref List<Child> v) => s.SerializeList("v", ref v), mode);
			Load("list mode " + mode + " / dictionary", "{\"v\":{\"b\":20,\"c\":3}}",
				new Dictionary<string, int> { { "a", 1 }, { "b", 2 } },
				(JsonSerializable.IStreamSerializer s, ref Dictionary<string, int> v) => s.SerializeDictionary("v", ref v), mode);
			Load("list mode " + mode + " / dictionary of objects", "{\"v\":{\"b\":{\"count\":20},\"c\":{\"name\":\"c\"}}}",
				new Dictionary<string, Child> { { "a", new Child("a", 1) }, { "b", new Child("b", 2) } },
				(JsonSerializable.IStreamSerializer s, ref Dictionary<string, Child> v) => s.SerializeDictionary("v", ref v), mode);
			Load("list mode " + mode + " / object", "{\"v\":{\"count\":20}}", new Child("a", 1),
				(JsonSerializable.IStreamSerializer s, ref Child v) => s.Serialize("v", ref v), mode);
		}

		_golden.Verify();
	}

	[Test]
	public void WholeDocuments()
	{
		_golden = new GoldenFile("streams-documents.golden.txt");

		var parent = new Parent
		{
			title = "top \"level\"",
			child = new Child("only", 1),
			children = new List<Child> { new Child("a", 1), new Child("b\n", 2) },
			scores = new Dictionary<string, int> { { "x", 1 }, { "y", 2 } }
		};

		_golden.RecordOutcome("ToJson", () => JsonSerializable.ToJson(parent));
		_golden.RecordOutcome("ToSmallerJson", () => JsonSerializable.ToSmallerJson(parent));
		_golden.RecordOutcome("Serialize", () => Describe.Value(JsonSerializable.Serialize(parent)));
		_golden.RecordOutcome("FromJson", () => Describe.Value(JsonSerializable.FromJson<Parent>(JsonSerializable.ToJson(parent))));
		_golden.RecordOutcome("FromJson of ToSmallerJson", () => Describe.Value(JsonSerializable.FromJson<Parent>(JsonSerializable.ToSmallerJson(parent))));
		_golden.RecordOutcome("Copy", () => Describe.Value(parent.Copy()));
		_golden.RecordOutcome("FromJson empty object", () => Describe.Value(JsonSerializable.FromJson<Parent>("{}")));
		_golden.RecordOutcome("FromJson unknown keys", () => Describe.Value(JsonSerializable.FromJson<Parent>("{\"title\":\"t\",\"extra\":[1,2],\"child\":{\"name\":\"n\",\"more\":true}}")));

		foreach (var (name, json) in new[]
		         {
			         ("array", "[1,2]"),
			         ("number", "12"),
			         ("text", "\"x\""),
			         ("null", "null"),
			         ("empty", ""),
			         ("not json", "nope"),
			         ("cut short", "{\"title\":\"t\"")
		         })
		{
			_golden.RecordOutcome("FromJson " + name, () =>
			{
				using var log = new LogCapture();
				var result = JsonSerializable.FromJson<Parent>(json);
				return Describe.Value(result) + log.Suffix();
			});
			_golden.RecordOutcome("FromJson " + name + " / throwOnInvalidJson", () =>
			{
				using var log = new LogCapture();
				var result = JsonSerializable.FromJson<Parent>(json, throwOnInvalidJson: true);
				return Describe.Value(result) + log.Suffix();
			});
		}

		// writing a document that is not an object
		_golden.RecordOutcome("JsonSaveStream array of values", () =>
		{
			using var stream = JsonSerializable.JsonSaveStream.Spawn();
			stream.Init(JsonSerializable.JsonSaveStream.JsonType.Array);
			var one = 1;
			var text = "two";
			stream.Serialize("ignored", ref one);
			stream.Serialize("ignored", ref text);
			stream.Conclude();
			return stream.ToString();
		});
		_golden.RecordOutcome("JsonSaveStream no wrapper", () =>
		{
			using var stream = JsonSerializable.JsonSaveStream.Spawn();
			stream.Init();
			var one = 1;
			var text = "two";
			stream.Serialize("a", ref one);
			stream.Serialize("b", ref text);
			stream.Conclude();
			return stream.ToString();
		});
		_golden.RecordOutcome("JsonSaveStream empty object", () =>
		{
			using var stream = JsonSerializable.JsonSaveStream.Spawn();
			stream.Init(JsonSerializable.JsonSaveStream.JsonType.Object);
			stream.Conclude();
			return stream.ToString();
		});

		// deleting, as the gameplay state sync does
		_golden.RecordOutcome("Delete entries by id", () =>
		{
			using var log = new LogCapture();
			var list = new EntryList { entries = { new Entry(1, "one", 10), new Entry(2, "two", 20), new Entry(3, "three", 30) } };
			var data = Json.Deserialize("{\"entries\":[{\"id\":2},{\"id\":9}]}") as IDictionary<string, object>;
			JsonSerializable.Delete(list, data);
			return Describe.Value(list.entries) + log.Suffix();
		});
		_golden.RecordOutcome("Delete nothing", () =>
		{
			using var log = new LogCapture();
			var list = new EntryList { entries = { new Entry(1, "one", 10) } };
			JsonSerializable.Delete(list, new Dictionary<string, object>());
			return Describe.Value(list.entries) + log.Suffix();
		});

		_golden.Verify();
	}
}
