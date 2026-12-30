using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Beamable.SmallerJSON.Tests.Features;

/// <summary>
/// What a <see cref="JsonTape"/> does when it is used in a way it was not meant for: given back
/// twice, used after it was given back, or searched with a hint from another object. None of
/// these may read another document or run forever.
/// </summary>
public class TapeSafetyTests
{
	[Test]
	public void Giving_a_tape_back_twice_does_not_touch_the_next_tape()
	{
		var stale = JsonTape.Parse("{\"old\":1}");
		stale.Dispose();

		// the next tape on this thread uses the memory of the first one.
		var live = JsonTape.Parse("{\"new\":[1,2,3]}");
		stale.Dispose();

		int hint = 0;
		int member = live.FindMember(JsonTape.Root, "new", ref hint);
		Assert.That(member, Is.GreaterThan(0));
		Assert.That(live.CountOf(member), Is.EqualTo(3));

		// and a third tape does not share anything with the second one, which is still open.
		using (var third = JsonTape.Parse("[true,false]"))
		{
			Assert.That(third.CountOf(JsonTape.Root), Is.EqualTo(2));
			Assert.That(live.CountOf(member), Is.EqualTo(3));
			Assert.That(live.KindOf(JsonTape.Root), Is.EqualTo(JsonTapeKind.Object));
		}

		live.Dispose();
	}

	[Test]
	public void A_tape_that_was_given_back_cannot_be_read()
	{
		var tape = JsonTape.Parse("{\"a\":1}");
		tape.Dispose();

		// a later tape takes the memory. The stale one must not show its content.
		using (var later = JsonTape.Parse("{\"secret\":\"of another document\"}"))
		{
			int hint = 0;
			Assert.Throws<NullReferenceException>(() => tape.KindOf(JsonTape.Root));
			Assert.Throws<NullReferenceException>(() => tape.FindMember(JsonTape.Root, "secret", ref hint));
			Assert.Throws<NullReferenceException>(() => tape.ToObject(JsonTape.Root));
			Assert.That(later.KindOf(JsonTape.Root), Is.EqualTo(JsonTapeKind.Object));
		}
	}

	[Test]
	public void A_hint_from_another_object_does_not_make_the_search_run_forever()
	{
		using (var tape = JsonTape.Parse("{\"a\":{\"x\":1,\"y\":2},\"b\":3}"))
		{
			int rootHint = 0;
			int child = tape.FindMember(JsonTape.Root, "a", ref rootHint);

			int childHint = 0;
			Assert.That(tape.FindMember(child, "x", ref childHint), Is.GreaterThan(0));

			// the hint of the child, given to a search in the root. Before, the steps of the
			// search went around inside the child and never came back to where they started.
			var search = Task.Run(() =>
			{
				int foreign = childHint;
				return tape.FindMember(JsonTape.Root, "zzz", ref foreign);
			});

			Assert.That(search.Wait(TimeSpan.FromSeconds(10)), Is.True, "the search did not end");
			Assert.That(search.Result, Is.EqualTo(-1));
		}
	}

	[Test]
	public void A_hint_that_is_out_of_range_is_ignored()
	{
		using (var tape = JsonTape.Parse("{\"a\":1,\"b\":2,\"c\":3}"))
		{
			foreach (int start in new[] { -5, 0, 1, 1000, int.MaxValue })
			{
				int hint = start;
				int node = tape.FindMember(JsonTape.Root, "b", ref hint);
				Assert.That(tape.ToObject(node), Is.EqualTo(2L), "hint " + start);
			}
		}
	}

	[Test]
	public void A_tape_of_no_text_stands_for_no_dictionary()
	{
		using (var tape = JsonTape.Parse(null))
		{
			Assert.That(tape.KindOf(JsonTape.Root), Is.EqualTo(JsonTapeKind.Null));
			Assert.That(tape.GetDeferredObject(JsonTape.Root), Is.Null);
			Assert.That(tape.UsesSourceObject(JsonTape.Root, new ArrayDict()), Is.False);
			Assert.That(tape.UsesSourceObject(JsonTape.Root, (ArrayDict)Json.Deserialize("{\"a\":1}")), Is.False);
		}
	}

	[Test]
	public void Tapes_on_many_threads_do_not_share_memory()
	{
		const int Threads = 8;
		const int Rounds = 2000;
		var failures = 0;
		var threads = new Thread[Threads];
		for (int t = 0; t < Threads; t++)
		{
			int id = t;
			threads[t] = new Thread(() =>
			{
				for (int round = 0; round < Rounds; round++)
				{
					string text = "{\"thread\":" + id + ",\"round\":" + round + ",\"list\":[" + id + "," + round + "]}";
					using (var tape = JsonTape.Parse(text))
					{
						int hint = 0;
						var thread = tape.ToObject(tape.FindMember(JsonTape.Root, "thread", ref hint));
						var number = tape.ToObject(tape.FindMember(JsonTape.Root, "round", ref hint));
						if (!Equals(thread, (long)id) || !Equals(number, (long)round))
						{
							Interlocked.Increment(ref failures);
						}
					}
				}
			});
		}

		foreach (var thread in threads)
		{
			thread.Start();
		}

		foreach (var thread in threads)
		{
			thread.Join();
		}

		Assert.That(failures, Is.EqualTo(0));
	}
}
