using BenchmarkDotNet.Attributes;
using Beamable.Serialization.SmallerJSON.TypeModel;

namespace Beamable.SmallerJSON.Benchmarks
{
	/// <summary>
	/// The cost of building the reflection information of a type, and of asking for it again.
	/// "Cold" is what the first use of a type costs. "Warm" is what every later use costs, and
	/// what the serializer used to pay "Cold" for on each object.
	/// </summary>
	public class TypeModelBenchmarks
	{
		private TypeModelCache _warm;
		private SerializedFieldModel _field;
		private Item _item;

		[GlobalSetup]
		public void Setup()
		{
			_warm = new TypeModelCache(UnityFieldConvention.Instance);
			_warm.Prewarm(typeof(Inventory));
			_field = _warm.Get(typeof(Item)).Fields[0];
			_item = new Item { id = 5 };
		}

		[Benchmark]
		public SerializedTypeModel BuildModel_Cold()
		{
			return new TypeModelCache(UnityFieldConvention.Instance).Get(typeof(Item));
		}

		[Benchmark]
		public int Prewarm_Cold()
		{
			var cache = new TypeModelCache(UnityFieldConvention.Instance);
			cache.Prewarm(typeof(Inventory));
			return cache.Count;
		}

		[Benchmark]
		public SerializedTypeModel GetModel_Warm() => _warm.Get(typeof(Item));

		[Benchmark]
		public object GetFieldValue() => _field.GetValue(_item);

		[Benchmark]
		public void SetFieldValue() => _field.SetValue(_item, 6L);
	}
}
