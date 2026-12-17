using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Beamable.Common;

namespace Beamable.Server
{
	public static class RequestContextExtensions
	{
		/// <summary>
		/// Builds the context of a message from a document that is parsed already. The fields are read from the
		/// document as it is, so a document that was parsed with options of the caller's own, such as trailing
		/// commas or comments, works.
		/// </summary>
		public static bool TryBuildRequestContext(this JsonDocument document, IMicroserviceArgs args,
			out MicroserviceRequestContext context)
		{
			long id = 0;
			string path = "";
			string methodName = "";
			long userID = 0;
			int status = 0;
			HashSet<string> scopes = new HashSet<string>();

			if (document == null)
			{
				context = null;
				return false;
			}

			JsonElement bodyElement = default;
			JsonElement headerElement = default;

			try
			{
				id = document.RootElement.GetProperty("id").GetInt32();
				JsonElement temp;

				if (document.RootElement.TryGetProperty("body", out temp))
				{
					bodyElement = temp.Clone();
				}

				if (document.RootElement.TryGetProperty("path", out temp))
				{
					path = temp.GetString();
				}

				if (document.RootElement.TryGetProperty("method", out temp))
				{
					methodName = temp.GetString();
				}

				if (document.RootElement.TryGetProperty("from", out temp) && temp.ValueKind == JsonValueKind.Number)
				{
					if (!temp.TryGetInt64(out userID))
					{
						userID = 0;
					}
				}

				if (document.RootElement.TryGetProperty("status", out temp))
				{
					status = temp.GetInt32();
				}

				if (document.RootElement.TryGetProperty("scopes", out temp) && temp.ValueKind == JsonValueKind.Array)
				{
					var scopeList = temp.EnumerateArray().Select(elem => elem.GetString()).ToList();
					scopes = new HashSet<string>(scopeList);
				}

				if (document.RootElement.TryGetProperty("headers", out temp) && temp.ValueKind == JsonValueKind.Object)
				{
					headerElement = temp.Clone();
				}
			}
			catch (Exception e)
			{
				BeamableLogger.LogException(e);
				throw;
			}

			var microserviceRequestContext =
				new MicroserviceRequestContext(args.CustomerID, args.ProjectName, id, status, userID, path, methodName,
					"", scopes, null) { BodyElement = bodyElement, HeaderElement = headerElement };
			context = microserviceRequestContext;
			return true;
		}

		/// <summary>
		/// Where the value of a field of the envelope is in the message.
		/// </summary>
		private struct Found
		{
			public bool isThere;
			public int start;
			public int length;
		}

		/// <summary>
		/// Builds the context of a message from its UTF-8 text. Only the fields of the envelope are read. The body is
		/// checked to be valid JSON and then kept as a slice of <paramref name="message"/>, without a copy; the
		/// context parses it only when <see cref="MicroserviceRequestContext.BodyElement"/> is read. So the caller
		/// must not change or reuse the memory afterwards.
		///
		/// The context is the one <see cref="TryBuildRequestContext(JsonDocument, IMicroserviceArgs, out MicroserviceRequestContext)"/>
		/// gives for the same text. When a field is there more than once, the last one counts and the earlier
		/// ones are not looked at, whatever they hold.
		/// </summary>
		/// <returns>false when there is no message</returns>
		/// <exception cref="JsonException">the message is not valid JSON, whatever its root is. This is thrown
		/// for exactly the text that <see cref="JsonDocument.Parse(ReadOnlyMemory{byte}, JsonDocumentOptions)"/>
		/// refuses, and before any exception about the shape of the message.</exception>
		/// <exception cref="InvalidOperationException">the message is JSON, and is not an object, or a field of
		/// the envelope has the wrong type</exception>
		/// <exception cref="KeyNotFoundException">the message has no id</exception>
		public static bool TryBuildRequestContext(ReadOnlyMemory<byte> message, IMicroserviceArgs args,
			out MicroserviceRequestContext context)
		{
			long id = 0;
			string path = "";
			string methodName = "";
			long userID = 0;
			int status = 0;
			HashSet<string> scopes = new HashSet<string>();

			if (message.IsEmpty)
			{
				context = null;
				return false;
			}

			Found idAt = default;
			Found bodyAt = default;
			Found pathAt = default;
			Found methodAt = default;
			Found fromAt = default;
			Found statusAt = default;
			Found scopesAt = default;
			Found headersAt = default;
			JsonElement headerElement = default;

			try
			{
				var reader = new Utf8JsonReader(message.Span);
				reader.Read();
				if (reader.TokenType != JsonTokenType.StartObject)
				{
					// First whether the text is JSON at all, then its shape: "[1," and "true extra" are not
					// JSON, and "[1,2]" is JSON of the wrong shape. Reading to the end throws for the first two.
					var root = reader.TokenType;
					reader.Skip();
					reader.Read();
					throw new InvalidOperationException($"The message must be a JSON object, but it is a {root}.");
				}

				// first only where each field is. A field that is there twice is found twice, and the second
				// place replaces the first: what the first one holds never matters, as it does not for
				// JsonElement.TryGetProperty. Skipping a value checks that it is valid JSON.
				//
				// Nothing in this loop may say anything but "this is not JSON": that has to be said first,
				// for the whole text, and it is what ends the connection. A name is compared here, and a
				// name with an escape is decoded for that, which fails for an escape that is half a
				// character, such as "\ud83d" alone. That is an error of a field. It is kept, the field is one
				// that is not known, and the error is thrown when the text was read to its end.
				System.Runtime.ExceptionServices.ExceptionDispatchInfo nameFailure = null;
				while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
				{
					int field = FieldOther;
					if (!reader.ValueIsEscaped)
					{
						field = WhichField(ref reader);
					}
					else
					{
						try
						{
							field = WhichField(ref reader);
						}
						catch (InvalidOperationException e)
						{
							if (nameFailure == null)
							{
								nameFailure = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e);
							}
						}
					}

					reader.Read();
					var found = new Found { isThere = true, start = (int)reader.TokenStartIndex };
					reader.Skip();
					found.length = (int)reader.BytesConsumed - found.start;
					switch (field)
					{
						case FieldId: idAt = found; break;
						case FieldBody: bodyAt = found; break;
						case FieldPath: pathAt = found; break;
						case FieldMethod: methodAt = found; break;
						case FieldFrom: fromAt = found; break;
						case FieldStatus: statusAt = found; break;
						case FieldScopes: scopesAt = found; break;
						case FieldHeaders: headersAt = found; break;
					}
				}

				// throws when anything but white space follows the object.
				reader.Read();

				// the text is JSON. Now the first thing that was wrong with a field.
				nameFailure?.Throw();

				// then the fields, in the order and with the rules of the overload that takes a document.
				if (!idAt.isThere)
				{
					throw new KeyNotFoundException("The message has no id.");
				}

				id = ValueOf(message, idAt).GetInt32();

				if (pathAt.isThere)
				{
					path = ValueOf(message, pathAt).GetString();
				}

				if (methodAt.isThere)
				{
					methodName = ValueOf(message, methodAt).GetString();
				}

				if (fromAt.isThere)
				{
					var fromValue = ValueOf(message, fromAt);
					if (fromValue.TokenType == JsonTokenType.Number && !fromValue.TryGetInt64(out userID))
					{
						userID = 0;
					}
				}

				if (statusAt.isThere)
				{
					status = ValueOf(message, statusAt).GetInt32();
				}

				if (scopesAt.isThere)
				{
					var scope = ValueOf(message, scopesAt);
					if (scope.TokenType == JsonTokenType.StartArray)
					{
						while (scope.Read() && scope.TokenType != JsonTokenType.EndArray)
						{
							scopes.Add(scope.GetString());
						}
					}
				}

				if (headersAt.isThere)
				{
					var headers = ValueOf(message, headersAt);
					if (headers.TokenType == JsonTokenType.StartObject)
					{
						headerElement = JsonElement.ParseValue(ref headers);
					}
				}
			}
			catch (Exception e)
			{
				BeamableLogger.LogException(e);
				throw;
			}

			var microserviceRequestContext =
				new MicroserviceRequestContext(args.CustomerID, args.ProjectName, id, status, userID, path, methodName,
					"", scopes, null) { HeaderElement = headerElement };
			if (bodyAt.isThere)
			{
				microserviceRequestContext.SetBodyUtf8(message.Slice(bodyAt.start, bodyAt.length));
			}

			context = microserviceRequestContext;
			return true;
		}

		private const int FieldOther = 0;
		private const int FieldId = 1;
		private const int FieldBody = 2;
		private const int FieldPath = 3;
		private const int FieldMethod = 4;
		private const int FieldFrom = 5;
		private const int FieldStatus = 6;
		private const int FieldScopes = 7;
		private const int FieldHeaders = 8;

		private static int WhichField(ref Utf8JsonReader reader)
		{
			if (reader.ValueTextEquals("id"))
			{
				return FieldId;
			}

			if (reader.ValueTextEquals("body"))
			{
				return FieldBody;
			}

			if (reader.ValueTextEquals("path"))
			{
				return FieldPath;
			}

			if (reader.ValueTextEquals("method"))
			{
				return FieldMethod;
			}

			if (reader.ValueTextEquals("from"))
			{
				return FieldFrom;
			}

			if (reader.ValueTextEquals("status"))
			{
				return FieldStatus;
			}

			if (reader.ValueTextEquals("scopes"))
			{
				return FieldScopes;
			}

			if (reader.ValueTextEquals("headers"))
			{
				return FieldHeaders;
			}

			return FieldOther;
		}

		/// <summary>
		/// A reader that stands on the value at <paramref name="found"/>.
		/// </summary>
		private static Utf8JsonReader ValueOf(ReadOnlyMemory<byte> message, Found found)
		{
			var reader = new Utf8JsonReader(message.Span.Slice(found.start, found.length));
			reader.Read();
			return reader;
		}
	}
}
