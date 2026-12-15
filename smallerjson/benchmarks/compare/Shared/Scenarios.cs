using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using System;
using System.Collections.Generic;
using System.Text;

// The scenarios of the three-way comparison (main, feature/smallerjson-package, the performance
// branch). This file is compiled as it is into the .NET harness and into the Unity project, and
// it only uses what all three versions of the library have.
namespace SmallerJsonCompare
{
	public enum Rarity { Common, Rare, Epic }

	[Serializable]
	public class Stat
	{
		public string name;
		public double value;
	}

	[Serializable]
	public class Item
	{
		public long id;
		public string contentId;
		public string displayName;
		public string description;
		public int amount;
		public float weight;
		public bool equipped;
		public Rarity rarity;
		public Stat primary;
		public List<Stat> stats;
		public Dictionary<string, string> properties;
		public string[] tags;
	}

	[Serializable]
	public class Inventory
	{
		public long playerId;
		public string scope;
		public List<Item> items;
	}

	// the same payload written the way the generated OpenAPI models are.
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

	public sealed class Scenario
	{
		public string Name;
		public string What;
		public Func<object> Run;

		/// <summary>null when the scenario works; otherwise why this version of the library cannot run it</summary>
		public string Unsupported;
	}

	public static class Scenarios
	{
		public static Inventory BuildInventory(int itemCount)
		{
			var random = new Random(12345);
			var inventory = new Inventory { playerId = 1234567890123, scope = "items.equipment", items = new List<Item>(itemCount) };
			for (var i = 0; i < itemCount; i++)
			{
				inventory.items.Add(new Item
				{
					id = 9000000000 + i,
					contentId = "items.equipment.sword_" + (i % 37),
					displayName = i % 10 == 0 ? "Sword of the \"Dawn\" — Zmęczony" : "Plain Iron Sword " + i,
					description = i % 7 == 0
						? "Line one.\nLine two has a tab\there, a backslash \\ and a quote \"."
						: "A dependable blade for the early game. Nothing in this text needs an escape, like most text.",
					amount = random.Next(1, 100),
					weight = (float)Math.Round(random.NextDouble() * 20, 2),
					equipped = i % 3 == 0,
					rarity = (Rarity)(i % 3),
					primary = new Stat { name = "damage", value = Math.Round(random.NextDouble() * 500, 3) },
					stats = new List<Stat>
					{
						new Stat { name = "speed", value = random.Next(1, 50) },
						new Stat { name = "crit", value = Math.Round(random.NextDouble(), 4) },
						new Stat { name = "durability", value = random.Next(100, 1000) }
					},
					properties = new Dictionary<string, string>
					{
						{ "origin", "forge" }, { "season", "s" + (i % 5) }, { "bound", i % 2 == 0 ? "true" : "false" }
					},
					tags = new[] { "weapon", "melee", "tier" + (i % 4) }
				});
			}

			return inventory;
		}

		static StreamInventory ToStream(Inventory source)
		{
			var result = new StreamInventory { playerId = source.playerId, scope = source.scope };
			foreach (var item in source.items)
			{
				result.items.Add(ToStream(item));
			}

			return result;
		}

		static StreamItem ToStream(Item item)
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

			return copy;
		}

		static string Write(object value)
		{
			return Json.Serialize(value, new StringBuilder());
		}

		static string LongStringsJson()
		{
			// values of 1 to 16 KB, like a base64 blob or a long text in a content object.
			const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
			var random = new Random(777);
			var sb = new StringBuilder("{");
			for (int i = 0; i < 16; i++)
			{
				if (i > 0) sb.Append(',');
				sb.Append("\"blob").Append(i).Append("\":\"");
				int length = 1024 * (i + 1);
				for (int c = 0; c < length; c++)
				{
					sb.Append(alphabet[random.Next(alphabet.Length)]);
				}

				sb.Append('"');
			}

			return sb.Append('}').ToString();
		}

		static string NumbersJson()
		{
			var random = new Random(4242);
			var sb = new StringBuilder("{\"ints\":[");
			for (int i = 0; i < 5000; i++)
			{
				if (i > 0) sb.Append(',');
				sb.Append(random.Next(-1000, 1000000));
			}

			sb.Append("],\"doubles\":[");
			for (int i = 0; i < 5000; i++)
			{
				if (i > 0) sb.Append(',');
				sb.Append(Math.Round(random.NextDouble() * 10000, 4).ToString("R", System.Globalization.CultureInfo.InvariantCulture));
			}

			return sb.Append("]}").ToString();
		}

		static string Pretty(string json)
		{
			// two spaces of indentation and a line for each member, as an editor saves a file.
			var sb = new StringBuilder();
			int depth = 0;
			bool inString = false;
			for (int i = 0; i < json.Length; i++)
			{
				char c = json[i];
				if (inString)
				{
					sb.Append(c);
					if (c == '\\') sb.Append(json[++i]);
					else if (c == '"') inString = false;
					continue;
				}

				switch (c)
				{
					case '"': inString = true; sb.Append(c); break;
					case '{':
					case '[':
						sb.Append(c).Append('\n').Append(' ', ++depth * 2); break;
					case '}':
					case ']':
						sb.Append('\n').Append(' ', --depth * 2).Append(c); break;
					case ',': sb.Append(c).Append('\n').Append(' ', depth * 2); break;
					case ':': sb.Append(": "); break;
					default: sb.Append(c); break;
				}
			}

			return sb.ToString();
		}

		public static List<Scenario> Build()
		{
			var largeObject = BuildInventory(500);
			var mediumObject = BuildInventory(20);
			var smallObject = largeObject.items[0];
			string smallJson = Write(smallObject);
			string mediumJson = Write(mediumObject);
			string largeJson = Write(largeObject);
			string prettyJson = Pretty(largeJson);
			string longStringsJson = LongStringsJson();
			string numbersJson = NumbersJson();
			byte[] largeBytes = Encoding.UTF8.GetBytes(largeJson);
			byte[] scratch = new byte[largeBytes.Length];
			object largeTree = Json.Deserialize(largeJson);
			object numbersTree = Json.Deserialize(numbersJson);
			object longStringsTree = Json.Deserialize(longStringsJson);
			var smallStream = ToStream(smallObject);
			var mediumStream = ToStream(mediumObject);
			var largeStream = ToStream(largeObject);
			var builder = new StringBuilder(1024 * 1024);

			// one object with many keys, all different: the first write of a tree checks its keys.
			var wide = new StringBuilder("{");
			for (int i = 0; i < 4096; i++)
			{
				wide.Append(i == 0 ? "" : ",").Append("\"key").Append(i).Append("\":").Append(i);
			}

			string wideJson = wide.Append('}').ToString();

			var list = new List<Scenario>();
			Action<string, string, Func<object>, Func<object, bool>> add = (name, what, run, check) =>
			{
				var scenario = new Scenario { Name = name, What = what, Run = run };
				try
				{
					object result = run();
					if (check != null && !check(result))
					{
						scenario.Unsupported = "gives a wrong result";
					}
				}
				catch (Exception e)
				{
					scenario.Unsupported = "throws " + e.GetType().Name;
				}

				list.Add(scenario);
			};

			string sizes = " (" + smallJson.Length + " B / " + mediumJson.Length / 1024 + " KB / " + largeJson.Length / 1024 + " KB)";

			// untyped: what the requester does with every response before anything else.
			add("Parse_Small", "Json.Deserialize(string), one item" + sizes, () => Json.Deserialize(smallJson), r => r is IDictionary<string, object>);
			add("Parse_Medium", "Json.Deserialize(string), 20 items", () => Json.Deserialize(mediumJson), r => r is IDictionary<string, object>);
			add("Parse_Large", "Json.Deserialize(string), 500 items", () => Json.Deserialize(largeJson), r => r is IDictionary<string, object>);
			add("Parse_Large_Pretty", "the same 500 items, indented", () => Json.Deserialize(prettyJson), r => Write(r) == largeJson);
			add("Parse_Large_Bytes", "Json.Deserialize(byte[]), 500 items", () =>
			{
				Buffer.BlockCopy(largeBytes, 0, scratch, 0, scratch.Length);
				return Json.Deserialize(scratch);
			}, r => r is IDictionary<string, object>);
			add("Parse_LongStrings", "16 strings of 1 to 16 KB", () => Json.Deserialize(longStringsJson), r => Write(r) == longStringsJson);
			add("Parse_Numbers", "5000 ints and 5000 doubles", () => Json.Deserialize(numbersJson), r => r is IDictionary<string, object>);
			add("WriteTree_Large", "Json.Serialize of the parsed tree, 500 items", () => Json.Serialize(largeTree, builder), r => (string)r == largeJson);
			add("WriteTree_Numbers", "Json.Serialize of the parsed numbers", () => Json.Serialize(numbersTree, builder), r => ((string)r).Length > 1000);
			add("WriteTree_LongStrings", "Json.Serialize of the long strings", () => Json.Serialize(longStringsTree, builder), r => (string)r == longStringsJson);

			// a tree is written once far more often than twice. The rows above write a tree that was
			// written before; these parse a new one each time, so they are the parse and the first
			// write together. Take the parse row of the same document away to get the write alone.
			add("WriteTree_Fresh_Large", "parse 500 items and Json.Serialize the new tree (less Parse_Large = first write)", () => Json.Serialize(Json.Deserialize(largeJson), builder), r => (string)r == largeJson);
			add("Parse_WideObject", "Json.Deserialize(string), one object with 4096 keys", () => Json.Deserialize(wideJson), r => r is IDictionary<string, object>);
			add("WriteTree_Fresh_WideObject", "parse the 4096 keys and Json.Serialize the new tree (less Parse_WideObject = first write)", () => Json.Serialize(Json.Deserialize(wideJson), builder), r => (string)r == wideJson);

			// typed through reflection: Json.Deserialize<T> and Json.Serialize of plain classes.
			add("ReadObject_Small", "Json.Deserialize<Item>", () => Json.Deserialize<Item>(smallJson), r => Write(r) == smallJson);
			add("ReadObject_Large", "Json.Deserialize<Inventory>, 500 items", () => Json.Deserialize<Inventory>(largeJson), r => Write(r) == largeJson);
			add("WriteObject_Small", "Json.Serialize(Item)", () => Json.Serialize(smallObject, builder), r => (string)r == smallJson);
			add("WriteObject_Large", "Json.Serialize(Inventory), 500 items", () => Json.Serialize(largeObject, builder), r => (string)r == largeJson);

			// typed through JsonSerializable: every generated OpenAPI model, so every SDK call.
			string smallStreamJson = JsonSerializable.ToJson(smallStream);
			string mediumStreamJson = JsonSerializable.ToJson(mediumStream);
			string largeStreamJson = JsonSerializable.ToJson(largeStream);
			add("FromJson_Small", "JsonSerializable.FromJson, one item", () => JsonSerializable.FromJson<StreamItem>(smallStreamJson), r => JsonSerializable.ToJson((StreamItem)r) == smallStreamJson);
			add("FromJson_Medium", "JsonSerializable.FromJson, 20 items", () => JsonSerializable.FromJson<StreamInventory>(mediumStreamJson), r => JsonSerializable.ToJson((StreamInventory)r) == mediumStreamJson);
			add("FromJson_Large", "JsonSerializable.FromJson, 500 items", () => JsonSerializable.FromJson<StreamInventory>(largeStreamJson), r => JsonSerializable.ToJson((StreamInventory)r) == largeStreamJson);
			add("ToJson_Small", "JsonSerializable.ToJson, one item", () => JsonSerializable.ToJson(smallStream), r => (string)r == smallStreamJson);
			add("ToJson_Medium", "JsonSerializable.ToJson, 20 items", () => JsonSerializable.ToJson(mediumStream), r => (string)r == mediumStreamJson);
			add("ToJson_Large", "JsonSerializable.ToJson, 500 items", () => JsonSerializable.ToJson(largeStream), r => (string)r == largeStreamJson);
			ContentScenarios.AddTo(add);
			return list;
		}
	}
}
