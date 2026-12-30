using Beamable.Common.Content;
using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace tests.JsonTests;

// These tests exercise the runtime shape that `BuildPrimitiveOneOfWrapper` emits for a primitive
// oneOf (e.g. StatsValue = string | long | double | bool | array). The wrapper does NOT implement
// JsonSerializable.ISerializable — it carries IRawJsonProvider and a SerializeAt helper that the
// parent invokes directly. The class body below is a hand-rolled copy of the generator's output,
// so the assertions verify the runtime contract the generator depends on.
public class PrimitiveOneOfWrapperTests
{
	public class StatsValue : IRawJsonProvider
	{
		public OptionalString StringValue;
		public OptionalLong IntValue;
		public OptionalDouble DoubleValue;
		public OptionalBool BoolValue;
		public OptionalArrayOfStatsValue ArrayValue;

		public object ToRawValue()
		{
			if (StringValue != null && StringValue.HasValue) return StringValue.Value;
			if (IntValue != null && IntValue.HasValue) return IntValue.Value;
			if (DoubleValue != null && DoubleValue.HasValue) return DoubleValue.Value;
			if (BoolValue != null && BoolValue.HasValue) return BoolValue.Value;
			if (ArrayValue != null && ArrayValue.HasValue)
			{
				var raw = new List<object>();
				foreach (var item in ArrayValue.Value) raw.Add(item != null ? item.ToRawValue() : null);
				return raw;
			}
			return null;
		}

		public string ToJson()
		{
			var raw = ToRawValue();
			if (raw == null) return "null";
			var sb = new StringBuilder();
			Json.Serialize(raw, sb);
			return sb.ToString();
		}

		public void SerializeAt(JsonSerializable.IStreamSerializer s, string key)
		{
			if (s.isSaving)
			{
				s.SetValue(key, ToRawValue());
				return;
			}
			if (!s.HasKey(key)) return;
			AssignFromRaw(this, s.GetValue(key));
		}

		private static void AssignFromRaw(StatsValue target, object raw)
		{
			if (raw == null) return;
			if (raw is string vStr) { target.StringValue = new OptionalString(vStr); return; }
			if (raw is bool vBool) { target.BoolValue = new OptionalBool(vBool); return; }
			if (raw is long vLong) { target.IntValue = new OptionalLong(vLong); return; }
			if (raw is int vInt) { target.IntValue = new OptionalLong(vInt); return; }
			if (raw is ulong vWhole && vWhole <= long.MaxValue) { target.IntValue = new OptionalLong((long)vWhole); return; }
			if (raw is double vDouble) { target.DoubleValue = vDouble; return; }
			if (raw is float vFloat) { target.DoubleValue = (double)vFloat; return; }
			if (raw is ulong vULong) { target.DoubleValue = (double)vULong; return; }
			if (raw is IList vList)
			{
				var built = new List<StatsValue>();
				foreach (var elem in vList)
				{
					var inner = new StatsValue();
					AssignFromRaw(inner, elem);
					built.Add(inner);
				}
				target.ArrayValue = new OptionalArrayOfStatsValue(built.ToArray());
			}
		}
	}

	public class OptionalArrayOfStatsValue : OptionalArray<StatsValue>
	{
		public OptionalArrayOfStatsValue() { }
		public OptionalArrayOfStatsValue(StatsValue[] value)
		{
			HasValue = true;
			Value = value;
		}
	}

	// A container that owns a StatsValue field — this is how the generator emits parent models
	// that reference a primitive-oneOf schema (it calls field.SerializeAt(s, "key") instead of
	// the default s.Serialize(key, ref field) path).
	public class PlayerStat : JsonSerializable.ISerializable
	{
		public string key;
		public StatsValue value = new StatsValue();

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("key", ref key);
			value.SerializeAt(s, "value");
		}
	}

	[Test]
	public void StringBranch_RoundTrip()
	{
		var stat = new PlayerStat
		{
			key = "displayName",
			value = new StatsValue { StringValue = new OptionalString("Alice") }
		};

		var json = JsonSerializable.ToJson(stat);
		Assert.That(json, Is.EqualTo(@"{""key"":""displayName"",""value"":""Alice""}"));

		var clone = JsonSerializable.FromJson<PlayerStat>(json);
		Assert.That(clone.value.StringValue?.HasValue, Is.True);
		Assert.That(clone.value.StringValue.Value, Is.EqualTo("Alice"));
		Assert.That(clone.value.IntValue?.HasValue ?? false, Is.False);
		Assert.That(clone.value.BoolValue?.HasValue ?? false, Is.False);
	}

	[Test]
	public void IntBranch_RoundTrip()
	{
		var stat = new PlayerStat
		{
			key = "score",
			value = new StatsValue { IntValue = new OptionalLong(42) }
		};

		var json = JsonSerializable.ToJson(stat);
		Assert.That(json, Is.EqualTo(@"{""key"":""score"",""value"":42}"));

		var clone = JsonSerializable.FromJson<PlayerStat>(json);
		Assert.That(clone.value.IntValue?.HasValue, Is.True);
		Assert.That(clone.value.IntValue.Value, Is.EqualTo(42L));
	}

	[Test]
	public void DoubleBranch_RoundTrip()
	{
		var stat = new PlayerStat
		{
			key = "ratio",
			value = new StatsValue { DoubleValue = 0.5 }
		};

		var json = JsonSerializable.ToJson(stat);
		Assert.That(json, Is.EqualTo(@"{""key"":""ratio"",""value"":0.5}"));

		var clone = JsonSerializable.FromJson<PlayerStat>(json);
		Assert.That(clone.value.DoubleValue?.HasValue, Is.True);
		Assert.That(clone.value.DoubleValue.Value, Is.EqualTo(0.5));
	}

	// A whole number above long.MaxValue is a ulong in the tree a stream reads from. No integer branch holds
	// it, so it is the number branch, as it was when the parser gave a double for it.
	[TestCase("9223372036854775808", 9223372036854775808d)]
	[TestCase("12345678901234567890", 12345678901234567890d)]
	[TestCase("18446744073709551615", 18446744073709551615d)]
	[TestCase("18446744073709551616", 18446744073709551616d)]
	[TestCase("1e19", 1e19)]
	public void DoubleBranch_TakesAWholeNumberAboveTheLargestLong(string number, double expected)
	{
		var json = "{\"key\":\"id\",\"value\":" + number + "}";

		var clone = JsonSerializable.FromJson<PlayerStat>(json);
		Assert.That(clone.value.IntValue?.HasValue ?? false, Is.False);
		Assert.That(clone.value.DoubleValue?.HasValue, Is.True, "the number is not dropped");
		Assert.That(clone.value.DoubleValue.Value, Is.EqualTo(expected));

		// and the class the generator made, for the same text.
		var generated = JsonSerializable.FromJson<Beamable.Api.Autogenerated.Models.AuthV2BatchAccountsStat>(json);
		Assert.That(generated.value.IntValue?.HasValue ?? false, Is.False);
		Assert.That(generated.value.DoubleValue?.HasValue, Is.True, "the number is not dropped");
		Assert.That(generated.value.DoubleValue.Value, Is.EqualTo(expected));

		var array = JsonSerializable.FromJson<Beamable.Api.Autogenerated.Models.AuthV2BatchAccountsStat>("{\"value\":[" + number + ",1]}");
		Assert.That(array.value.ArrayValue.Value[0].DoubleValue.Value, Is.EqualTo(expected));
		Assert.That(array.value.ArrayValue.Value[1].IntValue.Value, Is.EqualTo(1));
	}

	[TestCase("9223372036854775808", 9223372036854775808d)]
	[TestCase("15000000000000000000", 15000000000000000000d)]
	[TestCase("18446744073709551615", 18446744073709551615d)]
	public void StatKey_KeepsAWholeNumberAboveTheLargestLong(string number, double expected)
	{
		// the case of the review: the value of a stat came back as null, and as [null,1] in an array.
		var stat = JsonSerializable.FromJson<Beamable.Api.Autogenerated.Models.StatKey>("{\"key\":\"score\",\"value\":" + number + "}");
		Assert.That(stat.value.ToJson(), Is.Not.EqualTo("null"));
		Assert.That(double.Parse(stat.value.ToJson(), CultureInfo.InvariantCulture), Is.EqualTo(expected));
		Assert.That(stat.value.DoubleValue.Value, Is.EqualTo(expected));

		var array = JsonSerializable.FromJson<Beamable.Api.Autogenerated.Models.StatKey>("{\"key\":\"score\",\"value\":[" + number + ",1]}");
		var written = (IList)Json.Deserialize(array.value.ToJson());
		Assert.That(written[0], Is.Not.Null, array.value.ToJson());
		Assert.That(System.Convert.ToDouble(written[0], CultureInfo.InvariantCulture), Is.EqualTo(expected));
		Assert.That(written[1], Is.EqualTo(1L));
	}

	[Test]
	public void EveryGeneratedWrapperWithANumberBranch_TakesAWholeNumberAboveTheLargestLong()
	{
		// every class the generator made a reader of raw values for. One that is generated again
		// without the ulong line is caught here.
		var wrappers = typeof(Beamable.Api.Autogenerated.Models.StatKey).Assembly.GetTypes()
			.Where(type => typeof(IRawJsonProvider).IsAssignableFrom(type)
			               && type.GetMethod("AssignFromRaw", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic) != null
			               && type.GetField("DoubleValue") != null)
			.ToList();
		Assert.That(wrappers.Count, Is.GreaterThanOrEqualTo(3), "the wrappers are found");

		foreach (var wrapper in wrappers)
		{
			var assign = wrapper.GetMethod("AssignFromRaw", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
			foreach (object raw in new object[] { 9223372036854775808UL, ulong.MaxValue, new List<object> { 15000000000000000000UL, 1L } })
			{
				var target = System.Activator.CreateInstance(wrapper);
				assign.Invoke(null, new[] { target, raw });
				string json = (string)wrapper.GetMethod("ToJson").Invoke(target, null);

				Assert.That(json, Is.Not.EqualTo("null"), wrapper.FullName);
				Assert.That(json, Does.Not.Contain("null"), wrapper.FullName + ": " + json);
			}
		}
	}

	// The parser makes a ulong only above long.MaxValue, but a caller can put any ulong into the dictionary a
	// model is read from. One that fits a long goes to the integer branch: through the number branch,
	// 2^53 + 1 comes back as 2^53.
	[TestCase(0UL)]
	[TestCase(9007199254740992UL)]
	[TestCase(9007199254740993UL)]
	[TestCase(9223372036854775807UL)]
	public void StatKey_FromADictionaryOfTheCaller_KeepsAUlongThatFitsALong(ulong number)
	{
		string digits = number.ToString(CultureInfo.InvariantCulture);

		// the case of the review.
		var key = new Beamable.Api.Autogenerated.Models.StatKey();
		JsonSerializable.Deserialize(key, new ArrayDict { { "key", "score" }, { "value", number } });
		Assert.That(key.value.ToJson(), Is.EqualTo(digits));
		Assert.That(key.value.IntValue.Value, Is.EqualTo((long)number));
		Assert.That(key.value.DoubleValue?.HasValue ?? false, Is.False);

		// in a list, beside one that no long holds.
		var listed = new Beamable.Api.Autogenerated.Models.StatKey();
		JsonSerializable.Deserialize(listed, new ArrayDict { { "key", "score" }, { "value", new List<object> { number, 9223372036854775808UL } } });
		Assert.That(listed.value.ToJson(), Does.StartWith("[" + digits + ","));
		Assert.That(listed.value.ArrayValue.Value[0].IntValue.Value, Is.EqualTo((long)number));
		Assert.That(listed.value.ArrayValue.Value[1].DoubleValue.Value, Is.EqualTo(9223372036854775808d));

		// the same dictionary into the other generated models, and into the copy of the reader in this file.
		var stat = new Beamable.Api.Autogenerated.Models.AuthV2BatchAccountsStat();
		JsonSerializable.Deserialize(stat, new ArrayDict { { "value", number } });
		Assert.That(stat.value.ToJson(), Is.EqualTo(digits));

		var copy = new PlayerStat();
		JsonSerializable.Deserialize(copy, new ArrayDict { { "key", "score" }, { "value", number } });
		Assert.That(copy.value.ToJson(), Is.EqualTo(digits));
	}

	[Test]
	public void EveryGeneratedWrapperWithAnIntegerBranch_TakesAUlongThatFitsALong()
	{
		var wrappers = typeof(Beamable.Api.Autogenerated.Models.StatKey).Assembly.GetTypes()
			.Where(type => typeof(IRawJsonProvider).IsAssignableFrom(type)
			               && type.GetMethod("AssignFromRaw", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic) != null
			               && type.GetField("IntValue") != null)
			.ToList();
		Assert.That(wrappers.Count, Is.GreaterThanOrEqualTo(3), "the wrappers are found");

		foreach (var wrapper in wrappers)
		{
			var assign = wrapper.GetMethod("AssignFromRaw", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
			foreach (ulong number in new[] { 0UL, 9007199254740993UL, 9223372036854775807UL })
			{
				var target = System.Activator.CreateInstance(wrapper);
				assign.Invoke(null, new[] { target, (object)number });
				Assert.That((string)wrapper.GetMethod("ToJson").Invoke(target, null), Is.EqualTo(number.ToString(CultureInfo.InvariantCulture)), wrapper.FullName);

				var asLong = System.Activator.CreateInstance(wrapper);
				assign.Invoke(null, new[] { asLong, (object)(long)number });
				Assert.That(wrapper.GetMethod("ToJson").Invoke(target, null), Is.EqualTo(wrapper.GetMethod("ToJson").Invoke(asLong, null)), wrapper.FullName + ": the ulong is read as the long is");
			}
		}
	}

	[Test]
	public void IntBranch_TakesTheLargestLong()
	{
		var generated = JsonSerializable.FromJson<Beamable.Api.Autogenerated.Models.AuthV2BatchAccountsStat>("{\"value\":9223372036854775807}");
		Assert.That(generated.value.IntValue.Value, Is.EqualTo(long.MaxValue));
		Assert.That(generated.value.DoubleValue?.HasValue ?? false, Is.False);
	}

	[Test]
	public void BoolBranch_RoundTrip()
	{
		var stat = new PlayerStat
		{
			key = "isActive",
			value = new StatsValue { BoolValue = new OptionalBool(true) }
		};

		var json = JsonSerializable.ToJson(stat);
		Assert.That(json, Is.EqualTo(@"{""key"":""isActive"",""value"":true}"));

		var clone = JsonSerializable.FromJson<PlayerStat>(json);
		Assert.That(clone.value.BoolValue?.HasValue, Is.True);
		Assert.That(clone.value.BoolValue.Value, Is.True);
	}

	[Test]
	public void ArrayBranch_RoundTripWithMixedPrimitives()
	{
		// Recursive array branch — each element is itself a StatsValue picking whichever primitive
		// branch matches the JSON token kind on the way back in.
		var stat = new PlayerStat
		{
			key = "tags",
			value = new StatsValue
			{
				ArrayValue = new OptionalArrayOfStatsValue(new[]
				{
					new StatsValue { StringValue = new OptionalString("alpha") },
					new StatsValue { IntValue = new OptionalLong(7) },
					new StatsValue { BoolValue = new OptionalBool(false) }
				})
			}
		};

		var json = JsonSerializable.ToJson(stat);
		Assert.That(json, Is.EqualTo(@"{""key"":""tags"",""value"":[""alpha"",7,false]}"));

		var clone = JsonSerializable.FromJson<PlayerStat>(json);
		Assert.That(clone.value.ArrayValue?.HasValue, Is.True);
		Assert.That(clone.value.ArrayValue.Value, Has.Length.EqualTo(3));
		Assert.That(clone.value.ArrayValue.Value[0].StringValue.Value, Is.EqualTo("alpha"));
		Assert.That(clone.value.ArrayValue.Value[1].IntValue.Value, Is.EqualTo(7L));
		Assert.That(clone.value.ArrayValue.Value[2].BoolValue.Value, Is.False);
	}

	[Test]
	public void NoBranchSet_SerializesAsNull()
	{
		var stat = new PlayerStat { key = "empty", value = new StatsValue() };

		var json = JsonSerializable.ToJson(stat);
		Assert.That(json, Is.EqualTo(@"{""key"":""empty"",""value"":null}"));
	}

	// Regression: CliRequester.RequestJson goes through JsonSerializable.Serialize(obj) which
	// uses SaveStream — and SaveStream.SerializeNestedJson throws NotImplementedException.
	// The wrapper must serialize via SetValue, not SerializeNestedJson, so request bodies that
	// contain a primitive-oneOf field don't crash. This test exercises the SaveStream path.
	[Test]
	public void SaveStream_StoresRawValueInDictionary()
	{
		var stat = new PlayerStat
		{
			key = "score",
			value = new StatsValue { IntValue = new OptionalLong(42) }
		};

		var dict = JsonSerializable.Serialize(stat);
		Assert.That(dict["key"], Is.EqualTo("score"));
		Assert.That(dict["value"], Is.EqualTo(42L));
	}

	[Test]
	public void SaveStream_ArrayBranchStoresFlattenedList()
	{
		var stat = new PlayerStat
		{
			key = "tags",
			value = new StatsValue
			{
				ArrayValue = new OptionalArrayOfStatsValue(new[]
				{
					new StatsValue { StringValue = new OptionalString("alpha") },
					new StatsValue { IntValue = new OptionalLong(7) }
				})
			}
		};

		var dict = JsonSerializable.Serialize(stat);
		Assert.That(dict["value"], Is.InstanceOf<IList>());
		var list = (IList)dict["value"];
		Assert.That(list[0], Is.EqualTo("alpha"));
		Assert.That(list[1], Is.EqualTo(7L));
	}
}
