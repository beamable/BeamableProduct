using Beamable.Common.Content;
using Beamable.Serialization;
using NUnit.Framework;

namespace tests.JsonTests;

public class ArrayOfMapsTests
{
	/// <summary>A model as the generator writes one for an array of free-form objects.</summary>
	public class Tuna : JsonSerializable.ISerializable
	{
		public OptionalArrayOfMapOfObject records = new OptionalArrayOfMapOfObject();

		public void Serialize(JsonSerializable.IStreamSerializer s)
		{
			if (s.HasKey("records") || records.HasValue)
			{
				s.SerializeArray("records", ref records.Value);
				records.HasValue = true;
			}
		}
	}

	[Test]
	public void An_array_of_maps_reads_each_value_as_it_is_and_writes_it_back()
	{
		const string json = "{\"records\":[{\"e\":\"tick\",\"n\":56,\"ratio\":1.5,\"ok\":true,\"none\":null},{}]}";

		var tuna = JsonSerializable.FromJson<Tuna>(json);

		var first = tuna.records.Value[0];
		Assert.That(first["e"], Is.EqualTo("tick"));
		Assert.That(first["n"], Is.EqualTo(56L));
		Assert.That(first["ratio"], Is.EqualTo(1.5));
		Assert.That(first["ok"], Is.EqualTo(true));
		Assert.That(first["none"], Is.Null);
		Assert.That(tuna.records.Value[1], Is.Empty);
		Assert.That(JsonSerializable.ToJson(tuna), Is.EqualTo(json));
	}
}
