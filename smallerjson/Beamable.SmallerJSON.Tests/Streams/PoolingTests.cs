using Beamable.Common.Pooling;
using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Beamable.SmallerJSON.Tests.Streams;

/// <summary>
/// What is kept between two documents, and what happens when it is given back wrongly.
/// </summary>
[NonParallelizable]
public class PoolingTests
{
	private class Counted : ClassPool<Counted>
	{
		public int recycled;

		public override void OnRecycle()
		{
			recycled++;
		}
	}

	[Test]
	public void Recycling_an_instance_twice_does_not_hand_it_to_two_callers()
	{
		using var log = new LogCapture();
		var instance = Counted.Spawn();
		int before = instance.recycled;

		instance.Recycle();
		Assert.DoesNotThrow(() => instance.Recycle());
		Assert.DoesNotThrow(() => instance.Dispose());

		Assert.That(instance.recycled, Is.EqualTo(before + 1), "OnRecycle ran once");
		Assert.That(log.messages, Has.Count.EqualTo(2));
		Assert.That(log.messages[0], Does.StartWith("error: ").And.Contain("Counted").And.Contain("twice"));

		var first = Counted.Spawn();
		var second = Counted.Spawn();
		Assert.That(second, Is.Not.SameAs(first));

		// and it can be given back again once it was spawned again.
		first.Recycle();
		second.Recycle();
		Assert.That(log.messages, Has.Count.EqualTo(2));
	}

	private class Preallocated : ClassPool<Preallocated>
	{
	}

	[Test]
	public void A_preallocated_instance_is_in_the_pool()
	{
		using var log = new LogCapture();
		Preallocated.Preallocate(2);

		var first = Preallocated.Spawn();
		var second = Preallocated.Spawn();
		Assert.That(second, Is.Not.SameAs(first));

		first.Recycle();
		second.Recycle();
		Assert.That(log.messages, Is.Empty);
	}

	private class Slow : ClassPool<Slow>
	{
		public static bool otherThreadGotOne;

		public override void OnRecycle()
		{
			// another thread can spawn one while this code of the type runs.
			var other = Task.Run(() => Spawn());
			otherThreadGotOne = other.Wait(TimeSpan.FromSeconds(10));
		}
	}

	[Test]
	public void OnRecycle_does_not_hold_up_the_other_threads()
	{
		Slow.Spawn().Recycle();

		Assert.That(Slow.otherThreadGotOne, Is.True);
	}

	[Test]
	public void A_tree_from_a_tape_does_not_make_a_second_scratch_for_a_string_with_an_escape()
	{
		using var tape = JsonTape.Parse("{\"na\\tme\":\"line\\nbreak\"}");
		Assert.That(((ArrayDict)tape.ToObject(JsonTape.Root))["na\tme"], Is.EqualTo("line\nbreak"));

		// warm, then measure. The dictionary and its two strings are about 200 bytes. A scratch
		// is more than 3000, and one was made for each call while the first was rented out.
		const int rounds = 200;
		tape.ToObject(JsonTape.Root);
		long before = GC.GetAllocatedBytesForCurrentThread();
		for (int i = 0; i < rounds; i++)
		{
			GC.KeepAlive(tape.ToObject(JsonTape.Root));
		}

		long each = (GC.GetAllocatedBytesForCurrentThread() - before) / rounds;

		Assert.That(each, Is.LessThan(1024));
	}

	[Test]
	public void A_string_with_an_escape_is_read_from_a_tape_one_at_a_time_too()
	{
		using var tape = JsonTape.Parse("{\"a\":\"x\\ny\",\"b\":\"\\u00e9\"}");

		int hint = 0;
		Assert.That(tape.GetString(tape.FindMember(JsonTape.Root, "a", ref hint)), Is.EqualTo("x\ny"));
		Assert.That(tape.GetString(tape.FindMember(JsonTape.Root, "b", ref hint)), Is.EqualTo("\u00e9"));
		Assert.That(((ArrayDict)tape.ToObject(JsonTape.Root))["a"], Is.EqualTo("x\ny"));
	}
}
