using BenchmarkDotNet.Attributes;
using Beamable.Serialization.SmallerJSON;
using System;
using System.Collections.Generic;
using System.Text;

namespace Beamable.SmallerJSON.Benchmarks
{
	/// <summary>
	/// Inputs that are mostly one kind of thing, so that a change to one scanning loop or one
	/// conversion shows up clearly: whitespace, numbers, long strings.
	/// </summary>
	public class ShapeBenchmarks
	{
		private string _prettyJson;
		private string _numbersJson;
		private object _numbersTree;
		private string _longStringsJson;
		private object _longStringsTree;
		private readonly StringBuilder _builder = new StringBuilder(1024 * 1024);

		[GlobalSetup]
		public void Setup()
		{
			var compact = Payloads.ToJson(Payloads.BuildInventory(500));
			_prettyJson = Json.FormatJson(compact);

			_numbersTree = BuildNumbers(20000);
			_numbersJson = Payloads.ToJson(_numbersTree);

			_longStringsTree = BuildLongStrings();
			_longStringsJson = Payloads.ToJson(_longStringsTree);
		}

		/// <summary>
		/// Half whole numbers of every size, half fractions.
		/// </summary>
		public static object BuildNumbers(int count)
		{
			var random = new Random(4242);
			var list = new List<object>(count);
			for (var i = 0; i < count; i++)
			{
				switch (i % 4)
				{
					case 0:
						list.Add((long)random.Next(0, 100));
						break;
					case 1:
						list.Add(random.NextInt64(-1_000_000_000_000, 1_000_000_000_000));
						break;
					case 2:
						list.Add(Math.Round(random.NextDouble() * 1000, 3));
						break;
					default:
						list.Add(random.NextDouble() * 1e9);
						break;
				}
			}

			return new ArrayDict { { "values", list } };
		}

		/// <summary>
		/// Text values of 1 KB to 16 KB with nothing to escape, like encoded binary data. None is
		/// large enough for the large object heap, whose collections would hide everything else.
		/// </summary>
		public static object BuildLongStrings()
		{
			var random = new Random(777);
			var list = new List<object>();
			foreach (var size in new[] { 1, 2, 4, 8, 16, 8, 4, 2, 1, 2, 4, 8, 16, 8, 4, 2 })
			{
				var bytes = new byte[size * 1024 * 3 / 4];
				random.NextBytes(bytes);
				list.Add(Convert.ToBase64String(bytes));
			}

			return new ArrayDict { { "blobs", list } };
		}

		/// <summary>
		/// The large payload of <see cref="JsonBenchmarks"/> with line breaks and indentation.
		/// </summary>
		[Benchmark]
		public object ParseString_Pretty() => Json.Deserialize(_prettyJson);

		[Benchmark]
		public object ParseString_Numbers() => Json.Deserialize(_numbersJson);

		[Benchmark]
		public string WriteTree_Numbers() => Json.Serialize(_numbersTree, _builder);

		[Benchmark]
		public object ParseString_LongStrings() => Json.Deserialize(_longStringsJson);

		[Benchmark]
		public string WriteTree_LongStrings() => Json.Serialize(_longStringsTree, _builder);
	}
}
