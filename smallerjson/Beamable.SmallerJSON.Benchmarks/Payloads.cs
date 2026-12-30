using System;
using System.Collections.Generic;
using System.Text;

namespace Beamable.SmallerJSON.Benchmarks
{
	public enum Rarity
	{
		Common,
		Rare,
		Epic
	}

	[Serializable]
	public class Stat
	{
		public string name;
		public double value;
	}

	/// <summary>
	/// Shaped like the objects the SDK sends and receives: a handful of scalars, a nested
	/// object, a list, and a dictionary.
	/// </summary>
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

	public static class Payloads
	{
		/// <summary>
		/// The same items every time, so that runs can be compared.
		/// </summary>
		public static Inventory BuildInventory(int itemCount)
		{
			var random = new Random(12345);
			var inventory = new Inventory { playerId = 1234567890123, scope = "items.equipment", items = new List<Item>(itemCount) };
			for (var i = 0; i < itemCount; i++)
			{
				var item = new Item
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
				};
				inventory.items.Add(item);
			}

			return inventory;
		}

		public static string ToJson(object value) => Beamable.Serialization.SmallerJSON.Json.Serialize(value, new StringBuilder());
	}
}
