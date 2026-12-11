using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.Json;
using Beamable.Common;

namespace Beamable.Server
{
	public static class RequestContextExtensions
	{
		public static bool TryBuildRequestContext(this JsonDocument document, IMicroserviceArgs args,
			out MicroserviceRequestContext context)
		{
			if (document == null)
			{
				context = null;
				return false;
			}

			// the text the document was parsed from. The context keeps it, so it must not be the document's own memory.
			byte[] message = JsonMarshal.GetRawUtf8Value(document.RootElement).ToArray();
			return TryBuildRequestContext(message, args, out context);
		}

		/// <summary>
		/// Builds the context of a message from its UTF-8 text. Only the fields of the envelope are read. The body is
		/// checked to be valid JSON and then kept as a slice of <paramref name="message"/>, without a copy; the
		/// context parses it only when <see cref="MicroserviceRequestContext.BodyElement"/> is read. So the caller
		/// must not change or reuse the memory afterwards.
		/// </summary>
		/// <returns>false when there is no message</returns>
		/// <exception cref="JsonException">the message is not valid JSON</exception>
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

			bool hasId = false;
			bool hasBody = false;
			ReadOnlyMemory<byte> body = default;
			JsonElement headerElement = default;

			try
			{
				var reader = new Utf8JsonReader(message.Span);
				reader.Read();
				if (reader.TokenType != JsonTokenType.StartObject)
				{
					throw new InvalidOperationException($"The message must be a JSON object, but it is a {reader.TokenType}.");
				}

				// when a field is there twice, the last one counts, as it does for JsonElement.TryGetProperty.
				while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
				{
					if (reader.ValueTextEquals("id"))
					{
						reader.Read();
						id = reader.GetInt32();
						hasId = true;
					}
					else if (reader.ValueTextEquals("body"))
					{
						reader.Read();
						int start = (int)reader.TokenStartIndex;
						reader.Skip();
						body = message.Slice(start, (int)reader.BytesConsumed - start);
						hasBody = true;
					}
					else if (reader.ValueTextEquals("path"))
					{
						reader.Read();
						path = reader.GetString();
					}
					else if (reader.ValueTextEquals("method"))
					{
						reader.Read();
						methodName = reader.GetString();
					}
					else if (reader.ValueTextEquals("from"))
					{
						reader.Read();
						if (reader.TokenType == JsonTokenType.Number)
						{
							if (!reader.TryGetInt64(out userID))
							{
								userID = 0;
							}
						}
						else
						{
							reader.Skip();
						}
					}
					else if (reader.ValueTextEquals("status"))
					{
						reader.Read();
						status = reader.GetInt32();
					}
					else if (reader.ValueTextEquals("scopes"))
					{
						reader.Read();
						if (reader.TokenType == JsonTokenType.StartArray)
						{
							scopes = new HashSet<string>();
							while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
							{
								scopes.Add(reader.GetString());
							}
						}
						else
						{
							reader.Skip();
						}
					}
					else if (reader.ValueTextEquals("headers"))
					{
						reader.Read();
						if (reader.TokenType == JsonTokenType.StartObject)
						{
							headerElement = JsonElement.ParseValue(ref reader);
						}
						else
						{
							headerElement = default;
							reader.Skip();
						}
					}
					else
					{
						reader.Read();
						reader.Skip();
					}
				}

				// throws when anything but white space follows the object.
				reader.Read();

				if (!hasId)
				{
					throw new KeyNotFoundException("The message has no id.");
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
			if (hasBody)
			{
				microserviceRequestContext.SetBodyUtf8(body);
			}

			context = microserviceRequestContext;
			return true;
		}
	}
}
