using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using Beamable.SmallerJSON.Tests.Streams;
using NUnit.Framework;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;

namespace Beamable.SmallerJSON.Tests.Features;

/// <summary>
/// Every entry point of the library at once, from several threads. What a thread keeps between
/// two documents (the scratch, the tape, the pools) must never reach another thread.
/// </summary>
public class ConcurrencyTests
{
	[Serializable]
	private class Plain
	{
		public string name;
		public int count;
		public long[] numbers;
		public List<Plain> inner;
		public Dictionary<string, double> scores;
	}

	private sealed class Marker
	{
		public int value;
	}

	private sealed class MarkerConverter : IJsonTypeConverter
	{
		public bool CanConvert(Type type) => type == typeof(Marker);
		public object ToJson(object value) => (long)((Marker)value).value;
		public object FromJson(object node, Type type) => new Marker { value = (int)(long)node };
	}

	[Test]
	public void Every_entry_point_gives_the_same_result_on_eight_threads()
	{
		const int threads = 8;
		var failures = new ConcurrentQueue<string>();
		var start = new ManualResetEventSlim();
		var watch = Stopwatch.StartNew();
		var workers = new Thread[threads];
		var converters = new ConcurrentQueue<MarkerConverter>();

		for (int t = 0; t < threads; t++)
		{
			int seed = t;
			workers[t] = new Thread(() =>
			{
				try
				{
					// one for each thread: taking away the converter of another thread leaves this one.
					var converter = new MarkerConverter();
					converters.Enqueue(converter);
					start.Wait();
					int round = 0;
					while (watch.ElapsedMilliseconds < 1500 && failures.IsEmpty)
					{
						// each thread has documents of its own, so a value from another thread shows.
						string tag = "t" + seed + "r" + round++;
						string streamJson = "{\"title\":\"" + tag + "\",\"child\":{\"name\":\"" + tag + "\\n\",\"count\":" + round
						                    + "},\"children\":[{\"name\":\"a" + tag + "\",\"count\":1},{\"name\":\"b\",\"count\":2}],\"scores\":{\"" + tag + "\":" + seed + "}}";

						var parent = JsonSerializable.FromJson<Parent>(streamJson);
						if (parent.title != tag || parent.child.name != tag + "\n" || parent.child.count != round
						    || parent.children.Count != 2 || parent.children[0].name != "a" + tag || parent.scores[tag] != seed)
						{
							failures.Enqueue("FromJson " + tag);
						}

						if (JsonSerializable.ToJson(parent) != streamJson)
						{
							failures.Enqueue("ToJson " + tag + ": " + JsonSerializable.ToJson(parent));
						}

						string plainJson = "{\"name\":\"" + tag + "\",\"count\":" + round + ",\"numbers\":[" + seed + "," + round
						                   + "],\"inner\":[{\"name\":\"in" + tag + "\",\"count\":0,\"numbers\":[],\"inner\":[],\"scores\":{}}],\"scores\":{\"" + tag + "\":1.5}}";
						var plain = Json.Deserialize<Plain>(plainJson);
						if (plain.name != tag || plain.count != round || plain.numbers[0] != seed || plain.numbers[1] != round
						    || plain.inner[0].name != "in" + tag || plain.scores[tag] != 1.5)
						{
							failures.Enqueue("Deserialize<T> " + tag);
						}

						if (Json.Serialize(plain, new StringBuilder()) != plainJson)
						{
							failures.Enqueue("Serialize " + tag + ": " + Json.Serialize(plain, new StringBuilder()));
						}

						var tree = (ArrayDict)Json.Deserialize(Encoding.UTF8.GetBytes(plainJson));
						if ((string)tree["name"] != tag || Json.Serialize(tree, new StringBuilder()) != plainJson)
						{
							failures.Enqueue("tree " + tag);
						}

						using (var tape = JsonTape.Parse(streamJson))
						{
							int hint = 0;
							if (tape.GetString(tape.FindMember(JsonTape.Root, "title", ref hint)) != tag)
							{
								failures.Enqueue("tape " + tag);
							}
						}

						// two of the threads add and remove a converter all the time.
						if (seed < 2)
						{
							Json.Converters.Add(converter);
							var marker = Json.Deserialize<Marker>("7");
							Json.Converters.Remove(converter);
							if (marker.value != 7)
							{
								failures.Enqueue("converter " + tag);
							}
						}
					}
				}
				catch (Exception e)
				{
					failures.Enqueue(e.ToString());
				}
			});
			workers[t].Start();
		}

		start.Set();
		foreach (var worker in workers)
		{
			worker.Join();
		}

		foreach (var converter in converters)
		{
			Json.Converters.Remove(converter);
		}

		Assert.That(failures, Is.Empty, string.Join("\n", failures));
	}
}
