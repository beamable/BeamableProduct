using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;

namespace Beamable.SmallerJSON.Tests.Features;

/// <summary>
/// Arrays and objects are read and written up to <see cref="JsonDepth.Max"/> levels inside each
/// other. One level more is an exception, where it used to be a stack overflow, which ends the
/// process and cannot be caught.
///
/// Every case runs on a thread with the stack of a secondary thread on a phone, so that the
/// limit is shown to fit there.
/// </summary>
public class DepthLimitTests
{
	private const int SmallStack = 512 * 1024;

	private const int Limit = JsonDepth.Max;

	[Serializable]
	public class Link
	{
		public int value;
		public Link next;
	}

	[Serializable]
	public class Holder
	{
		public List<object> items;
	}

	public class StreamLink : JsonSerializable.ISerializable
	{
		public int value;
		public StreamLink next;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("value", ref value);
			s.Serialize("next", ref next);
		}
	}

	private static void OnSmallStack(Action action)
	{
		ExceptionDispatchInfo failure = null;
		var thread = new Thread(() =>
		{
			try
			{
				action();
			}
			catch (Exception e)
			{
				failure = ExceptionDispatchInfo.Capture(e);
			}
		}, SmallStack);
		thread.Start();
		thread.Join();
		failure?.Throw();
	}

	private static string Arrays(int depth)
	{
		return new string('[', depth) + new string(']', depth);
	}

	private static string Objects(int depth)
	{
		var builder = new StringBuilder();
		for (int i = 0; i < depth; i++)
		{
			builder.Append("{\"a\":");
		}

		builder.Append("1");
		builder.Append('}', depth);
		return builder.ToString();
	}

	private static string Links(int depth)
	{
		var builder = new StringBuilder();
		for (int i = 0; i < depth; i++)
		{
			builder.Append("{\"value\":").Append(i).Append(",\"next\":");
		}

		builder.Append("null");
		builder.Append('}', depth);
		return builder.ToString();
	}

	private static int DepthOf(object tree)
	{
		int depth = 0;
		while (true)
		{
			if (tree is List<object> list && list.Count > 0)
			{
				tree = list[0];
			}
			else if (tree is ArrayDict dict && dict.Count > 0)
			{
				tree = dict.ValueAt(0);
			}
			else if (tree is List<object> || tree is ArrayDict)
			{
				return depth + 1;
			}
			else
			{
				return depth;
			}

			depth++;
		}
	}

	public static IEnumerable<TestCaseData> Documents()
	{
		yield return new TestCaseData((Func<int, string>)Arrays).SetName("{m}(arrays)");
		yield return new TestCaseData((Func<int, string>)Objects).SetName("{m}(objects)");
	}

	[TestCaseSource(nameof(Documents))]
	public void Parsing_a_string_reads_the_limit_and_refuses_one_more(Func<int, string> document)
	{
		OnSmallStack(() =>
		{
			Assert.That(DepthOf(Json.Deserialize(document(Limit))), Is.EqualTo(Limit));
			Assert.Throws<FormatException>(() => Json.Deserialize(document(Limit + 1)));
		});
	}

	[TestCaseSource(nameof(Documents))]
	public void Parsing_bytes_reads_the_limit_and_refuses_one_more(Func<int, string> document)
	{
		OnSmallStack(() =>
		{
			Assert.That(DepthOf(Json.Deserialize(Encoding.UTF8.GetBytes(document(Limit)))), Is.EqualTo(Limit));
			Assert.Throws<FormatException>(() => Json.Deserialize(Encoding.UTF8.GetBytes(document(Limit + 1))));
		});
	}

	[TestCaseSource(nameof(Documents))]
	public void A_tape_reads_the_limit_and_refuses_one_more(Func<int, string> document)
	{
		OnSmallStack(() =>
		{
			using (var tape = JsonTape.Parse(document(Limit)))
			{
				Assert.That(DepthOf(tape.ToObject(JsonTape.Root)), Is.EqualTo(Limit));
			}

			Assert.Throws<FormatException>(() => JsonTape.Parse(document(Limit + 1)));
		});
	}

	[Test]
	public void A_document_that_only_opens_arrays_is_refused_and_does_not_end_the_process()
	{
		OnSmallStack(() =>
		{
			var text = new string('[', 100_000);
			Assert.Throws<FormatException>(() => Json.Deserialize(text));
			Assert.Throws<FormatException>(() => Json.Deserialize(Encoding.UTF8.GetBytes(text)));
			Assert.Throws<FormatException>(() => JsonTape.Parse(text));
			Assert.Throws<FormatException>(() => Json.Deserialize<Holder>("{\"items\":" + text));
			Assert.That(Json.IsValidJson(text + "]"), Is.False);
		});
	}

	[Test]
	public void The_parser_works_again_after_a_document_was_refused()
	{
		OnSmallStack(() =>
		{
			Assert.Throws<FormatException>(() => Json.Deserialize(Arrays(Limit + 1)));
			Assert.Throws<FormatException>(() => JsonTape.Parse(Arrays(Limit + 1)));
			Assert.Throws<FormatException>(() => Json.Deserialize(Encoding.UTF8.GetBytes(Objects(Limit + 1))));

			// the stack of open containers and the tape of the refused documents were given back.
			var tree = (ArrayDict)Json.Deserialize("{\"a\":[1,2,{\"b\":true}]}");
			Assert.That(Json.Serialize(tree, null), Is.EqualTo("{\"a\":[1,2,{\"b\":true}]}"));
			using (var tape = JsonTape.Parse("[1,[2]]"))
			{
				Assert.That(tape.CountOf(JsonTape.Root), Is.EqualTo(2));
			}
		});
	}

	[Test]
	public void Reading_into_a_type_reads_the_limit_and_refuses_one_more()
	{
		OnSmallStack(() =>
		{
			var deepest = Json.Deserialize<Link>(Links(Limit));
			int count = 0;
			for (var link = deepest; link != null && count <= Limit; link = link.next)
			{
				// the last link has a next that the JSON gives as null, which reads as defaults.
				count++;
			}

			Assert.That(count, Is.GreaterThanOrEqualTo(Limit));
			Assert.Throws<FormatException>(() => Json.Deserialize<Link>(Links(Limit + 1)));
		});
	}

	[Test]
	public void Converting_a_tree_that_contains_itself_is_refused()
	{
		OnSmallStack(() =>
		{
			var tree = new ArrayDict();
			tree["value"] = 1L;
			tree["next"] = tree;

			Assert.Throws<FormatException>(() => Json.ConvertToType<Link>(tree));
			Assert.Throws<FormatException>(() => Json.Populate(tree, new Link { next = SelfReferring() }));
		});
	}

	private static Link SelfReferring()
	{
		var link = new Link();
		link.next = link;
		return link;
	}

	[Test]
	public void Walking_a_tree_that_contains_itself_is_refused()
	{
		OnSmallStack(() =>
		{
			var list = new List<object>();
			list.Add(list);

			Assert.Throws<FormatException>(() => Json.Walk(list, new CountingVisitor()));
		});
	}

	[Test]
	public void Writing_a_tree_writes_the_limit_and_refuses_one_more()
	{
		OnSmallStack(() =>
		{
			Assert.That(Json.Serialize(NestedLists(Limit), null), Is.EqualTo(Arrays(Limit)));
			Assert.Throws<CannotSerializeException>(() => Json.Serialize(NestedLists(Limit + 1), null));
		});
	}

	private static object NestedLists(int depth)
	{
		List<object> outer = null;
		for (int i = 0; i < depth; i++)
		{
			var list = new List<object>();
			if (outer != null)
			{
				list.Add(outer);
			}

			outer = list;
		}

		return outer;
	}

	[Test]
	public void Writing_an_object_that_refers_to_itself_is_refused()
	{
		OnSmallStack(() =>
		{
			Assert.Throws<CannotSerializeException>(() => Json.Serialize(SelfReferring(), null));

			var list = new List<object>();
			list.Add(list);
			Assert.Throws<CannotSerializeException>(() => Json.Serialize(list, null));

			var dictionary = new Dictionary<string, object>();
			dictionary["self"] = dictionary;
			Assert.Throws<CannotSerializeException>(() => Json.Serialize(dictionary, null));
		});
	}

	[Test]
	public void Writing_a_chain_of_objects_writes_the_limit()
	{
		OnSmallStack(() =>
		{
			Link first = null;
			for (int i = 0; i < Limit; i++)
			{
				first = new Link { value = i, next = first };
			}

			var json = Json.Serialize(first, null);
			Assert.That(json, Does.StartWith("{\"value\":" + (Limit - 1) + ",\"next\":{"));
		});
	}

	private sealed class Loop
	{
	}

	private sealed class Back
	{
	}

	private sealed class LoopConverter : IJsonTypeConverter
	{
		public bool CanConvert(Type type) => type == typeof(Loop) || type == typeof(Back);

		// each of the two types is written as the other one.
		public object ToJson(object value) => value is Loop ? new Back() : (object)new Loop();

		public object FromJson(object node, Type targetType) => throw new NotSupportedException();
	}

	[Test]
	public void Two_converters_that_write_each_others_type_are_refused()
	{
		var converter = new LoopConverter();
		Json.Converters.Add(converter);
		try
		{
			OnSmallStack(() => Assert.Throws<CannotSerializeException>(() => Json.Serialize(new Loop(), null)));
		}
		finally
		{
			Json.Converters.Remove(converter);
		}
	}

	[Test]
	public void A_stream_model_reads_the_limit_and_refuses_one_more()
	{
		OnSmallStack(() =>
		{
			var model = JsonSerializable.FromJson<StreamLink>(Links(Limit));
			int count = 0;
			for (var link = model; link != null; link = link.next)
			{
				count++;
			}

			Assert.That(count, Is.EqualTo(Limit));
			Assert.Throws<FormatException>(() => JsonSerializable.FromJson<StreamLink>(Links(Limit + 1)));
		});
	}

	private sealed class CountingVisitor : IJsonTreeVisitor
	{
		public void BeginObject(int count) { }
		public void Key(string key, int index) { }
		public void EndObject(int count) { }
		public void BeginArray(int count) { }
		public void Element(int index) { }
		public void EndArray(int count) { }
		public void Value(object value) { }
	}
}
