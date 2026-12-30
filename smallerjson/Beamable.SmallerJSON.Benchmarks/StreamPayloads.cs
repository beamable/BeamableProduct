using Beamable.Serialization;
using System.Collections.Generic;

namespace Beamable.SmallerJSON.Benchmarks
{
	/// <summary>
	/// The payload of <see cref="Payloads"/> written the way the generated OpenAPI models are:
	/// each type lists its fields in <c>Serialize</c>, and the same method reads and writes.
	/// </summary>
	public class StreamStat : JsonSerializable.ISerializable
	{
		public string name;
		public double value;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("name", ref name);
			s.Serialize("value", ref value);
		}
	}

	public class StreamItem : JsonSerializable.ISerializable
	{
		public long id;
		public string contentId;
		public string displayName;
		public string description;
		public int amount;
		public float weight;
		public bool equipped;
		public int rarity;
		public StreamStat primary = new StreamStat();
		public List<StreamStat> stats = new List<StreamStat>();
		public Dictionary<string, string> properties = new Dictionary<string, string>();
		public string[] tags;

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("id", ref id);
			s.Serialize("contentId", ref contentId);
			s.Serialize("displayName", ref displayName);
			s.Serialize("description", ref description);
			s.Serialize("amount", ref amount);
			s.Serialize("weight", ref weight);
			s.Serialize("equipped", ref equipped);
			s.Serialize("rarity", ref rarity);
			s.Serialize("primary", ref primary);
			s.SerializeList("stats", ref stats);
			s.SerializeDictionary("properties", ref properties);
			s.SerializeArray("tags", ref tags);
		}
	}

	public class StreamInventory : JsonSerializable.ISerializable
	{
		public long playerId;
		public string scope;
		public List<StreamItem> items = new List<StreamItem>();

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			s.Serialize("playerId", ref playerId);
			s.Serialize("scope", ref scope);
			s.SerializeList("items", ref items);
		}
	}

	public static class StreamPayloads
	{
		public static StreamInventory From(Inventory source)
		{
			var result = new StreamInventory { playerId = source.playerId, scope = source.scope };
			foreach (var item in source.items)
			{
				var copy = new StreamItem
				{
					id = item.id,
					contentId = item.contentId,
					displayName = item.displayName,
					description = item.description,
					amount = item.amount,
					weight = item.weight,
					equipped = item.equipped,
					rarity = (int)item.rarity,
					primary = new StreamStat { name = item.primary.name, value = item.primary.value },
					properties = new Dictionary<string, string>(item.properties),
					tags = (string[])item.tags.Clone()
				};
				foreach (var stat in item.stats)
				{
					copy.stats.Add(new StreamStat { name = stat.name, value = stat.value });
				}

				result.items.Add(copy);
			}

			return result;
		}
	}
}
