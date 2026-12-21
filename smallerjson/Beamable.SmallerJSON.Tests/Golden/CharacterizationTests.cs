using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Beamable.SmallerJSON.Tests.Golden;

/// <summary>
/// These tests do not say what the library should do. They record what it does, in the
/// .golden.txt files next to this file, so that internal changes can be shown to change no output.
/// Some of the recorded outputs are surprising, or wrong; they are recorded all the same.
///
/// The tests run under the invariant culture. Parts of the library format and parse numbers with
/// the current culture (see <see cref="CultureSensitivityTests"/>), and the recorded output must
/// not depend on the machine.
/// </summary>
[SetCulture("")]
public class CharacterizationTests
{
	// "\uD83D\uDE00" is one emoji as a surrogate pair. The escapes are spelled out, so that this
	// source file stays ASCII.
	private const string EMOJI = "\uD83D\uDE00";

	private static readonly (string name, string json)[] Documents =
	{
		// literals
		("literal null", "null"),
		("literal true", "true"),
		("literal false", "false"),
		("literal True", "True"),
		("literal NULL", "NULL"),
		("literal nul", "nul"),
		("literal NaN", "NaN"),
		("literal Infinity", "Infinity"),
		("literal -Infinity", "-Infinity"),

		// numbers
		("number zero", "0"),
		("number negative zero", "-0"),
		("number int", "42"),
		("number negative int", "-42"),
		("number long max", "9223372036854775807"),
		("number long min", "-9223372036854775808"),
		("number above long max", "9223372036854775808"),
		("number ulong max", "18446744073709551615"),
		("number 30 digits", "123456789012345678901234567890"),
		("number decimal", "1.5"),
		("number decimal zero fraction", "1.0"),
		("number small decimal", "0.1"),
		("number many decimals", "3.141592653589793238462643383279"),
		("number exponent", "1e5"),
		("number exponent upper plus", "1E+5"),
		("number exponent negative", "-1.5e-3"),
		("number exponent too large", "1e400"),
		("number exponent tiny", "1e-400"),
		("number leading zeros", "0123"),
		("number leading plus", "+1"),
		("number leading dot", ".5"),
		("number trailing dot", "5."),
		("number hex", "0x10"),
		("number minus only", "-"),
		("number double minus", "--1"),

		// strings
		("string empty", "\"\""),
		("string plain", "\"hello world\""),
		("string simple escapes", "\"q\\\" b\\\\ s\\/ \\b \\f \\n \\r \\t\""),
		("string unicode escape", "\"\\u0041\\u00e9\\u4e2d\""),
		("string unicode escape upper hex", "\"\\u00E9\\u4E2D\""),
		("string escaped surrogate pair", "\"\\ud83d\\ude00\""),
		("string escaped lone high surrogate", "\"\\ud83d\""),
		("string escaped lone low surrogate", "\"\\ude00\""),
		("string escaped nul", "\"a\\u0000b\""),
		("string raw two byte", "\"caf\u00e9\""),
		("string raw three byte", "\"\u4e2d\u6587\""),
		("string raw four byte", "\"" + EMOJI + "\""),
		("string raw tab", "\"a\tb\""),
		("string raw newline", "\"a\nb\""),
		("string unknown escape", "\"a\\xb\""),
		("string short unicode escape", "\"\\u12\""),
		("string bad unicode escape", "\"\\uZZZZ\""),
		("string unterminated", "\"abc"),
		("string unterminated escape", "\"abc\\"),
		("string single quotes", "'abc'"),
		("string looks like number", "\"123\""),
		("string with structure characters", "\"{[,:]}\""),

		// strings: plain runs next to escapes, which is where the scanning loops change state
		("string only escape", "\"\\n\""),
		("string starts with escape", "\"\\nabc\""),
		("string ends with escape", "\"abc\\n\""),
		("string escaped quote at end", "\"abc\\\"\""),
		("string escape then long run", "\"a\\nbcdefghijklmnopqrstuvwxyz0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ\""),
		("string long run then escape", "\"abcdefghijklmnopqrstuvwxyz0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ\\t\""),
		("string consecutive escapes", "\"\\\\\\\"\\n\\t\\/\\b\\f\\r\""),
		("string escapes between runs", "\"ab\\ncd\\tef\\\\gh\\\"ij\""),
		("string unicode escape then run", "\"\\u0041bcd\""),
		("string run then unicode escape", "\"abc\\u0044\""),
		("string unicode escapes between runs", "\"a\\u0042c\\u0044e\""),
		("string two digit unicode escape after run", "\"ab\\u00\""),
		("string three digit unicode escape after run", "\"ab\\u004\""),
		("string unicode escape cut by end of input", "\"ab\\u0041"),
		("string escape then raw non ascii", "\"\\n\u00e9\u4e2d\""),
		("string raw non ascii then escape", "\"\u00e9\\t" + EMOJI + "x\""),
		("string raw non ascii between escapes", "\"\\n\u00e9\\n\u4e2d\\n\""),
		("string unknown escape between runs", "\"ab\\qcd\\zef\""),
		("string backslash before closing quote of next", "[\"a\\\\\",\"b\"]"),
		("strings in array with escapes", "[\"plain\",\"e\\nscaped\",\"\",\"plain again\",\"\\\"\"]"),
		("object escaped keys and values", "{\"a\\tb\":\"c\\nd\",\"plain\":\"x\",\"\\u0041\":\"\\u0042\"}"),
		("object repeated keys", "[{\"k\":1,\"k\\n\":2},{\"k\":3,\"k\\n\":4},{\"k\":5,\"other\":6}]"),
		("object many distinct keys",
		 "{\"k00\":0,\"k01\":1,\"k02\":2,\"k03\":3,\"k04\":4,\"k05\":5,\"k06\":6,\"k07\":7,\"k08\":8,\"k09\":9,\"k10\":10,\"k11\":11," +
		 "\"k12\":12,\"k13\":13,\"k14\":14,\"k15\":15,\"k16\":16,\"k17\":17,\"k18\":18,\"k19\":19,\"k20\":20,\"k21\":21,\"k22\":22,\"k00\":23}"),

		// numbers and whitespace: where the scan stops
		("number followed by letters", "12abc"),
		("number followed by brace", "[12]"),
		("numbers with exponents in array", "[1e2,-3.5E-2,+4,5e,6.,7-8]"),
		("number then whitespace then close", "[ 1 \t\r\n ]"),
		("long whitespace runs", "{" + new string(' ', 70) + "\"a\"" + new string('\n', 70) + ":" + new string('\t', 70) + "1" + new string('\r', 70) + "}"),
		("whitespace other kinds", "[1,\u000b2,\u00853,\u20284]"),
		("whitespace inside string kept", "\"  a \t b  \""),

		// arrays
		("array empty", "[]"),
		("array empty with space", "[ ]"),
		("array of ints", "[1,2,3]"),
		("array mixed", "[1,\"a\",true,null,1.5,{},[]]"),
		("array nested", "[[1,[2,[3]]],[]]"),
		("array trailing comma", "[1,2,]"),
		("array leading comma", "[,1]"),
		("array double comma", "[1,,2]"),
		("array missing comma", "[1 2]"),
		("array unterminated", "[1,2"),
		("array only close", "]"),
		("array wrong close", "[1}"),

		// objects
		("object empty", "{}"),
		("object empty with space", "{ }"),
		("object one", "{\"a\":1}"),
		("object key order", "{\"z\":1,\"a\":2,\"m\":3}"),
		("object nested", "{\"a\":{\"b\":{\"c\":[1,{\"d\":null}]}}}"),
		("object duplicate keys", "{\"a\":1,\"a\":2}"),
		("object empty key", "{\"\":1}"),
		("object escaped key", "{\"a\\nb\":1,\"\\u0041\":2}"),
		("object unicode key", "{\"caf\u00e9\":1}"),
		("object trailing comma", "{\"a\":1,}"),
		("object missing colon", "{\"a\" 1}"),
		("object missing value", "{\"a\":}"),
		("object missing comma", "{\"a\":1 \"b\":2}"),
		("object unquoted key", "{a:1}"),
		("object number key", "{1:2}"),
		("object single quoted key", "{'a':1}"),
		("object unterminated", "{\"a\":1"),
		("object unterminated after key", "{\"a\""),
		("object only close", "}"),
		("object all value kinds",
		 "{\"s\":\"x\",\"i\":1,\"d\":1.5,\"t\":true,\"f\":false,\"n\":null,\"a\":[],\"o\":{}}"),

		// whitespace and surroundings
		("whitespace everywhere", " \t\r\n{ \"a\" : [ 1 , 2 ] , \"b\" : { } } \r\n"),
		("whitespace only", "   "),
		("empty input", ""),
		("trailing garbage after object", "{} x"),
		("trailing garbage after number", "1 2"),
		("two documents", "{}{}"),
		("line comment", "// c\n1"),
		("block comment", "/* c */ 1"),
		("byte order mark", "\uFEFF{\"a\":1}"),
		("form feed whitespace", "\f1"),
		("non breaking space", "\u00a01"),
	};

	private static IEnumerable<(string name, string json)> AllDocuments()
	{
		foreach (var document in Documents)
		{
			yield return document;
		}

		const int depth = 200;
		yield return ("deep arrays", new string('[', depth) + new string(']', depth));
		yield return ("deep objects", string.Concat(Enumerable.Repeat("{\"a\":", depth)) + "1" + new string('}', depth));

		var longString = new StringBuilder();
		for (var i = 0; i < 5000; i++)
		{
			longString.Append((char)('a' + i % 26));
		}

		yield return ("long string", "\"" + longString + "\"");
	}

	[Test]
	[Timeout(60000)]
	public void ParseString()
	{
		var golden = new GoldenFile("parse-string.golden.txt");
		foreach (var (name, json) in AllDocuments())
		{
			golden.RecordOutcome(name, () => Dump.Tree(Json.Deserialize(json)));
		}

		golden.RecordOutcome("null string", () => Dump.Tree(Json.Deserialize((string)null)));
		golden.Verify();
	}

	[Test]
	[Timeout(60000)]
	public void ParseBytes()
	{
		var golden = new GoldenFile("parse-bytes.golden.txt");
		foreach (var (name, json) in AllDocuments())
		{
			var bytes = new UTF8Encoding(false).GetBytes(json);
			golden.RecordOutcome(name, () => Dump.Tree(Json.Deserialize(bytes)));
		}

		golden.RecordOutcome("null bytes", () => Dump.Tree(Json.Deserialize((byte[])null)));
		golden.RecordOutcome("invalid utf8 in string",
		                     () => Dump.Tree(Json.Deserialize(new byte[] { (byte)'"', 0xC3, 0x28, 0xFF, (byte)'"' })));
		golden.RecordOutcome("truncated utf8 in string",
		                     () => Dump.Tree(Json.Deserialize(new byte[] { (byte)'"', 0xE4, 0xB8, (byte)'"' })));
		golden.Verify();
	}

	[Test]
	[Timeout(60000)]
	public void ParseThenSerialize()
	{
		var golden = new GoldenFile("round-trip.golden.txt");
		foreach (var (name, json) in AllDocuments())
		{
			golden.RecordOutcome(name, () => Json.Serialize(Json.Deserialize(json), new StringBuilder()));
		}

		golden.Verify();
	}

	[Test]
	[Timeout(60000)]
	public void Validate()
	{
		var golden = new GoldenFile("validate.golden.txt");
		foreach (var (name, json) in AllDocuments())
		{
			golden.RecordOutcome(name, () => Json.IsValidJson(json) ? "valid" : "invalid");
		}

		golden.RecordOutcome("null string", () => Json.IsValidJson(null) ? "valid" : "invalid");
		golden.Verify();
	}

	[Test]
	public void Format()
	{
		var golden = new GoldenFile("format.golden.txt");

		// the result is quoted, so that line ends and trailing spaces are visible in the file.
		void Case(string name, Func<string> format) => golden.RecordOutcome(name, () => Dump.Quote(format().Replace("\r\n", "\n")));

		Case("empty object", () => Json.FormatJson("{}"));
		Case("empty array", () => Json.FormatJson("[]"));
		Case("flat object", () => Json.FormatJson("{\"a\":1,\"b\":\"x\"}"));
		Case("nested", () => Json.FormatJson("{\"a\":[1,2,{\"b\":null}],\"c\":{\"d\":true}}"));
		Case("comma inside string", () => Json.FormatJson("{\"a\":\"x,y\"}"));
		Case("brace inside string", () => Json.FormatJson("{\"a\":\"{x}\"}"));
		Case("escaped quote inside string", () => Json.FormatJson("{\"a\":\"x\\\",y\"}"));
		Case("already formatted", () => Json.FormatJson("{\n  \"a\": 1,\n  \"b\": 2\n}"));
		Case("tab indent", () => Json.FormatJson("{\"a\":[1]}", '\t', 1));
		Case("four spaces", () => Json.FormatJson("{\"a\":[1]}", ' ', 4));
		Case("zero indent", () => Json.FormatJson("{\"a\":[1]}", ' ', 0));
		Case("primitive", () => Json.FormatJson("42"));
		Case("empty input", () => Json.FormatJson(""));
		Case("unbalanced close", () => Json.FormatJson("}"));
		Case("null input", () => Json.FormatJson(null));
		golden.Verify();
	}

	[Test]
	public void SerializeValues()
	{
		var golden = new GoldenFile("serialize.golden.txt");

		void Case(string name, Func<object> build) =>
			golden.RecordOutcome(name, () => Json.Serialize(build(), new StringBuilder()));

		// scalars
		Case("null", () => null);
		Case("true", () => true);
		Case("false", () => false);
		Case("int", () => 42);
		Case("int min", () => int.MinValue);
		Case("uint max", () => uint.MaxValue);
		Case("long max", () => long.MaxValue);
		Case("long min", () => long.MinValue);
		Case("ulong max", () => ulong.MaxValue);
		Case("byte", () => (byte)255);
		Case("sbyte", () => (sbyte)-128);
		Case("short", () => (short)-32768);
		Case("ushort", () => (ushort)65535);
		Case("char", () => 'x');
		Case("char quote", () => '"');
		Case("char non ascii", () => '\u00e9');
		Case("float", () => 1.5f);
		Case("float tenth", () => 0.1f);
		Case("float whole", () => 3f);
		Case("float max", () => float.MaxValue);
		Case("float epsilon", () => float.Epsilon);
		Case("float NaN", () => float.NaN);
		Case("float infinity", () => float.PositiveInfinity);
		Case("double", () => 1.5d);
		Case("double tenth", () => 0.1d);
		Case("double whole", () => 3d);
		Case("double third", () => 1d / 3d);
		Case("double large", () => 1e300);
		Case("double small", () => 1e-7);
		Case("double max", () => double.MaxValue);
		Case("double negative zero", () => -0.0d);
		Case("double NaN", () => double.NaN);
		Case("double infinity", () => double.PositiveInfinity);
		Case("double negative infinity", () => double.NegativeInfinity);
		Case("decimal", () => 1.10m);
		Case("decimal precise", () => 0.1234567890123456789012345678m);
		Case("decimal max", () => decimal.MaxValue);
		Case("enum", () => Flavor.Chocolate);
		Case("enum explicit value", () => Flavor.Mint);
		Case("enum undefined value", () => (Flavor)77);

		// strings
		Case("string empty", () => "");
		Case("string plain", () => "hello world");
		Case("string escapes", () => "q\" b\\ s/ \b \f \n \r \t");
		Case("string control characters", () => "\u0000\u0001\u001f\u007f");
		Case("string latin", () => "caf\u00e9");
		Case("string cjk", () => "\u4e2d\u6587");
		Case("string emoji", () => EMOJI);
		Case("string lone surrogate", () => "\ud83d");
		Case("string line separators", () => "\u2028\u2029");
		Case("string printable ascii", () => new string(Enumerable.Range(32, 95).Select(i => (char)i).ToArray()));
		Case("string escape at start", () => "\nabc");
		Case("string escape at end", () => "abc\n");
		Case("string escape in middle of long runs", () => new string('a', 80) + "\"" + new string('b', 80));
		Case("string consecutive escapes", () => "\"\"\\\\\n\n\u0001\u0002");
		Case("string non ascii between runs", () => "abc\u00e9def\u4e2dghi" + EMOJI + "jkl");
		Case("string single quote", () => "\"");
		Case("string single backslash", () => "\\");
		Case("string delete and tilde", () => "~\u007f~");
		Case("string space and unit separator", () => " \u001f ");
		Case("string long plain", () => new string('x', 1000));

		// collections
		Case("array empty", () => new int[0]);
		Case("array ints", () => new[] { 1, 2, 3 });
		Case("array strings with null", () => new[] { "a", null, "b" });
		Case("array jagged", () => new[] { new[] { 1 }, new int[0], new[] { 2, 3 } });
		Case("list objects", () => new List<object> { 1, "a", true, null, 1.5, new List<object>(), new ArrayDict() });
		Case("list of lists", () => new List<List<int>> { new List<int> { 1 }, new List<int>() });
		Case("hash set", () => new HashSet<long> { 3, 1, 2 });
		Case("queue", () => new Queue<string>(new[] { "a", "b" }));
		Case("enumerable", () => Enumerable.Range(0, 3).Select(i => i * 2));
		Case("dictionary", () => new Dictionary<string, object> { { "b", 1 }, { "a", "x" }, { "c", null } });
		Case("dictionary int keys", () => new Dictionary<int, string> { { 2, "two" }, { 1, "one" } });
		Case("dictionary enum keys", () => new Dictionary<Flavor, int> { { Flavor.Mint, 1 } });
		Case("dictionary key needs escape", () => new Dictionary<string, int> { { "a\"b\n", 1 } });
		Case("dictionary empty", () => new Dictionary<string, object>());
		Case("array dict order", () => new ArrayDict { { "z", 1 }, { "a", 2 }, { "m", new ArrayDict { { "k", null } } } });
		Case("value tuple", () => (1, "two"));
		Case("anonymous type", () => new { a = 1, b = "two" });
		Case("nullable with value", () => (int?)5);

		// classes
		Case("scalars default", () => new Scalars());
		Case("scalars set", () => new Scalars
		{
			text = "t\"x",
			number = -7,
			big = long.MaxValue,
			single = 0.25f,
			precise = 1d / 3d,
			money = 12.50m,
			flag = true,
			flavor = Flavor.Mint,
			letter = 'z'
		});
		Case("field rules", () => new FieldRules());
		Case("field rules with delegate unset", () => new FieldRules { AutoProperty = "changed", MarkedAutoProperty = "changed" });
		Case("base rules", () => new BaseRules());
		Case("derived rules", () => new DerivedRules());
		Case("hiding rules", () => new HidingRules());
		Case("struct", () => new PointStruct { x = 1, y = 2 });
		Case("outer default", () => new Outer());
		Case("outer filled", BuildOuter);
		Case("linked nodes", () => new LinkedNode { value = 1, next = new LinkedNode { value = 2 } });
		Case("unity types", () => new HoldsUnityTypes { v2 = new Vector2(1.5f, -2f), v3 = new Vector3(1, 2, 3), color = new Color(0.1f, 0.2f, 0.3f, 1f) });
		Case("vector2 direct", () => new Vector2(1, 2));
		Case("list of classes", () => new List<Inner> { new Inner { id = 1, label = "a" }, null, new Inner() });
		Case("dictionary of classes", () => new Dictionary<string, Inner> { { "k", new Inner { id = 1 } } });

		// raw json
		Case("raw json direct", () => new RawJsonProvider { Json = "{\"pre\":[1,2]}" });
		Case("raw json non ascii", () => new RawJsonProvider { Json = "{\"k\":\"caf\u00e9\n\"}" });
		Case("raw json in class", () => new HoldsRawJson { raw = new RawJsonHolder { json = "{\"x\":1}" } });
		Case("raw json null provider in class", () => new HoldsRawJson());
		Case("raw json null text", () => new RawJsonProvider());
		Case("raw json in list", () => new List<object> { new RawJsonProvider { Json = "1" }, new RawJsonProvider { Json = "[]" } });
		Case("raw json keeps quotes and backslashes", () => new RawJsonProvider { Json = "{\"a\":\"b\\\"c\\\\\"}" });
		Case("raw json control characters between runs", () => new RawJsonProvider { Json = "[1,\t2,\r\n3,\u007f4]" });
		Case("raw json empty", () => new RawJsonProvider { Json = "" });
		Case("raw json non ascii at both ends", () => new RawJsonProvider { Json = "\u00e9[1]\u00e9" });

		// semantic types have no special case when written
		Case("semantic types", () => new HoldsSemantics { id = new LongOrStringId(5), count = new LongOnlyId(6), name = new StringName("n") });

		golden.Verify();
	}

	private static object BuildOuter()
	{
		return new Outer
		{
			name = "outer",
			inner = new Inner { id = 1, label = "one" },
			inners = new List<Inner> { new Inner { id = 2, label = "two" }, null },
			innerArray = new[] { new Inner { id = 3 } },
			innerMap = new Dictionary<string, Inner> { { "four", new Inner { id = 4, label = "four" } } },
			counts = new Dictionary<string, int> { { "a", 1 }, { "b", 2 } },
			maybe = 9,
			grid = new List<List<int>> { new List<int> { 1, 2 }, new List<int> { 3 } },
			anything = new List<object> { 1L, "x" },
			point = new PointStruct { x = 5, y = 6 },
			flavors = new[] { Flavor.Vanilla, Flavor.Mint }
		};
	}

	[Test]
	public void SerializeReusesTheBuilder()
	{
		var builder = new StringBuilder("left over");
		Assert.AreEqual("[1]", Json.Serialize(new[] { 1 }, builder));
		Assert.AreEqual("[1]", builder.ToString(), "the builder holds the output, and what it held before is dropped");
		Assert.AreEqual("{\"id\":2,\"label\":\"\"}", Json.Serialize(new Inner { id = 2, label = "" }, builder));
		Assert.AreEqual("null", Json.Serialize(null, null));
	}

	[Test]
	public void DeserializeTyped()
	{
		var golden = new GoldenFile("deserialize-typed.golden.txt");

		void Case<T>(string name, string json) =>
			golden.RecordOutcome(name, () => Dump.Graph(Json.Deserialize<T>(json)));

		// top level values
		Case<int>("int", "5");
		Case<int>("int from decimal", "5.7");
		Case<int>("int from string", "\"12\"");
		Case<int>("int from bad string", "\"x\"");
		Case<int>("int from null", "null");
		Case<int>("int overflow", "3000000000");
		Case<long>("long", "5");
		Case<long>("long from decimal", "5.5");
		Case<float>("float", "1.5");
		Case<float>("float from int", "2");
		Case<double>("double from int", "2");
		Case<decimal>("decimal", "1.25");
		Case<bool>("bool", "true");
		Case<bool>("bool from number", "1");
		Case<bool>("bool from string", "\"true\"");
		Case<string>("string", "\"x\"");
		Case<string>("string from number", "12");
		Case<string>("string from decimal", "1.50");
		Case<string>("string from bool", "true");
		Case<string>("string from null", "null");
		Case<string>("string from object", "{\"a\":1}");
		Case<char>("char from string", "\"x\"");
		Case<short>("short", "5");
		Case<byte>("byte", "5");
		Case<uint>("uint", "5");
		Case<ulong>("ulong", "5");
		Case<int?>("nullable int", "5");
		Case<int?>("nullable int from null", "null");
		Case<Flavor>("enum from number", "10");
		Case<Flavor>("enum from name", "\"Mint\"");
		Case<Flavor>("enum from lower case name", "\"chocolate\"");
		Case<Flavor>("enum from unknown name", "\"Lemon\"");
		Case<Flavor>("enum from undefined number", "77");
		Case<Flavor>("enum from decimal", "1.0");
		Case<Flavor>("enum from null", "null");
		Case<object>("object from object", "{\"a\":[1]}");
		Case<object>("object from number", "1");
		Case<object>("object from null", "null");
		Case<ArrayDict>("array dict", "{\"a\":{\"b\":1}}");
		Case<ArrayDict>("array dict from list", "[1]");

		// collections
		Case<List<int>>("list of int", "[1,2,3]");
		Case<List<int>>("list of int from null", "null");
		Case<List<int>>("list of int from object", "{}");
		Case<List<int>>("list of int from number", "1");
		Case<List<int>>("list of int with null element", "[1,null]");
		Case<List<string>>("list of string with null element", "[\"a\",null]");
		Case<List<object>>("list of object", "[1,\"a\",{\"b\":2}]");
		Case<int[]>("array of int", "[1,2,3]");
		Case<int[]>("array of int from null", "null");
		Case<long[]>("array of long", "[1,2]");
		Case<double[]>("array of double from ints", "[1,2]");
		Case<string[]>("array of string", "[\"a\",\"b\"]");
		Case<int[][]>("jagged array", "[[1],[],[2,3]]");
		Case<List<List<string>>>("list of lists", "[[\"a\"],[]]");
		Case<Inner[]>("array of class", "[{\"id\":1,\"label\":\"a\"},null,{}]");
		Case<List<Inner>>("list of class", "[{\"id\":1,\"label\":\"a\"},null,{}]");
		Case<Dictionary<string, int>>("dictionary of int", "{\"a\":1,\"b\":2}");
		Case<Dictionary<string, Inner>>("dictionary of class", "{\"a\":{\"id\":1},\"b\":null}");
		Case<Dictionary<string, List<int>>>("dictionary of lists", "{\"a\":[1],\"b\":[]}");
		Case<Dictionary<string, object>>("dictionary of object", "{\"a\":1,\"b\":{\"c\":2}}");
		Case<Dictionary<string, int>>("dictionary from null", "null");
		Case<Dictionary<string, int>>("dictionary from list", "[1]");
		Case<Dictionary<int, string>>("dictionary with int keys", "{\"1\":\"a\"}");
		Case<HashSet<int>>("hash set", "[1,2]");
		Case<IList<int>>("interface list", "[1,2]");
		Case<IDictionary<string, int>>("interface dictionary", "{\"a\":1}");

		// classes
		Case<Scalars>("scalars all present",
		              "{\"text\":\"t\",\"number\":1,\"big\":9223372036854775807,\"single\":1.5,\"precise\":0.1,\"money\":2.5,\"flag\":true,\"flavor\":1}");
		Case<Scalars>("scalars char", "{\"letter\":\"q\"}");
		Case<Scalars>("scalars empty object", "{}");
		Case<Scalars>("scalars explicit nulls", "{\"text\":null,\"number\":null,\"flag\":null,\"flavor\":null}");
		Case<Scalars>("scalars from null", "null");
		Case<Scalars>("scalars from list", "[]");
		Case<Scalars>("scalars from number", "1");
		Case<Scalars>("scalars from string", "\"x\"");
		Case<Scalars>("scalars unknown keys", "{\"nope\":1,\"number\":2,\"Number\":3}");
		Case<Scalars>("scalars loose types", "{\"text\":5,\"number\":\"6\",\"single\":7,\"precise\":\"8.5\",\"flag\":\"true\",\"flavor\":\"mint\"}");
		Case<Scalars>("scalars wrong type for int", "{\"number\":{}}");
		Case<Scalars>("scalars char from long string", "{\"letter\":\"xy\"}");
		Case<FieldRules>("field rules empty object", "{}");
		Case<FieldRules>("field rules every name",
		                 "{\"publicField\":\"1\",\"privatePlain\":\"2\",\"privateMarked\":\"3\",\"publicNonSerialized\":\"4\"," +
		                 "\"privateNonSerialized\":\"5\",\"markedAndNonSerialized\":\"6\",\"protectedField\":\"7\",\"internalField\":\"8\"," +
		                 "\"readonlyField\":\"9\",\"staticField\":\"10\",\"constField\":\"11\",\"AutoProperty\":\"12\"," +
		                 "\"<AutoProperty>k__BackingField\":\"13\",\"MarkedAutoProperty\":\"14\",\"<MarkedAutoProperty>k__BackingField\":\"15\"," +
		                 "\"ComputedProperty\":\"16\",\"SomeEvent\":null,\"callback\":null}");
		Case<BaseRules>("base rules every name",
		                "{\"basePublic\":\"1\",\"baseProtected\":\"2\",\"baseInternal\":\"3\",\"basePrivate\":\"4\",\"basePrivateMarked\":\"5\"," +
		                "\"<BaseMarkedAuto>k__BackingField\":\"6\"}");
		Case<DerivedRules>("derived rules every name",
		                   "{\"basePublic\":\"1\",\"baseProtected\":\"2\",\"baseInternal\":\"3\",\"basePrivate\":\"4\",\"basePrivateMarked\":\"5\"," +
		                   "\"<BaseMarkedAuto>k__BackingField\":\"6\",\"derivedPublic\":\"7\",\"derivedPrivate\":\"8\"}");
		Case<DerivedRules>("derived rules empty object", "{}");
		Case<HidingRules>("hiding rules", "{\"basePublic\":\"1\"}");
		Case<PointStruct>("struct", "{\"x\":1,\"y\":2,\"hidden\":3}");
		Case<PointStruct>("struct from null", "null");
		Case<PointStruct>("struct empty object", "{}");
		Case<Outer>("outer empty object", "{}");
		Case<Outer>("outer explicit nulls",
		            "{\"name\":null,\"inner\":null,\"inners\":null,\"innerArray\":null,\"innerMap\":null,\"counts\":null,\"maybe\":null," +
		            "\"grid\":null,\"anything\":null,\"point\":null,\"flavors\":null}");
		Case<Outer>("outer filled",
		            "{\"name\":\"outer\",\"inner\":{\"id\":1,\"label\":\"one\"},\"inners\":[{\"id\":2,\"label\":\"two\"},null]," +
		            "\"innerArray\":[{\"id\":3}],\"innerMap\":{\"four\":{\"id\":4,\"label\":\"four\"}},\"counts\":{\"a\":1,\"b\":2}," +
		            "\"maybe\":9,\"grid\":[[1,2],[3]],\"anything\":[1,\"x\"],\"point\":{\"x\":5,\"y\":6},\"flavors\":[0,\"Mint\"]}");
		Case<Outer>("outer anything is object", "{\"anything\":{\"k\":1.5}}");
		Case<Outer>("outer inner is list", "{\"inner\":[]}");
		Case<Outer>("outer inners is object", "{\"inners\":{}}");
		Case<LinkedNode>("linked nodes", "{\"value\":1,\"next\":{\"value\":2,\"next\":{\"value\":3}}}");
		Case<LinkedNode>("linked nodes default depth", "{}");
		Case<HoldsAbstract>("abstract field missing", "{}");
		Case<HoldsAbstract>("abstract field present", "{\"thing\":{\"a\":1}}");
		Case<HoldsInterfaceList>("interface list field missing", "{}");
		Case<HoldsInterfaceList>("interface list field present", "{\"list\":[1]}");
		Case<HoldsInterfaceDictionary>("interface dictionary field missing", "{}");
		Case<HoldsInterfaceDictionary>("interface dictionary field present", "{\"map\":{\"a\":1}}");
		Case<HoldsNoDefaultConstructor>("no default constructor field missing", "{}");
		Case<HoldsNoDefaultConstructor>("no default constructor field present", "{\"item\":{\"a\":1}}");
		Case<NoDefaultConstructor>("no default constructor", "{\"a\":1}");
		Case<AbstractThing>("abstract class", "{\"a\":1}");
		Case<HoldsHashSet>("hash set field missing", "{}");
		Case<HoldsHashSet>("hash set field present", "{\"set\":[1]}");
		Case<HoldsIntKeyDictionary>("int key dictionary field missing", "{}");
		Case<HoldsIntKeyDictionary>("int key dictionary field present", "{\"map\":{\"1\":\"a\"}}");
		Case<HoldsUnityTypes>("unity types", "{\"v2\":{\"x\":1.5,\"y\":-2},\"v3\":{\"x\":1,\"y\":2,\"z\":3},\"color\":{\"r\":0.1,\"g\":0.2,\"b\":0.3,\"a\":1}}");
		Case<HoldsUnityTypes>("unity types missing", "{}");
		Case<HoldsRawJson>("raw json holder", "{\"before\":\"x\",\"raw\":{\"json\":\"{}\"},\"after\":\"y\"}");
		Case<RawJsonProvider>("raw json provider", "{\"Json\":\"[1]\"}");

		// semantic types
		Case<LongOrStringId>("semantic long or string from number", "5");
		Case<LongOrStringId>("semantic long or string from string", "\"0005\"");
		Case<LongOrStringId>("semantic long or string from decimal", "5.5");
		Case<LongOrStringId>("semantic long or string from null", "null");
		Case<LongOrStringId>("semantic long or string from object", "{\"number\":5}");
		Case<LongOnlyId>("semantic long only from number", "5");
		Case<LongOnlyId>("semantic long only from string", "\"42\"");
		Case<LongOnlyId>("semantic long only from bad string", "\"abc\"");
		Case<LongOnlyId>("semantic long only from bool", "true");
		Case<StringName>("semantic string from string", "\"n\"");
		Case<StringName>("semantic string from number", "5");
		Case<StringName>("semantic string from list", "[1]");
		Case<LongOnlyId?>("semantic nullable from number", "5");
		Case<HoldsSemantics>("semantics in class", "{\"id\":\"7\",\"count\":8,\"name\":\"n\",\"counts\":[1,\"2\"]}");
		Case<HoldsSemantics>("semantics missing in class", "{}");

		golden.RecordOutcome("null json", () => Dump.Graph(Json.Deserialize<Scalars>(null)));
		golden.RecordOutcome("null target type", () => Dump.Graph(Json.Deserialize("{}", null)));
		golden.RecordOutcome("invalid json", () => Dump.Graph(Json.Deserialize<Scalars>("{\"number\":")));
		golden.RecordOutcome("empty json", () => Dump.Graph(Json.Deserialize<Scalars>("")));
		golden.Verify();
	}

	[Test]
	public void Callbacks()
	{
		var golden = new GoldenFile("callbacks.golden.txt");

		void Case(string name, Func<string> run)
		{
			CallbackRecorder.Log.Clear();
			golden.RecordOutcome(name, () =>
			{
				var result = run();
				return result + "\n" + string.Join("\n", CallbackRecorder.Log);
			});
		}

		CallbackRecorder Tree() => new CallbackRecorder
		{
			name = "root",
			value = 1,
			child = new CallbackRecorder { name = "child", value = 2 },
			children = new List<CallbackRecorder>
			{
				new CallbackRecorder { name = "first", value = 3 },
				new CallbackRecorder { name = "second", value = 4 }
			}
		};

		Case("serialize single", () => Json.Serialize(new CallbackRecorder { name = "only", value = 5 }, new StringBuilder()));
		Case("serialize tree", () => Json.Serialize(Tree(), new StringBuilder()));
		Case("serialize in list", () => Json.Serialize(new List<CallbackRecorder> { new CallbackRecorder { name = "a" }, new CallbackRecorder { name = "b" } }, new StringBuilder()));
		Case("serialize in dictionary", () => Json.Serialize(new Dictionary<string, CallbackRecorder> { { "k", new CallbackRecorder { name = "a" } } }, new StringBuilder()));
		Case("serialize callback list", () => Json.Serialize(new CallbackList { 1, 2 }, new StringBuilder()));
		Case("deserialize single", () => Dump.Graph(Json.Deserialize<CallbackRecorder>("{\"name\":\"only\",\"value\":5,\"computed\":\"c\"}")));
		Case("deserialize tree", () => Dump.Graph(Json.Deserialize<CallbackRecorder>(
			                                          "{\"name\":\"root\",\"value\":1,\"child\":{\"name\":\"child\",\"value\":2,\"child\":null,\"children\":[]}," +
			                                          "\"children\":[{\"name\":\"first\",\"child\":null},{\"name\":\"second\",\"child\":null}]}")));
		Case("deserialize missing child", () => Dump.Graph(Json.Deserialize<LinkedCallback>("{\"name\":\"root\"}")));
		Case("deserialize callback list", () => Dump.Graph(Json.Deserialize<CallbackList>("[1,2,3]")));
		Case("deserialize list of recorders", () => Dump.Graph(Json.Deserialize<List<CallbackRecorder>>("[{\"name\":\"a\",\"child\":null},{\"name\":\"b\",\"child\":null}]")));
		golden.Verify();
	}

	/// <summary>
	/// One level of nesting, so the defaults made for a missing field stay small.
	/// </summary>
	public class LinkedCallback : ISerializationCallbackReceiver
	{
		public string name;
		public Inner inner;

		public void OnBeforeSerialize()
		{
			CallbackRecorder.Log.Add("before:" + name);
		}

		public void OnAfterDeserialize()
		{
			CallbackRecorder.Log.Add($"after:{name}:inner={(inner == null ? "null" : "set")}");
		}
	}
}
