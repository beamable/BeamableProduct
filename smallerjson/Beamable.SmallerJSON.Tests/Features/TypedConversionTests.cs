using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Beamable.SmallerJSON.Tests.Features;

/// <summary>
/// <see cref="Json.ConvertToType{T}"/>, <see cref="Json.Populate(string, object)"/>, and the
/// converters and instance factories of <see cref="Json.Converters"/>.
/// </summary>
public class TypedConversionTests
{
	[Serializable]
	public class Inner
	{
		public string label;
		public int weight;
	}

	[Serializable]
	public class Outer
	{
		public string name;
		public int count;
		public Inner inner;
		public List<int> numbers;
		public Dictionary<string, string> tags;
		[SerializeField] private string secret;

		public string Secret => secret;
	}

	[Serializable]
	public class WithCallback : ISerializationCallbackReceiver
	{
		public int value;
		[NonSerialized] public int afterDeserialize;

		public void OnBeforeSerialize() { }

		public void OnAfterDeserialize()
		{
			afterDeserialize++;
		}
	}

	[TearDown]
	public void RemoveConverters()
	{
		Json.Converters.Clear();
	}

	// ---- ConvertToType

	[Test]
	public void ConvertToType_gives_the_same_object_as_Deserialize()
	{
		const string json = "{\"name\":\"n\",\"count\":3,\"inner\":{\"label\":\"l\",\"weight\":2},\"numbers\":[1,2],\"tags\":{\"a\":\"b\"},\"secret\":\"s\"}";

		var tree = Json.Deserialize(json);
		var fromTree = Json.ConvertToType<Outer>(tree);
		var fromText = Json.Deserialize<Outer>(json);

		Assert.That(Golden.Dump.Graph(fromTree), Is.EqualTo(Golden.Dump.Graph(fromText)));
		Assert.That(fromTree.inner.weight, Is.EqualTo(2));
		Assert.That(fromTree.Secret, Is.EqualTo("s"));
	}

	[Test]
	public void ConvertToType_reads_a_part_of_a_tree()
	{
		var tree = (ArrayDict)Json.Deserialize("{\"payload\":{\"label\":\"l\",\"weight\":2},\"other\":1}");

		var inner = (Inner)Json.ConvertToType(tree["payload"], typeof(Inner));

		Assert.That(inner.label, Is.EqualTo("l"));
		Assert.That(inner.weight, Is.EqualTo(2));
	}

	[Test]
	public void ConvertToType_reads_lists_dictionaries_and_single_values()
	{
		Assert.That(Json.ConvertToType<List<int>>(Json.Deserialize("[1,2,3]")), Is.EqualTo(new[] { 1, 2, 3 }));
		Assert.That(Json.ConvertToType<int[]>(Json.Deserialize("[1,2,3]")), Is.EqualTo(new[] { 1, 2, 3 }));
		Assert.That(Json.ConvertToType<Dictionary<string, long>>(Json.Deserialize("{\"a\":1}"))["a"], Is.EqualTo(1L));
		Assert.That(Json.ConvertToType<string>(Json.Deserialize("\"x\"")), Is.EqualTo("x"));
		Assert.That(Json.ConvertToType<double>(Json.Deserialize("1.5")), Is.EqualTo(1.5d));
	}

	[Test]
	public void Deserialize_reads_documents_that_are_not_an_object()
	{
		Assert.That(Json.Deserialize<List<string>>("[\"a\",\"b\"]"), Is.EqualTo(new[] { "a", "b" }));
		Assert.That(Json.Deserialize<Inner[]>("[{\"label\":\"l\"}]")[0].label, Is.EqualTo("l"));
		Assert.That(Json.Deserialize<Dictionary<string, int>>("{\"a\":1,\"b\":2}"), Has.Count.EqualTo(2));
		Assert.That(Json.Deserialize<long>("12"), Is.EqualTo(12L));
		Assert.That(Json.Deserialize<bool>("true"), Is.True);
	}

	[Test]
	public void ConvertToType_needs_a_type()
	{
		Assert.Throws<ArgumentNullException>(() => Json.ConvertToType(new ArrayDict(), null));
	}

	// ---- Populate

	[Test]
	public void Populate_sets_the_fields_the_json_has_and_keeps_the_others()
	{
		var target = new Outer { name = "before", count = 7, numbers = new List<int> { 9 } };

		Json.Populate("{\"name\":\"after\"}", target);

		Assert.That(target.name, Is.EqualTo("after"));
		Assert.That(target.count, Is.EqualTo(7));
		Assert.That(target.numbers, Is.EqualTo(new[] { 9 }));
		Assert.That(target.inner, Is.Null, "a field the JSON does not have is not given a default either");
	}

	[Test]
	public void Populate_fills_a_nested_object_that_is_there_already()
	{
		var inner = new Inner { label = "before", weight = 5 };
		var target = new Outer { inner = inner };

		Json.Populate("{\"inner\":{\"label\":\"after\"}}", target);

		Assert.That(target.inner, Is.SameAs(inner));
		Assert.That(inner.label, Is.EqualTo("after"));
		Assert.That(inner.weight, Is.EqualTo(5));
	}

	[Test]
	public void Populate_makes_a_nested_object_that_is_not_there()
	{
		var target = new Outer();

		Json.Populate("{\"inner\":{\"label\":\"new\"}}", target);

		Assert.That(target.inner.label, Is.EqualTo("new"));
		Assert.That(target.inner.weight, Is.EqualTo(0));
	}

	[Test]
	public void Populate_replaces_lists_and_dictionaries_as_a_whole()
	{
		var target = new Outer
		{
			numbers = new List<int> { 1, 2, 3 },
			tags = new Dictionary<string, string> { { "old", "x" } }
		};

		Json.Populate("{\"numbers\":[9],\"tags\":{\"new\":\"y\"}}", target);

		Assert.That(target.numbers, Is.EqualTo(new[] { 9 }));
		Assert.That(target.tags.Keys, Is.EqualTo(new[] { "new" }));
	}

	[Test]
	public void Populate_sets_private_serialized_fields()
	{
		var target = new Outer();

		Json.Populate("{\"secret\":\"s\"}", target);

		Assert.That(target.Secret, Is.EqualTo("s"));
	}

	[Test]
	public void Populate_calls_OnAfterDeserialize()
	{
		var target = new WithCallback { value = 1 };

		Json.Populate("{\"value\":2}", target);

		Assert.That(target.value, Is.EqualTo(2));
		Assert.That(target.afterDeserialize, Is.EqualTo(1));
	}

	[Test]
	public void Populate_accepts_a_tree()
	{
		var target = new Inner { label = "before", weight = 5 };

		Json.Populate((ArrayDict)Json.Deserialize("{\"weight\":6}"), target);

		Assert.That(target.label, Is.EqualTo("before"));
		Assert.That(target.weight, Is.EqualTo(6));
	}

	[Test]
	public void Populate_refuses_what_it_cannot_fill()
	{
		Assert.Throws<ArgumentException>(() => Json.Populate("[1,2]", new Outer()));
		Assert.Throws<ArgumentException>(() => Json.Populate("12", new Outer()));
		Assert.Throws<ArgumentNullException>(() => Json.Populate((string)null, new Outer()));
		Assert.Throws<ArgumentNullException>(() => Json.Populate("{}", null));
		Assert.Throws<ArgumentException>(() => Json.Populate("{}", new Vector2(1, 2)));
	}

	// ---- converters

	public struct Money
	{
		public long cents;
		public string currency;
	}

	[Serializable]
	public class Price
	{
		public string item;
		public Money cost;
		public Money? discount;
		public List<Money> history;
	}

	/// <summary>Reads and writes <see cref="Money"/> as text, such as "12.50 EUR".</summary>
	private class MoneyConverter : IJsonTypeConverter
	{
		public int reads;
		public int writes;

		public bool CanConvert(Type type) => type == typeof(Money);

		public object FromJson(object node, Type type)
		{
			reads++;
			var parts = ((string)node).Split(' ');
			var amount = decimal.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
			return new Money { cents = (long)(amount * 100), currency = parts[1] };
		}

		public object ToJson(object value)
		{
			writes++;
			var money = (Money)value;
			return (money.cents / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " " + money.currency;
		}
	}

	[Test]
	public void A_converter_writes_its_type()
	{
		Json.Converters.Add(new MoneyConverter());
		var price = new Price
		{
			item = "sword",
			cost = new Money { cents = 1250, currency = "EUR" },
			history = new List<Money> { new Money { cents = 100, currency = "USD" } }
		};

		var json = Json.Serialize(price, null);

		Assert.That(json, Is.EqualTo("{\"item\":\"sword\",\"cost\":\"12.50 EUR\",\"discount\":null,\"history\":[\"1.00 USD\"]}"));
	}

	[Test]
	public void A_converter_reads_its_type()
	{
		var converter = new MoneyConverter();
		Json.Converters.Add(converter);

		var price = Json.Deserialize<Price>("{\"item\":\"sword\",\"cost\":\"12.50 EUR\",\"discount\":\"1.00 EUR\",\"history\":[\"1.00 USD\",\"2.00 USD\"]}");

		Assert.That(price.cost.cents, Is.EqualTo(1250));
		Assert.That(price.cost.currency, Is.EqualTo("EUR"));
		Assert.That(price.discount.Value.cents, Is.EqualTo(100), "a nullable of the type goes to the converter too");
		Assert.That(price.history, Has.Count.EqualTo(2));
		Assert.That(price.history[1].cents, Is.EqualTo(200));
		Assert.That(converter.reads, Is.EqualTo(4));
	}

	[Test]
	public void A_converter_is_not_asked_for_null()
	{
		var converter = new MoneyConverter();
		Json.Converters.Add(converter);

		var price = Json.Deserialize<Price>("{\"item\":\"sword\",\"discount\":null}");

		Assert.That(price.discount.HasValue, Is.True, "a null becomes the default of the type, as for every field");
		Assert.That(price.discount.Value.cents, Is.EqualTo(0));
		Assert.That(converter.reads, Is.EqualTo(0));
	}

	[Test]
	public void Without_the_converter_the_type_is_read_and_written_field_by_field()
	{
		var price = new Price { item = "sword", cost = new Money { cents = 1250, currency = "EUR" }, history = new List<Money>() };

		var json = Json.Serialize(price, null);

		Assert.That(json, Does.Contain("\"cost\":{\"cents\":1250,\"currency\":\"EUR\"}"));
	}

	[Test]
	public void A_removed_converter_is_no_longer_used()
	{
		var converter = new MoneyConverter();
		Json.Converters.Add(converter);
		Assert.That(Json.Serialize(new Money { cents = 100, currency = "USD" }, null), Is.EqualTo("\"1.00 USD\""));

		Assert.That(Json.Converters.Remove(converter), Is.True);
		Assert.That(Json.Converters.Remove(converter), Is.False);

		Assert.That(Json.Serialize(new Money { cents = 100, currency = "USD" }, null), Is.EqualTo("{\"cents\":100,\"currency\":\"USD\"}"));
		Assert.That(Json.Converters.ConverterCount, Is.EqualTo(0));
	}

	private class FixedConverter : IJsonTypeConverter
	{
		private readonly string _text;

		public FixedConverter(string text)
		{
			_text = text;
		}

		public bool CanConvert(Type type) => type == typeof(Money);
		public object FromJson(object node, Type type) => new Money { currency = _text };
		public object ToJson(object value) => _text;
	}

	[Test]
	public void The_converter_that_was_added_last_wins()
	{
		Json.Converters.Add(new FixedConverter("first"));
		Assert.That(Json.Serialize(new Money(), null), Is.EqualTo("\"first\""));

		Json.Converters.Add(new FixedConverter("second"));

		Assert.That(Json.Serialize(new Money(), null), Is.EqualTo("\"second\""));
		Assert.That(Json.Deserialize<Money>("\"x\"").currency, Is.EqualTo("second"));
	}

	[Test]
	public void Adding_the_same_converter_twice_registers_it_once()
	{
		var converter = new MoneyConverter();

		Json.Converters.Add(converter);
		Json.Converters.Add(converter);

		Assert.That(Json.Converters.ConverterCount, Is.EqualTo(1));
		Assert.Throws<ArgumentNullException>(() => Json.Converters.Add(null));
	}

	private class PassThroughConverter : IJsonTypeConverter
	{
		public bool CanConvert(Type type) => type == typeof(Money) || type == typeof(Inner);
		public object FromJson(object node, Type type) => throw new NotSupportedException();

		// a new box for the struct, the same instance for the class: both mean "write it the usual way".
		public object ToJson(object value) => value is Money money ? (object)new Money { cents = money.cents, currency = money.currency } : value;
	}

	[Test]
	public void A_converter_that_gives_back_its_own_type_does_not_loop()
	{
		Json.Converters.Add(new PassThroughConverter());

		Assert.That(Json.Serialize(new Money { cents = 1, currency = "X" }, null), Is.EqualTo("{\"cents\":1,\"currency\":\"X\"}"));
		Assert.That(Json.Serialize(new Inner { label = "l", weight = 2 }, null), Is.EqualTo("{\"label\":\"l\",\"weight\":2}"));
	}

	private class TreeConverter : IJsonTypeConverter
	{
		public bool CanConvert(Type type) => type == typeof(Money);

		public object FromJson(object node, Type type)
		{
			var list = (System.Collections.IList)node;
			return new Money { cents = (long)list[0], currency = (string)list[1] };
		}

		public object ToJson(object value)
		{
			var money = (Money)value;
			return new List<object> { money.cents, money.currency };
		}
	}

	[Test]
	public void A_converter_may_give_a_list_or_a_dictionary()
	{
		Json.Converters.Add(new TreeConverter());

		var json = Json.Serialize(new Price { item = "i", cost = new Money { cents = 5, currency = "EUR" }, history = new List<Money>() }, null);
		var back = Json.Deserialize<Price>(json);

		Assert.That(json, Does.Contain("\"cost\":[5,\"EUR\"]"));
		Assert.That(back.cost.cents, Is.EqualTo(5));
		Assert.That(back.cost.currency, Is.EqualTo("EUR"));
	}

	// ---- instance factories

	public class NoDefaultConstructor
	{
		public string name;
		[NonSerialized] public string madeBy;

		public NoDefaultConstructor(string madeBy)
		{
			this.madeBy = madeBy;
		}
	}

	[Serializable]
	public class Holder
	{
		public NoDefaultConstructor item;
	}

	private class Factory : IJsonInstanceFactory
	{
		private readonly string _name;

		public Factory(string name)
		{
			_name = name;
		}

		public bool CanCreate(Type type) => type == typeof(NoDefaultConstructor);
		public object Create(Type type) => new NoDefaultConstructor(_name);
	}

	[Test]
	public void An_instance_factory_makes_the_objects_of_its_type()
	{
		Json.Converters.AddInstanceFactory(new Factory("factory"));

		var holder = Json.Deserialize<Holder>("{\"item\":{\"name\":\"n\"}}");

		Assert.That(holder.item.madeBy, Is.EqualTo("factory"));
		Assert.That(holder.item.name, Is.EqualTo("n"));
	}

	[Test]
	public void Without_a_factory_a_type_without_a_default_constructor_cannot_be_made()
	{
		Assert.Throws<MissingMethodException>(() => Json.Deserialize<Holder>("{\"item\":{\"name\":\"n\"}}"));
	}

	[Test]
	public void The_instance_factory_that_was_added_last_wins_and_can_be_removed()
	{
		var first = new Factory("first");
		var second = new Factory("second");
		Json.Converters.AddInstanceFactory(first);
		Json.Converters.AddInstanceFactory(second);

		Assert.That(Json.Deserialize<NoDefaultConstructor>("{\"name\":\"n\"}").madeBy, Is.EqualTo("second"));

		Assert.That(Json.Converters.RemoveInstanceFactory(second), Is.True);
		Assert.That(Json.Deserialize<NoDefaultConstructor>("{\"name\":\"n\"}").madeBy, Is.EqualTo("first"));
		Assert.That(Json.Converters.InstanceFactoryCount, Is.EqualTo(1));
	}

	[Test]
	public void Clear_removes_converters_and_factories()
	{
		Json.Converters.Add(new MoneyConverter());
		Json.Converters.AddInstanceFactory(new Factory("f"));

		Json.Converters.Clear();

		Assert.That(Json.Converters.ConverterCount, Is.EqualTo(0));
		Assert.That(Json.Converters.InstanceFactoryCount, Is.EqualTo(0));
		Assert.That(Json.Converters.TryGetConverter(typeof(Money), out _), Is.False);
		Assert.That(Json.Converters.TryCreateInstance(typeof(NoDefaultConstructor), out _), Is.False);
	}
}
