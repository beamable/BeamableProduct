using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SmallerJsonCompare
{
	// These models use the JSON fields from ClientManifestResponse and SaveContentRequest.
	// They keep this harness independent of the rest of Beamable.Common.
	public static class ContentScenarios
	{
		public const int SmallManifestSize = 12;
		public const int LargeManifestSize = 4096;
		public const int ContentEntryCount = 250;

		public sealed class Manifest : JsonSerializable.ISerializable
		{
			public string clientVersion;
			public long createdAt;
			public ManifestItem[] items;

			public void Serialize(JsonSerializable.IStreamSerializer stream)
			{
				stream.Serialize("clientVersion", ref clientVersion);
				stream.Serialize("createdAt", ref createdAt);
				stream.SerializeArray("items", ref items);
			}
		}

		public sealed class ManifestItem : JsonSerializable.ISerializable
		{
			public string contentId;
			public string[] tags;
			public string type;
			public string uri;
			public string version;

			public void Serialize(JsonSerializable.IStreamSerializer stream)
			{
				stream.Serialize("contentId", ref contentId);
				stream.SerializeArray("tags", ref tags);
				stream.Serialize("type", ref type);
				stream.Serialize("uri", ref uri);
				stream.Serialize("version", ref version);
			}
		}

		public sealed class SaveContent : JsonSerializable.ISerializable
		{
			public ContentEntry[] content;

			public void Serialize(JsonSerializable.IStreamSerializer stream)
			{
				stream.SerializeArray("content", ref content);
			}
		}

		public sealed class ContentEntry : JsonSerializable.ISerializable
		{
			public string checksum;
			public string id;
			public Dictionary<string, ContentProperty> properties;
			public string[] tags;

			public void Serialize(JsonSerializable.IStreamSerializer stream)
			{
				stream.Serialize("checksum", ref checksum);
				stream.Serialize("id", ref id);
				stream.SerializeDictionary("properties", ref properties);
				stream.SerializeArray("tags", ref tags);
			}
		}

		public sealed class ContentProperty : JsonSerializable.ISerializable
		{
			public JsonString data;

			public void Serialize(JsonSerializable.IStreamSerializer stream)
			{
				stream.SerializeNestedJson("data", ref data);
			}
		}

		public static void AddTo(Action<string, string, Func<object>, Func<object, bool>> add)
		{
			AddManifest(add, "Small", SmallManifestSize);
			AddManifest(add, "Large", LargeManifestSize);
			string entries = BuildContent();
			add("ContentEntries250_Parse", "Parse the SaveContentRequest JSON into a tree",
				() => Json.Deserialize(entries), result => Json.Serialize(result, new StringBuilder()) == entries);
			add("ContentEntries250_Read", "Read the 250 content definitions with their property data",
				() => JsonSerializable.FromJson<SaveContent>(entries), ValidateContent);
		}

		private static void AddManifest(Action<string, string, Func<object>, Func<object, bool>> add, string label, int count)
		{
			string manifest = BuildManifest(count);
			add("ContentManifest" + label + "_Parse", "Parse the client manifest JSON into a tree",
				() => Json.Deserialize(manifest), result => Json.Serialize(result, new StringBuilder()) == manifest);
			add("ContentManifest" + label + "_Read", "Read the client manifest into stream models",
				() => JsonSerializable.FromJson<Manifest>(manifest), result => ValidateManifest(result, count));
		}

		private static string ContentId(int index) => "items.equipment.sword_" + index.ToString(CultureInfo.InvariantCulture);
		private static string Checksum(int index) => index.ToString("x32", CultureInfo.InvariantCulture);

		private static string BuildManifest(int count)
		{
			var json = new StringBuilder("{\"clientVersion\":\"1.2.3\",\"createdAt\":1733836800000,\"items\":[");
			for (int i = 0; i < count; i++)
			{
				if (i > 0) json.Append(',');
				string id = ContentId(i);
				string version = Checksum(i);
				json.Append("{\"contentId\":\"").Append(id)
				    .Append("\",\"tags\":[\"equipment\",\"starter\"],\"type\":\"content\",\"uri\":\"https://content.example/")
				    .Append(id).Append('/').Append(version).Append(".json\",\"version\":\"").Append(version).Append("\"}");
			}
			return json.Append("]}").ToString();
		}

		private static string BuildContent()
		{
			var json = new StringBuilder("{\"content\":[");
			for (int i = 0; i < ContentEntryCount; i++)
			{
				if (i > 0) json.Append(',');
				json.Append("{\"checksum\":\"").Append(Checksum(i)).Append("\",\"id\":\"").Append(ContentId(i))
				    .Append("\",\"properties\":{\"displayName\":{\"data\":\"Iron Sword ")
				    .Append(i.ToString(CultureInfo.InvariantCulture))
				    .Append("\"},\"stats\":{\"data\":{\"damage\":")
				    .Append((i + 1).ToString(CultureInfo.InvariantCulture))
				    .Append(",\"weight\":1.5,\"attributes\":[\"iron\",\"melee\"]}}},\"tags\":[\"equipment\",\"starter\"]}");
			}
			return json.Append("]}").ToString();
		}

		private static bool ValidateManifest(object result, int count)
		{
			if (!(result is Manifest manifest) || manifest.items == null || manifest.items.Length != count ||
			    manifest.clientVersion != "1.2.3" || manifest.createdAt != 1733836800000L)
			{
				return false;
			}

			for (int i = 0; i < count; i++)
			{
				ManifestItem item = manifest.items[i];
				string id = ContentId(i);
				string version = Checksum(i);
				if (item.contentId != id || item.version != version || item.type != "content" ||
				    item.uri != "https://content.example/" + id + "/" + version + ".json" ||
				    !HasExpectedTags(item.tags))
				{
					return false;
				}
			}
			return true;
		}

		private static bool ValidateContent(object result)
		{
			if (!(result is SaveContent request) || request.content == null || request.content.Length != ContentEntryCount)
			{
				return false;
			}

			for (int i = 0; i < request.content.Length; i++)
			{
				ContentEntry entry = request.content[i];
				if (entry.id != ContentId(i) || entry.checksum != Checksum(i) || !HasExpectedTags(entry.tags) ||
				    (string)entry.properties["displayName"].data.ValueObject != "Iron Sword " + i.ToString(CultureInfo.InvariantCulture) ||
				    !(entry.properties["stats"].data.ValueObject is IDictionary stats) ||
				    (long)stats["damage"] != i + 1 || (double)stats["weight"] != 1.5 ||
				    !(stats["attributes"] is IList attributes) || attributes.Count != 2 ||
				    (string)attributes[0] != "iron" || (string)attributes[1] != "melee")
				{
					return false;
				}
			}
			return true;
		}

		private static bool HasExpectedTags(string[] tags) =>
			tags != null && tags.Length == 2 && tags[0] == "equipment" && tags[1] == "starter";
	}
}
