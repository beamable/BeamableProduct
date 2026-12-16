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
	private static string Run(bool fromTape, bool withFactory, Action<JsonSerializable.LoadStream, int, int, StringBuilder> script)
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
				JsonSerializable.FromJson<Scripted>(Document, factories);
			}
			else
			{
				JsonSerializable.FromJsonViaTree<Scripted>(Document, factories);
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
