using BenchmarkDotNet.Attributes;
using Beamable.Serialization.SmallerJSON;
using System;
using System.Collections.Generic;
using System.Text;

namespace Beamable.SmallerJSON.Benchmarks
{
	/// <summary>
	/// Parsing and writing through the public API. "Small" is one item (about 700 bytes), the
	/// size of a typical request body. "Large" is an inventory of 500 items (about 350 KB).
	/// </summary>
	public class JsonBenchmarks
	{
		private string _smallJson;
		private string _largeJson;
		private byte[] _smallBytes;
		private byte[] _largeBytes;
		private byte[] _scratch;
		private object _largeTree;
		private Item _smallObject;
		private Inventory _largeObject;
		private string _plainText;
		private string _escapedText;
		private readonly StringBuilder _builder = new StringBuilder(1024 * 1024);

		[GlobalSetup]
		public void Setup()
		{
			_largeObject = Payloads.BuildInventory(500);
			_smallObject = _largeObject.items[0];
			_smallJson = Payloads.ToJson(_smallObject);
			_largeJson = Payloads.ToJson(_largeObject);
			_smallBytes = Encoding.UTF8.GetBytes(_smallJson);
			_largeBytes = Encoding.UTF8.GetBytes(_largeJson);
			_scratch = new byte[_largeBytes.Length];
			_largeTree = Json.Deserialize(_largeJson);

			var plain = new StringBuilder();
			var escaped = new StringBuilder();
			for (var i = 0; i < 200; i++)
			{
				plain.Append("The quick brown fox jumps over the lazy dog. ");
				escaped.Append("The \"quick\" brown fox\njumps over the lązy dog.\t");
			}

			_plainText = plain.ToString();
			_escapedText = escaped.ToString();

			// fail early, and loudly, if the payloads do not survive a round trip.
			if (Payloads.ToJson(Json.Deserialize<Inventory>(_largeJson)) != _largeJson)
			{
				throw new InvalidOperationException("the benchmark payload does not round trip");
			}
		}

		[Benchmark]
		public object ParseString_Small() => Json.Deserialize(_smallJson);

		[Benchmark]
		public object ParseString_Large() => Json.Deserialize(_largeJson);

		// The byte parser unescapes strings inside the array it is given, so each call needs a
		// fresh copy of the input. The copy is part of the measurement.
		[Benchmark]
		public object ParseBytes_Small()
		{
			var copy = new byte[_smallBytes.Length];
			Buffer.BlockCopy(_smallBytes, 0, copy, 0, copy.Length);
			return Json.Deserialize(copy);
		}

		[Benchmark]
		public object ParseBytes_Large()
		{
			Buffer.BlockCopy(_largeBytes, 0, _scratch, 0, _scratch.Length);
			return Json.Deserialize(_scratch);
		}

		[Benchmark]
		public string WriteTree_Large() => Json.Serialize(_largeTree, _builder);

		[Benchmark]
		public string WriteObject_Small() => Json.Serialize(_smallObject, _builder);

		[Benchmark]
		public string WriteObject_Large() => Json.Serialize(_largeObject, _builder);

		[Benchmark]
		public Item ReadObject_Small() => Json.Deserialize<Item>(_smallJson);

		[Benchmark]
		public Inventory ReadObject_Large() => Json.Deserialize<Inventory>(_largeJson);

		[Benchmark]
		public string WriteString_Plain() => Json.Serialize(_plainText, _builder);

		[Benchmark]
		public string WriteString_Escaped() => Json.Serialize(_escapedText, _builder);
	}
}
