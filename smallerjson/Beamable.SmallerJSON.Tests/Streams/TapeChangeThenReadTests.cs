using Beamable.Common.Pooling;
using Beamable.Serialization;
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

namespace Beamable.SmallerJSON.Tests.Streams;

/// <summary>
/// A serializer can get a dictionary or a list of the document, change it, and read the same
/// member again in the same callback. When the whole tree was made first, the second read saw
/// the change, whichever call it was. A stream that reads from a <see cref="JsonTape"/> has to
/// see it too, and must not read the member from the text a second time.
///
/// These tests take every way to get such a dictionary or list, every kind of change, and every
/// call that reads a member, and compare the stream on the tape with the stream on the tree.
/// </summary>
public class TapeChangeThenReadTests
{
	private const string Members =
		"\"scores\":{\"a\":1,\"b\":2},\"texts\":{\"a\":\"x\",\"b\":\"y\"},"
		+ "\"nodes\":{\"old\":{\"n\":1},\"other\":{\"n\":2,\"inner\":{\"k\":5}}},"
		+ "\"mixed\":{\"a\":{\"n\":1},\"b\":[1,2],\"c\":3},"
		+ "\"node\":{\"n\":1,\"inner\":{\"k\":2}},"
		+ "\"list\":[{\"n\":2,\"inner\":{\"k\":3}},{\"n\":3}],"
		+ "\"numbers\":[1,2,3],\"strings\":[\"a\",\"b\"],\"rect\":[1,2,3,4],\"vec\":[1,2],"
		+ "\"grad\":[[0,1,1,0],[1,0,0,1,0,0,1,0]],\"nested\":[[1,2],[3]],\"n\":7";

	private const string Document = "{" + Members + ",\"child\":{" + Members + "}}";

	private static readonly string[] Keys =
	{
		"scores", "texts", "nodes", "mixed", "node", "list", "numbers", "strings", "rect", "vec", "grad", "nested"
	};

	/// <summary>
	/// A model that does what the test of the moment tells it to.
	/// </summary>
	public sealed class Scripted : JsonSerializable.ISerializable
	{
		/// <summary>The stream, how deep the model is in the document, and which visit to that depth this is.</summary>
		[ThreadStatic] public static Action<JsonSerializable.LoadStream, int, int> step;
		[ThreadStatic] public static int[] visits;
		[ThreadStatic] private static int _depth;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			Visit(s);
		}

		public static void Visit(JsonSerializable.IStreamSerializer s)
		{
			int depth = _depth++;
			try
			{
				step((JsonSerializable.LoadStream)s, depth, visits[depth]++);
			}
			finally
			{
				--_depth;
			}
		}
	}

	/// <summary><see cref="Scripted"/> for a linked list of pooled models.</summary>
	public sealed class PooledScripted : ClassPool<PooledScripted>, JsonSerializable.ISerializable
	{
		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			Scripted.Visit(s);
		}
	}

	/// <summary><see cref="Scripted"/> for a list whose elements are matched by their id.</summary>
	public sealed class IdentifiedScripted : JsonSerializable.ISerializeIdentifiable
	{
		public long SerializationID => 3;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			Scripted.Visit(s);
		}
	}

	public sealed class PooledNode : ClassPool<PooledNode>, JsonSerializable.ISerializable
	{
		public int n;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("n", ref n);
		}
	}

	private sealed class CreatesNothing : JsonSerializable.ISerializableFactory
	{
		public bool CanCreate(Type type)
		{
			return false;
		}

		public JsonSerializable.ISerializable TryCreate(Type type, IDictionary<string, object> dict)
		{
			return null;
		}
	}

	private const int Acquires = 7;

	/// <summary>
	/// A dictionary or a list of the document that belongs to the member <paramref name="key"/>,
	/// or null when this way does not apply to the member.
	/// </summary>
	private static object Acquire(int way, JsonSerializable.LoadStream s, string key)
	{
		switch (way)
		{
			case 0:
				return s.GetValue(key);
			case 1:
			{
				IDictionary<string, object> raw = null;
				s.Serialize(key, ref raw);
				return raw;
			}
			case 2:
				return s.curDict[key];
			case 3:
				// the dictionary that a model keeps of the object it was read from.
				switch (key)
				{
					case "node":
					{
						TapeAliasingTests.Node node = null;
						s.Serialize(key, ref node);
						return node.dictionary;
					}
					case "nodes":
					{
						Dictionary<string, TapeAliasingTests.Node> map = null;
						s.SerializeDictionary(key, ref map);
						return map["old"].dictionary;
					}
					case "list":
					{
						List<TapeAliasingTests.Node> list = null;
						s.SerializeList(key, ref list);
						return list[0].dictionary;
					}
					case "mixed":
					{
						Dictionary<string, object> map = null;
						s.SerializeDictionary(key, ref map);
						return map["a"];
					}
				}

				return null;
			case 4:
				// one level further in: the dictionary that a model inside the member was given.
				switch (key)
				{
					case "node":
					{
						TapeAliasingTests.Node node = null;
						s.Serialize(key, ref node);
						return node.inner;
					}
					case "nodes":
					{
						Dictionary<string, TapeAliasingTests.Node> map = null;
						s.SerializeDictionary(key, ref map);
						return map["other"].inner;
					}
					case "list":
					{
						List<TapeAliasingTests.Node> list = null;
						s.SerializeList(key, ref list);
						return list[0].inner;
					}
				}

				return null;
			case 5:
				return FirstContainerIn(s.GetValue(key));
			case 6:
				if (key == "list")
				{
					TapeAliasingTests.Node[] array = null;
					s.SerializeArray(key, ref array);
					return array[1].dictionary;
				}

				return null;
		}

		return null;
	}

	private static object FirstContainerIn(object container)
	{
		if (container is IDictionary<string, object> dictionary)
		{
			return dictionary.Values.FirstOrDefault(value => value is IDictionary<string, object> || value is IList);
		}

		if (container is IList list)
		{
			return list.Cast<object>().FirstOrDefault(value => value is IDictionary<string, object> || value is IList);
		}

		return null;
	}

	private static object Replacement(object old)
	{
		switch (old)
		{
			case long whole: return whole + 98;
			case double real: return real + 0.5;
			case string text: return text + "z";
			case bool flag: return !flag;
			case IDictionary<string, object> _:
			{
				var made = new ArrayDict();
				made["n"] = 42L;
				return made;
			}
			case IList _: return new List<object> { 9L, 8L };
			default: return 5L;
		}
	}

	private const int Changes = 6;

	/// <summary>
	/// Change <paramref name="container"/>. False when this kind of change does not apply to it.
	/// </summary>
	private static bool Change(int kind, object container)
	{
		if (container is IDictionary<string, object> dictionary)
		{
			string first = dictionary.Keys.FirstOrDefault();
			if (first == null)
			{
				return false;
			}

			switch (kind)
			{
				case 0:
					dictionary[first] = Replacement(dictionary[first]);
					return true;
				case 1:
					dictionary["added"] = Replacement(dictionary[first]);
					return true;
				case 2:
					dictionary.Remove(first);
					return true;
				case 3:
				{
					object value = dictionary[first];
					dictionary.Remove(first);
					dictionary["renamed"] = value;
					return true;
				}
				case 4:
				{
					object inner = FirstContainerIn(dictionary);
					return inner != null && Change(0, inner);
				}
				case 5:
					// an object that says it is partial is not made into a model.
					dictionary["partial"] = true;
					return true;
			}
		}
		else if (container is IList list)
		{
			if (list.Count == 0)
			{
				return false;
			}

			switch (kind)
			{
				case 0:
					list[0] = Replacement(list[0]);
					return true;
				case 1:
					list.Add(Replacement(list[0]));
					return true;
				case 2:
					list.RemoveAt(0);
					return true;
				case 3:
				{
					if (list.Count < 2)
					{
						return false;
					}

					object first = list[0];
					list[0] = list[1];
					list[1] = first;
					return true;
				}
				case 4:
				{
					object inner = FirstContainerIn(list);
					return inner != null && Change(0, inner);
				}
			}
		}

		return false;
	}

	private static readonly Func<JsonSerializable.LoadStream, string, object>[] Reads =
	{
		(s, key) => { Dictionary<string, int> v = null; s.SerializeDictionary(key, ref v); return v; },
		(s, key) => { Dictionary<string, long> v = null; s.SerializeDictionary(key, ref v); return v; },
		(s, key) => { Dictionary<string, double> v = null; s.SerializeDictionary(key, ref v); return v; },
		(s, key) => { Dictionary<string, string> v = null; s.SerializeDictionary(key, ref v); return v; },
		(s, key) => { Dictionary<string, TapeAliasingTests.Node> v = null; s.SerializeDictionary(key, ref v); return v; },
		(s, key) => { Dictionary<string, object> v = null; s.SerializeDictionary(key, ref v); return v; },
		(s, key) => { Dictionary<string, Suit> v = null; s.SerializeDictionary(key, ref v); return v; },
		(s, key) => { SortedDictionary<string, int> v = null; s.SerializeDictionary<SortedDictionary<string, int>, int>(key, ref v); return v; },
		(s, key) => { var v = new Dictionary<string, TapeAliasingTests.Node> { { "old", new TapeAliasingTests.Node { n = -1 } } }; s.SerializeDictionary(key, ref v); return v; },
		(s, key) => { TapeAliasingTests.Node v = null; s.Serialize(key, ref v); return v; },
		(s, key) => { var v = new TapeAliasingTests.Node { n = -1 }; s.Serialize(key, ref v); return v; },
		(s, key) => { var v = new TapeAliasingTests.Node { n = -1 }; s.SerializeInline(key, ref v); return v; },
		(s, key) => { IDictionary<string, object> v = null; s.Serialize(key, ref v); return v; },
		(s, key) => { JsonString v = null; s.SerializeNestedJson(key, ref v); return v; },
		(s, key) => { List<TapeAliasingTests.Node> v = null; s.SerializeList(key, ref v); return v; },
		(s, key) => { List<TapeAliasingTests.Node> v = null; s.SerializeKnownList(key, ref v); return v; },
		(s, key) => { var v = new List<TapeAliasingTests.Node> { new TapeAliasingTests.Node { n = -1 } }; s.SerializeList(key, ref v); return v; },
		(s, key) => { TapeAliasingTests.Node[] v = null; s.SerializeArray(key, ref v); return v; },
		(s, key) => { List<int> v = null; s.SerializeList(key, ref v); return v; },
		(s, key) => { int[] v = null; s.SerializeArray(key, ref v); return v; },
		(s, key) => { List<object> v = null; s.SerializeList(key, ref v); return v; },
		(s, key) => { object[] v = null; s.SerializeArray(key, ref v); return v; },
		(s, key) => { List<string> v = null; s.SerializeList(key, ref v); return v; },
		(s, key) => { string[] v = null; s.SerializeArray(key, ref v); return v; },
		(s, key) => { List<List<int>> v = null; s.SerializeList(key, ref v); return v; },
		(s, key) => { var v = new LinkedList<PooledNode>(); s.SerializeILL(key, ref v); return v.Select(node => node.n).ToList(); },
		(s, key) => { Rect v = default; s.Serialize(key, ref v); return v; },
		(s, key) => { Vector2 v = default; s.Serialize(key, ref v); return v; },
		(s, key) => { Vector3 v = default; s.Serialize(key, ref v); return v; },
		(s, key) => { Vector4 v = default; s.Serialize(key, ref v); return v; },
		(s, key) => { Color v = default; s.Serialize(key, ref v); return v; },
		(s, key) => { Quaternion v = default; s.Serialize(key, ref v); return v; },
		(s, key) => { Gradient v = null; s.Serialize(key, ref v); return v; },
		(s, key) => s.GetValue(key),
		(s, key) => s.HasKey(key),
		(s, key) => { int v = -1; s.Serialize(key, ref v); return v; },
		(s, key) => { long? v = null; s.Serialize(key, ref v); return v; },
		(s, key) => { double v = -1; s.Serialize(key, ref v); return v; },
		(s, key) => { string v = null; s.Serialize(key, ref v); return v; },
		(s, key) => { bool? v = null; s.Serialize(key, ref v); return v; },
		(s, key) => { Guid v = default; s.Serialize(key, ref v); return v; },
		(s, key) => { StringBuilder v = null; s.Serialize(key, ref v); return v; },
	};

	private static string Read(int which, JsonSerializable.LoadStream s, string key)
	{
		try
		{
			return Render(Reads[which](s, key));
		}
		catch (Exception exception)
		{
			return "throws " + exception.GetType().Name;
		}
	}

	private static string Render(object value)
	{
		var text = new StringBuilder();
		Render(value, text, 0);
		return text.ToString();
	}

	private static void Render(object value, StringBuilder text, int depth)
	{
		if (depth > 12)
		{
			text.Append("...");
			return;
		}

		switch (value)
		{
			case null:
				text.Append("null");
				return;
			case string s:
				text.Append('"').Append(s).Append('"');
				return;
			case StringBuilder builder:
				text.Append("builder\"").Append(builder).Append('"');
				return;
			case JsonString json:
				text.Append("json ").Append(json.Json);
				return;
			case TapeAliasingTests.Node node:
				text.Append("Node(").Append(node.n).Append(", inner ");
				Render(node.inner, text, depth + 1);
				text.Append(", from ");
				Render(node.dictionary, text, depth + 1);
				text.Append(')');
				return;
			case IDictionary<string, object> tree:
				text.Append('{');
				foreach (var pair in tree)
				{
					text.Append(pair.Key).Append(':');
					Render(pair.Value, text, depth + 1);
					text.Append(',');
				}

				text.Append('}');
				return;
			case IDictionary typed:
				text.Append(value.GetType().Name).Append('{');
				foreach (DictionaryEntry entry in typed)
				{
					text.Append(entry.Key).Append(':');
					Render(entry.Value, text, depth + 1);
					text.Append(',');
				}

				text.Append('}');
				return;
			case IEnumerable many:
				text.Append('[');
				foreach (object element in many)
				{
					Render(element, text, depth + 1);
					text.Append(',');
				}

				text.Append(']');
				return;
		}

		Type type = value.GetType();
		if (type.Namespace == "UnityEngine")
		{
			text.Append(type.Name).Append('(');
			foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
			{
				Render(field.GetValue(value), text, depth + 1);
				text.Append(' ');
			}

			foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
			{
				if (property.PropertyType.IsArray && property.GetIndexParameters().Length == 0)
				{
					Render(property.GetValue(value), text, depth + 1);
					text.Append(' ');
				}
			}

			text.Append(')');
			return;
		}

		text.Append(value is IFormattable formattable ? formattable.ToString(null, CultureInfo.InvariantCulture) : value.ToString());
		text.Append(' ').Append(type.Name);
	}

	/// <summary>
	/// One reading of <see cref="Document"/> in which <paramref name="script"/> runs, and what it noted.
	/// </summary>
	private static string Run(bool fromTape, bool withFactory, Action<JsonSerializable.LoadStream, int, int, StringBuilder> script, string document = Document)
	{
		var noted = new StringBuilder();
		Scripted.visits = new int[8];
		Scripted.step = (s, depth, visit) => script(s, depth, visit, noted);
		var factories = withFactory ? new JsonSerializable.ISerializableFactory[] { new CreatesNothing() } : null;
		using var log = new LogCapture();
		try
		{
			if (fromTape)
			{
				JsonSerializable.FromJson<Scripted>(document, factories);
			}
			else
			{
				JsonSerializable.FromJsonViaTree<Scripted>(document, factories);
			}
		}
		catch (Exception exception)
		{
			noted.Append(" | the reading throws ").Append(exception.GetType().Name);
		}

		noted.Append(" | ").Append(log.messages.Count).Append(" reports");
		return noted.ToString();
	}

	/// <summary>
	/// Get a container of the member, change it, and read the member, all in the model of the document.
	/// </summary>
	private static Action<JsonSerializable.LoadStream, int, int, StringBuilder> AtTheRoot(string key, int acquire, int change, int read)
	{
		return (s, depth, visit, noted) =>
		{
			if (depth != 0)
			{
				return;
			}

			object container = Acquire(acquire, s, key);
			if (container == null || !Change(change, container))
			{
				noted.Append("does not apply");
				return;
			}

			noted.Append(Read(read, s, key)).Append(" | then the document is ").Append(Render(s.curDict));
		};
	}

	/// <summary>
	/// Get a container and change it in the model of the object "child", then read "child" again
	/// from the model of the document: the member through a second model, and "child" itself.
	/// </summary>
	private static Action<JsonSerializable.LoadStream, int, int, StringBuilder> OneLevelDown(string key, int acquire, int change, int read)
	{
		bool applies = false;
		return (s, depth, visit, noted) =>
		{
			if (depth == 0)
			{
				Scripted first = null;
				s.Serialize("child", ref first);
				if (!applies)
				{
					noted.Append("does not apply");
					return;
				}

				Scripted second = null;
				s.Serialize("child", ref second);
				noted.Append(" | and child read from the document: ").Append(Read(read, s, "child"));
				noted.Append(" | then the document is ").Append(Render(s.curDict));
			}
			else if (depth == 1 && visit == 0)
			{
				object container = Acquire(acquire, s, key);
				applies = container != null && Change(change, container);
			}
			else if (depth == 1 && visit == 1)
			{
				noted.Append(Read(read, s, key));
			}
		};
	}

	private static void CompareEveryCell(bool oneLevelDown, bool withFactory)
	{
		var differences = new List<string>();
		int cells = 0;
		foreach (string key in Keys)
		{
			for (int acquire = 0; acquire < Acquires; acquire++)
			{
				for (int change = 0; change < Changes; change++)
				{
					for (int read = 0; read < Reads.Length; read++)
					{
						string fromTree = Run(false, withFactory, oneLevelDown ? OneLevelDown(key, acquire, change, read) : AtTheRoot(key, acquire, change, read));
						if (fromTree.StartsWith("does not apply"))
						{
							break;
						}

						string fromTape = Run(true, withFactory, oneLevelDown ? OneLevelDown(key, acquire, change, read) : AtTheRoot(key, acquire, change, read));
						++cells;
						if (fromTape != fromTree && differences.Count < 12)
						{
							differences.Add($"member {key}, got by way {acquire}, change {change}, read {read}:\n   tree: {fromTree}\n   tape: {fromTape}");
						}
					}
				}
			}
		}

		Assert.That(cells, Is.GreaterThan(5000), "the comparison ran");
		Assert.That(differences, Is.Empty, string.Join("\n", differences));
	}

	[Test]
	public void A_read_after_a_change_sees_the_change() => CompareEveryCell(false, false);

	[Test]
	public void A_read_after_a_change_sees_the_change_with_a_factory() => CompareEveryCell(false, true);

	[Test]
	public void A_read_after_a_change_one_level_down_sees_the_change() => CompareEveryCell(true, false);

	[Test]
	public void A_read_after_a_change_one_level_down_sees_the_change_with_a_factory() => CompareEveryCell(true, true);

	[Test]
	public void Changes_and_reads_in_any_order_give_what_the_tree_gives()
	{
		// the seeds are fixed, so a failure names a sequence that fails again.
		var differences = new List<string>();
		for (int seed = 0; seed < 3000 && differences.Count < 8; seed++)
		{
			var random = new System.Random(seed);
			int length = random.Next(3, 9);
			var steps = new (bool changes, string key, int a, int b)[length];
			for (int i = 0; i < length; i++)
			{
				bool changes = random.Next(3) == 0;
				steps[i] = (changes, Keys[random.Next(Keys.Length)], changes ? random.Next(Acquires) : random.Next(Reads.Length), random.Next(Changes));
			}

			Action<JsonSerializable.LoadStream, int, int, StringBuilder> script = (s, depth, visit, noted) =>
			{
				if (depth != 0)
				{
					return;
				}

				foreach (var step in steps)
				{
					if (step.changes)
					{
						object container = Acquire(step.a, s, step.key);
						noted.Append(container != null && Change(step.b, container) ? "changed " : "nothing ");
					}
					else
					{
						noted.Append(Read(step.a, s, step.key)).Append(" ; ");
					}
				}

				noted.Append(" | then the document is ").Append(Render(s.curDict));
			};

			string fromTree = Run(false, false, script);
			string fromTape = Run(true, false, script);
			if (fromTape != fromTree)
			{
				string described = string.Join(", ", steps.Select(step => step.changes ? $"change {step.key} way {step.a} kind {step.b}" : $"read {step.key} #{step.a}"));
				differences.Add($"seed {seed}: {described}\n   tree: {fromTree}\n   tape: {fromTape}");
			}
		}

		Assert.That(differences, Is.Empty, string.Join("\n", differences));
	}

	// ---- a change that is made while the member is being read
	//
	// The model of the document keeps a dictionary or a list of a member and then reads the member into
	// models. The model of one element changes what was kept: an element that is still to come, one that
	// was read already, or the element itself. With the whole tree made first, the read goes over the very
	// container that is changed, so it sees every change from where it is. A stream on a tape has to as well.

	private const string WalkDocument =
		"{\"nodes\":{\"a\":{\"n\":1},\"b\":{\"n\":2},\"c\":{\"n\":3},\"d\":{\"n\":4}},"
		+ "\"list\":[{\"n\":1},{\"n\":2,\"id\":3},{\"n\":3},{\"n\":4,\"id\":9}],"
		+ "\"twice\":{\"a\":{\"n\":1},\"a\":{\"n\":2},\"b\":{\"n\":3},\"c\":{\"n\":4},\"d\":{\"n\":5}},"
		+ "\"deep\":{\"a\":{\"n\":1,\"inner\":{\"k\":1}},\"b\":{\"n\":2},\"c\":{\"n\":3,\"inner\":{\"k\":3}}}}";

	private static readonly string[] WalkKeys = { "nodes", "list", "twice", "deep" };

	private const int Holds = 7;

	/// <summary>
	/// The dictionary of the document, which was not looked at yet, and the member that is read. The
	/// dictionary or the list of the member is taken from it when the change is made.
	/// </summary>
	private sealed class NotLookedAtYet
	{
		public IDictionary<string, object> document;
		public string key;
	}

	/// <summary>
	/// What the model of the document keeps of the member before it reads it.
	/// </summary>
	private static object Hold(int way, JsonSerializable.LoadStream s, string key)
	{
		switch (way)
		{
			case 0:
				// kept and not looked at: a dictionary from here has not read itself from the text yet.
				return s.GetValue(key);
			case 1:
			{
				IDictionary<string, object> raw = null;
				s.Serialize(key, ref raw);
				return raw;
			}
			case 2:
			{
				// kept and looked at.
				object held = s.GetValue(key);
				int count = (held as ICollection)?.Count ?? 0;
				return count >= 0 ? held : null;
			}
			case 3:
				return s.curDict[key];
			case 4:
				// the dictionary of an object in the member: the last one, which is read last.
				return LastContainerIn(s.GetValue(key));
			case 5:
			{
				// the dictionary that the model of the last object was given in an earlier read. Nothing
				// of the document has read itself from the text then.
				if (s.GetValue(key) is IList)
				{
					List<TapeAliasingTests.Node> list = null;
					s.SerializeList(key, ref list);
					return list.Last().dictionary;
				}

				Dictionary<string, TapeAliasingTests.Node> map = null;
				s.SerializeDictionary(key, ref map);
				return map.Values.Last().dictionary;
			}
			case 6:
				return new NotLookedAtYet { document = s.curDict, key = key };
		}

		return null;
	}

	private static object LastContainerIn(object container)
	{
		if (container is IDictionary<string, object> dictionary)
		{
			return dictionary.Values.LastOrDefault(value => value is IDictionary<string, object>);
		}

		return (container as IList)?.Cast<object>().LastOrDefault(value => value is IDictionary<string, object>);
	}

	private static ArrayDict MadeNode(long n)
	{
		var made = new ArrayDict();
		made["n"] = n;
		return made;
	}

	/// <summary>Another value for a member: a list, or a dictionary, of <paramref name="count"/> nodes that the text does not have.</summary>
	private static object Another(object old, int count)
	{
		if (old is IList)
		{
			var list = new List<object>();
			for (int i = 0; i < count; i++)
			{
				list.Add(MadeNode(50 + i));
			}

			return list;
		}

		var dictionary = new ArrayDict();
		for (int i = 0; i < count; i++)
		{
			dictionary[((char)('a' + i)).ToString()] = MadeNode(50 + i);
		}

		return dictionary;
	}

	private const int ChangesDuringAWalk = 20;

	/// <summary>
	/// Change what was kept. False when this kind of change does not apply to it.
	/// </summary>
	private static bool ChangeDuringAWalk(int kind, object held)
	{
		if (held is NotLookedAtYet later)
		{
			switch (kind)
			{
				case 10:
					// the member itself gets another value. The read goes on in the one it began with.
					later.document[later.key] = later.document[later.key] is IList
						? (object)new List<object> { MadeNode(50), MadeNode(51), MadeNode(52), MadeNode(53), MadeNode(54) }
						: new ArrayDict { { "a", MadeNode(50) }, { "b", MadeNode(51) }, { "c", MadeNode(52) }, { "d", MadeNode(53) }, { "e", MadeNode(54) } };
					return true;
				case 11:
					return later.document.Remove(later.key);

				// the member gets another value of every size: shorter than what is read, as long, longer.
				case 12:
					later.document[later.key] = Another(later.document[later.key], 1);
					return true;
				case 13:
					later.document[later.key] = Another(later.document[later.key], 3);
					return true;
				case 14:
					later.document[later.key] = Another(later.document[later.key], ((ICollection)later.document[later.key]).Count);
					return true;
				case 15:
					// and a value that is not a container at all.
					later.document[later.key] = 5L;
					return true;
				case 16:
				{
					// what is read is changed first, and then another value takes its place.
					object old = later.document[later.key];
					ChangeDuringAWalk(2, old);
					later.document[later.key] = Another(old, 1);
					return true;
				}
				case 17:
				{
					// another value takes its place, and what is read is changed after that, by who kept it.
					object old = later.document[later.key];
					later.document[later.key] = Another(old, 3);
					ChangeDuringAWalk(0, old);
					ChangeDuringAWalk(2, old);
					return true;
				}
				case 18:
				{
					object old = later.document[later.key];
					later.document[later.key] = Another(old, 5);
					later.document[later.key] = Another(old, 1);
					return true;
				}
				case 19:
				{
					object old = later.document[later.key];
					ChangeDuringAWalk(3, old);
					later.document.Remove(later.key);
					return true;
				}
				default:
					return later.document.TryGetValue(later.key, out object member) && ChangeDuringAWalk(kind, member);
			}
		}

		if (held is IDictionary<string, object> dictionary)
		{
			switch (kind)
			{
				case 0:
					if (!dictionary.ContainsKey("c")) return false;
					dictionary["c"] = MadeNode(99);
					return true;
				case 1:
					if (!dictionary.ContainsKey("a")) return false;
					dictionary["a"] = MadeNode(98);
					return true;
				case 2:
					dictionary["e"] = MadeNode(5);
					return true;
				case 3:
					return dictionary.Remove("c");
				case 4:
					return dictionary.Remove("a");
				case 5:
					if (!(dictionary.TryGetValue("c", out object inner) && inner is IDictionary<string, object> innerDictionary)) return false;
					innerDictionary["n"] = 77L;
					return true;
				case 6:
					dictionary.Clear();
					return true;
				case 7:
					if (!dictionary.ContainsKey("c")) return false;
					dictionary["c"] = 5L;
					return true;
				case 8:
				{
					if (!dictionary.TryGetValue("d", out object value)) return false;
					dictionary.Remove("d");
					dictionary["z"] = value;
					return true;
				}
				case 9:
					// what was kept is one object of the member: a field of it.
					dictionary["n"] = 55L;
					return true;
			}
		}
		else if (held is IList list)
		{
			switch (kind)
			{
				case 0:
					if (list.Count < 3) return false;
					list[2] = MadeNode(99);
					return true;
				case 1:
					if (list.Count < 1) return false;
					list[0] = MadeNode(98);
					return true;
				case 2:
					list.Add(MadeNode(5));
					return true;
				case 3:
					if (list.Count < 3) return false;
					list.RemoveAt(2);
					return true;
				case 4:
					if (list.Count < 1) return false;
					list.RemoveAt(0);
					return true;
				case 5:
					if (list.Count < 3 || !(list[2] is IDictionary<string, object> inner)) return false;
					inner["n"] = 77L;
					return true;
				case 6:
					list.Clear();
					return true;
				case 7:
					if (list.Count < 3) return false;
					list[2] = 5L;
					return true;
				case 8:
					list.Insert(0, MadeNode(0));
					return true;
			}
		}

		return false;
	}

	/// <summary>The reads of a member whose elements are models, which is what makes a read a walk.</summary>
	private static readonly Func<JsonSerializable.LoadStream, string, object>[] Walks =
	{
		(s, key) => { Dictionary<string, Scripted> v = null; s.SerializeDictionary(key, ref v); return v?.Keys.ToList(); },
		(s, key) => { SortedDictionary<string, Scripted> v = null; s.SerializeDictionary<SortedDictionary<string, Scripted>, Scripted>(key, ref v); return v?.Keys.ToList(); },
		(s, key) => { var v = new Dictionary<string, Scripted> { { "c", new Scripted() }, { "x", new Scripted() } }; s.SerializeDictionary(key, ref v); return v.Keys.ToList(); },
		(s, key) => { List<Scripted> v = null; s.SerializeList(key, ref v); return v?.Count; },
		(s, key) => { List<Scripted> v = null; s.SerializeKnownList(key, ref v); return v?.Count; },
		(s, key) => { var v = new List<Scripted> { new Scripted() }; s.SerializeList(key, ref v); return v.Count; },
		(s, key) => { Scripted[] v = null; s.SerializeArray(key, ref v); return v?.Length; },
		(s, key) => { var v = new Scripted[2]; s.SerializeArray(key, ref v); return v.Length; },
		(s, key) => { var v = new LinkedList<PooledScripted>(); s.SerializeILL(key, ref v); return v.Count; },
		(s, key) => InMode(s, JsonSerializable.ListMode.kMerge, () => { var v = new List<IdentifiedScripted> { new IdentifiedScripted() }; s.SerializeList(key, ref v); return v.Count; }),
		(s, key) => InMode(s, JsonSerializable.ListMode.kSoftReplace, () => { var v = new List<IdentifiedScripted> { new IdentifiedScripted() }; s.SerializeList(key, ref v); return v.Count; }),
		(s, key) => InMode(s, JsonSerializable.ListMode.kMerge, () => { var v = new Dictionary<string, Scripted> { { "c", new Scripted() } }; s.SerializeDictionary(key, ref v); return v.Keys.ToList(); }),
	};

	private static object InMode(JsonSerializable.LoadStream s, JsonSerializable.ListMode mode, Func<object> read)
	{
		var before = s.mode;
		s.mode = mode;
		try
		{
			return read();
		}
		finally
		{
			s.mode = before;
		}
	}

	private static string Walk(int which, JsonSerializable.LoadStream s, string key)
	{
		try
		{
			return Render(Walks[which](s, key));
		}
		catch (Exception exception)
		{
			return "throws " + exception.GetType().Name;
		}
	}

	private static Action<JsonSerializable.LoadStream, int, int, StringBuilder> ChangedDuringTheWalk(string key, int hold, int walk, int change, int when)
	{
		object held = null;
		return (s, depth, visit, noted) =>
		{
			if (depth == 0)
			{
				held = Hold(hold, s, key);
				if (held == null)
				{
					noted.Append("does not apply");
					return;
				}

				noted.Append(" -> ").Append(Walk(walk, s, key));
				noted.Append(" | then what was kept is ").Append(Render(held));
				noted.Append(" | read again:");
				noted.Append(" -> ").Append(Walk(walk, s, key));
				noted.Append(" | then the document is ").Append(Render(s.curDict));
			}
			else if (depth == 1)
			{
				// what the model of an element sees of itself, before and after the change it may make.
				int n = -1;
				s.Serialize("n", ref n);
				noted.Append('[').Append(n);
				if (visit == when)
				{
					noted.Append(ChangeDuringAWalk(change, held) ? " changes" : " changes nothing");
				}

				int again = -1;
				s.Serialize("n", ref again);
				noted.Append(' ').Append(again).Append(']');
			}
		};
	}

	[Test]
	public void A_change_that_is_made_while_a_member_is_read_is_seen_from_where_the_read_is()
	{
		var differences = new List<string>();
		int cells = 0;
		int changed = 0;
		int failed = 0;
		foreach (string key in WalkKeys)
		{
			for (int hold = 0; hold < Holds; hold++)
			{
				for (int walk = 0; walk < Walks.Length; walk++)
				{
					for (int change = 0; change < ChangesDuringAWalk; change++)
					{
						// every cell is compared: there is no kind of change that the tape is let off.
						for (int when = 0; when < 9; when++)
						{
							string fromTree = Run(false, false, ChangedDuringTheWalk(key, hold, walk, change, when), WalkDocument);
							if (fromTree.StartsWith("does not apply"))
							{
								continue;
							}

							string fromTape = Run(true, false, ChangedDuringTheWalk(key, hold, walk, change, when), WalkDocument);
							++cells;
							if (fromTree.Contains(" changes "))
							{
								++changed;
							}

							if (fromTape != fromTree)
							{
								++failed;
							}

							if (fromTape != fromTree && differences.Count < 10)
							{
								differences.Add($"member {key}, kept by way {hold}, walk {walk}, change {change} at visit {when}:\n   tree: {fromTree}\n   tape: {fromTape}");
							}
						}
					}
				}
			}
		}

		Assert.That(cells, Is.GreaterThan(20000), "the comparison ran");
		Assert.That(changed, Is.GreaterThan(8000), "and the changes were made");
		Assert.That(differences, Is.Empty, $"{failed} of {cells} differ\n" + string.Join("\n", differences));
	}

	/// <summary>
	/// The member is a list, and while its elements are read the dictionary of the document is given
	/// another list in its place. With the whole tree made first the read goes on in the list it began
	/// with: it took that list once. On a tape that list is made when the dictionary reads itself, which is
	/// inside the very call that then puts another in its place, so the tape keeps it for the read: see
	/// <see cref="JsonTape.Watch"/>. The read from the tape goes on in it too, whatever is done after.
	/// </summary>
	[Test]
	public void A_list_that_is_replaced_as_a_whole_while_it_is_read_is_read_on_in_the_list_it_began_with()
	{
		const int document = 6;
		foreach (int replacedBy in new[] { 10, 12, 13, 14, 18 })
		{
			for (int walk = 3; walk <= 10; walk++)
			{
				string fromTree = Run(false, false, ChangedDuringTheWalk("list", document, walk, replacedBy, 1), WalkDocument);
				string fromTape = Run(true, false, ChangedDuringTheWalk("list", document, walk, replacedBy, 1), WalkDocument);

				Assert.That(fromTree, Does.StartWith(" -> [1 1][2 changes 2][3 3][4 4]"), $"walk {walk}, change {replacedBy}: the tree reads on in the list it began with");
				Assert.That(fromTape, Is.EqualTo(fromTree), $"walk {walk}, change {replacedBy}");
			}
		}

		// a dictionary that is replaced as a whole is read on in the one the read began with, from either.
		int dictionaryOfModels = 0;
		string treeOfNodes = Run(false, false, ChangedDuringTheWalk("nodes", document, dictionaryOfModels, 10, 1), WalkDocument);
		string tapeOfNodes = Run(true, false, ChangedDuringTheWalk("nodes", document, dictionaryOfModels, 10, 1), WalkDocument);
		Assert.That(treeOfNodes, Does.StartWith(" -> [1 1][2 changes 2][3 3][4 4][\"a\",\"b\",\"c\",\"d\",]"));
		Assert.That(tapeOfNodes, Is.EqualTo(treeOfNodes));
	}

	/// <summary>
	/// The case of the review: the model of the first element puts another list in the place of the one
	/// that is being read into an array.
	/// </summary>
	public sealed class ReplacesTheListItIsIn : JsonSerializable.ISerializable
	{
		[ThreadStatic] public static int replaceWith;
		[ThreadStatic] public static bool intoAList;
		[ThreadStatic] private static IDictionary<string, object> _parent;

		public Element[] array;
		public List<Element> list;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			_parent = ((JsonSerializable.LoadStream)s).curDict;
			if (intoAList)
			{
				s.SerializeList("nodes", ref list);
			}
			else
			{
				s.SerializeArray("nodes", ref array);
			}
		}

		public IEnumerable<int> Read => (intoAList ? (IEnumerable<Element>)list : array).Select(element => element == null ? -1 : element.n);

		public sealed class Element : JsonSerializable.ISerializable
		{
			public int n;

			public void Serialize(JsonSerializable.IStreamSerializer s)
			{
				s.Serialize("n", ref n);
				if (n == 1)
				{
					_parent["nodes"] = Another(new List<object>(), replaceWith);
				}
			}
		}
	}

	[TestCase(3, false)]
	[TestCase(1, false)]
	[TestCase(2, false)]
	[TestCase(0, false)]
	[TestCase(3, true)]
	[TestCase(1, true)]
	[TestCase(0, true)]
	public void A_list_that_the_model_of_its_first_element_replaces_is_read_as_it_was(int replaceWith, bool intoAList)
	{
		const string document = "{\"nodes\":[{\"n\":1},{\"n\":2}]}";
		ReplacesTheListItIsIn.replaceWith = replaceWith;
		ReplacesTheListItIsIn.intoAList = intoAList;

		// three in the place of two threw IndexOutOfRangeException from the tape, and one gave [1, null].
		var fromTree = JsonSerializable.FromJsonViaTree<ReplacesTheListItIsIn>(document);
		var fromTape = JsonSerializable.FromJson<ReplacesTheListItIsIn>(document);

		Assert.That(fromTree.Read, Is.EqualTo(new[] { 1, 2 }));
		Assert.That(fromTape.Read, Is.EqualTo(new[] { 1, 2 }));
	}

	/// <summary>
	/// A read that ends with an exception inside an element, which the model of the document catches. The
	/// reads after it are what they are from a tree: nothing of the read that failed is left behind.
	/// </summary>
	public sealed class ReadsOnAfterAFailure : JsonSerializable.ISerializable
	{
		[ThreadStatic] public static int pass;
		[ThreadStatic] private static IDictionary<string, object> _parent;

		public string noted = "";

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			_parent = ((JsonSerializable.LoadStream)s).curDict;
			for (pass = 0; pass < 4; pass++)
			{
				try
				{
					if (pass % 2 == 0)
					{
						Element[] array = null;
						s.SerializeArray("nodes", ref array);
						noted += "array " + string.Join(",", array.Select(element => element.n)) + ";";
					}
					else
					{
						List<Element> list = null;
						s.SerializeList("other", ref list);
						noted += "list " + string.Join(",", list.Select(element => element.n)) + ";";
					}
				}
				catch (InvalidOperationException)
				{
					noted += "failed;";
				}
			}
		}

		public sealed class Element : JsonSerializable.ISerializable
		{
			public int n;

			public void Serialize(JsonSerializable.IStreamSerializer s)
			{
				s.Serialize("n", ref n);
				if (pass < 2 && n % 10 == 2)
				{
					throw new InvalidOperationException("the second element of the first two reads fails");
				}

				if (pass == 2 && n == 1)
				{
					_parent["nodes"] = Another(new List<object>(), 3);
					_parent["other"] = Another(new List<object>(), 1);
				}
			}
		}
	}

	[Test]
	public void A_read_that_failed_in_an_element_leaves_the_reads_after_it_as_they_are_from_a_tree()
	{
		const string document = "{\"nodes\":[{\"n\":1},{\"n\":2},{\"n\":3}],\"other\":[{\"n\":11},{\"n\":12}]}";

		string fromTree = JsonSerializable.FromJsonViaTree<ReadsOnAfterAFailure>(document).noted;
		string fromTape = JsonSerializable.FromJson<ReadsOnAfterAFailure>(document).noted;

		Assert.That(fromTree, Is.EqualTo("failed;failed;array 1,2,3;list 50;"));
		Assert.That(fromTape, Is.EqualTo(fromTree));
	}

	private sealed class ReplacesALaterEntryWhileItIsRead : JsonSerializable.ISerializable
	{
		[ThreadStatic] public static IDictionary<string, object> kept;
		public Dictionary<string, Entry> nodes;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			kept = (IDictionary<string, object>)s.GetValue("nodes");
			s.SerializeDictionary("nodes", ref nodes);
		}

		public sealed class Entry : JsonSerializable.ISerializable
		{
			public int value;

			public void Serialize(JsonSerializable.IStreamSerializer s)
			{
				s.Serialize("value", ref value);
				if (value == 1)
				{
					// the first entry replaces the second one, which has not been read yet.
					var replacement = new ArrayDict();
					replacement["value"] = 99L;
					kept["second"] = replacement;
				}
			}
		}
	}

	[Test]
	public void An_entry_that_is_replaced_by_the_model_of_an_earlier_one_is_read_as_it_is_now()
	{
		// the case of the review.
		const string json = "{\"nodes\":{\"first\":{\"value\":1},\"second\":{\"value\":2}}}";

		Assert.That(JsonSerializable.FromJsonViaTree<ReplacesALaterEntryWhileItIsRead>(json).nodes["second"].value, Is.EqualTo(99));
		Assert.That(JsonSerializable.FromJson<ReplacesALaterEntryWhileItIsRead>(json).nodes["second"].value, Is.EqualTo(99));
	}

	private sealed class ChangesThenReadsNumbers : JsonSerializable.ISerializable
	{
		public Dictionary<string, int> scores;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			var raw = (IDictionary<string, object>)s.GetValue("scores");
			raw["a"] = 99L;
			s.SerializeDictionary("scores", ref scores);
		}
	}

	[Test]
	public void A_dictionary_of_numbers_is_read_with_the_change_made_through_GetValue()
	{
		const string json = "{\"scores\":{\"a\":1,\"b\":2}}";

		Assert.That(JsonSerializable.FromJsonViaTree<ChangesThenReadsNumbers>(json).scores["a"], Is.EqualTo(99));
		Assert.That(JsonSerializable.FromJson<ChangesThenReadsNumbers>(json).scores["a"], Is.EqualTo(99));
	}

	private sealed class RenamesThenReadsModels : JsonSerializable.ISerializable
	{
		public Dictionary<string, Child> items;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			var raw = (IDictionary<string, object>)s.GetValue("items");
			object value = raw["old"];
			raw.Remove("old");
			raw["new"] = value;
			s.SerializeDictionary("items", ref items);
		}
	}

	[Test]
	public void A_dictionary_of_models_is_read_with_the_key_that_was_renamed_through_GetValue()
	{
		const string json = "{\"items\":{\"old\":{\"name\":\"n\",\"count\":1}}}";

		foreach (var result in new[] { JsonSerializable.FromJsonViaTree<RenamesThenReadsModels>(json), JsonSerializable.FromJson<RenamesThenReadsModels>(json) })
		{
			Assert.That(result.items.Keys, Is.EqualTo(new[] { "new" }));
			Assert.That(result.items["new"].name, Is.EqualTo("n"));
		}
	}
}
