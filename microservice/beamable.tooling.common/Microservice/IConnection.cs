using System.Net.WebSockets;
using System.Diagnostics;
using System.Text.Json;


namespace Beamable.Server
{
	public interface IConnectionProvider
	{
		IConnection Create(string host, IMicroserviceArgs args);
	}

	public interface IConnection

	{

		IConnection Connect();

		Task Close();

		Task SendMessage(string message, Stopwatch sw = null);

		Task SendBinaryMessage(byte[] data, Stopwatch sw = null);

		/// <summary>
		/// Like <see cref="SendMessage(string, Stopwatch)"/>, but the message is skipped, and the task cancelled, when
		/// <paramref name="skipIfCancelled"/> is cancelled before the message starts to be written. Once its first frame
		/// is written, the message is sent in full.
		/// </summary>
		Task SendMessage(string message, Stopwatch sw, CancellationToken skipIfCancelled) =>
			skipIfCancelled.IsCancellationRequested ? Task.FromCanceled(skipIfCancelled) : SendMessage(message, sw);

		/// <summary>
		/// Like <see cref="SendBinaryMessage(byte[], Stopwatch)"/>, but skipped when <paramref name="skipIfCancelled"/> is
		/// cancelled before the message starts to be written.
		/// </summary>
		Task SendBinaryMessage(byte[] data, Stopwatch sw, CancellationToken skipIfCancelled) =>
			skipIfCancelled.IsCancellationRequested ? Task.FromCanceled(skipIfCancelled) : SendBinaryMessage(data, sw);

		IConnection OnConnect(Action<IConnection> onConnect);

		IConnection OnDisconnect(Action<IConnection, bool> onDisconnect);

		IConnection OnMessage(Action<IConnection, JsonDocument, long> onMessage);
		IConnection OnMessage(Action<IConnection, JsonDocument, long, Stopwatch> onMessage);

		WebSocketState State { get; }

		/// <summary>
		/// Tears the connection down at once, without a close handshake, because it is presumed broken. The disconnect
		/// callbacks run, so the owner can reconnect.
		/// </summary>
		void Abort(string reason) { }
	}

	/// <summary>
	/// A connection that can hand over a message as the UTF-8 text it received, for a handler that reads the text
	/// itself and does not need a <see cref="JsonDocument"/> of the whole message. A connection that does not
	/// implement this is given a handler of documents, with <see cref="IConnection.OnMessage(Action{IConnection, JsonDocument, long, Stopwatch})"/>.
	/// </summary>
	public interface IRawMessageConnection : IConnection
	{
		/// <summary>
		/// Set how a received message is read and what is done with it.
		/// </summary>
		/// <param name="read">
		/// Called for each message with its UTF-8 text, as it was received and not checked. It is called where
		/// the connection receives: for one message at a time, in the order they arrived, and before the next
		/// message is received. An exception from it ends the connection, the way a message that is not JSON
		/// always has, and no later message is read or handled. So it should throw only for a message that the
		/// connection cannot go on after, and return quickly: nothing else is received while it runs.
		/// The memory belongs to the handler from then on; the connection does not change or reuse it.
		/// </param>
		/// <param name="handle">
		/// Called with what <paramref name="read"/> returned, on a task of its own, so a message that takes long
		/// does not hold up the next one.
		/// </param>
		IConnection OnRawMessage<TRead>(Func<ReadOnlyMemory<byte>, TRead> read, Action<IConnection, TRead, long, Stopwatch> handle);
	}
}
