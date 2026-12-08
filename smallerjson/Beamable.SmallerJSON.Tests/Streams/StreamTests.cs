using Beamable.Common.Pooling;
using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;

namespace Beamable.SmallerJSON.Tests.Streams;

/// <summary>
/// What the stream serializers and the pools are expected to do. The recorded output of every
/// stream method is in <see cref="StreamCharacterizationTests"/>.
/// </summary>
public class StreamTests
{
	[Test]
	public void ToJson_then_FromJson_gives_back_the_same_values()
	{
		var original = new Parent
		{
			title = "top",
			child = new Child("only", 1),
			children = new List<Child> { new Child("a", 1), new Child("b", 2) },
			scores = new Dictionary<string, int> { { "x", 1 }, { "y", 2 } }
		};

		var copy = JsonSerializable.FromJson<Parent>(JsonSerializable.ToJson(original));

		Assert.That(copy.title, Is.EqualTo("top"));
		Assert.That(copy.child.name, Is.EqualTo("only"));
		Assert.That(copy.child.count, Is.EqualTo(1));
		Assert.That(copy.children, Has.Count.EqualTo(2));
		Assert.That(copy.children[1].name, Is.EqualTo("b"));
		Assert.That(copy.children[1].count, Is.EqualTo(2));
		Assert.That(copy.scores, Is.EquivalentTo(original.scores));
	}

	[Test]
	public void ToJson_and_ToSmallerJson_write_the_same_document_for_objects_and_lists()
	{
		// not for a dictionary of numbers or text: ToSmallerJson writes those as an empty object.
		// streams.golden.txt records that.
		var value = new Parent
		{
			title = "top",
			child = new Child("only", 1),
			children = new List<Child> { new Child("a", 1) }
		};

		Assert.That(JsonSerializable.ToSmallerJson(value), Is.EqualTo(JsonSerializable.ToJson(value)));
	}

	[Test]
	public void Copy_makes_a_separate_object()
	{
		var original = new Parent { title = "top", child = new Child("only", 1) };

		var copy = original.Copy();
		copy.child.name = "changed";

		Assert.That(copy.title, Is.EqualTo("top"));
		Assert.That(original.child.name, Is.EqualTo("only"));
	}

	[Test]
	public void Serialize_writes_a_dictionary_that_Deserialize_reads()
	{
		var original = new Child("kid", 3);

		var data = JsonSerializable.Serialize(original);
		var copy = new Child();
		JsonSerializable.Deserialize(copy, data);

		Assert.That(data["name"], Is.EqualTo("kid"));
		Assert.That(data["count"], Is.EqualTo(3));
		Assert.That(copy.name, Is.EqualTo("kid"));
		Assert.That(copy.count, Is.EqualTo(3));
	}

	[Test]
	public void Merge_keeps_fields_that_the_update_leaves_out()
	{
		var list = new EntryList { entries = { new Entry(1, "one", 10), new Entry(2, "two", 20) } };
		var update = (IDictionary<string, object>)Json.Deserialize("{\"entries\":[{\"id\":2,\"label\":\"changed\"},{\"id\":3,\"label\":\"three\"}]}");

		JsonSerializable.Deserialize(list, update, JsonSerializable.ListMode.kMerge);

		Assert.That(list.entries, Has.Count.EqualTo(3));
		Assert.That(list.entries[0].label, Is.EqualTo("one"));
		Assert.That(list.entries[1].label, Is.EqualTo("changed"));
		Assert.That(list.entries[1].amount, Is.EqualTo(20), "the update did not mention the amount");
		Assert.That(list.entries[2].id, Is.EqualTo(3));
	}

	[Test]
	public void Replace_drops_what_the_update_leaves_out()
	{
		var list = new EntryList { entries = { new Entry(1, "one", 10), new Entry(2, "two", 20) } };
		var update = (IDictionary<string, object>)Json.Deserialize("{\"entries\":[{\"id\":2,\"label\":\"changed\"}]}");

		JsonSerializable.Deserialize(list, update, JsonSerializable.ListMode.kReplace);

		Assert.That(list.entries, Has.Count.EqualTo(1));
		Assert.That(list.entries[0].id, Is.EqualTo(2));
		Assert.That(list.entries[0].label, Is.EqualTo("changed"));
		Assert.That(list.entries[0].amount, Is.EqualTo(0), "a replaced entry starts from a new object");
	}

	[Test]
	public void Delete_removes_the_entries_with_the_given_ids()
	{
		var list = new EntryList { entries = { new Entry(1, "one", 10), new Entry(2, "two", 20), new Entry(3, "three", 30) } };
		var data = (IDictionary<string, object>)Json.Deserialize("{\"entries\":[{\"id\":2}]}");

		JsonSerializable.Delete(list, data);

		Assert.That(list.entries.ConvertAll(entry => entry.id), Is.EqualTo(new long[] { 1, 3 }));
	}

	[Test]
	public void TypeLookupFactory_creates_the_sub_type_named_in_the_type_field()
	{
		var original = new Drawing
		{
			shapes = new Shape[] { new Circle { type = "circle", radius = 2 }, new Square { type = "square", side = 3 } },
			main = new Square { type = "square", side = 5 }
		};
		var json = JsonSerializable.ToJson(original);
		var factory = new JsonSerializable.TypeLookupFactory<Shape>()
		              .Add<Circle>("circle")
		              .Add<Square>("square");

		var copy = JsonSerializable.FromJson<Drawing>(json, new List<JsonSerializable.ISerializableFactory> { factory });

		Assert.That(copy.shapes, Has.Length.EqualTo(2));
		Assert.That(copy.shapes[0], Is.TypeOf<Circle>());
		Assert.That(((Circle)copy.shapes[0]).radius, Is.EqualTo(2));
		Assert.That(copy.shapes[1], Is.TypeOf<Square>());
		Assert.That(((Square)copy.shapes[1]).side, Is.EqualTo(3));
		Assert.That(copy.main, Is.TypeOf<Square>());
		Assert.That(((Square)copy.main).side, Is.EqualTo(5));
	}

	[Test]
	public void Without_a_factory_the_declared_type_is_created()
	{
		var original = new Drawing { shapes = new Shape[] { new Circle { type = "circle", radius = 2 } } };

		var copy = JsonSerializable.FromJson<Drawing>(JsonSerializable.ToJson(original));

		Assert.That(copy.shapes[0], Is.TypeOf<Shape>());
		Assert.That(copy.shapes[0].type, Is.EqualTo("circle"));
	}

	[Test]
	public void TypeLookupFactory_leaves_null_for_a_type_it_does_not_know()
	{
		var factory = new JsonSerializable.TypeLookupFactory<Shape>().Add<Circle>("circle");
		var json = "{\"shapes\":[{\"type\":\"circle\",\"radius\":1},{\"type\":\"triangle\"},{\"radius\":4}]}";

		var copy = JsonSerializable.FromJson<Drawing>(json, new List<JsonSerializable.ISerializableFactory> { factory });

		Assert.That(copy.shapes, Has.Length.EqualTo(3));
		Assert.That(copy.shapes[0], Is.TypeOf<Circle>());
		Assert.That(copy.shapes[1], Is.Null, "the factory does not know the type 'triangle'");
		Assert.That(copy.shapes[2], Is.Null, "the element has no type field");
	}

	[Test]
	public void A_factory_given_to_one_FromJson_call_is_not_used_by_the_next()
	{
		var json = JsonSerializable.ToJson(new Drawing { shapes = new Shape[] { new Circle { type = "circle", radius = 2 } } });
		var factory = new JsonSerializable.TypeLookupFactory<Shape>().Add<Circle>("circle");

		// the load stream comes from a pool, so the second call gets the stream the first one used.
		var first = JsonSerializable.FromJson<Drawing>(json, new List<JsonSerializable.ISerializableFactory> { factory });
		var second = JsonSerializable.FromJson<Drawing>(json);

		Assert.That(first.shapes[0], Is.TypeOf<Circle>());
		Assert.That(second.shapes[0], Is.TypeOf<Shape>());
	}

	[Test]
	public void JsonString_from_text_parses_only_when_asked()
	{
		var json = JsonString.FromJson("{\"a\":1}");

		Assert.That(json.Json, Is.EqualTo("{\"a\":1}"));
		Assert.That(json.ValueObject, Is.InstanceOf<ArrayDict>());
		Assert.That(((ArrayDict)json.ValueObject)["a"], Is.EqualTo(1L));
		Assert.That(json.ValueObject, Is.SameAs(json.ValueObject), "the parsed value is kept");
	}

	[Test]
	public void JsonString_from_a_value_writes_it_when_asked()
	{
		var json = JsonString.FromValue(new ArrayDict { { "a", 1L }, { "b", "x" } });

		Assert.That(json.Json, Is.EqualTo("{\"a\":1,\"b\":\"x\"}"));
	}

	[Test]
	public void JsonString_from_a_serializable_reads_back_as_that_type()
	{
		var json = JsonString.FromSerializable(new Child("kid", 3));

		var copy = json.Deserialize<Child>();

		Assert.That(json.Json, Is.EqualTo("{\"name\":\"kid\",\"count\":3}"));
		Assert.That(copy.name, Is.EqualTo("kid"));
		Assert.That(copy.count, Is.EqualTo(3));
	}

	[Test]
	public void FromJson_reports_a_document_that_is_not_an_object_and_returns_null()
	{
		using var log = new LogCapture();

		var result = JsonSerializable.FromJson<Child>("[1,2]");

		Assert.That(result, Is.Null);
		Assert.That(log.messages, Has.Count.EqualTo(1));
		Assert.That(log.messages[0], Does.StartWith("error: Could not deserialize json into type"));
	}

	[Test]
	public void FromJson_throws_for_a_document_that_is_not_an_object_when_asked_to()
	{
		Assert.Throws<ArgumentException>(() => JsonSerializable.FromJson<Child>("[1,2]", throwOnInvalidJson: true));
	}

	// ---- JsonLog

	[Test]
	public void JsonLog_sends_each_kind_of_message_to_its_handler()
	{
		using var log = new LogCapture();

		JsonLog.Warning("careful");
		JsonLog.Error("broken");
		JsonLog.Error(new InvalidOperationException("thrown"));

		Assert.That(log.messages, Is.EqualTo(new[]
		{
			"warning: careful",
			"error: broken",
			"exception: InvalidOperationException: thrown"
		}));
	}

	[Test]
	public void JsonLog_without_handlers_drops_the_message()
	{
		using var log = new LogCapture();
		JsonLog.WarningHandler = null;
		JsonLog.ErrorHandler = null;
		JsonLog.ExceptionHandler = null;

		Assert.DoesNotThrow(() =>
		{
			JsonLog.Warning("careful");
			JsonLog.Error("broken");
			JsonLog.Error(new InvalidOperationException("thrown"));
			JsonLog.Assert(false);
		});
	}

	[Test]
	public void JsonLog_sends_an_exception_to_the_error_handler_when_there_is_no_exception_handler()
	{
		using var log = new LogCapture();
		JsonLog.ExceptionHandler = null;

		JsonLog.Error(new InvalidOperationException("thrown"));

		Assert.That(log.messages, Has.Count.EqualTo(1));
		Assert.That(log.messages[0], Does.StartWith("error: System.InvalidOperationException: thrown"));
	}

	[Test]
	public void JsonLog_Assert_reports_only_a_false_condition()
	{
		using var log = new LogCapture();

		JsonLog.Assert(true);
		Assert.That(log.messages, Is.Empty);

		JsonLog.Assert(false);
		Assert.That(log.messages, Is.EqualTo(new[] { "exception: Exception: Assertion failed" }));
	}

	// ---- pools

	private class Pooled : ClassPool<Pooled>
	{
		public int recycled;
		public string state;

		public override void OnRecycle()
		{
			recycled++;
			state = null;
		}
	}

	[Test]
	public void ClassPool_hands_out_a_recycled_object_again()
	{
		var first = Pooled.Spawn();
		var recycledBefore = first.recycled;
		first.state = "used";
		first.Recycle();

		var second = Pooled.Spawn();

		Assert.That(second, Is.SameAs(first));
		Assert.That(second.recycled, Is.EqualTo(recycledBefore + 1));
		Assert.That(second.state, Is.Null, "OnRecycle clears the object before it is handed out again");
		second.Recycle();
	}

	[Test]
	public void ClassPool_gives_different_objects_while_both_are_in_use()
	{
		var first = Pooled.Spawn();
		var second = Pooled.Spawn();

		Assert.That(second, Is.Not.SameAs(first));

		first.Recycle();
		second.Recycle();
	}

	[Test]
	public void ClassPool_Dispose_recycles()
	{
		Pooled first;
		using (first = Pooled.Spawn())
		{
			first.state = "used";
		}

		Assert.That(first.recycled, Is.GreaterThanOrEqualTo(1));
		Assert.That(first.state, Is.Null);
	}

	[Test]
	public void ClassPool_ClearList_recycles_every_element_and_empties_the_list()
	{
		var list = new LinkedList<Pooled>();
		var a = Pooled.Spawn();
		var b = Pooled.Spawn();
		var recycledBefore = a.recycled + b.recycled;
		list.AddLast(a);
		list.AddLast(b);

		Pooled.ClearList(list);

		Assert.That(list, Is.Empty);
		Assert.That(a.recycled + b.recycled, Is.EqualTo(recycledBefore + 2));
	}

	[Test]
	public void StringBuilderPool_hands_out_an_empty_builder_every_time()
	{
		System.Text.StringBuilder used;
		using (var first = StringBuilderPool.StaticPool.Spawn())
		{
			first.Builder.Append("left over");
			used = first.Builder;
		}

		using (var second = StringBuilderPool.StaticPool.Spawn())
		{
			Assert.That(second.Builder, Is.SameAs(used), "the builder that was just returned is handed out again");
			Assert.That(second.Builder.Length, Is.EqualTo(0));
		}
	}

	[Test]
	public void StringBuilderPool_still_gives_a_builder_when_more_are_in_use_than_it_holds()
	{
		// the static pool holds four builders.
		var spawned = new List<StringBuilderPool.PooledStringBuilder>();
		var builders = new HashSet<System.Text.StringBuilder>();
		for (var i = 0; i < 7; i++)
		{
			var pooled = StringBuilderPool.StaticPool.Spawn();
			spawned.Add(pooled);
			builders.Add(pooled.Builder);
		}

		Assert.That(builders, Has.Count.EqualTo(7), "every builder in use is a different one");

		foreach (var pooled in spawned)
		{
			pooled.Dispose();
		}
	}

	[Test]
	public void StringBuilderPool_static_pools_exist()
	{
		using var small = StringBuilderPool.StaticPool.Spawn();
		using var large = StringBuilderPool.LargeStaticPool.Spawn();

		Assert.That(small.Builder, Is.Not.Null);
		Assert.That(large.Builder, Is.Not.Null);
	}
}
