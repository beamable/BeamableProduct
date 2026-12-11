using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Beamable.Server;

/// <summary>
/// Represents a microservice-specific request context.
/// </summary>
public class MicroserviceRequestContext : RequestContext
{
	/// <summary>
	/// Initializes a new instance of the <see cref="MicroserviceRequestContext"/> class.
	/// </summary>
	public MicroserviceRequestContext(string cid, string pid, long id, int status, long userId, string path, string method, string body, HashSet<string> scopes = null, IDictionary<string, string> headers = null) : base(cid, pid, id, status, userId, path, method, body, scopes, headers)
	{
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="MicroserviceRequestContext"/> class with minimal information.
	/// </summary>
	public MicroserviceRequestContext(string cid, string pid) : base(cid, pid)
	{
	}

	/// <summary>
	/// The cancellation token associated with the request context.
	/// </summary>
	public CancellationToken CancellationToken { get; set; }
	
	/// <summary>
	/// The JSON element representing the request body.
	/// </summary>
	public JsonElement BodyElement
	{
		get
		{
			var parsed = _bodyElement;
			if (parsed == null)
			{
				// the body came as text and nobody asked for the element before.
				var reader = new Utf8JsonReader(_bodyUtf8.Span);
				_bodyElement = parsed = new StrongBox<JsonElement>(JsonElement.ParseValue(ref reader));
			}

			return parsed.Value;
		}
		set
		{
			_bodyElement = new StrongBox<JsonElement>(value);
			_bodyUtf8 = default;
		}
	}
	/// <summary>
	/// The JSON element representing the request headers.
	/// </summary>
	public JsonElement HeaderElement { get; set; }

	/// <summary>
	/// Gets a value indicating whether the cancellation token is canceled.
	/// </summary>
	public override bool IsCancelled => CancellationToken.IsCancellationRequested;
	
	/// <summary>
	/// Gets the request body as a string.
	/// </summary>
	public override string Body
	{
		get
		{
			if (_body != null)
			{
				return _body;
			}
			
			// an object or an array reads the same as its text. Anything else (a string without its quotes, an
			// empty text for null) reads as the element does.
			var utf8 = _bodyUtf8.Span;
			if (utf8.Length > 0 && (utf8[0] == (byte)'{' || utf8[0] == (byte)'['))
			{
				_body = Encoding.UTF8.GetString(utf8);
			}
			else
			{
				_body = BodyElement.ToString();
			}

			return _body;
		}
	}

	/// <summary>
	/// Gets the request headers.
	/// </summary>
	public override RequestHeaders Headers
	{
		get
		{
			if (_headers != null)
			{
				return _headers;
			}

			if (HeaderElement.ValueKind == JsonValueKind.Object)
			{
				_headers = new RequestHeaders(
					JsonConvert.DeserializeObject<Dictionary<string, string>>(HeaderElement.GetRawText()));
			}
			else
			{
				_headers = new RequestHeaders();
			}

			return _headers;
		}
	}

	private static readonly StrongBox<JsonElement> NoBody = new StrongBox<JsonElement>();

	private string _body;
	private RequestHeaders _headers;

	// the body is kept in one of two forms: the element, or the UTF-8 text it is parsed from when somebody asks
	// for the element. In a box, so that a reader on another thread never sees a half-written element.
	private StrongBox<JsonElement> _bodyElement = NoBody;
	private ReadOnlyMemory<byte> _bodyUtf8;

	/// <summary>
	/// Sets the body as the UTF-8 text of one JSON value. Nothing is parsed or copied here: <see cref="Body"/>
	/// decodes the text, and <see cref="BodyElement"/> parses it, when they are first read. The reply of the
	/// backend to a request needs only the first, so its body is not parsed until the caller parses it.
	/// </summary>
	internal void SetBodyUtf8(ReadOnlyMemory<byte> utf8)
	{
		_bodyUtf8 = utf8;
		_bodyElement = null;
	}
	
	/// <summary>
	/// Throws a cancellation exception if the cancellation token is canceled.
	/// </summary>
	public override void ThrowIfCancelled()
	{
		CancellationToken.ThrowIfCancellationRequested();
	}
}
