#nullable disable
using Beamable.Common;
using Beamable.Common.Content;
using Beamable.Common.Content.Serialization;
using Beamable.Common.Inventory;
using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace tests.ContentSerializerTests;

/// <summary>
/// Pins down what the content serializer writes and reads, case by case, in a checked-in file.
///
/// Content checksums are made from the JSON that the serializer writes. A change of one character
/// in that JSON makes every content object of a game look modified. So the file was recorded from
/// the serializer before its writing and reading code was reworked, and the reworked code must
/// give the same file.
///
/// To record the file again after an intended change, run with BEAM_UPDATE_GOLDEN=1 and review the diff.
/// </summary>
[NonParallelizable]
[SetCulture("")]
public class ContentSerializerGoldenTests
{
	private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

	private object _previousCache;
	private FieldInfo _cacheField;
	private IDebug _previousDebug;
	private Probe _probe;

	/// <summary>
	/// The serializer reports a field it cannot read through UnityEngine.Debug, which has no
	/// receiver in a test run and would throw. This one keeps the messages.
	/// </summary>
	private class QuietDebug : IDebug
	{
		public readonly List<string> errors = new List<string>();

		public void Assert(bool assertion) { }
		public void Log(string info) { }
		public void Log(string info, params object[] args) { }
		public void LogWarning(string warning) { }
		public void LogWarning(string warning, params object[] args) { }
		public void LogException(Exception ex) => errors.Add(ex.ToString());
		public void LogError(Exception ex) => errors.Add(ex.ToString());
		public void LogError(string error) => errors.Add(error);
		public void LogError(string error, params object[] args) => errors.Add(error);
		public void LogFormat(string format, params object[] args) { }
	}

	/// <summary>
	/// Opens the protected methods of the serializer.
	/// </summary>
	private class Probe : ContentSerializer<ContentObject>
	{
		public string Argument(object arg, Type argType) => SerializeArgument(arg, argType);
		public string NullString(Type argType) => GetNullStringForType(argType);
		public object Result(object parsed, Type type) => DeserializeResult(parsed, type, new StringBuilder());

		protected override TContent CreateInstance<TContent>()
		{
			return ScriptableObject.CreateInstance<TContent>();
		}

		protected override ContentObject CreateInstanceWithType(Type type)
		{
			return (ContentObject)ScriptableObject.CreateInstance(type);
		}
	}

	[OneTimeSetUp]
	public void SetUpCache()
	{
		_cacheField = typeof(ContentTypeReflectionCache).GetField("Instance", BindingFlags.Static | BindingFlags.NonPublic);
		_previousCache = _cacheField.GetValue(null);

		var cache = new ContentTypeReflectionCache();
		cache.OnSetupForCacheGeneration();
		cache.OnBaseTypeOfInterestFound(cache.BaseTypesOfInterest[0], new[] { typeof(GoldenContent), typeof(GoldenSmallContent), typeof(GoldenTwinContent), typeof(GoldenTwinHolderContent), typeof(GoldenLargeNumberContent) });
		_probe = new Probe();

		_previousDebug = Debug.Instance;
		Debug.Instance = new QuietDebug();
	}

	[OneTimeTearDown]
	public void RestoreCache()
	{
		_cacheField.SetValue(null, _previousCache);
		Debug.Instance = _previousDebug;
	}

	// ---- fixtures

	private static GoldenContent FullContent()
	{
		var content = new GoldenContent
		{
			flag = true,
			number = -12,
			big = long.MaxValue,
			single = 0.1f,
			precise = 1.0 / 3.0,
			money = 12.50m,
			small = -300,
			tiny = 255,
			signedTiny = -128,
			unsignedSmall = 65535,
			unsignedNumber = 4000000000,
			// the largest values do not survive reading, see the cases of Reading_structures.
			unsignedBig = 9000000000000000000,
			letter = 'A',
			text = "plain text",
			nullText = null,
			escapedText = "quote \" backslash \\ slash / newline \n tab \t bell \u0007 e-acute é snowman ☃ emoji 😀",
			kind = GoldenKind.Second,
			flags = GoldenFlags.A | GoldenFlags.C,

			nullableSet = 5,
			nullableUnset = null,
			nullablePoint = new GoldenPoint { x = 1, y = 2.5f },
			nullableKind = GoldenKind.Third,

			optionalSet = new OptionalInt { HasValue = true, Value = 3 },
			optionalUnset = new OptionalInt { HasValue = false, Value = 8 },
			optionalNull = null,
			optionalText = new OptionalString { HasValue = true, Value = "optional \"text\"" },
			optionalLeaf = new OptionalGoldenLeaf { HasValue = true, Value = new GoldenLeaf(1, "in optional", 1.5f) },
			optionalKind = new OptionalGoldenKind { HasValue = true, Value = GoldenKind.Third },
			optionalList = new OptionalListInt { HasValue = true, Value = new List<int> { 1, 2 } },

			ints = new List<int> { 3, 2, 1 },
			strings = new[] { "a", null, "", "c \"quoted\"" },
			doubles = new List<double> { 0, -0.5, 1e300, double.Epsilon },
			kinds = new List<GoldenKind> { GoldenKind.Third, GoldenKind.First },
			leaves = new List<GoldenLeaf> { new GoldenLeaf(1, "first", 0.5f), null, new GoldenLeaf(3, null, 0) },
			leafArray = new[] { new GoldenLeaf(4, "in array", 4) },
			grid = new[] { new[] { 1, 2 }, new int[0], null },
			nullList = null,
			nullArray = null,
			emptyList = new List<int>(),

			leaf = new GoldenLeaf(7, "leaf", 7.25f)
			{
				bonus = new OptionalInt { HasValue = true, Value = 70 },
				maybe = 71,
				tags = new List<string> { "x", "y" },
				kind = GoldenKind.Second
			},
			nullLeaf = null,
			branch = new GoldenBranch
			{
				name = "branch",
				leaf = new GoldenLeaf(8, "branch leaf", 8),
				leaves = new List<GoldenLeaf> { new GoldenLeaf(9, "nine", 9) },
				leafArray = null,
				price = new CurrencyRef { Id = "currency.gems" },
				counts = new SerializableDictionaryStringToInt { { "one", 1 } }
			},
			plain = new GoldenPlain { value = 5 },
			nullPlain = null,
			nullNoDefault = null,
			point = new GoldenPoint { x = -1, y = 0.25f },
			color = new Color(0.25f, 0.5f, 0.75f, 1f),
			receiver = new GoldenReceiver { raw = 4 },

			counts = new SerializableDictionaryStringToInt { { "b", 2 }, { "a", 1 }, { "key \"quoted\"", 3 } },
			words = new SerializableDictionaryStringToString { { "hello", "world" }, { "empty", "" }, { "none", null } },
			wordLists = new SerializableDictionaryStringToStringArray { { "list", new[] { "x", "y" } }, { "none", null } },
			nullCounts = null,

			currencyRef = new CurrencyRef { Id = "currency.gems" },
			nullRef = null,
			refs = new List<CurrencyRef> { new CurrencyRef { Id = "currency.gems" }, new CurrencyRef { Id = "currency.coins" } },
			currencyLink = new CurrencyLink { Id = "currency.gems" },
			links = new List<CurrencyLink> { new CurrencyLink { Id = "currency.gems" }, new CurrencyLink { Id = "currency.coins" } },
			linkArray = new[] { new CurrencyLink { Id = "currency.coins" } },
			asset = new AssetReference("guid-1") { SubObjectName = "sub" },
			nullAsset = null,
			sprite = new AssetReferenceSprite("guid-2"),

			original = 1,
			renamedTwice = 2,
			ignored = 3,
			Auto = "auto property"
		};
		content.SetHiddenMarked(6);
		content.SetIdAndVersion("goldenSerializer.sample", "123");
		return content;
	}

	private static GoldenContent DefaultContent()
	{
		var content = new GoldenContent();
		content.SetIdAndVersion("goldenSerializer.empty", null);
		return content;
	}

	// ---- whole numbers above long.MaxValue. The parser gives one as a ulong, where it gave a double.

	[TestCase(9223372036854775808UL)]
	[TestCase(9223372036854775809UL)]
	[TestCase(15000000000000000000UL)]
	[TestCase(18446744073709551615UL)]
	public void A_ulong_above_the_largest_long_survives_a_round_trip(ulong value)
	{
		var content = new GoldenLargeNumberContent
		{
			unsignedId = value,
			ids = new List<ulong> { value, 1 },
			part = new GoldenLargeNumbers { unsignedId = value, ids = new List<ulong> { 2, value } },
			parts = new List<GoldenLargeNumbers> { new GoldenLargeNumbers { unsignedId = value } }
		};
		content.SetIdAndVersion("goldenLargeNumbers.sample", "1");

		var written = ClientContentSerializer.SerializeContent(content);
		Assert.That(written, Does.Contain(value.ToString(CultureInfo.InvariantCulture)), "the number is written with its digits");

		var read = ClientContentSerializer.DeserializeContent<GoldenLargeNumberContent>(written);
		Assert.That(read.ContentException, Is.Null);
		Assert.That(read.unsignedId, Is.EqualTo(value));
		Assert.That(read.ids, Is.EqualTo(new[] { value, 1UL }));
		Assert.That(read.part.unsignedId, Is.EqualTo(value), "in an object of the content");
		Assert.That(read.part.ids, Is.EqualTo(new[] { 2UL, value }));
		Assert.That(read.parts[0].unsignedId, Is.EqualTo(value), "in an object of a list");
		Assert.That(ClientContentSerializer.SerializeContent(read), Is.EqualTo(written));
	}

	[TestCase("9223372036854775808", 9223372036854775808d)]
	[TestCase("15000000000000000000", 15000000000000000000d)]
	[TestCase("18446744073709551615", 18446744073709551615d)]
	public void A_double_field_takes_a_whole_number_above_the_largest_long(string number, double expected)
	{
		// the case of the Play Mode tests: the field is a double and the JSON has no fraction.
		var json = "{\"id\":\"goldenLargeNumbers.read\",\"version\":\"1\",\"properties\":{\"big\":{\"data\":" + number + "},"
		           + "\"part\":{\"data\":{\"big\":" + number + ",\"unsignedId\":" + number + "}},"
		           + "\"parts\":{\"data\":[{\"big\":" + number + "}]}}}";

		var read = ClientContentSerializer.DeserializeContent<GoldenLargeNumberContent>(json);

		Assert.That(read.ContentException, Is.Null);
		Assert.That(read.big, Is.EqualTo(expected));
		Assert.That(read.part.big, Is.EqualTo(expected), "in an object of the content");
		Assert.That(read.part.unsignedId, Is.EqualTo(ulong.Parse(number, CultureInfo.InvariantCulture)));
		Assert.That(read.parts[0].big, Is.EqualTo(expected), "in an object of a list");
	}

	// ---- writing

	[Test]
	public void Writing()
	{
		var golden = new GoldenText("content-serializer-writing.golden.txt");

		golden.RecordOutcome("full content: document", () => ClientContentSerializer.SerializeContent(FullContent()));
		golden.RecordOutcome("full content: properties", () => ClientContentSerializer.SerializeProperties(FullContent()));
		golden.RecordOutcome("full content: checksum", () => ClientContentSerializer.CalculateChecksum(ClientContentSerializer.SerializeProperties(FullContent())));
		golden.RecordOutcome("default content: document", () => ClientContentSerializer.SerializeContent(DefaultContent()));
		golden.RecordOutcome("default content: checksum", () => ClientContentSerializer.CalculateChecksum(ClientContentSerializer.SerializeProperties(DefaultContent())));
		golden.RecordOutcome("small content: document", () =>
		{
			var small = new GoldenSmallContent { number = 1, text = "t", bonus = new OptionalInt { HasValue = true, Value = 2 } };
			small.SetIdAndVersion("goldenSmall.one", "v");
			return ClientContentSerializer.SerializeContent(small);
		});
		golden.RecordOutcome("receiver: calls after a document was written", () =>
		{
			var content = FullContent();
			ClientContentSerializer.SerializeContent(content);
			return "before=" + content.receiver.beforeCalls + " after=" + content.receiver.afterCalls;
		});

		void Argument(string name, object value, Type type)
		{
			golden.RecordOutcome("argument: " + name + " as " + TypeName(type), () => _probe.Argument(value, type));
		}

		void Typed<T>(string name, T value)
		{
			Argument(name, value, typeof(T));
		}

		// values
		Typed("true", true);
		Typed("false", false);
		Typed("int", -12);
		Typed("int max", int.MaxValue);
		Typed("long min", long.MinValue);
		Typed("long max", long.MaxValue);
		Typed("short", (short)-300);
		Typed("byte", (byte)255);
		Typed("sbyte", (sbyte)-128);
		Typed("ushort", (ushort)65535);
		Typed("uint", 4000000000u);
		Typed("ulong max", ulong.MaxValue);
		Argument("ulong max", ulong.MaxValue, typeof(object));
		Argument("uint", 4000000000u, typeof(object));
		Argument("int", 5, typeof(object));
		Typed("float 0.1", 0.1f);
		Typed("float max", float.MaxValue);
		Typed("float epsilon", float.Epsilon);
		Typed("float negative zero", -0f);
		Typed("float whole", 3f);
		Typed("float NaN", float.NaN);
		Typed("float infinity", float.PositiveInfinity);
		Typed("double 0.1", 0.1d);
		Typed("double third", 1.0 / 3.0);
		Typed("double big", 1e300);
		Typed("double max", double.MaxValue);
		Typed("double epsilon", double.Epsilon);
		Typed("double negative zero", -0d);
		Typed("double whole", 3d);
		Typed("double NaN", double.NaN);
		Typed("double negative infinity", double.NegativeInfinity);
		Typed("decimal", 12.50m);
		Typed("decimal max", decimal.MaxValue);
		Typed("decimal small", 0.0000000000000000000000000001m);
		Typed("char A", 'A');
		Typed("char e-acute", 'é');
		Typed("char zero", '\0');
		Typed("string", "plain");
		Typed("string empty", "");
		Typed("string escapes", "quote \" backslash \\ slash / newline \n return \r tab \t bell \u0007 delete \u007f");
		Typed("string unicode", "e-acute é snowman ☃ emoji 😀 lone surrogate \ud83d");
		Typed("enum", GoldenKind.Second);
		Typed("enum flags", GoldenFlags.A | GoldenFlags.C);
		Typed("enum flags none", GoldenFlags.None);
		Typed("enum undefined", (GoldenKind)42);
		Typed("DateTime", new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc));
		Typed("Guid", new Guid("00112233-4455-6677-8899-aabbccddeeff"));

		// nulls, by the type that was asked for
		foreach (var type in new[]
		         {
			         typeof(void), typeof(object), typeof(string), typeof(int), typeof(int?), typeof(List<int>), typeof(int[]),
			         typeof(IList), typeof(GoldenLeaf), typeof(GoldenBranch), typeof(GoldenPlain), typeof(GoldenNoDefault),
			         typeof(GoldenPoint), typeof(GoldenPoint?), typeof(GoldenKind), typeof(OptionalInt), typeof(OptionalGoldenLeaf),
			         typeof(CurrencyRef), typeof(CurrencyLink), typeof(AssetReference), typeof(SerializableDictionaryStringToInt),
			         typeof(Dictionary<string, int>), typeof(Color), typeof(GoldenReceiver)
		         })
		{
			Argument("null", null, type);
			golden.RecordOutcome("null string: " + TypeName(type), () => _probe.NullString(type));
		}

		// lists
		Typed("list of int", new List<int> { 3, 2, 1 });
		Typed("list empty", new List<int>());
		Typed("array of string", new[] { "a", null, "", "c \"quoted\"" });
		Typed("list of object", new List<object> { 1, "two", 3.5, true, null, 'c', GoldenKind.Third, new List<int> { 1 }, new GoldenPoint { x = 1, y = 2 } });
		Typed("array of arrays", new[] { new[] { 1, 2 }, new int[0], null });
		Typed("list of leaf", new List<GoldenLeaf> { new GoldenLeaf(1, "first", 0.5f), null });
		Typed("array of point", new[] { new GoldenPoint { x = 1, y = 2 }, default });
		Typed("list of nullable", new List<int?> { 1, null });
		Typed("list of optional", new List<OptionalInt> { new OptionalInt { HasValue = true, Value = 1 }, new OptionalInt(), null });
		Typed("list of ref", new List<CurrencyRef> { new CurrencyRef { Id = "currency.gems" }, new CurrencyRef(), null });
		Typed("list of link", new List<CurrencyLink> { new CurrencyLink { Id = "currency.gems" } });
		Typed("list of map", new List<SerializableDictionaryStringToInt> { new SerializableDictionaryStringToInt { { "a", 1 } } });

		// maps
		Typed("map of int", new Dictionary<string, int> { { "b", 2 }, { "a", 1 } });
		Typed("map with int keys", new Dictionary<int, string> { { 2, "two" }, { 1, "one" } });
		Typed("map with an empty key", new Dictionary<string, int> { { "", 1 }, { "kept", 2 } });
		Typed("map with keys to escape", new Dictionary<string, int> { { "quote \" backslash \\ newline \n e-acute é", 1 } });
		Typed("map empty", new Dictionary<string, int>());
		Typed("map of object", new Dictionary<string, object>
		{
			{ "number", 1 }, { "text", "t" }, { "null", null }, { "list", new List<int> { 1, 2 } },
			{ "leaf", new GoldenLeaf(1, "in a map", 0.5f) }, { "point", new GoldenPoint { x = 1, y = 2 } },
			{ "kind", GoldenKind.Third }, { "char", 'c' }, { "float", 0.1f }, { "optional", new OptionalInt { HasValue = true, Value = 1 } },
			{ "ref", new CurrencyRef { Id = "currency.gems" } }, { "nested", new Dictionary<string, object> { { "deep", 1L } } }
		});
		Typed("map of int, serializable", new SerializableDictionaryStringToInt { { "one", 1 }, { "two", 2 } });
		Typed("map of string array", new SerializableDictionaryStringToStringArray { { "list", new[] { "x", "y" } }, { "none", null } });
		Typed("ArrayDict", new ArrayDict { { "a", 1 }, { "b", new ArrayDict { { "c", "d" } } } });

		// references
		Typed("ref", new CurrencyRef { Id = "currency.gems" });
		Typed("ref without id", new CurrencyRef());
		Typed("ref with id to escape", new CurrencyRef { Id = "currency.\"gems\"" });
		Typed("link", new CurrencyLink { Id = "currency.gems" });
		Typed("asset", new AssetReference("guid-1") { SubObjectName = "sub" });
		Typed("asset without values", new AssetReference());
		Typed("asset sprite", new AssetReferenceSprite("guid-2"));

		// objects
		Typed("leaf", new GoldenLeaf(7, "leaf", 7.25f) { bonus = new OptionalInt { HasValue = true, Value = 70 }, maybe = 71, tags = new List<string> { "x" }, kind = GoldenKind.Third });
		Typed("leaf default", new GoldenLeaf());
		Argument("leaf", new GoldenLeaf(7, "leaf", 7.25f), typeof(object));
		Typed("branch", new GoldenBranch { name = "branch", leaf = new GoldenLeaf(8, "b", 8), leaves = new List<GoldenLeaf>(), price = new CurrencyRef { Id = "currency.gems" } });
		Typed("branch default", new GoldenBranch());
		Typed("plain", new GoldenPlain { value = 5 });
		Typed("no default constructor", new GoldenNoDefault(5));
		Typed("point", new GoldenPoint { x = -1, y = 0.25f });
		Typed<GoldenPoint?>("nullable point", new GoldenPoint { x = -1, y = 0.25f });
		Typed("color", new Color(0.25f, 0.5f, 0.75f, 1f));
		Typed("optional int", new OptionalInt { HasValue = true, Value = 3 });
		Typed("optional int without value", new OptionalInt());
		Typed("optional leaf", new OptionalGoldenLeaf { HasValue = true, Value = new GoldenLeaf(1, "o", 1) });
		Typed("receiver", new GoldenReceiver { raw = 4 });
		Typed("raw json provider", new PropertyValue { rawJson = "{\"raw\":1}" });
		Typed("content", FullContent());

		// two fields under one name
		Typed("twins", new GoldenTwins { a = 1, other = 2 });
		Typed("twins, both with a value", new GoldenTwinsWithOptional { a = new OptionalInt { HasValue = true, Value = 1 }, other = 2 });
		Typed("twins, one without a value", new GoldenTwinsWithOptional { a = new OptionalInt(), other = 2 });
		Typed("twins in a list", new List<GoldenTwinsWithOptional> { new GoldenTwinsWithOptional { a = new OptionalInt(), other = 2 }, new GoldenTwinsWithOptional { a = new OptionalInt { HasValue = true, Value = 1 }, other = 2 } });
		golden.RecordOutcome("twins as content", () =>
		{
			var content = new GoldenTwinContent { a = new OptionalInt(), other = 2 };
			content.SetIdAndVersion("goldenTwins.one", "v");
			return ClientContentSerializer.SerializeContent(content);
		});
		golden.RecordOutcome("twins inside content, writable", () =>
		{
			var content = new GoldenTwinHolderContent { twins = null, list = new List<GoldenTwinsWithOptional> { new GoldenTwinsWithOptional { a = new OptionalInt(), other = 2 } } };
			content.twins = null;
			content.SetIdAndVersion("goldenTwinHolder.one", "v");
			return ClientContentSerializer.SerializeContent(content);
		});
		golden.RecordOutcome("twins inside content", () =>
		{
			var content = new GoldenTwinHolderContent { twins = new GoldenTwins { a = 1, other = 2 } };
			content.SetIdAndVersion("goldenTwinHolder.one", "v");
			return ClientContentSerializer.SerializeContent(content);
		});

		golden.Verify();
	}

	// ---- reading

	[Test]
	public void Reading_values()
	{
		var golden = new GoldenText("content-serializer-reading-values.golden.txt");

		object[] values =
		{
			null, 0L, 5L, -1L, 65L, 300L, 70000L, 5000000000L, long.MaxValue, long.MinValue,
			0d, 1.5d, 2.5d, -0.5d, 0.1d, 1.0 / 3.0, 65d, 1e30d, 1e300d, double.MaxValue, double.Epsilon, double.NaN, double.PositiveInfinity,
			0.1f, 3f, float.MaxValue, float.NaN,
			7, 65, -1, int.MaxValue,
			true, false,
			"", "text", "12", "1.5", "true", "Second", "second", "A, C", "currency.gems"
		};
		Type[] types =
		{
			typeof(bool), typeof(int), typeof(long), typeof(short), typeof(byte), typeof(sbyte), typeof(ushort), typeof(uint), typeof(ulong),
			typeof(char), typeof(float), typeof(double), typeof(decimal), typeof(string), typeof(object),
			typeof(GoldenKind), typeof(GoldenFlags), typeof(int?), typeof(double?), typeof(GoldenKind?), typeof(DateTime),
			typeof(OptionalInt), typeof(OptionalString), typeof(OptionalGoldenKind), typeof(CurrencyRef), typeof(CurrencyLink), typeof(Unit)
		};

		foreach (var cultureName in new[] { "", "de-DE" })
		{
			var previous = CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
			try
			{
				var label = cultureName.Length == 0 ? "invariant" : cultureName;
				foreach (var type in types)
				{
					var lines = new StringBuilder();
					foreach (var value in values)
					{
						string outcome;
						try
						{
							outcome = Describe(_probe.Result(value, type));
						}
						catch (Exception ex)
						{
							outcome = "THROWS " + ex.GetType().Name;
						}

						lines.Append(Describe(value)).Append(" -> ").Append(outcome).Append('\n');
					}

					golden.Record("to " + TypeName(type) + ", " + label, lines.ToString().TrimEnd('\n'));
				}
			}
			finally
			{
				CultureInfo.CurrentCulture = previous;
			}
		}

		golden.Verify();
	}

	[Test]
	public void Reading_structures()
	{
		var golden = new GoldenText("content-serializer-reading-structures.golden.txt");

		void Read(string name, string json, Type type)
		{
			golden.RecordOutcome(name + " to " + TypeName(type) + ": " + json, () => Describe(_probe.Result(Json.Deserialize(json), type)));
		}

		// lists
		foreach (var type in new[] { typeof(List<int>), typeof(int[]), typeof(List<long>), typeof(List<string>), typeof(string[]), typeof(List<double>), typeof(List<object>), typeof(List<GoldenKind>), typeof(OptionalListInt), typeof(IList), typeof(string) })
		{
			Read("list", "[1,2,3]", type);
			Read("list", "[]", type);
			Read("list", "[1,\"two\",3.5,true,null]", type);
			Read("list", "[\"First\",\"Third\"]", type);
		}

		Read("list", "[[1,2],[],null]", typeof(int[][]));
		Read("list", "[[1,2],[],null]", typeof(List<List<int>>));
		Read("list", "[[1,2],[],null]", typeof(List<int[]>));
		Read("list", "[{\"id\":1,\"label\":\"a\"},null,{}]", typeof(List<GoldenLeaf>));
		Read("list", "[{\"id\":1,\"label\":\"a\"},null,{}]", typeof(GoldenLeaf[]));
		Read("list", "[{\"x\":1,\"y\":2.5},{}]", typeof(GoldenPoint[]));
		Read("list", "[1,null]", typeof(List<int?>));
		Read("list", "[1,null,{\"HasValue\":false}]", typeof(List<OptionalInt>));
		Read("list", "[\"currency.gems\",{\"id\":\"currency.coins\"},null]", typeof(List<CurrencyRef>));
		Read("list", "[\"currency.gems\",{\"id\":\"currency.coins\"}]", typeof(List<CurrencyLink>));
		Read("list", "[{\"a\":1}]", typeof(List<SerializableDictionaryStringToInt>));

		// objects
		const string leaf = "{\"id\":7,\"label\":\"leaf\",\"weight\":7.25,\"hidden\":5,\"bonus\":70,\"maybe\":71,\"tags\":[\"x\",\"y\"],\"kind\":\"Second\"}";
		Read("object", leaf, typeof(GoldenLeaf));
		Read("object", leaf, typeof(OptionalGoldenLeaf));
		Read("object", leaf, typeof(object));
		Read("object", leaf, typeof(GoldenPlain));
		Read("object", leaf, typeof(GoldenNoDefault));
		Read("object", leaf, typeof(int));
		Read("object", leaf, typeof(string));
		Read("object", leaf, typeof(List<int>));
		Read("object", "{}", typeof(GoldenLeaf));
		Read("object", "{\"id\":\"7\",\"label\":7,\"weight\":\"7.25\",\"bonus\":\"70\",\"maybe\":\"71\",\"tags\":\"x\",\"kind\":7}", typeof(GoldenLeaf));
		Read("object", "{\"id\":1.5,\"label\":true,\"weight\":7,\"bonus\":1.5,\"maybe\":2.5,\"tags\":[1,2],\"kind\":2}", typeof(GoldenLeaf));
		Read("object", "{\"id\":null,\"label\":null,\"weight\":null,\"bonus\":null,\"maybe\":null,\"tags\":null,\"kind\":null}", typeof(GoldenLeaf));
		Read("object", "{\"id\":99999999999}", typeof(GoldenLeaf));
		Read("object", "{\"kind\":\"Missing\"}", typeof(GoldenLeaf));
		Read("object", "{\"bonus\":{\"HasValue\":false,\"Value\":3}}", typeof(GoldenLeaf));
		Read("object", "{\"bonus\":{\"HasValue\":true,\"Value\":3}}", typeof(GoldenLeaf));
		Read("object", "{\"unknown\":1,\"ID\":2,\"Label\":\"case\"}", typeof(GoldenLeaf));
		Read("object", "{\"name\":\"branch\",\"leaf\":" + leaf + ",\"leaves\":[" + leaf + "],\"leafArray\":[],\"price\":\"currency.gems\",\"counts\":{\"one\":1}}", typeof(GoldenBranch));
		Read("object", "{\"name\":\"branch\",\"leaf\":null,\"leaves\":null,\"price\":{\"id\":\"currency.gems\"},\"counts\":null}", typeof(GoldenBranch));
		Read("object", "{\"x\":-1,\"y\":0.25}", typeof(GoldenPoint));
		Read("object", "{\"x\":-1,\"y\":0.25}", typeof(GoldenPoint?));
		Read("object", "{\"r\":0.25,\"g\":0.5,\"b\":0.75,\"a\":1}", typeof(Color));
		Read("object", "{\"raw\":4,\"beforeCalls\":0,\"afterCalls\":0}", typeof(GoldenReceiver));

		// optionals
		foreach (var json in new[] { "3", "null", "\"3\"", "1.5", "{\"HasValue\":false}", "{\"HasValue\":false,\"Value\":3}", "{\"HasValue\":true,\"Value\":3}", "{\"HasValue\":\"false\"}", "{}", "[1]" })
		{
			Read("optional", json, typeof(OptionalInt));
			Read("optional", json, typeof(OptionalString));
		}

		Read("optional", "\"Third\"", typeof(OptionalGoldenKind));
		Read("optional", "2", typeof(OptionalGoldenKind));
		Read("optional", "[1,2]", typeof(OptionalListInt));
		Read("optional", "null", typeof(OptionalListInt));

		// references
		foreach (var type in new[] { typeof(CurrencyRef), typeof(CurrencyLink) })
		{
			Read("reference", "\"currency.gems\"", type);
			Read("reference", "\"\"", type);
			Read("reference", "{\"id\":\"currency.gems\"}", type);
			Read("reference", "{\"id\":null}", type);
			Read("reference", "{\"id\":5}", type);
			Read("reference", "{}", type);
			Read("reference", "null", type);
			Read("reference", "5", type);
			Read("reference", "[\"currency.gems\"]", type);
		}

		foreach (var type in new[] { typeof(AssetReference), typeof(AssetReferenceSprite) })
		{
			Read("asset", "{\"referenceKey\":\"guid-1\",\"subObjectName\":\"sub\"}", type);
			Read("asset", "{\"referenceKey\":\"guid-1\"}", type);
			Read("asset", "{\"subObjectName\":\"sub\"}", type);
			Read("asset", "{}", type);
			Read("asset", "\"guid-1\"", type);
			Read("asset", "null", type);
		}

		// maps
		Read("map", "{\"b\":2,\"a\":1}", typeof(SerializableDictionaryStringToInt));
		Read("map", "{\"b\":2.5,\"a\":\"1\"}", typeof(SerializableDictionaryStringToInt));
		Read("map", "{\"hello\":\"world\",\"none\":null,\"number\":1}", typeof(SerializableDictionaryStringToString));
		Read("map", "{\"list\":[\"x\",\"y\"],\"none\":null}", typeof(SerializableDictionaryStringToStringArray));
		Read("map", "{}", typeof(SerializableDictionaryStringToInt));
		Read("map", "[1]", typeof(SerializableDictionaryStringToInt));
		Read("map", "{\"b\":2,\"a\":1}", typeof(Dictionary<string, int>));

		// numbers, as the parser gives them
		foreach (var json in new[] { "0", "-0", "-0.0", "1", "1.0", "1e2", "1E+2", "0.1", "9223372036854775807", "9223372036854775808", "18446744073709551615", "1e400", "-1e400", "123456789012345678901234567890" })
		{
			foreach (var type in new[] { typeof(int), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(string) })
			{
				Read("number", json, type);
			}
		}

		golden.Verify();
	}

	[Test]
	public void Reading_content()
	{
		var golden = new GoldenText("content-serializer-reading-content.golden.txt");

		golden.RecordOutcome("round trip: full content", () =>
		{
			var written = ClientContentSerializer.SerializeContent(FullContent());
			var read = ClientContentSerializer.DeserializeContent<GoldenContent>(written);
			var writtenAgain = ClientContentSerializer.SerializeContent(read);
			return writtenAgain == written ? "the same document" : writtenAgain;
		});
		golden.RecordOutcome("round trip: default content", () =>
		{
			var written = ClientContentSerializer.SerializeContent(DefaultContent());
			var read = ClientContentSerializer.DeserializeContent<GoldenContent>(written);
			var writtenAgain = ClientContentSerializer.SerializeContent(read);
			return writtenAgain == written ? "the same document" : writtenAgain;
		});
		golden.RecordOutcome("round trip: fields of the full content", () =>
		{
			var read = ClientContentSerializer.DeserializeContent<GoldenContent>(ClientContentSerializer.SerializeContent(FullContent()));
			return DescribeContent(read);
		});
		golden.RecordOutcome("round trip: fields of the default content", () =>
		{
			var read = ClientContentSerializer.DeserializeContent<GoldenContent>(ClientContentSerializer.SerializeContent(DefaultContent()));
			return DescribeContent(read);
		});

		void Properties(string name, string properties, params string[] fields)
		{
			var json = "{\"id\":\"goldenSerializer.read\",\"version\":\"9\",\"properties\":" + properties + "}";
			golden.RecordOutcome("properties: " + name + ": " + properties, () =>
			{
				var read = ClientContentSerializer.DeserializeContent<GoldenContent>(json);
				return DescribeFields(read, fields);
			});
			golden.RecordOutcome("properties, exceptions disabled: " + name + ": " + properties, () =>
			{
				var read = ClientContentSerializer.DeserializeContent<GoldenContent>(json, true);
				return DescribeFields(read, fields) + "\ncontent exception = " + (read.ContentException == null ? "none" : read.ContentException.GetType().Name);
			});
			golden.RecordOutcome("properties, from the CLI: " + name + ": " + properties, () =>
			{
				var read = new GoldenContent();
				ClientContentSerializer.DeserializeContentFromCli(json, read, "goldenSerializer.fromCli", out var difference);
				return DescribeFields(read, fields) + "\nid = " + read.Id + "\ndifference = " + DescribeDifference(difference);
			});
		}

		Properties("values", "{\"flag\":{\"data\":true},\"number\":{\"data\":-12},\"big\":{\"data\":9223372036854775807},\"single\":{\"data\":0.1},\"precise\":{\"data\":0.333},\"money\":{\"data\":12.5},\"letter\":{\"data\":65},\"text\":{\"data\":\"t\"},\"kind\":{\"data\":\"Second\"},\"flags\":{\"data\":\"A, C\"}}",
			"flag", "number", "big", "single", "precise", "money", "letter", "text", "kind", "flags");
		Properties("values of other kinds", "{\"flag\":{\"data\":1},\"number\":{\"data\":\"12\"},\"big\":{\"data\":1.5},\"single\":{\"data\":1},\"precise\":{\"data\":1},\"money\":{\"data\":1},\"letter\":{\"data\":\"A\"},\"text\":{\"data\":12},\"kind\":{\"data\":1},\"flags\":{\"data\":5}}",
			"flag", "number", "big", "single", "precise", "money", "letter", "text", "kind", "flags");
		Properties("nulls", "{\"flag\":{\"data\":null},\"number\":{\"data\":null},\"text\":{\"data\":null},\"kind\":{\"data\":null},\"ints\":{\"data\":null},\"leaf\":{\"data\":null},\"optionalSet\":{\"data\":null},\"currencyRef\":{\"data\":null},\"nullableSet\":{\"data\":null}}",
			"flag", "number", "text", "kind", "ints", "leaf", "optionalSet", "currencyRef", "nullableSet");
		Properties("a number too large for the field", "{\"tiny\":{\"data\":300},\"number\":{\"data\":1}}", "tiny", "number");
		Properties("a text that is no enum value", "{\"kind\":{\"data\":\"Missing\"},\"number\":{\"data\":1}}", "kind", "number");
		Properties("nullable and optional", "{\"nullableSet\":{\"data\":5},\"nullablePoint\":{\"data\":{\"x\":1,\"y\":2.5}},\"nullableKind\":{\"data\":\"Third\"},\"optionalSet\":{\"data\":3},\"optionalText\":{\"data\":\"o\"},\"optionalLeaf\":{\"data\":{\"id\":1}},\"optionalKind\":{\"data\":\"Third\"},\"optionalList\":{\"data\":[1,2]}}",
			"nullableSet", "nullableUnset", "nullablePoint", "nullableKind", "optionalSet", "optionalUnset", "optionalNull", "optionalText", "optionalLeaf", "optionalKind", "optionalList");
		Properties("lists and objects", "{\"ints\":{\"data\":[3,2,1]},\"strings\":{\"data\":[\"a\",null]},\"leaves\":{\"data\":[{\"id\":1},null]},\"grid\":{\"data\":[[1],[]]},\"leaf\":{\"data\":{\"id\":7,\"weight\":1.5}},\"branch\":{\"data\":{\"name\":\"b\",\"price\":\"currency.gems\"}},\"point\":{\"data\":{\"x\":1}},\"color\":{\"data\":{\"r\":0.5}},\"receiver\":{\"data\":{\"raw\":4}}}",
			"ints", "strings", "leaves", "grid", "leaf", "branch", "point", "color", "receiver");
		Properties("maps", "{\"counts\":{\"data\":{\"b\":2,\"a\":1}},\"words\":{\"data\":{\"hello\":\"world\"}},\"wordLists\":{\"data\":{\"list\":[\"x\"]}}}",
			"counts", "words", "wordLists", "nullCounts");
		Properties("references", "{\"currencyRef\":{\"data\":\"currency.gems\"},\"refs\":{\"data\":[\"currency.gems\",{\"id\":\"currency.coins\"}]},\"currencyLink\":{\"$link\":\"currency.gems\"},\"links\":{\"$links\":[\"currency.gems\",\"currency.coins\"]},\"linkArray\":{\"$links\":[\"currency.coins\"]},\"asset\":{\"data\":{\"referenceKey\":\"guid-1\",\"subObjectName\":\"sub\"}},\"sprite\":{\"data\":{\"referenceKey\":\"guid-2\"}}}",
			"currencyRef", "refs", "currencyLink", "links", "linkArray", "asset", "sprite");
		Properties("references, older keys", "{\"currencyRef\":{\"link\":\"currency.gems\"},\"currencyLink\":{\"link\":\"currency.gems\"},\"links\":{\"links\":[\"currency.gems\"]},\"linkArray\":{\"links\":[]}}",
			"currencyRef", "currencyLink", "links", "linkArray");
		Properties("a link in a field that is no link", "{\"number\":{\"$link\":\"currency.gems\"}}", "number");
		Properties("a link as data", "{\"currencyLink\":{\"data\":\"currency.gems\"},\"links\":{\"data\":[\"currency.gems\"]}}", "currencyLink", "links");
		Properties("names", "{\"hiddenMarked\":{\"data\":6},\"hiddenPlain\":{\"data\":8},\"renamed\":{\"data\":1},\"original\":{\"data\":9},\"olderName\":{\"data\":2},\"ignored\":{\"data\":3},\"Auto\":{\"data\":\"auto\"},\"<Auto>k__BackingField\":{\"data\":\"backing\"}}",
			"hiddenMarked", "hiddenPlain", "original", "renamedTwice", "ignored", "<Auto>k__BackingField");
		Properties("a name and its former name", "{\"renamedWithFormer\":{\"data\":1},\"olderName\":{\"data\":2}}", "renamedTwice");
		Properties("unknown properties", "{\"number\":{\"data\":1},\"unknown\":{\"data\":2}}", "number");
		Properties("properties that are not objects", "{\"number\":5,\"text\":\"t\",\"ints\":[1],\"flag\":null}", "number", "text", "ints", "flag");
		Properties("properties without data", "{\"number\":{},\"text\":{\"other\":1}}", "number", "text");
		Properties("no properties", "{}", "number", "optionalSet", "optionalNull");

		void Document(string name, string json)
		{
			golden.RecordOutcome("document: " + name + ": " + json, () =>
			{
				var read = ClientContentSerializer.DeserializeContent<GoldenSmallContent>(json);
				return "id = " + read.Id + "\nversion = " + Describe(read.Version) + "\n" + DescribeFields(read, new[] { "number", "text", "bonus" });
			});
		}

		Document("complete", "{\"id\":\"goldenSmall.one\",\"version\":\"v\",\"properties\":{\"number\":{\"data\":1},\"text\":{\"data\":\"t\"},\"bonus\":{\"data\":2}}}");
		Document("no version", "{\"id\":\"goldenSmall.one\",\"properties\":{\"number\":{\"data\":1}}}");
		Document("version as a number", "{\"id\":\"goldenSmall.one\",\"version\":12,\"properties\":{}}");
		Document("no id", "{\"version\":\"v\",\"properties\":{}}");
		Document("no properties", "{\"id\":\"goldenSmall.one\",\"version\":\"v\"}");
		Document("properties are null", "{\"id\":\"goldenSmall.one\",\"version\":\"v\",\"properties\":null}");
		Document("an id of another type", "{\"id\":\"other.one\",\"version\":\"v\",\"properties\":{}}");
		Document("an id with dots", "{\"id\":\"goldenSmall.one.two\",\"version\":\"v\",\"properties\":{}}");
		Document("not an object", "[1]");
		Document("not JSON", "nope");
		Document("empty", "");

		golden.Verify();
	}

	// ---- describing values

	private static string DescribeDifference(SchemaDifference difference)
	{
		return difference.ToString();
	}

	private static FieldInfo FindField(Type type, string name)
	{
		for (var current = type; current != null && current != typeof(object); current = current.BaseType)
		{
			var field = current.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
			if (field != null)
			{
				return field;
			}
		}

		throw new ArgumentException("no field " + name + " on " + type);
	}

	private static string DescribeFields(object instance, IEnumerable<string> fields)
	{
		var lines = new List<string>();
		foreach (var name in fields)
		{
			lines.Add(name + " = " + Describe(FindField(instance.GetType(), name).GetValue(instance)));
		}

		return string.Join("\n", lines);
	}

	private static string DescribeContent(GoldenContent content)
	{
		var names = typeof(GoldenContent)
			.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
			.Select(f => f.Name)
			.OrderBy(n => n, StringComparer.Ordinal);
		return "id = " + content.Id + "\nversion = " + Describe(content.Version) + "\n" + DescribeFields(content, names);
	}

	private static string TypeName(Type type)
	{
		if (type.IsArray)
		{
			return TypeName(type.GetElementType()) + "[]";
		}

		var nullable = Nullable.GetUnderlyingType(type);
		if (nullable != null)
		{
			return TypeName(nullable) + "?";
		}

		if (!type.IsGenericType)
		{
			return type.Name;
		}

		var name = type.Name.Substring(0, type.Name.IndexOf('`'));
		return name + "<" + string.Join(",", type.GetGenericArguments().Select(TypeName)) + ">";
	}

	/// <summary>
	/// Text with every character outside printable ASCII written as its code, so that the golden
	/// file stays a plain text file.
	/// </summary>
	private static string Ascii(string text)
	{
		var builder = new StringBuilder();
		foreach (var c in text)
		{
			if (c >= 32 && c < 127)
			{
				builder.Append(c);
			}
			else
			{
				builder.Append("<U+").Append(((int)c).ToString("X4", Invariant)).Append('>');
			}
		}

		return builder.ToString();
	}

	/// <summary>
	/// A value with its type, in a form that does not depend on the culture or the time zone.
	/// </summary>
	private static string Describe(object value)
	{
		switch (value)
		{
			case null:
				return "null";
			case string text:
				return "\"" + Ascii(text) + "\"";
			case bool flag:
				return flag ? "true" : "false";
			case char letter:
				return "Char:" + ((int)letter).ToString(Invariant);
			case float single:
				return "Single:" + single.ToString("R", Invariant);
			case double number:
				return "Double:" + number.ToString("R", Invariant);
			case Enum constant:
				return constant.GetType().Name + "." + constant;
			case DateTime time:
				return "DateTime:" + time.Ticks.ToString(Invariant) + ":" + time.Kind;
			case Unit _:
				return "Unit";
			case IFormattable formattable when value.GetType().IsPrimitive || value is decimal:
				return value.GetType().Name + ":" + formattable.ToString(null, Invariant);
			case Optional optional:
				return TypeName(value.GetType()) + (optional.HasValue ? "(" + Describe(optional.GetValue()) + ")" : "(no value)");
			case IContentLink link:
				return TypeName(value.GetType()) + "<" + Describe(link.GetId()) + ">";
			case IContentRef reference:
				return TypeName(value.GetType()) + "<" + Describe(reference.GetId()) + ">";
			case AssetReference asset:
				return TypeName(value.GetType()) + "<" + Describe(asset.AssetGUID) + "," + Describe(asset.SubObjectName) + ">";
			case IDictionary map:
			{
				var entries = new List<string>();
				foreach (DictionaryEntry entry in map)
				{
					entries.Add(Describe(entry.Key) + ": " + Describe(entry.Value));
				}

				return TypeName(value.GetType()) + "{" + string.Join(", ", entries) + "}";
			}
			case IList list:
			{
				var elements = new List<string>();
				foreach (var element in list)
				{
					elements.Add(Describe(element));
				}

				return TypeName(value.GetType()) + "[" + string.Join(", ", elements) + "]";
			}
			default:
			{
				var type = value.GetType();
				var fields = new List<FieldInfo>();
				for (var current = type; current != null && current != typeof(object); current = current.BaseType)
				{
					fields.AddRange(current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
				}

				var parts = fields
					.OrderBy(f => f.Name, StringComparer.Ordinal)
					.Select(f => f.Name + "=" + Describe(f.GetValue(value)));
				return TypeName(type) + "{" + string.Join(", ", parts) + "}";
			}
		}
	}
}
