using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Beamable.Microservice.Tests.Socket;
using Beamable.Server;
using NUnit.Framework;

namespace microserviceTests.microservice.dbmicroservice.BeamableMicroServiceTests
{
	/// <summary>
	/// How a service reads what its connection receives: from the text when the connection hands that over, and
	/// from a document when the connection parses its messages itself (beamable/BeamableProduct#5030, review).
	/// </summary>
	[TestFixture]
	public class WebsocketMessageReadTests : CommonTest
	{
		/// <summary>
		/// A connection that only knows documents, as one written before <see cref="IRawMessageConnection"/>
		/// existed. Everything goes to a <see cref="TestSocket"/>, which the test drives.
		/// </summary>
		private sealed class DocumentOnlyConnection : IConnection
		{
			private readonly TestSocket _socket;

			public DocumentOnlyConnection(TestSocket socket)
			{
				_socket = socket;
			}

			public IConnection Connect()
			{
				_socket.Connect();
				return this;
			}

			public Task Close() => _socket.Close();
			public Task SendMessage(string message, Stopwatch sw = null) => _socket.SendMessage(message, sw);
			public Task SendBinaryMessage(byte[] data, Stopwatch sw = null) => _socket.SendBinaryMessage(data, sw);

			public IConnection OnConnect(Action<IConnection> onConnect)
			{
				_socket.OnConnect(_ => onConnect(this));
				return this;
			}

			public IConnection OnDisconnect(Action<IConnection, bool> onDisconnect)
			{
				_socket.OnDisconnect((_, clean) => onDisconnect(this, clean));
				return this;
			}

			public IConnection OnMessage(Action<IConnection, JsonDocument, long> onMessage) =>
				OnMessage((connection, document, number, _) => onMessage(connection, document, number));

			public IConnection OnMessage(Action<IConnection, JsonDocument, long, Stopwatch> onMessage)
			{
				_socket.OnMessage((_, document, number, sw) => onMessage(this, document, number, sw));
				return this;
			}

			public WebSocketState State => _socket.State;
			public void Abort(string reason) => _socket.Abort(reason);
		}

		private sealed class DocumentOnlyProvider : IConnectionProvider
		{
			private readonly Action<TestSocket> _configure;

			public DocumentOnlyProvider(Action<TestSocket> configure)
			{
				_configure = configure;
			}

			public IConnection Create(string host, IMicroserviceArgs args)
			{
				var socket = new TestSocket();
				_configure(socket);
				return new DocumentOnlyConnection(socket);
			}
		}

		private static string Nested(int depth) => new string('[', depth) + "1" + new string(']', depth);

		private static Task<bool> ExpectReply(TestSocket socket, int requestId, int sum)
		{
			var replied = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
			socket.AddMessageHandler(MessageMatcher.WithReqId(requestId).WithStatus(200).WithPayload<int>(n => n == sum),
				MessageResponder.Custom(_ =>
				{
					replied.TrySetResult(true);
					return null;
				}), MessageFrequency.OnlyOnce(), requiresAuth: false);
			return replied.Task;
		}

		private static string AddRequest(int id, int a, int b, string restOfBody = "") =>
			"{\"id\":" + id + ",\"method\":\"post\",\"path\":\"micro_sample/Add\",\"from\":1,\"body\":{\"payload\":[" + a + "," + b + "]" + restOfBody + "}}";

		[Test]
		[NonParallelizable]
		[TimeoutWithTeardown(60 * 1000)]
		public async Task AConnectionThatOnlyKnowsDocuments_IsReadFromItsDocuments()
		{
			// The reviewer's case: the connection parses with a depth limit of its own, and the body is nested deeper
			// than a reader with default options goes. The service reads the document as it is.
			TestSocket testSocket = null;
			var ms = new TestSetup(new DocumentOnlyProvider(socket =>
			{
				testSocket = socket;
				socket.AddStandardMessageHandlers();
			}));
			await ms.Start<SimpleMicroservice>(new TestArgs());
			Assert.IsTrue(ms.HasInitialized);

			var deep = AddRequest(1, 1, 2, ",\"deep\":" + Nested(64));
			Assert.That(() => JsonDocument.Parse(deep), Throws.InstanceOf<JsonException>(), "deeper than a default reader goes");
			Assert.That(() => RequestContextExtensions.TryBuildRequestContext(Encoding.UTF8.GetBytes(deep), new TestArgs(), out _),
				Throws.InstanceOf<JsonException>(), "so the reader of raw messages refuses it");
			allowErrorLogs = true; // the line above logged what it threw.

			var replied = ExpectReply(testSocket, 1, 3);
			testSocket.SendToClient(JsonDocument.Parse(deep, new JsonDocumentOptions { MaxDepth = 128 }));
			Assert.That(await Task.WhenAny(replied, Task.Delay(5000)), Is.SameAs(replied), "a document that is nested deep is served");

			// and with what else a connection may allow around the fields of the envelope. (The text of the body
			// is parsed again by the method call, so the body itself has to be plain JSON, as it always had to.)
			var relaxed = "{ /* who */ \"id\": 2, \"method\": \"post\", \"path\": \"micro_sample/Add\", \"from\": 1, \"scopes\": [\"a\",], \"body\": {\"payload\": [4, 5]}, }";
			replied = ExpectReply(testSocket, 2, 9);
			testSocket.SendToClient(JsonDocument.Parse(relaxed, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }));
			Assert.That(await Task.WhenAny(replied, Task.Delay(5000)), Is.SameAs(replied), "a document with comments and trailing commas is served");

			Assert.That(testSocket.AbortReason, Is.Null);
			Assert.That(testSocket.ReceiveFailure, Is.Null);
			await ms.OnShutdown(this, null);
			Assert.IsTrue(testSocket.AllMocksCalled());
		}

		[Test]
		[NonParallelizable]
		[TimeoutWithTeardown(60 * 1000)]
		public async Task ADocumentOfTheWrongShape_IsLoggedAndTheNextMessageIsServed()
		{
			allowErrorLogs = true;
			TestSocket testSocket = null;
			var ms = new TestSetup(new DocumentOnlyProvider(socket =>
			{
				testSocket = socket;
				socket.AddStandardMessageHandlers();
			}));
			await ms.Start<SimpleMicroservice>(new TestArgs());

			testSocket.SendToClient(JsonDocument.Parse("[1,2]"));
			testSocket.SendToClient(JsonDocument.Parse("{\"status\":200}"));

			var replied = ExpectReply(testSocket, 1, 3);
			testSocket.SendToClient(JsonDocument.Parse(AddRequest(1, 1, 2)));
			Assert.That(await Task.WhenAny(replied, Task.Delay(5000)), Is.SameAs(replied));
			Assert.That(testSocket.AbortReason, Is.Null);
			await ms.OnShutdown(this, null);
		}

		[Test]
		[NonParallelizable]
		[TimeoutWithTeardown(60 * 1000)]
		public async Task TextOfTheWrongShape_IsLoggedAndTheNextMessageIsServed()
		{
			allowErrorLogs = true;
			TestSocket testSocket = null;
			var ms = new TestSetup(new TestSocketProvider(socket =>
			{
				testSocket = socket;
				socket.AddStandardMessageHandlers();
			}));
			await ms.Start<SimpleMicroservice>(new TestArgs());

			// JSON, and not a message: none of these ends the connection.
			foreach (var message in new[] { "[1,2]", "true", "\"text\"", "1", "{\"status\":200}", "{\"id\":\"one\"}", "{\"id\":7,\"path\":5}" })
			{
				testSocket.SendToClient(message);
				Assert.That(testSocket.ReceiveFailure, Is.Null, message);
			}

			var replied = ExpectReply(testSocket, 1, 3);
			testSocket.SendToClient(AddRequest(1, 1, 2));
			Assert.That(await Task.WhenAny(replied, Task.Delay(5000)), Is.SameAs(replied));
			Assert.That(testSocket.AbortReason, Is.Null);
			Assert.That(testSocket.MockIsConnectionOpen, Is.True);
			await ms.OnShutdown(this, null);
		}

		[TestCase("{\"id\":1")]
		[TestCase("[")]
		[TestCase("[1,")]
		[TestCase("true extra")]
		[TestCase("{\"id\":1,\"body\":{\"open\":[1,2}}")]
		[NonParallelizable]
		[TimeoutWithTeardown(60 * 1000)]
		public async Task TextThatIsNotJson_EndsTheConnection_AndTheServiceServesOnANewOne(string notJson)
		{
			allowErrorLogs = true;
			var sockets = new List<TestSocket>();
			var ms = new TestSetup(new TestSocketProvider(socket =>
			{
				sockets.Add(socket);
				if (sockets.Count == 1)
				{
					socket.AddStandardMessageHandlers(addShutdownResponder: false);
				}
				else
				{
					SocketRecoveryTests.AddReconnectHandlers(socket);
				}
			}));
			await ms.Start<SimpleMicroservice>(new TestArgs());

			// the connection ends where the message is read: the service is not asked to handle it.
			var recovered = Task.Run(() => sockets[0].SendToClient(notJson));
			Assert.That(await Task.WhenAny(recovered, Task.Delay(20000)), Is.SameAs(recovered));
			await recovered;

			Assert.That(sockets[0].ReceiveFailure, Is.InstanceOf<JsonException>());
			Assert.That(sockets[0].MockIsConnectionOpen, Is.False);
			Assert.That(await SocketRecoveryTests.Eventually(() => sockets.Count >= 2, TimeSpan.FromSeconds(10)), Is.True,
				"the service connects again");
			await ReconnectFailureTests.AssertAnswersARequest(sockets.Last(), 1, "and serves on the new connection");
			await ms.OnShutdown(this, null);
		}
	}
}
