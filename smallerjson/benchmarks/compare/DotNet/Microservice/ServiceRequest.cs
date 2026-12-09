using Beamable.Common.Pooling;
using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Json = Beamable.Serialization.SmallerJSON.Json;

// The JSON work of one microservice request, replayed step by step.
//
// Each method does what the named place in the microservice does, with the same library: the
// envelope with System.Text.Json, the arguments, hand-written APIs and the response with
// Newtonsoft, and the outgoing envelope, the bodies of generated clients and string arguments with
// SmallerJSON. Only the SmallerJSON steps differ between the versions that are compared; the rest
// is there so that the result is the cost of a request and not of a part of it.
//
// Not replayed: the socket, compression, logging, telemetry, and the callable's own work.
namespace SmallerJsonCompare.Microservice
{
	/// <summary>what RequestContextExtensions.TryBuildRequestContext reads from a message</summary>
	public sealed class Envelope
	{
		public long Id;
		public string Path;
		public string Method;
		public long From;
		public int Status;
		public HashSet<string> Scopes;
		public JsonElement Body;
		public JsonElement Headers;
	}

	public sealed class InboundCall
	{
		public Envelope Context;
		public Dictionary<string, string> Headers;
		public string Reason;
		public RewardRequest Request;
	}

	public static class ServiceRequest
	{
		// the microservice uses UnityJsonContractResolver: fields, not properties. Its converters
		// for Beamable types are left out; none of the types here would use one.
		private sealed class FieldsOnly : DefaultContractResolver
		{
			protected override List<MemberInfo> GetSerializableMembers(Type objectType)
			{
				return objectType.GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>().ToList();
			}

			protected override Newtonsoft.Json.Serialization.JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
			{
				var property = base.CreateProperty(member, memberSerialization);
				property.Readable = true;
				property.Writable = true;
				return property;
			}
		}

		public static readonly JsonSerializerSettings Settings = new JsonSerializerSettings { ContractResolver = new FieldsOnly() };

		/// <summary>when set, every message the request sends is added here. Used to compare versions.</summary>
		[ThreadStatic] public static List<string> Sent;

		private static void Note(string message)
		{
			var sent = Sent;
			if (sent != null) sent.Add(message);
		}

		// EasyWebSocket.cs:588 and RequestContextExtensions.cs:33-64
		public static Envelope ReadEnvelope(byte[] utf8)
		{
			using (var document = JsonDocument.Parse(utf8))
			{
				var root = document.RootElement;
				var envelope = new Envelope { Id = root.GetProperty("id").GetInt32() };
				if (root.TryGetProperty("body", out var temp)) envelope.Body = temp.Clone();
				if (root.TryGetProperty("path", out temp)) envelope.Path = temp.GetString();
				if (root.TryGetProperty("method", out temp)) envelope.Method = temp.GetString();
				if (root.TryGetProperty("from", out temp)) temp.TryGetInt64(out envelope.From);
				if (root.TryGetProperty("status", out temp)) envelope.Status = temp.GetInt32();
				if (root.TryGetProperty("scopes", out temp) && temp.ValueKind == JsonValueKind.Array)
				{
					envelope.Scopes = new HashSet<string>(temp.EnumerateArray().Select(x => x.GetString()));
				}

				if (root.TryGetProperty("headers", out temp)) envelope.Headers = temp.Clone();
				return envelope;
			}
		}

		// ServiceMethodHelper.DeserializeStringParameter
		public static string StringParameter(string json)
		{
			if (string.IsNullOrWhiteSpace(json)) return json;
			object parsed = Json.Deserialize(json);
			if (parsed is string result) return result;
			if (parsed is ArrayDict dict) return Json.Serialize(dict, new StringBuilder());
			if (json.StartsWith("\"") && json.EndsWith("\"")) return json.Substring(1, json.Length - 2);
			return json;
		}

		/// <summary>the call of the client: envelope, headers, and the two arguments of the callable</summary>
		public static InboundCall Inbound(byte[] message)
		{
			var call = new InboundCall { Context = ReadEnvelope(message) };

			// MicroserviceRequestContext.Headers, read for the trace context and the telemetry attributes.
			var headers = JsonConvert.DeserializeObject<Dictionary<string, string>>(call.Context.Headers.GetRawText());
			call.Headers = new Dictionary<string, string>(headers, StringComparer.OrdinalIgnoreCase);
			call.Headers.TryGetValue("traceparent", out _);
			call.Headers.TryGetValue("x-ks-user-agent", out _);
			call.Headers.TryGetValue("x-ks-beam-sdk-version", out _);
			call.Headers.TryGetValue("x-ks-game-version", out _);

			// PayloadArrayParameterProvider: the payload is parsed again and cut into one text per argument.
			var arguments = new List<string>(2);
			call.Context.Body.TryGetProperty("payload", out var payload);
			using (var payloadDocument = JsonDocument.Parse(payload.ToString()))
			{
				foreach (var argument in payloadDocument.RootElement.EnumerateArray())
				{
					arguments.Add(argument.GetRawText());
				}
			}

			call.Reason = StringParameter(arguments[0]);
			call.Request = (RewardRequest)JsonConvert.DeserializeObject(arguments[1], typeof(RewardRequest), Settings);
			return call;
		}

		/// <summary>
		/// One call to the backend, as MicroserviceRequester makes it: the body, the envelope, the
		/// bytes to send; then the reply, read as a message and its body parsed into the result.
		/// </summary>
		/// <param name="body">a string from a generated client, an object from a hand-written API, or null</param>
		/// <param name="parser">the parser of a generated client; null for a hand-written API</param>
		public static T Call<T>(long id, string method, string path, object body, Func<string, T> parser, byte[] reply)
		{
			if (body == null) body = new { };
			object wrapper = body is string text
				? new RawJsonProvider { Json = text }
				: new RawJsonProvider { Json = JsonConvert.SerializeObject(body, Settings) };

			var message = new ArrayDict
			{
				["id"] = id,
				["method"] = method,
				["path"] = path,
				["from"] = (long?)ServiceData.PlayerId,
				["body"] = wrapper,
				["headers"] = new Dictionary<string, string>()
			};
			string json;
			using (var builder = StringBuilderPool.StaticPool.Spawn())
			{
				json = Json.Serialize(message, builder.Builder);
			}

			byte[] sent = Encoding.UTF8.GetBytes(json);
			Note(json);
			GC.KeepAlive(sent);

			var context = ReadEnvelope(reply);
			string replyBody = context.Body.ToString();
			return parser != null ? parser(replyBody) : JsonConvert.DeserializeObject<T>(replyBody, Settings);
		}

		public static InventoryView GetInventory(ServiceData data)
		{
			return Call<InventoryView>(-1, "get", "object/inventory/" + ServiceData.PlayerId, null,
				json => JsonSerializable.FromJson<InventoryView>(json), data.InventoryReply);
		}

		public static InventoryUpdateRequest BuildUpdate(RewardRequest request)
		{
			var update = new InventoryUpdateRequest
			{
				currencies = new Dictionary<string, long> { ["currency.gems"] = request.amount },
				newItems = new[]
				{
					new ItemCreateRequest
					{
						contentId = "items.chest.gold",
						properties = new[]
						{
							new ItemProperty { name = "reward", value = request.rewardId },
							new ItemProperty { name = "level", value = "1" }
						}
					},
					new ItemCreateRequest { contentId = "items.ticket.raid", properties = new ItemProperty[0] }
				}
			};
			update.transaction.HasValue = true;
			update.transaction.Value = "reward-1042";
			return update;
		}

		public static InventoryUpdateResponse PutInventory(ServiceData data, InventoryUpdateRequest update)
		{
			return Call<InventoryUpdateResponse>(-2, "put", "object/inventory/" + ServiceData.PlayerId, JsonSerializable.ToJson(update),
				json => JsonSerializable.FromJson<InventoryUpdateResponse>(json), data.UpdateReply);
		}

		// MicroserviceStatsApi.GetStats
		public static Dictionary<string, string> GetStats(ServiceData data)
		{
			var response = Call<StatsResponse>(-3, "get", "object/stats/client.public.player." + ServiceData.PlayerId + "/client",
				new StatsRequest { stats = "TOTAL_LOGINS,STAT_1,STAT_2" }, null, data.StatsReply);
			var result = new Dictionary<string, string>(response.stats.Count);
			foreach (var pair in response.stats)
			{
				result[pair.Key] = pair.Value is JContainer container ? container.ToString(Formatting.None) : $"{pair.Value}";
			}

			return result;
		}

		public static RewardResult BuildResult(InboundCall call, InventoryView inventory, InventoryUpdateResponse updated,
		                                       Dictionary<string, string> stats, InventoryUpdateRequest update)
		{
			int count = 0;
			foreach (var group in inventory.items) count += group.items.Length;
			long gems = 0;
			foreach (var currency in inventory.currencies)
			{
				if (currency.id == "currency.gems") gems = currency.amount;
			}

			stats.TryGetValue("TOTAL_LOGINS", out string logins);
			return new RewardResult
			{
				granted = updated.result == "ok",
				reason = call.Reason,
				transaction = updated.data["trxn"],
				gems = gems + call.Request.amount,
				itemCount = count + update.newItems.Length,
				logins = logins,
				newItems = update.newItems.Select(x => x.contentId).ToArray()
			};
		}

		// DefaultResponseSerializer.SerializeResponse, then the bytes to send.
		public static byte[] Respond(long id, object result)
		{
			string json = JsonConvert.SerializeObject(new GatewayResponse { id = id, status = 200, body = result }, Settings);
			Note(json);
			return Encoding.UTF8.GetBytes(json);
		}

		/// <summary>the whole request, on one thread without waiting</summary>
		public static byte[] Run(ServiceData data)
		{
			var call = Inbound(data.Inbound);
			var inventory = GetInventory(data);
			var update = BuildUpdate(call.Request);
			var updated = PutInventory(data, update);
			var stats = GetStats(data);
			return Respond(call.Context.Id, BuildResult(call, inventory, updated, stats, update));
		}

		/// <summary>
		/// The whole request with a wait after each call to the backend, so that what the request
		/// holds lives as long as it does in a service that waits for the network.
		/// </summary>
		public static async Task<byte[]> RunAsync(ServiceData data, int backendDelayMs)
		{
			var call = Inbound(data.Inbound);
			var inventory = GetInventory(data);
			await Task.Delay(backendDelayMs).ConfigureAwait(false);
			var update = BuildUpdate(call.Request);
			var updated = PutInventory(data, update);
			await Task.Delay(backendDelayMs).ConfigureAwait(false);
			var stats = GetStats(data);
			await Task.Delay(backendDelayMs).ConfigureAwait(false);
			return Respond(call.Context.Id, BuildResult(call, inventory, updated, stats, update));
		}

		/// <summary>only the steps of the request that SmallerJSON does</summary>
		public static object SmallerJsonSteps(ServiceData data)
		{
			string reason = StringParameter(data.StringArgument);
			string a = Envelope(-1, "get", "{}");
			var inventory = JsonSerializable.FromJson<InventoryView>(data.InventoryBody);
			string b = Envelope(-2, "put", JsonSerializable.ToJson(data.SampleUpdate));
			var updated = JsonSerializable.FromJson<InventoryUpdateResponse>(data.UpdateReplyBody);
			string c = Envelope(-3, "get", "{\"stats\":\"TOTAL_LOGINS,STAT_1,STAT_2\"}");
			return new object[] { reason, a, inventory, b, updated, c };
		}

		private static string Envelope(long id, string method, string body)
		{
			var message = new ArrayDict
			{
				["id"] = id,
				["method"] = method,
				["path"] = "object/inventory/" + ServiceData.PlayerId,
				["from"] = (long?)ServiceData.PlayerId,
				["body"] = new RawJsonProvider { Json = body },
				["headers"] = new Dictionary<string, string>()
			};
			using (var builder = StringBuilderPool.StaticPool.Spawn())
			{
				return Json.Serialize(message, builder.Builder);
			}
		}
	}
}
