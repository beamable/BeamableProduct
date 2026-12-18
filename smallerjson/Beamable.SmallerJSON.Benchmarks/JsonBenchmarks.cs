using BenchmarkDotNet.Attributes;
using Beamable.Serialization.SmallerJSON;
using System;
using System.Collections.Generic;
using System.Text;

namespace Beamable.SmallerJSON.Benchmarks
{
	/// <summary>
	/// Parsing and writing through the public API. "Small" is one item (about 500 bytes), the
	/// size of a typical request body. "Large" is an inventory of 500 items (about 250 KB).
	/// </summary>
	public class JsonBenchmarks
	{
		private string _smallJson;
		private string _largeJson;
		private byte[] _smallBytes;
		private byte[] _largeBytes;
		private byte[] _scratch;
		private object _largeTree;

		// one object with 4096 keys, all different.
		private string _wideJson;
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

			var wide = new StringBuilder("{");
			for (int i = 0; i < 4096; i++)
			{
				wide.Append(i == 0 ? "" : ",").Append("\"key").Append(i).Append("\":").Append(i);
			}

			_wideJson = wide.Append('}').ToString();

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

		// WriteTree_Large writes a tree that was written before, so what the first write works
		// out about it is there already. A tree is mostly written once: these two parse a new
		// tree each time. Take ParseString_Large, or ParseString_WideObject, away for the write.
		[Benchmark]
		public string WriteTree_Fresh_Large() => Json.Serialize(Json.Deserialize(_largeJson), _builder);

		[Benchmark]
		public object ParseString_WideObject() => Json.Deserialize(_wideJson);

		[Benchmark]
		public string WriteTree_Fresh_WideObject() => Json.Serialize(Json.Deserialize(_wideJson), _builder);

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
