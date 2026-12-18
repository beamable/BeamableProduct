using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Beamable.Server;
using NUnit.Framework;

namespace microserviceTests.microservice.dbmicroservice.MicroserviceRequesterTests
{
	[TestFixture]
	public class HandleMessageTests : CommonTest
	{

		[Test]
		[TimeoutWithTeardown(5 * 60 * 1000)]
		public async Task EventSubscriptionMultiThreadedAccess()
		{
			var context = new SocketRequesterContext(() =>
				throw new NotImplementedException("This test should never access the socket"));


			const int threadCount = 500;
			const int cycleCount = 1000;

			const string eventName = "test";
			const string eventPath = "event/test";


			Exception failure = null;
			var subscription = context.Subscribe<int>(eventName, _ =>
			{
				// do nothing...
			});
			Task Launch(int threadNumber)
			{
				var task = Task.Run(async () =>
				{
					try
					{
						for (var i = 0; i < cycleCount; i++)
						{
							var id = (threadNumber * cycleCount) + i;
							var rc = new MicroserviceRequestContext("cid", "pid", id, 200, 1, eventPath, "get", "1",
								new HashSet<string>())
							{
								BodyElement = JsonElement.Parse("1")
							};
							await context.HandleMessage(null, rc);
						}
					}
					catch (Exception ex)
					{
						failure = ex;
						throw;
					}
				});
				return task;
			}

			var threads = new List<Task>();
			for (var i = 0; i < threadCount; i++)
			{
				threads.Add(Launch(i));
			}

			await Task.WhenAll(threads);

			if (failure != null)
			{
				Assert.Fail("Failed thread. " + failure.Message + " " + failure.StackTrace);
			}

		}

		[Test]
		public async Task EventSubscriptionUnsubscribeDuringDispatch()
		{
			var context = new SocketRequesterContext(() =>
				throw new NotImplementedException("This test should never access the socket"));

			const string eventName = "test";
			var calls = new List<string>();

			PlatformSubscription<int> first = null;
			first = context.Subscribe<int>(eventName, _ =>
			{
				calls.Add("first");
				first.Unsubscribe();
			});
			context.Subscribe<int>(eventName, _ => calls.Add("second"));

			MicroserviceRequestContext EventContext(long id) =>
				new MicroserviceRequestContext("cid", "pid", id, 200, 1, "event/" + eventName, "get", "1", new HashSet<string>())
				{
					BodyElement = JsonElement.Parse("1")
				};

			// The first subscriber removes itself while the event is being dispatched; the second must still run.
			await context.HandleMessage(null, EventContext(1));
			Assert.AreEqual(new[] { "first", "second" }, calls);

			// Later events only reach the remaining subscriber.
			calls.Clear();
			await context.HandleMessage(null, EventContext(2));
			Assert.AreEqual(new[] { "second" }, calls);
		}
	}
}
