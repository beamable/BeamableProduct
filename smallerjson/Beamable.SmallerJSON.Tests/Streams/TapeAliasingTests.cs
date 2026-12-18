using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

namespace Beamable.SmallerJSON.Tests.Streams;

/// <summary>
/// When the whole tree was made before a stream read from it, an object of the document had one
/// dictionary: whoever asked for it got that one, and a change made through it was seen by
/// everybody. A stream that reads from a <see cref="JsonTape"/> makes a dictionary only when one
/// is asked for, and these tests check that it is still one for each object, in whatever order
/// and through whichever call it is asked for.
/// </summary>
public class TapeAliasingTests
{
	private const string Document =
		"{\"kind\":\"Hearts\",\"child\":{\"n\":1,\"inner\":{\"k\":2}},\"list\":[{\"n\":2},{\"n\":3}],"
		+ "\"loose\":[{\"n\":4},[5]],\"map\":{\"a\":{\"n\":6}},\"n\":7}";

	/// <summary>
	/// A nested object that notes the dictionary it was read from.
	/// </summary>
	public sealed class Node : JsonSerializable.ISerializable
	{
		public IDictionary<string, object> dictionary;
		public IDictionary<string, object> inner;
		public int n;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			dictionary = ((JsonSerializable.LoadStream)s).curDict;
			s.Serialize("n", ref n);
			s.Serialize("inner", ref inner);
		}
	}

	/// <summary>
	/// Asks for the parts of <see cref="Document"/> through the calls in <see cref="order"/>, and
	/// notes each dictionary and list it is given under the name of the part.
	/// </summary>
	public sealed class Probe : JsonSerializable.ISerializable
	{
		public const int Steps = 15;

		[ThreadStatic] public static int[] order;

		public readonly List<KeyValuePair<string, object>> seen = new List<KeyValuePair<string, object>>();

		private void Note(string part, object reference)
		{
			seen.Add(new KeyValuePair<string, object>(part, reference));
		}

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			var load = (JsonSerializable.LoadStream)s;
			foreach (int step in order)
			{
				Run(step, load);
			}

			// and in the end, what the dictionary of the document holds.
			var root = load.curDict;
			var child = (IDictionary<string, object>)root["child"];
			Note("child", child);
			Note("inner", child["inner"]);
			var list = (IList)root["list"];
			Note("list", list);
			Note("list0", list[0]);
			Note("list1", list[1]);
			var loose = (IList)root["loose"];
			Note("loose", loose);
			Note("loose0", loose[0]);
			Note("loose1", loose[1]);
			var map = (IDictionary<string, object>)root["map"];
			Note("map", map);
			Note("mapa", map["a"]);
		}

		private void Run(int step, JsonSerializable.LoadStream s)
		{
			switch (step)
			{
				case 0:
				{
					Node node = null;
					s.Serialize("child", ref node);
					Note("child", node.dictionary);
					Note("inner", node.inner);
					break;
				}
				case 1:
				{
					IDictionary<string, object> raw = null;
					s.Serialize("child", ref raw);
					Note("child", raw);
					break;
				}
				case 2:
					Note("child", s.GetValue("child"));
					break;
				case 3:
				{
					IDictionary<string, object> raw = null;
					s.Serialize("child", ref raw);
					Note("inner", raw["inner"]);
					break;
				}
				case 4:
				{
					List<Node> nodes = null;
					s.SerializeList("list", ref nodes);
					Note("list0", nodes[0].dictionary);
					Note("list1", nodes[1].dictionary);
					break;
				}
				case 5:
				{
					var list = (IList)s.GetValue("list");
					Note("list", list);
					Note("list0", list[0]);
					break;
				}
				case 6:
				{
					List<object> loose = null;
					s.SerializeList("loose", ref loose);
					Note("loose0", loose[0]);
					Note("loose1", loose[1]);
					break;
				}
				case 7:
				{
					Dictionary<string, Node> map = null;
					s.SerializeDictionary("map", ref map);
					Note("mapa", map["a"].dictionary);
					break;
				}
				case 8:
				{
					IDictionary<string, object> map = null;
					s.Serialize("map", ref map);
					Note("map", map);
					Note("mapa", map["a"]);
					break;
				}
				case 9:
					s.curDict["touched"] = true;
					Note("child", s.curDict["child"]);
					break;
				case 10:
				{
					Node[] nodes = null;
					s.SerializeArray("list", ref nodes);
					Note("list0", nodes[0].dictionary);
					Note("list1", nodes[1].dictionary);
					break;
				}
				case 11:
				{
					JsonString nested = null;
					s.SerializeNestedJson("child", ref nested);
					Note("child", nested.ValueObject);
					break;
				}
				case 12:
				{
					Suit suit = Suit.Clubs;
					s.SerializeEnum("kind", ref suit);
					int n = 0;
					s.Serialize("n", ref n);
					break;
				}
				case 13:
				{
					Dictionary<string, object> map = null;
					s.SerializeDictionary("map", ref map);
					Note("mapa", map["a"]);
					break;
				}
				case 14:
				{
					var existing = new Node();
					s.SerializeInline("child", ref existing);
					Note("child", existing.dictionary);
					Note("inner", existing.inner);
					break;
				}
			}
		}

		/// <summary>
		/// The parts that were given as more than one object.
		/// </summary>
		public string Copies()
		{
			var copies = new List<string>();
			foreach (var part in seen.Select(pair => pair.Key).Distinct())
			{
				var references = seen.Where(pair => pair.Key == part).Select(pair => pair.Value).ToList();
				if (references.Any(reference => reference == null) || references.Any(reference => !ReferenceEquals(reference, references[0])))
				{
					copies.Add(part);
				}
			}

			return string.Join(",", copies);
		}
	}

	private static void AssertOneDictionaryEach(int[] order)
	{
		Probe.order = order;
		string steps = string.Join(",", order);

		var fromTree = JsonSerializable.FromJsonViaTree<Probe>(Document);
		Assert.That(fromTree.Copies(), Is.Empty, "from the tree, steps " + steps);

		var fromTape = JsonSerializable.FromJson<Probe>(Document);
		Assert.That(fromTape.Copies(), Is.Empty, "from the tape, steps " + steps);
	}

	[Test]
	public void Every_single_call_gives_the_dictionary_of_the_document()
	{
		for (int step = 0; step < Probe.Steps; step++)
		{
			AssertOneDictionaryEach(new[] { step });
		}
	}

	[Test]
	public void Every_pair_of_calls_gives_the_same_dictionary_in_both_orders()
	{
		for (int first = 0; first < Probe.Steps; first++)
		{
			for (int second = 0; second < Probe.Steps; second++)
			{
				AssertOneDictionaryEach(new[] { first, second });
			}
		}
	}

	[Test]
	public void Calls_in_any_order_give_the_same_dictionary()
	{
		// the seeds are fixed, so a failure names an order that fails again.
		for (int seed = 0; seed < 4000; seed++)
		{
			var random = new System.Random(seed);
			var order = new int[random.Next(3, 9)];
			for (int i = 0; i < order.Length; i++)
			{
				order[i] = random.Next(Probe.Steps);
			}

			AssertOneDictionaryEach(order);
		}
	}

	private sealed class ReadsChildTwice : JsonSerializable.ISerializable
	{
		public IDictionary<string, object> first;
		public IDictionary<string, object> second;
		public object value;
		public object valueAgain;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("child", ref first);
			first["x"] = 42L;
			value = s.GetValue("child");
			s.Serialize("child", ref second);
			valueAgain = s.GetValue("child");
		}
	}

	[Test]
	public void A_change_to_a_child_dictionary_is_seen_by_the_next_read()
	{
		var result = JsonSerializable.FromJson<ReadsChildTwice>("{\"child\":{\"a\":1}}");

		Assert.That(result.value, Is.SameAs(result.first));
		Assert.That(result.second, Is.SameAs(result.first));
		Assert.That(result.valueAgain, Is.SameAs(result.first));
		Assert.That(((IDictionary<string, object>)result.value)["x"], Is.EqualTo(42L));
		Assert.That(result.first["a"], Is.EqualTo(1L));
	}

	private sealed class KeepsDictionaries : JsonSerializable.ISerializable
	{
		public IDictionary<string, object> dictionary;
		public KeepsDictionaries child;
		public List<KeepsDictionaries> children;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			dictionary = ((JsonSerializable.LoadStream)s).curDict;
			s.Serialize("child", ref child);
			s.SerializeList("children", ref children);
		}
	}

	[Test]
	public void Dictionaries_that_are_first_read_after_the_stream_is_gone_are_still_one_each()
	{
		// nothing is read from the dictionaries while the stream is there, and the tape is
		// given back and used for another document before anything is.
		var result = JsonSerializable.FromJson<KeepsDictionaries>(
			"{\"child\":{\"child\":{\"v\":1}},\"children\":[{\"v\":2},{\"v\":3,\"child\":{\"v\":4}}]}");
		JsonSerializable.FromJson<KeepsDictionaries>("{\"child\":{\"v\":9},\"children\":[{\"v\":9}]}");

		// from the inside out
		Assert.That(result.child.child.dictionary["v"], Is.EqualTo(1L));
		Assert.That(result.child.dictionary["child"], Is.SameAs(result.child.child.dictionary));
		Assert.That(result.dictionary["child"], Is.SameAs(result.child.dictionary));

		// and from the outside in
		var children = (IList)result.dictionary["children"];
		Assert.That(children[0], Is.SameAs(result.children[0].dictionary));
		Assert.That(children[1], Is.SameAs(result.children[1].dictionary));
		Assert.That(result.children[1].dictionary["child"], Is.SameAs(result.children[1].child.dictionary));
		Assert.That(result.children[1].child.dictionary["v"], Is.EqualTo(4L));

		result.children[0].dictionary["v"] = 20L;
		Assert.That(((IDictionary<string, object>)children[0])["v"], Is.EqualTo(20L));
	}

	[Test]
	public void The_tape_gives_one_dictionary_for_an_object()
	{
		using var tape = JsonTape.Parse("{\"a\":{\"b\":{\"c\":1}},\"list\":[{\"d\":2}]}");
		int hint = 0;
		int a = tape.FindMember(JsonTape.Root, "a", ref hint);
		int list = tape.FindMember(JsonTape.Root, "list", ref hint);
		hint = 0;
		int b = tape.FindMember(a, "b", ref hint);

		var root = tape.GetDeferredObject(JsonTape.Root);
		Assert.That(tape.GetDeferredObject(JsonTape.Root), Is.SameAs(root));
		Assert.That(tape.GetDeferredObject(list), Is.Null, "an array has no dictionary");

		// a dictionary that was asked for first is the one the dictionary around it holds,
		var inner = tape.GetDeferredObject(b);
		Assert.That(((ArrayDict)root["a"])["b"], Is.SameAs(inner));

		// and one that was made by the dictionary around it is the one that is given afterwards.
		Assert.That(tape.GetDeferredObject(a), Is.SameAs(root["a"]));
		Assert.That(tape.GetDeferredObject(tape.FirstChild(list)), Is.SameAs(((IList)root["list"])[0]));
		Assert.That(tape.UsesSourceObject(JsonTape.Root, root), Is.False, "the dictionary was read");
	}

	[Test]
	public void The_tape_says_which_values_a_dictionary_can_have_changed()
	{
		using var tape = JsonTape.Parse("{\"a\":{\"b\":{\"c\":1}},\"list\":[{\"d\":2}],\"z\":{\"e\":3}}");
		int hint = 0;
		int a = tape.FindMember(JsonTape.Root, "a", ref hint);
		int list = tape.FindMember(JsonTape.Root, "list", ref hint);
		int z = tape.FindMember(JsonTape.Root, "z", ref hint);
		hint = 0;
		int b = tape.FindMember(a, "b", ref hint);
		hint = 0;
		int c = tape.FindMember(b, "c", ref hint);

		// a dictionary that was handed out and not read holds nothing that could be changed.
		var inner = tape.GetDeferredObject(b);
		foreach (int node in new[] { JsonTape.Root, a, b, c, list, z })
		{
			Assert.That(tape.MayHaveChanged(node), Is.False, "node " + node);
		}

		// once it has read itself: what is in it, and what is around it.
		Assert.That(inner.Count, Is.EqualTo(1));
		Assert.That(tape.MayHaveChanged(b), Is.True);
		Assert.That(tape.MayHaveChanged(c), Is.True);
		Assert.That(tape.MayHaveChanged(a), Is.True);
		Assert.That(tape.MayHaveChanged(JsonTape.Root), Is.True);
		Assert.That(tape.MayHaveChanged(list), Is.False);
		Assert.That(tape.MayHaveChanged(z), Is.False);

		// the dictionaries that have read themselves are one stretch of the text, so a value
		// between two of them counts as well.
		Assert.That(tape.GetDeferredObject(z).Count, Is.EqualTo(1));
		Assert.That(tape.MayHaveChanged(z), Is.True);
		Assert.That(tape.MayHaveChanged(list), Is.True);
	}

	[Test]
	public void A_wide_object_read_backwards_still_has_one_dictionary_for_each_member()
	{
		var json = new StringBuilder("{");
		const int members = 300;
		for (int i = 0; i < members; i++)
		{
			json.Append(i == 0 ? "" : ",").Append("\"m").Append(i).Append("\":{\"i\":").Append(i).Append('}');
		}

		json.Append('}');

		using var tape = JsonTape.Parse(json.ToString());
		var handed = new ArrayDict[members];
		for (int i = members - 1; i >= 0; i -= 2)
		{
			int hint = 0;
			handed[i] = tape.GetDeferredObject(tape.FindMember(JsonTape.Root, "m" + i, ref hint));
		}

		var root = tape.GetDeferredObject(JsonTape.Root);
		for (int i = 0; i < members; i++)
		{
			var member = (ArrayDict)root["m" + i];
			Assert.That(member["i"], Is.EqualTo((long)i));
			if (handed[i] != null)
			{
				Assert.That(member, Is.SameAs(handed[i]), "member " + i);
			}

			int hint = 0;
			Assert.That(tape.GetDeferredObject(tape.FindMember(JsonTape.Root, "m" + i, ref hint)), Is.SameAs(member), "member " + i);
		}
	}

	private sealed class ReadsAnEnum : JsonSerializable.ISerializable
	{
		public Suit suit;
		public Suit named;
		public bool stillOnTheTape;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.SerializeEnum("suit", ref suit);
			s.SerializeEnum("named", ref named, value => value.ToString(), text => (Suit)Enum.Parse(typeof(Suit), text));
			bool hasSuit = s.HasKey("suit");
			object value = s.GetValue("suit");
			stillOnTheTape = hasSuit && value != null && ((ArrayDict)((JsonSerializable.LoadStream)s).curDict).IsDeferred;
		}
	}

	[Test]
	public void Reading_an_enum_does_not_make_the_tree()
	{
		var result = JsonSerializable.FromJson<ReadsAnEnum>("{\"suit\":\"Hearts\",\"named\":\"Spades\",\"other\":{\"a\":[1,2]}}");

		Assert.That(result.suit, Is.EqualTo(Suit.Hearts));
		Assert.That(result.named, Is.EqualTo(Suit.Spades));
		Assert.That(result.stillOnTheTape, Is.True);
	}

	private sealed class ChecksKeysFirst : JsonSerializable.ISerializable
	{
		public int a, b, c;
		public bool missing;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			// the order of the text, the reverse of it, and a key that is not there in between.
			if (s.HasKey("a")) s.Serialize("a", ref a);
			missing = s.HasKey("nope");
			if (s.HasKey("c")) s.Serialize("c", ref c);
			if (s.HasKey("b")) s.Serialize("b", ref b);
		}
	}

	[Test]
	public void Checking_for_a_key_does_not_change_what_is_read()
	{
		var result = JsonSerializable.FromJson<ChecksKeysFirst>("{\"a\":1,\"b\":2,\"c\":3}");

		Assert.That(new[] { result.a, result.b, result.c }, Is.EqualTo(new[] { 1, 2, 3 }));
		Assert.That(result.missing, Is.False);
	}

	private sealed class NodeFactory : JsonSerializable.ISerializableFactory
	{
		public readonly List<IDictionary<string, object>> given = new List<IDictionary<string, object>>();

		public bool CanCreate(Type type)
		{
			return type == typeof(Node);
		}

		public JsonSerializable.ISerializable TryCreate(Type type, IDictionary<string, object> dict)
		{
			given.Add(dict);
			return new Node();
		}
	}

	private sealed class ReadsThroughAFactory : JsonSerializable.ISerializable
	{
		public Node child;
		public List<Node> list;
		public object childOfTheDocument;
		public object firstOfTheDocument;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("child", ref child);
			s.SerializeList("list", ref list);
			var root = ((JsonSerializable.LoadStream)s).curDict;
			childOfTheDocument = root["child"];
			firstOfTheDocument = ((IList)root["list"])[0];
		}
	}

	[Test]
	public void A_factory_is_given_the_dictionary_of_the_document()
	{
		var factory = new NodeFactory();
		var result = JsonSerializable.FromJson<ReadsThroughAFactory>(Document, new[] { factory });

		Assert.That(factory.given.Count, Is.EqualTo(3));
		Assert.That(factory.given[0], Is.SameAs(result.childOfTheDocument));
		Assert.That(result.child.dictionary, Is.SameAs(result.childOfTheDocument));
		Assert.That(factory.given[1], Is.SameAs(result.firstOfTheDocument));
		Assert.That(result.list[0].dictionary, Is.SameAs(result.firstOfTheDocument));
		Assert.That(result.list[1].n, Is.EqualTo(3));
	}

	private sealed class Maps : JsonSerializable.ISerializable
	{
		public Dictionary<string, int> numbers;
		public Dictionary<string, string> texts;
		public Dictionary<string, Child> children;
		public Dictionary<string, object> anything;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.SerializeDictionary("numbers", ref numbers);
			s.SerializeDictionary("texts", ref texts);
			s.SerializeDictionary("children", ref children);
			s.SerializeDictionary("anything", ref anything);
		}
	}

	[Test]
	public void A_null_in_a_dictionary_is_the_empty_value_of_its_type()
	{
		const string json = "{\"numbers\":{\"a\":null,\"b\":2},\"texts\":{\"a\":null,\"b\":\"t\"},"
		                  + "\"children\":{\"a\":null,\"b\":{\"name\":\"n\"}},\"anything\":{\"a\":null,\"b\":[1]}}";

		foreach (var result in new[] { JsonSerializable.FromJson<Maps>(json), JsonSerializable.FromJsonViaTree<Maps>(json) })
		{
			Assert.That(result.numbers, Is.EqualTo(new Dictionary<string, int> { { "a", 0 }, { "b", 2 } }));
			Assert.That(result.texts, Is.EqualTo(new Dictionary<string, string> { { "a", null }, { "b", "t" } }));
			Assert.That(result.children["a"], Is.Null);
			Assert.That(result.children["b"].name, Is.EqualTo("n"));
			Assert.That(result.anything["a"], Is.Null);
			Assert.That(result.anything["b"], Is.EqualTo(new List<object> { 1L }));
		}
	}

	[Test]
	public void An_element_that_does_not_fit_the_array_is_reported_and_left_empty()
	{
		foreach (bool fromTape in new[] { true, false })
		{
			using var log = new LogCapture();
			var numbers = fromTape
				? JsonSerializable.FromJsonArray<int>("[1,\"x\",{},3]")
				: JsonSerializable.FromJsonArrayViaTree<int>("[1,\"x\",{},3]");

			Assert.That(numbers, Is.EqualTo(new[] { 1, 0, 0, 3 }));
			Assert.That(log.messages.Count, Is.EqualTo(2), "one report for each element that does not fit");
		}
	}

	private sealed class Throws : JsonSerializable.ISerializable
	{
		public Dictionary<string, Throws> map = new Dictionary<string, Throws>();
		public Throws child;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			if (s.HasKey("fail"))
			{
				throw new InvalidOperationException("told to fail");
			}

			s.Serialize("child", ref child);
			s.SerializeDictionary("map", ref map);
		}
	}

	[Test]
	public void A_serializer_that_throws_leaves_the_streams_usable()
	{
		const string failing = "{\"child\":{\"child\":{\"fail\":1}},\"map\":{\"a\":{\"fail\":1}}}";
		for (int i = 0; i < 20; i++)
		{
			Assert.Throws<InvalidOperationException>(() => JsonSerializable.FromJson<Throws>(failing));
			Assert.Throws<InvalidOperationException>(() => JsonSerializable.FromJsonViaTree<Throws>(failing));

			var existing = new Throws();
			existing.map["a"] = new Throws();
			Assert.Throws<InvalidOperationException>(() => JsonSerializable.Deserialize(
				existing, (IDictionary<string, object>)Json.Deserialize("{\"map\":{\"a\":{\"fail\":1}}}"), JsonSerializable.ListMode.kMerge));
		}

		// the streams above went back to the pool, and read the next document from its start.
		var parent = JsonSerializable.FromJson<Parent>("{\"title\":\"t\",\"child\":{\"name\":\"c\",\"count\":2},\"children\":[{\"name\":\"d\"}]}");
		Assert.That(parent.title, Is.EqualTo("t"));
		Assert.That(parent.child.count, Is.EqualTo(2));
		Assert.That(parent.children[0].name, Is.EqualTo("d"));
	}

	private sealed class KeepsItsDictionary : JsonSerializable.ISerializable
	{
		public IDictionary<string, object> dictionary;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			dictionary = ((JsonSerializable.LoadStream)s).curDict;
		}
	}

	[Test]
	public void A_kept_dictionary_can_be_read_for_the_first_time_by_several_threads()
	{
		var json = new StringBuilder("{");
		for (int i = 0; i < 400; i++)
		{
			json.Append(i == 0 ? "" : ",").Append("\"k").Append(i).Append("\":{\"v\":[").Append(i).Append(",\"text\"]}");
		}

		json.Append('}');
		string document = json.ToString();

		const int threads = 8;
		for (int round = 0; round < 200; round++)
		{
			var dictionary = JsonSerializable.FromJson<KeepsItsDictionary>(document).dictionary;
			var failures = new List<string>();
			using var barrier = new Barrier(threads);
			var workers = new Thread[threads];
			for (int t = 0; t < threads; t++)
			{
				int key = (round + t * 37) % 400;
				workers[t] = new Thread(() =>
				{
					try
					{
						barrier.SignalAndWait();
						var member = (IDictionary<string, object>)dictionary["k" + key];
						var value = (IList)member["v"];
						if (dictionary.Count != 400 || !Equals(value[0], (long)key))
						{
							lock (failures) failures.Add("wrong content for k" + key);
						}
					}
					catch (Exception exception)
					{
						lock (failures) failures.Add(exception.ToString());
					}
				});
				workers[t].Start();
			}

			foreach (var worker in workers)
			{
				worker.Join();
			}

			Assert.That(failures, Is.Empty, "round " + round);
		}
	}
}
