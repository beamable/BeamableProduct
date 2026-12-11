using BenchmarkDotNet.Attributes;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Beamable.SmallerJSON.Benchmarks
{
	/// <summary>
	/// System.Text.Json on the payload of <see cref="JsonBenchmarks"/>. It is here as a point of
	/// reference for how far the numbers could go, not as something to be equal to: it does not
	/// follow Unity's field rules and its output is not the same text.
	/// </summary>
	public class ReferenceBenchmarks
	{
		private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };

		private Inventory _largeObject;
		private string _largeJson;

		[GlobalSetup]
		public void Setup()
		{
			_largeObject = Payloads.BuildInventory(500);
			_largeJson = Payloads.ToJson(_largeObject);
		}

		[Benchmark]
		public JsonNode Stj_ParseNode_Large() => JsonNode.Parse(_largeJson);

		[Benchmark]
		public Inventory Stj_ReadObject_Large() => JsonSerializer.Deserialize<Inventory>(_largeJson, Options);

		[Benchmark]
		public string Stj_WriteObject_Large() => JsonSerializer.Serialize(_largeObject, Options);
	}
}
