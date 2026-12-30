using BenchmarkDotNet.Attributes;
using Beamable.Serialization;
using System;

namespace Beamable.SmallerJSON.Benchmarks
{
	/// <summary>
	/// <c>JsonSerializable.ToJson</c> and <c>FromJson</c>: the path of every generated OpenAPI
	/// request and response. The payload is the one of <see cref="JsonBenchmarks"/>.
	/// </summary>
	public class StreamBenchmarks
	{
		private StreamItem _smallObject;
		private StreamInventory _largeObject;
		private string _smallJson;
		private string _largeJson;

		[GlobalSetup]
		public void Setup()
		{
			_largeObject = StreamPayloads.From(Payloads.BuildInventory(500));
			_smallObject = _largeObject.items[0];
			_smallJson = JsonSerializable.ToJson(_smallObject);
			_largeJson = JsonSerializable.ToJson(_largeObject);

			if (JsonSerializable.ToJson(JsonSerializable.FromJson<StreamInventory>(_largeJson)) != _largeJson)
			{
				throw new InvalidOperationException("the stream payload does not round trip");
			}
		}

		[Benchmark]
		public string ToJson_Small() => JsonSerializable.ToJson(_smallObject);

		[Benchmark]
		public string ToJson_Large() => JsonSerializable.ToJson(_largeObject);

		[Benchmark]
		public StreamItem FromJson_Small() => JsonSerializable.FromJson<StreamItem>(_smallJson);

		[Benchmark]
		public StreamInventory FromJson_Large() => JsonSerializable.FromJson<StreamInventory>(_largeJson);
	}
}
