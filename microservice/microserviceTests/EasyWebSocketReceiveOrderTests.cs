using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Beamable.Server;
using microserviceTests.microservice;
using microserviceTests.microservice.Util;
using NUnit.Framework;

namespace microserviceTests
{
	/// <summary>
	/// <see cref="EasyWebSocket"/> reads each message before it receives the next one, and ends on a message that
	/// cannot be read. So nothing that arrives after such a message is handed to anyone
	/// (beamable/BeamableProduct#5030, review).
	/// </summary>
	[TestFixture]
	[NonParallelizable]
	public class EasyWebSocketReceiveOrderTests : CommonTest
	{
		private static readonly TestArgs Args = new TestArgs();

		private sealed class Client
		{
			public EasyWebSocket Socket;
			public ServerConnection Server;
			public readonly TaskCompletionSource<bool> Disconnected =
				new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		}

		private static async Task<Client> Connect(RawWebSocketServer server, Action<EasyWebSocket> listen)
		{
			var client = new Client();
			var connected = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
			client.Socket = EasyWebSocket.Create(server.Url, new TestArgs());
			client.Socket.OnConnect(_ => connected.TrySetResult(true));
			client.Socket.OnDisconnect((_, clean) => client.Disconnected.TrySetResult(clean));
			listen(client.Socket);
			client.Socket.Connect();
			Assert.That(await Task.WhenAny(connected.Task, Task.Delay(5000)), Is.SameAs(connected.Task), "connect");
			client.Server = await server.NextConnection;
			return client;
		}

		/// <summary>The messages go out one right after the other, so the later ones are on their way before the first is read.</summary>
		private static async Task SendBackToBack(ServerConnection server, params string[] messages)
		{
			try
			{
				foreach (var message in messages)
				{
					await server.SendTextAsync(message);
				}
			}
			catch (Exception)
			{
				// the client may have ended the connection already, which is what these tests are about.
			}
		}

		private static MicroserviceRequestContext ReadEnvelope(ReadOnlyMemory<byte> message)
		{
			RequestContextExtensions.TryBuildRequestContext(message, Args, out var context);
			return context;
		}

		[Test]
		[TimeoutWithTeardown(120 * 1000)]
		public async Task AMessageAfterOneThatIsNotJson_IsNeverReadOrHandled()
		{
			// the envelope reader logs what it throws.
			allowErrorLogs = true;
			for (var round = 0; round < 20; round++)
			{
				using var server = new RawWebSocketServer();
				var read = new ConcurrentQueue<string>();
				var handled = new ConcurrentQueue<long>();
				var client = await Connect(server, socket => socket.OnRawMessage(
					message =>
					{
						read.Enqueue(Encoding.UTF8.GetString(message.Span));
						return ReadEnvelope(message);
					},
					(_, context, _, _) => handled.Enqueue(context.Id)));

				await SendBackToBack(client.Server, "{\"id\":1", "{\"id\":42}", "{\"id\":43}");

				Assert.That(await Task.WhenAny(client.Disconnected.Task, Task.Delay(5000)), Is.SameAs(client.Disconnected.Task),
					$"round {round}: a message that is not JSON ends the connection");
				Assert.That(client.Disconnected.Task.Result, Is.False, "and not as a clean close");

				// time for a message that got through to show up.
				await Task.Delay(100);
				Assert.That(read, Is.EqualTo(new[] { "{\"id\":1" }), $"round {round}: nothing is read after the message that ended the connection");
				Assert.That(handled, Is.Empty, $"round {round}: and nothing is handled");
			}
		}

		[Test]
		[TimeoutWithTeardown(120 * 1000)]
		public async Task AMessageAfterOneThatIsNotJson_IsNeverHandedToAHandlerOfDocuments()
		{
			for (var round = 0; round < 20; round++)
			{
				using var server = new RawWebSocketServer();
				var handled = new ConcurrentQueue<long>();
				var client = await Connect(server, socket => socket.OnMessage(
					(_, document, _, _) => handled.Enqueue(document.RootElement.GetProperty("id").GetInt64())));

				await SendBackToBack(client.Server, "{\"id\":1", "{\"id\":42}", "{\"id\":43}");

				Assert.That(await Task.WhenAny(client.Disconnected.Task, Task.Delay(5000)), Is.SameAs(client.Disconnected.Task),
					$"round {round}: a message that is not JSON ends the connection");
				Assert.That(client.Disconnected.Task.Result, Is.False);
				await Task.Delay(100);
				Assert.That(handled, Is.Empty, $"round {round}");
			}
		}

		[Test]
		[TimeoutWithTeardown(60 * 1000)]
		public async Task AMessageThatIsJsonOfTheWrongShape_DoesNotEndTheConnection()
		{
			// the service keeps what is wrong with such a message and throws it where the message is handled.
			allowErrorLogs = true;
			using var server = new RawWebSocketServer();
			var handled = new ConcurrentQueue<string>();
			var last = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
			var client = await Connect(server, socket => socket.OnRawMessage(
				message =>
				{
					try
					{
						return (object)ReadEnvelope(message);
					}
					catch (JsonException)
					{
						throw;
					}
					catch (Exception wrong)
					{
						return wrong;
					}
				},
				(_, result, _, _) =>
				{
					handled.Enqueue(result is MicroserviceRequestContext context ? "id " + context.Id : result.GetType().Name);
					if (result is MicroserviceRequestContext { Id: 9 })
					{
						last.TrySetResult(true);
					}
				}));

			await SendBackToBack(client.Server, "[1,2]", "true", "{\"status\":200}", "{\"id\":\"one\"}", "{\"id\":9}");

			Assert.That(await Task.WhenAny(last.Task, Task.Delay(5000)), Is.SameAs(last.Task), "the message after them is handled");
			Assert.That(await SocketWait.Eventually(() => handled.Count == 5, TimeSpan.FromSeconds(5)), Is.True);
			Assert.That(handled, Is.EquivalentTo(new[]
			{
				nameof(InvalidOperationException), nameof(InvalidOperationException), nameof(KeyNotFoundException),
				nameof(InvalidOperationException), "id 9"
			}));
			Assert.That(client.Disconnected.Task.IsCompleted, Is.False, "the connection is still open");
			await client.Socket.Close();
		}

		[Test]
		[TimeoutWithTeardown(60 * 1000)]
		public async Task AnyExceptionFromReading_EndsTheConnectionBeforeTheNextMessage()
		{
			using var server = new RawWebSocketServer();
			var read = new ConcurrentQueue<int>();
			var handled = new ConcurrentQueue<int>();
			var client = await Connect(server, socket => socket.OnRawMessage(
				message =>
				{
					using var document = JsonDocument.Parse(message);
					var id = document.RootElement.GetProperty("id").GetInt32();
					read.Enqueue(id);
					if (id == 2)
					{
						throw new NotSupportedException("this reader gives up on message 2");
					}

					return id;
				},
				(_, id, _, _) => handled.Enqueue(id)));

			await SendBackToBack(client.Server, "{\"id\":1}", "{\"id\":2}", "{\"id\":3}");

			Assert.That(await Task.WhenAny(client.Disconnected.Task, Task.Delay(5000)), Is.SameAs(client.Disconnected.Task));
			Assert.That(client.Disconnected.Task.Result, Is.False);
			await Task.Delay(100);
			Assert.That(read, Is.EqualTo(new[] { 1, 2 }));
			Assert.That(handled, Is.EqualTo(new[] { 1 }));
		}

		[Test]
		[TimeoutWithTeardown(60 * 1000)]
		public async Task MessagesAreReadInTheOrderTheyArrive_AndHandledSideBySide()
		{
			const int count = 300;
			using var server = new RawWebSocketServer();
			using var firstMayFinish = new ManualResetEventSlim();
			var readOrder = new List<long>();
			var readThreads = 0;
			var readSideBySide = false;
			var numbers = new ConcurrentQueue<long>();
			var handled = 0;
			var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
			var othersHandledWhileFirstWaits = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
			var client = await Connect(server, socket => socket.OnRawMessage(
				message =>
				{
					if (Interlocked.Increment(ref readThreads) != 1)
					{
						readSideBySide = true;
					}

					var context = ReadEnvelope(message);
					lock (readOrder)
					{
						readOrder.Add(context.Id);
					}

					Interlocked.Decrement(ref readThreads);
					return context;
				},
				(_, context, number, _) =>
				{
					numbers.Enqueue(number);
					if (context.Id == 1)
					{
						firstStarted.TrySetResult(true);
						firstMayFinish.Wait(TimeSpan.FromSeconds(20));
					}

					if (Interlocked.Increment(ref handled) == count - 1 && !firstMayFinish.IsSet)
					{
						othersHandledWhileFirstWaits.TrySetResult(true);
					}
				}));

			await client.Server.SendTextAsync("{\"id\":1,\"body\":{\"slow\":true}}");
			Assert.That(await Task.WhenAny(firstStarted.Task, Task.Delay(5000)), Is.SameAs(firstStarted.Task));
			for (var id = 2; id <= count; id++)
			{
				await client.Server.SendTextAsync("{\"id\":" + id + ",\"body\":{\"n\":[" + id + "]}}");
			}

			Assert.That(await Task.WhenAny(othersHandledWhileFirstWaits.Task, Task.Delay(10000)), Is.SameAs(othersHandledWhileFirstWaits.Task),
				"a message that takes long to handle does not hold up the messages after it");
			firstMayFinish.Set();
			Assert.That(await SocketWait.Eventually(() => Volatile.Read(ref handled) == count, TimeSpan.FromSeconds(5)), Is.True);

			lock (readOrder)
			{
				Assert.That(readOrder, Is.EqualTo(Enumerable.Range(1, count).Select(id => (long)id)), "read in the order they were sent");
			}

			Assert.That(readSideBySide, Is.False, "one message is read at a time");
			Assert.That(numbers.OrderBy(n => n), Is.EqualTo(Enumerable.Range(1, count).Select(n => (long)n)), "each message has a number of its own");
			Assert.That(client.Disconnected.Task.IsCompleted, Is.False);
			await client.Socket.Close();
		}

		private static class SocketWait
		{
			public static async Task<bool> Eventually(Func<bool> condition, TimeSpan limit)
			{
				var deadline = DateTime.UtcNow + limit;
				while (DateTime.UtcNow < deadline)
				{
					if (condition())
					{
						return true;
					}

					await Task.Delay(20);
				}

				return condition();
			}
		}
	}
}
