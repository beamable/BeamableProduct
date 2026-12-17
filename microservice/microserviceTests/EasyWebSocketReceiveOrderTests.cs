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

		private static readonly byte[] ByteOrderMark = { 0xEF, 0xBB, 0xBF };

		private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

		private static byte[] Marked(string text) => ByteOrderMark.Concat(Utf8(text)).ToArray();

		/// <summary>
		/// What the receive loop did with a message before there were handlers of raw messages, whoever
		/// handled messages and also when nobody did yet: a frame without a byte was skipped; any other was
		/// decompressed when it was binary, and given to <see cref="JsonDocument.ParseAsync"/> as a stream. When
		/// that threw, the connection ended.
		/// </summary>
		private static bool ConnectionStayedOpenBefore(byte[] frame, bool binary)
		{
			if (frame.Length == 0)
			{
				return true;
			}

			try
			{
				var bytes = binary ? Encoding.UTF8.GetBytes(SocketCompression.Decompress(frame)) : frame;
				using var stream = new System.IO.MemoryStream(bytes);
				using var document = JsonDocument.ParseAsync(stream).GetAwaiter().GetResult();
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		public enum Listener
		{
			RawMessages,
			Documents,
			RawMessagesRegisteredLater,
			DocumentsRegisteredLater,
		}

		private static IEnumerable<TestCaseData> MessagesThatMayEndTheConnection()
		{
			var messages = new (string name, byte[] bytes)[]
			{
				("valid", Utf8("{\"id\":1}")),
				("cut short", Utf8("{\"id\":1")),
				("no text", Utf8("")),
				("only spaces", Utf8("  ")),
				("a byte order mark and a valid message", Marked("{\"id\":1}")),
				("only a byte order mark", Marked("")),
				("a byte order mark and a message cut short", Marked("{\"id\":1")),
				("a name that cannot be decoded, and text after", Utf8("{\"id\":1,\"\\ud83d\":1} extra")),
				("a name that cannot be decoded", Utf8("{\"id\":1,\"\\ud83d\":1}")),
				("the wrong shape", Utf8("[1,2]")),
			};

			foreach (var (name, bytes) in messages)
			{
				foreach (bool compressed in new[] { false, true })
				{
					foreach (Listener listener in Enum.GetValues(typeof(Listener)))
					{
						// a compressed frame is the text behind one byte that names the codec.
						var frame = compressed ? SocketCompression.Compress(Encoding.UTF8.GetString(bytes), SocketCompression.CodecZstd) : bytes;
						yield return new TestCaseData(frame, compressed, listener)
							.SetName($"TheConnectionEndsOnAMessageExactlyWhenItDidBefore({name}, {(compressed ? "compressed" : "text")}, {listener})");
					}
				}
			}
		}

		/// <summary>
		/// The reviewer's method on beamable/BeamableProduct#5030: send a message, then <c>{"id":42}</c>. The second
		/// one is handled exactly when the connection survived the first, and the first decides that the same way
		/// whoever handles messages, and also when nobody does yet.
		/// </summary>
		[TestCaseSource(nameof(MessagesThatMayEndTheConnection))]
		[TimeoutWithTeardown(60 * 1000)]
		public async Task TheConnectionEndsOnAMessageExactlyWhenItDidBefore(byte[] frame, bool compressed, Listener listener)
		{
			// the envelope reader logs what it throws.
			allowErrorLogs = true;
			bool staysOpen = ConnectionStayedOpenBefore(frame, compressed);

			using var server = new RawWebSocketServer();
			var handled = new ConcurrentQueue<long>();
			var second = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
			void Note(long id)
			{
				handled.Enqueue(id);
				if (id == 42)
				{
					second.TrySetResult(true);
				}
			}

			void Listen(EasyWebSocket socket)
			{
				if (listener == Listener.RawMessages || listener == Listener.RawMessagesRegisteredLater)
				{
					socket.OnRawMessage(
						message =>
						{
							try
							{
								return ReadEnvelope(message)?.Id ?? -1;
							}
							catch (JsonException)
							{
								throw;
							}
							catch (Exception)
							{
								// the service keeps what is wrong with a message that is JSON, and the connection stays.
								return -2;
							}
						},
						(_, id, _, _) => Note(id));
				}
				else
				{
					socket.OnMessage((_, document, _, _) =>
					{
						long noted = -2;
						try
						{
							if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("id", out var id))
							{
								noted = id.GetInt64();
							}
						}
						catch (InvalidOperationException)
						{
							// a name that cannot be decoded: the document is JSON, and looking a field up in it throws.
						}

						Note(noted);
					});
				}
			}

			bool later = listener == Listener.RawMessagesRegisteredLater || listener == Listener.DocumentsRegisteredLater;
			var client = await Connect(server, socket =>
			{
				if (!later)
				{
					Listen(socket);
				}
			});

			await client.Server.Socket.SendAsync(frame, compressed ? System.Net.WebSockets.WebSocketMessageType.Binary : System.Net.WebSockets.WebSocketMessageType.Text, true, CancellationToken.None);
			if (later)
			{
				// the first message is read while nobody handles messages.
				await Task.Delay(250);
				Listen(client.Socket);
			}

			await SendBackToBack(client.Server, "{\"id\":42}");

			if (staysOpen)
			{
				Assert.That(await Task.WhenAny(second.Task, Task.Delay(5000)), Is.SameAs(second.Task), "the message after it is handled");
				Assert.That(client.Disconnected.Task.IsCompleted, Is.False, "the connection is still open");
				if (!later && frame.Length > 0)
				{
					Assert.That(await SocketWait.Eventually(() => handled.Count == 2, TimeSpan.FromSeconds(5)), Is.True, "and so is the message itself");
				}

				await client.Socket.Close();
			}
			else
			{
				Assert.That(await Task.WhenAny(client.Disconnected.Task, Task.Delay(5000)), Is.SameAs(client.Disconnected.Task), "the connection ends");
				Assert.That(client.Disconnected.Task.Result, Is.False, "and not as a clean close");
				await Task.Delay(100);
				Assert.That(handled, Is.Empty, "and nothing is handled");
			}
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
