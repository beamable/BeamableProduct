using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Beamable.SmallerJSON.Tests.Features;

/// <summary>
/// <see cref="Json.Deserialize{T}"/> reads through a tape without building the full tree. Before, it parsed
/// the whole text into a tree and converted the tree. Both ways are still there, and these tests run
/// every input through both and compare: the same object, or the same exception.
///
/// The inputs are a set of documents, each of them cut off after every character, and each of
/// them with every character replaced by something that breaks it. The parser forgives a lot,
/// and what it makes of a broken document must not depend on the way it was read.
/// </summary>
[SetCulture("")]
[NonParallelizable]
public class TypedTapeReadTests
{
	public enum Kind { None, Sword, Shield }

	[Serializable]
	public class Leaf
	{
		public string name;
		public double value;
	}

	[Serializable]
	public struct Pair
	{
		public int x;
		public long y;
	}

	[Serializable]
	public class WithCallback : ISerializationCallbackReceiver
	{
		public int raw;
		[NonSerialized] public int doubled;

		public void OnBeforeSerialize() { }
		public void OnAfterDeserialize() { doubled = raw * 2; }
	}

	[Serializable]
	public class ThrowsOnce : ISerializationCallbackReceiver
	{
		public static int Calls;
		public int value;

		public void OnBeforeSerialize() { }
		public void OnAfterDeserialize()
		{
			if (++Calls == 1) throw new InvalidOperationException("callback failure");
		}
	}

	[Test]
	public void Typed_read_propagates_the_first_callback_failure()
	{
		ThrowsOnce.Calls = 0;
		var error = Assert.Throws<InvalidOperationException>(() => Json.Deserialize<ThrowsOnce>("{\"value\":17}"));
		Assert.That(error.Message, Is.EqualTo("callback failure"));
		Assert.That(ThrowsOnce.Calls, Is.EqualTo(1));
	}

	[Test]
	public void Broken_root_does_not_invoke_a_completed_child_callback()
	{
		ThrowsOnce.Calls = 0;
		var result = Json.Deserialize<ThrowsOnceContainer>("{\"child\":{\"value\":17},");
		Assert.That(result.child.value, Is.Zero);
		Assert.That(ThrowsOnce.Calls, Is.Zero);
	}

	[Serializable]
	public class ThrowsOnceContainer
	{
		public ThrowsOnce child;
	}

	[Serializable]
	public class Renamed
	{
		[UnityEngine.Serialization.FormerlySerializedAs("oldName")]
		public string newName;
		public int count;
	}

	[Serializable]
	public class Root
	{
		public long id;
		public string text;
		public int amount;
		public float weight;
		public bool flag;
		public Kind kind;
		public Leaf leaf;
		public Pair pair;
		public List<Leaf> leaves;
		public Leaf[] leafArray;
		public int[] numbers;
		public List<string> words;
		public List<List<int>> nested;
		public Dictionary<string, string> labels;
		public Dictionary<string, Leaf> byName;
		public Dictionary<string, List<int>> lists;
		public int? maybe;
		public Pair? maybePair;
		public object anything;
		public ArrayDict tree;
		public List<object> loose;
		public WithCallback callback;
		public Renamed renamed;
		public Root child;
	}

	private const string Full =
		"{\"id\":9000000001,\"text\":\"a \\\"quoted\\\" text\",\"amount\":7,\"weight\":1.5,\"flag\":true,\"kind\":2,"
		+ "\"leaf\":{\"name\":\"one\",\"value\":1.25},\"pair\":{\"x\":3,\"y\":4},"
		+ "\"leaves\":[{\"name\":\"a\",\"value\":1},{\"value\":2,\"name\":\"b\"},null,{}],"
		+ "\"leafArray\":[{\"name\":\"c\",\"value\":3}],\"numbers\":[1,2,3],\"words\":[\"x\",\"y\"],\"nested\":[[1],[2,3],[]],"
		+ "\"labels\":{\"k\":\"v\",\"k2\":\"v2\"},\"byName\":{\"l\":{\"name\":\"d\",\"value\":4}},\"lists\":{\"p\":[5,6]},"
		+ "\"maybe\":5,\"maybePair\":{\"x\":1,\"y\":2},\"anything\":{\"free\":[1,\"two\",null]},\"tree\":{\"t\":true},\"loose\":[1,{\"a\":2}],"
		+ "\"callback\":{\"raw\":21},\"renamed\":{\"oldName\":\"was\",\"count\":2},"
		+ "\"child\":{\"id\":1,\"leaf\":{\"name\":\"deep\"},\"child\":{\"amount\":3}}}";

	private static readonly string[] Documents =
	{
		Full,
		"{}",
		"[]",
		"null",
		"5",
		"\"text\"",
		"{\"unknown\":{\"a\":[1,2,{\"b\":3}]},\"id\":4,\"alsoUnknown\":[],\"amount\":5}",
		"{\"amount\":1,\"amount\":2,\"id\":3,\"id\":4}",
		"{\"leaf\":null,\"leaves\":null,\"numbers\":null,\"labels\":null,\"pair\":null,\"maybe\":null,\"text\":null}",
		"{\"leaf\":[],\"amount\":\"12\",\"text\":5,\"flag\":\"true\",\"kind\":\"Shield\",\"weight\":2}",
		"{\"leaves\":[{\"name\":\"a\"},,{\"name\":\"b\"}],,\"amount\":3,}",
		"{ \"id\" : 1 ,\n\t\"leaf\" : { \"name\" : \"spaced\" } , \"numbers\" : [ 1 , 2 ] }",
		"{\"renamed\":{\"newName\":\"new\",\"oldName\":\"old\"},\"callback\":{\"raw\":1,\"raw\":5}}",
		"{\"labels\":{\"k\":\"a\",\"k\":\"b\"},\"byName\":{\"x\":null,\"y\":{}}}",
		"{\"nested\":[[1,[2]],5,null],\"lists\":{\"a\":5}}",
		"{\"pair\":{\"x\":1.5},\"numbers\":[1,\"2\",3.0]}",
		"{\"amount\":99999999999}",
		"{\"kind\":\"NoSuchKind\"}",
		"{\"leaf\":5}",
		"{\"numbers\":{\"a\":1}}",
		"{\"leaf\":{\"name\":{\"deep\":1}}}",
		"{\"numbers\":[1:2],\"id\":3}",
		"[1,:,2]",
	};

	private static readonly Type[] Targets =
	{
		typeof(Root), typeof(Leaf), typeof(Pair), typeof(Pair?), typeof(List<Leaf>), typeof(Leaf[]), typeof(int[]),
		typeof(Dictionary<string, Leaf>), typeof(Dictionary<string, int>), typeof(Dictionary<int, int>), typeof(object),
		typeof(ArrayDict), typeof(List<object>), typeof(string), typeof(int), typeof(Kind), typeof(WithCallback), typeof(Renamed),
		typeof(IList<int>), typeof(List<int>), typeof(int[,])
	};

	private static string Outcome(string json, Type target, bool fromTape)
	{
		try
		{
			// the old way is by the tree: the two halves of Deserialize, one after the other.
			object result = fromTape || json == null
				? Json.Deserialize(json, target)
				: Json.ConvertToType(Json.Deserialize(json), target);
			string text = result == null ? "<null>" : result.GetType().Name + " " + Json.Serialize(result, new StringBuilder());
			if (result is WithCallback callback)
			{
				text += " doubled=" + callback.doubled;
			}
			else if (result is Root root && root.callback != null)
			{
				text += " doubled=" + root.callback.doubled;
			}

			return text;
		}
		catch (Exception exception)
		{
			return "throws " + exception.GetType().Name;
		}
	}

	private static void AssertSame(string json, Type target)
	{
		string expected = Outcome(json, target, false);
		string actual = Outcome(json, target, true);
		if (expected != actual)
		{
			Assert.Fail($"reading as {target}:\n{json}\nfrom the tree: {expected}\nfrom the tape:  {actual}");
		}
	}

	[Test]
	public void Whole_documents_read_the_same_both_ways()
	{
		foreach (string document in Documents)
		{
			foreach (Type target in Targets)
			{
				AssertSame(document, target);
			}
		}

		// and the reading did happen: this is not two failures that look alike.
		var root = Json.Deserialize<Root>(Full);
		Assert.That(root.id, Is.EqualTo(9000000001));
		Assert.That(root.leaves.Count, Is.EqualTo(4));
		Assert.That(root.leaves[1].name, Is.EqualTo("b"));
		Assert.That(root.leaves[2], Is.Not.Null);
		Assert.That(root.leafArray[0].value, Is.EqualTo(3));
		Assert.That(root.nested[1], Is.EqualTo(new[] { 2, 3 }));
		Assert.That(root.byName["l"].name, Is.EqualTo("d"));
		Assert.That(root.maybePair.Value.y, Is.EqualTo(2));
		Assert.That(root.callback.doubled, Is.EqualTo(42));
		// the usual convention gives a field no former names, so "oldName" is not read.
		Assert.That(root.renamed.count, Is.EqualTo(2));
		Assert.That(root.child.child.amount, Is.EqualTo(3));
		Assert.That(root.child.text, Is.EqualTo(""));
		Assert.That(((ArrayDict)root.anything)["free"], Is.InstanceOf<List<object>>());
	}

	[Test]
	public void Documents_that_are_cut_off_read_the_same_both_ways()
	{
		Type[] targets = { typeof(Root), typeof(List<Leaf>), typeof(Dictionary<string, Leaf>), typeof(Leaf[]) };
		foreach (string document in Documents)
		{
			for (int length = 0; length < document.Length; length++)
			{
				string cut = document.Substring(0, length);
				foreach (Type target in targets)
				{
					AssertSame(cut, target);
				}
			}
		}
	}

	[Test]
	public void Documents_with_a_wrong_character_read_the_same_both_ways()
	{
		char[] wrong = { ',', ':', '}', ']', '"', 'x', '\\' };
		foreach (string document in Documents)
		{
			// the long document is broken at every third place, which still reaches every kind of token.
			for (int place = 0; place < document.Length; place += document.Length > 200 ? 3 : 1)
			{
				foreach (char c in wrong)
				{
					if (document[place] == c)
					{
						continue;
					}

					string broken = document.Substring(0, place) + c + document.Substring(place + 1);
					AssertSame(broken, typeof(Root));
				}
			}
		}
	}

	[Test]
	public void A_colon_where_a_value_should_be_ends_the_array()
	{
		// this used to be read forever, one null after another.
		Assert.That(Json.Deserialize("[1,:,2]"), Is.Null);
		Assert.That(Json.Deserialize(Encoding.UTF8.GetBytes("[:]")), Is.Null);
		Assert.That(Json.Deserialize<List<int>>("[1,:,2]"), Is.Empty);
		Assert.That(Json.Deserialize<int[]>("[:"), Is.Empty);
	}

	[Test]
	public void A_converter_and_an_instance_factory_are_asked_both_ways()
	{
		var converter = new LeafFromName();
		Json.Converters.Add(converter);
		try
		{
			AssertSame(Full, typeof(Root));
			AssertSame("[{\"name\":\"a\"},\"b\"]", typeof(List<Leaf>));
			Assert.That(Json.Deserialize<Root>(Full).leaf.name, Is.EqualTo("converted"));
		}
		finally
		{
			Json.Converters.Remove(converter);
		}

		Assert.That(Json.Deserialize<Root>(Full).leaf.name, Is.EqualTo("one"));
	}

	private sealed class LeafFromName : IJsonTypeConverter
	{
		public bool CanConvert(Type type) => type == typeof(Leaf);
		public object ToJson(object value) => ((Leaf)value).name;
		public object FromJson(object node, Type type) => new Leaf { name = "converted" };
	}
}
