using Beamable.Common.Semantics;
using System;
using System.Collections.Generic;
using UnityEngine;

// The fixtures keep fields that nothing reads, and fields that are only set through reflection.
#pragma warning disable CS0169, CS0414, CS0649, CS0067

namespace Beamable.Common.Semantics
{
	/// <summary>
	/// SmallerJSON finds semantic types by the full name of this interface, because it cannot
	/// reference Beamable.Common. Declaring the same name here lets the tests reach that code.
	/// </summary>
	public interface IBeamSemanticType<T> { }
}

namespace Beamable.SmallerJSON.Tests.Golden
{
	public enum Flavor
	{
		Vanilla,
		Chocolate,
		Mint = 10
	}

	public class Scalars
	{
		public string text;
		public int number;
		public long big;
		public float single;
		public double precise;
		public decimal money;
		public bool flag;
		public Flavor flavor;
		public char letter;
	}

	/// <summary>
	/// One field for each rule that decides whether a field is serialized.
	/// </summary>
	public class FieldRules
	{
		public string publicField = "public";
		private string privatePlain = "privatePlain";
		[SerializeField] private string privateMarked = "privateMarked";
		[NonSerialized] public string publicNonSerialized = "publicNonSerialized";
		[NonSerialized] private string privateNonSerialized = "privateNonSerialized";
		[SerializeField, NonSerialized] private string markedAndNonSerialized = "markedAndNonSerialized";
		protected string protectedField = "protected";
		internal string internalField = "internal";
		public readonly string readonlyField = "readonly";
		public static string staticField = "static";
		public const string constField = "const";
		public string AutoProperty { get; set; } = "auto";
		[field: SerializeField] public string MarkedAutoProperty { get; set; } = "markedAuto";
		public string ComputedProperty => "computed";
		public event Action SomeEvent;
		public Action callback;
	}

	public class BaseRules
	{
		public string basePublic = "basePublic";
		protected string baseProtected = "baseProtected";
		internal string baseInternal = "baseInternal";
		private string basePrivate = "basePrivate";
		[SerializeField] private string basePrivateMarked = "basePrivateMarked";
		[field: SerializeField] public string BaseMarkedAuto { get; set; } = "baseMarkedAuto";
	}

	public class DerivedRules : BaseRules
	{
		public string derivedPublic = "derivedPublic";
		private string derivedPrivate = "derivedPrivate";
	}

	public class HidingRules : BaseRules
	{
		public new string basePublic = "hiding";
	}

	public class Inner
	{
		public int id;
		public string label;
	}

	public struct PointStruct
	{
		public int x;
		public int y;
		private int hidden;
	}

	public class Outer
	{
		public string name;
		public Inner inner;
		public List<Inner> inners;
		public Inner[] innerArray;
		public Dictionary<string, Inner> innerMap;
		public Dictionary<string, int> counts;
		public int? maybe;
		public List<List<int>> grid;
		public object anything;
		public PointStruct point;
		public Flavor[] flavors;
	}

	public class LinkedNode
	{
		public int value;
		public LinkedNode next;
	}

	public abstract class AbstractThing
	{
		public int a;
	}

	public class NoDefaultConstructor
	{
		public int a;

		public NoDefaultConstructor(int a)
		{
			this.a = a;
		}
	}

	public class HoldsAbstract
	{
		public AbstractThing thing;
	}

	public class HoldsInterfaceList
	{
		public IList<int> list;
	}

	public class HoldsInterfaceDictionary
	{
		public IDictionary<string, int> map;
	}

	public class HoldsNoDefaultConstructor
	{
		public NoDefaultConstructor item;
	}

	public class HoldsHashSet
	{
		public HashSet<int> set;
	}

	public class HoldsIntKeyDictionary
	{
		public Dictionary<int, string> map;
	}

	public class HoldsUnityTypes
	{
		public Vector2 v2;
		public Vector3 v3;
		public Color color;
	}

	public class HoldsRawJson
	{
		public string before = "b";
		public RawJsonHolder raw;
		public string after = "a";
	}

	public class RawJsonHolder : Beamable.Serialization.SmallerJSON.IRawJsonProvider
	{
		public string json;
		public string ToJson() => json;
	}

	/// <summary>
	/// Writes to a shared log, so that a test can read the order of callbacks across a graph.
	/// </summary>
	public class CallbackRecorder : ISerializationCallbackReceiver
	{
		public static readonly List<string> Log = new List<string>();

		public string name;
		public int value;
		public string computed;
		public CallbackRecorder child;
		public List<CallbackRecorder> children;

		public void OnBeforeSerialize()
		{
			computed = "computed-" + value;
			Log.Add("before:" + name);
		}

		public void OnAfterDeserialize()
		{
			Log.Add($"after:{name}:value={value}:computed={computed}:child={(child == null ? "null" : child.name)}");
		}
	}

	public class CallbackList : List<int>, ISerializationCallbackReceiver
	{
		public void OnBeforeSerialize()
		{
			CallbackRecorder.Log.Add("before:list:" + Count);
		}

		public void OnAfterDeserialize()
		{
			CallbackRecorder.Log.Add("after:list:" + Count);
		}
	}

	public struct LongOrStringId : IBeamSemanticType<long>
	{
		public long number;
		public string text;

		public LongOrStringId(long number)
		{
			this.number = number;
			text = "from-long";
		}

		public LongOrStringId(string text)
		{
			number = -1;
			this.text = text;
		}
	}

	public struct LongOnlyId : IBeamSemanticType<long>
	{
		public long number;

		public LongOnlyId(long number)
		{
			this.number = number;
		}
	}

	public struct StringName : IBeamSemanticType<string>
	{
		public string text;

		public StringName(string text)
		{
			this.text = text;
		}
	}

	public class HoldsSemantics
	{
		public LongOrStringId id;
		public LongOnlyId count;
		public StringName name;
		public List<LongOnlyId> counts;
	}
}
