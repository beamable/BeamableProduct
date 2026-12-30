using Beamable.Serialization;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

// The data of the replayed microservice request.
//
// The inventory models follow the generated OpenAPI models (Runtime/OpenApi/Models.gs.cs in
// Beamable.Common): the same fields, the same Serialize methods, optional fields behind HasKey.
// They are copies so that this harness compiles against every version of the library without the
// rest of Beamable.Common. The other classes are plain classes, read and written by Newtonsoft as
// the microservice does for the arguments of a callable, hand-written APIs and the response.
namespace SmallerJsonCompare.Microservice
{
	public sealed class OptString
	{
		public bool HasValue;
		public string Value;
	}

	public sealed class OptLong
	{
		public bool HasValue;
		public long Value;
	}

	public sealed class OptBool
	{
		public bool HasValue;
		public bool Value;
	}

	public sealed class ItemProperty : JsonSerializable.ISerializable
	{
		public string name;
		public string value;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("name", ref name);
			s.Serialize("value", ref value);
		}
	}

	public sealed class Item : JsonSerializable.ISerializable
	{
		public OptLong createdAt = new OptLong();
		public long id;
		public ItemProperty[] properties;
		public OptString proxyId = new OptString();
		public OptLong updatedAt = new OptLong();

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			if (s.HasKey("createdAt") || (createdAt != null && createdAt.HasValue))
			{
				s.Serialize("createdAt", ref createdAt.Value);
				createdAt.HasValue = true;
			}

			s.Serialize("id", ref id);
			s.SerializeArray("properties", ref properties);
			if (s.HasKey("proxyId") || (proxyId != null && proxyId.HasValue))
			{
				s.Serialize("proxyId", ref proxyId.Value);
				proxyId.HasValue = true;
			}

			if (s.HasKey("updatedAt") || (updatedAt != null && updatedAt.HasValue))
			{
				s.Serialize("updatedAt", ref updatedAt.Value);
				updatedAt.HasValue = true;
			}
		}
	}

	public sealed class ItemGroup : JsonSerializable.ISerializable
	{
		public string id;
		public Item[] items;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("id", ref id);
			s.SerializeArray("items", ref items);
		}
	}

	public sealed class CurrencyView : JsonSerializable.ISerializable
	{
		public long amount;
		public string id;
		public ItemProperty[] properties;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("amount", ref amount);
			s.Serialize("id", ref id);
			s.SerializeArray("properties", ref properties);
		}
	}

	public sealed class InventoryView : JsonSerializable.ISerializable
	{
		public CurrencyView[] currencies;
		public ItemGroup[] items;
		public OptString scope = new OptString();

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.SerializeArray("currencies", ref currencies);
			s.SerializeArray("items", ref items);
			if (s.HasKey("scope") || (scope != null && scope.HasValue))
			{
				s.Serialize("scope", ref scope.Value);
				scope.HasValue = true;
			}
		}
	}

	public sealed class ItemCreateRequest : JsonSerializable.ISerializable
	{
		public string contentId;
		public ItemProperty[] properties;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("contentId", ref contentId);
			s.SerializeArray("properties", ref properties);
		}
	}

	public sealed class InventoryUpdateRequest : JsonSerializable.ISerializable
	{
		public OptBool applyVipBonus = new OptBool();
		public Dictionary<string, long> currencies;
		public ItemCreateRequest[] newItems;
		public OptString transaction = new OptString();

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			if (s.HasKey("applyVipBonus") || (applyVipBonus != null && applyVipBonus.HasValue))
			{
				s.Serialize("applyVipBonus", ref applyVipBonus.Value);
				applyVipBonus.HasValue = true;
			}

			if (s.HasKey("currencies") || currencies != null)
			{
				s.SerializeDictionary("currencies", ref currencies);
			}

			if (s.HasKey("newItems") || newItems != null)
			{
				s.SerializeArray("newItems", ref newItems);
			}

			if (s.HasKey("transaction") || (transaction != null && transaction.HasValue))
			{
				s.Serialize("transaction", ref transaction.Value);
				transaction.HasValue = true;
			}
		}
	}

	public sealed class InventoryUpdateResponse : JsonSerializable.ISerializable
	{
		public Dictionary<string, string> data;
		public string result;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.SerializeDictionary("data", ref data);
			s.Serialize("result", ref result);
		}
	}

	// the second argument of the callable.
	[Serializable]
	public sealed class RewardSource
	{
		public string kind;
		public long at;
	}

	[Serializable]
	public sealed class RewardRequest
	{
		public string rewardId;
		public int amount;
		public string[] tags;
		public RewardSource source;
	}

	[Serializable]
	public sealed class StatsRequest
	{
		public string stats;
	}

	[Serializable]
	public sealed class StatsResponse
	{
		public long id;
		public Dictionary<string, object> stats;
	}

	// what the callable returns.
	[Serializable]
	public sealed class RewardResult
	{
		public bool granted;
		public string reason;
		public string transaction;
		public long gems;
		public int itemCount;
		public string logins;
		public string[] newItems;
	}

	// the shape of GatewayResponse in the microservice.
	public struct GatewayResponse
	{
		public long id;
		public int status;
		public object body;
	}

	/// <summary>
	/// Everything one request reads, built once: the messages as the bytes the socket delivers, and
	/// a few values the scenarios for single steps start from.
	/// </summary>
	public sealed class ServiceData
	{
		public const long PlayerId = 1790312345678901;
		public const string Service = "micro_rewards";

		public string Size;
		public int ItemCount;
		public long Gems;

		/// <summary>the call of the client, as the gateway sends it</summary>
		public byte[] Inbound;

		/// <summary>the replies of the backend to the three calls</summary>
		public byte[] InventoryReply, UpdateReply, StatsReply;

		public string InventoryBody, UpdateReplyBody, StringArgument;
		public InventoryUpdateRequest SampleUpdate;
		public RewardResult SampleResult;

		public static ServiceData Typical() => Build("Typical", 8, 5);
		public static ServiceData Heavy() => Build("Heavy", 50, 10);

		public static ServiceData BySize(string size)
		{
			return string.Equals(size, "Heavy", StringComparison.OrdinalIgnoreCase) ? Heavy() : Typical();
		}

		private static string N(long value) => value.ToString(CultureInfo.InvariantCulture);

		private static ServiceData Build(string size, int groups, int itemsPerGroup)
		{
			var data = new ServiceData { Size = size, ItemCount = groups * itemsPerGroup };

			var inventory = BuildInventory(groups, itemsPerGroup);
			data.Gems = inventory.currencies[0].amount;
			data.InventoryBody = JsonSerializable.ToJson(inventory);
			data.InventoryReply = Reply(-1, data.InventoryBody);

			data.UpdateReplyBody = "{\"data\":{\"gamerTag\":\"" + N(PlayerId) + "\",\"trxn\":\"reward-1042\"},\"result\":\"ok\"}";
			data.UpdateReply = Reply(-2, data.UpdateReplyBody);

			var stats = new StringBuilder("{\"id\":" + N(PlayerId) + ",\"stats\":{");
			for (int i = 0; i < 30; i++)
			{
				if (i > 0) stats.Append(',');
				stats.Append("\"STAT_").Append(N(i)).Append("\":");
				if (i % 10 == 9) stats.Append("[\"a\",\"b\",").Append(N(i)).Append(']');
				else if (i % 3 == 0) stats.Append(N(i * 37));
				else stats.Append("\"value ").Append(N(i)).Append('"');
			}

			stats.Append(",\"TOTAL_LOGINS\":\"42\"}}");
			data.StatsReply = Reply(-3, stats.ToString());

			// a Unity client sends the arguments as one string that holds a JSON array.
			data.StringArgument = "\"daily login \\\"gold\\\" chest\"";
			string arguments = "[" + data.StringArgument +
			                   ",{\"rewardId\":\"rewards.daily.day_7\",\"amount\":250,\"tags\":[\"daily\",\"streak\"]," +
			                   "\"source\":{\"kind\":\"login\",\"at\":1733836800123}}]";
			string inbound =
				"{\"id\":1042,\"method\":\"post\",\"path\":\"" + Service + "/GrantReward\",\"from\":" + N(PlayerId) +
				",\"scopes\":[\"*\"],\"headers\":{" +
				"\"traceparent\":\"00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01\"," +
				"\"X-KS-USER-AGENT\":\"Unity-6000.0.71f1\",\"X-KS-USER-AGENT-VERSION\":\"6000.0.71f1\"," +
				"\"X-KS-BEAM-SDK-VERSION\":\"5.1.0\",\"X-KS-GAME-VERSION\":\"1.4.2\"," +
				"\"Origin\":\"https://game.example\",\"Content-Type\":\"application/json\"}," +
				"\"body\":{\"payload\":" + Newtonsoft.Json.JsonConvert.ToString(arguments) + "}}";
			data.Inbound = Encoding.UTF8.GetBytes(inbound);

			data.SampleUpdate = ServiceRequest.BuildUpdate(new RewardRequest { rewardId = "rewards.daily.day_7", amount = 250 });
			data.SampleResult = new RewardResult
			{
				granted = true,
				reason = "daily login \"gold\" chest",
				transaction = "reward-1042",
				gems = data.Gems + 250,
				itemCount = data.ItemCount + 2,
				logins = "42",
				newItems = new[] { "items.chest.gold", "items.ticket.raid" }
			};
			return data;
		}

		private static byte[] Reply(int id, string body)
		{
			return Encoding.UTF8.GetBytes("{\"id\":" + N(id) + ",\"status\":200,\"body\":" + body + "}");
		}

		private static InventoryView BuildInventory(int groups, int itemsPerGroup)
		{
			string[] names = { "gems", "coins", "energy", "tickets", "dust", "shards", "keys", "tokens", "medals", "essence" };
			var view = new InventoryView { currencies = new CurrencyView[names.Length], items = new ItemGroup[groups] };
			for (int i = 0; i < names.Length; i++)
			{
				view.currencies[i] = new CurrencyView
				{
					id = "currency." + names[i],
					amount = 1000 + i * 7919L,
					properties = i % 4 == 0 ? new[] { new ItemProperty { name = "source", value = "store" } } : new ItemProperty[0]
				};
			}

			long nextId = 1000001;
			for (int g = 0; g < groups; g++)
			{
				var group = new ItemGroup { id = "items.equipment.type_" + N(g), items = new Item[itemsPerGroup] };
				for (int i = 0; i < itemsPerGroup; i++)
				{
					var item = new Item { id = nextId++ };
					item.createdAt.HasValue = true;
					item.createdAt.Value = 1733836800123 + nextId * 1000;
					if (i % 2 == 0)
					{
						item.updatedAt.HasValue = true;
						item.updatedAt.Value = 1733923200456 + nextId * 1000;
					}

					item.properties = new[]
					{
						new ItemProperty { name = "level", value = N(1 + (g * 7 + i) % 60) },
						new ItemProperty { name = "rarity", value = (g + i) % 5 == 0 ? "epic" : "common" },
						new ItemProperty { name = "durability", value = N(100 - (g + i * 3) % 100) },
						new ItemProperty { name = "skin", value = "skins.default_" + N(i) }
					};
					group.items[i] = item;
				}

				view.items[g] = group;
			}

			return view;
		}
	}
}
