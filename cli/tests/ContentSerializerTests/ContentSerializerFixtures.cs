#nullable disable
using Beamable.Common.Content;
using Beamable.Common.Inventory;
using Beamable.Content;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

// The fixtures keep fields that nothing reads.
#pragma warning disable CS0169, CS0414, CS0649

namespace tests.ContentSerializerTests;

public enum GoldenKind
{
	First,
	Second,
	Third
}

[Flags]
public enum GoldenFlags
{
	None = 0,
	A = 1,
	B = 2,
	C = 4
}

[Serializable]
public class GoldenLeaf
{
	public int id;
	public string label;
	[SerializeField] private float weight;
	private int hidden = 99;
	public OptionalInt bonus;
	public int? maybe;
	public List<string> tags;
	public GoldenKind kind;

	public GoldenLeaf()
	{
	}

	public GoldenLeaf(int id, string label, float weight)
	{
		this.id = id;
		this.label = label;
		this.weight = weight;
	}
}

[Serializable]
public class GoldenBranch
{
	public string name;
	public GoldenLeaf leaf;
	public List<GoldenLeaf> leaves;
	public GoldenLeaf[] leafArray;
	public CurrencyRef price;
	public SerializableDictionaryStringToInt counts;
}

[Serializable]
public struct GoldenPoint
{
	public int x;
	public float y;
}

/// <summary>
/// Not marked as serializable, so a null of this type is written as null.
/// </summary>
public class GoldenPlain
{
	public int value;
}

/// <summary>
/// Serializable, but with no constructor without arguments, so no default instance can be made.
/// </summary>
[Serializable]
public class GoldenNoDefault
{
	public int value;

	public GoldenNoDefault(int value)
	{
		this.value = value;
	}
}

[Serializable]
public class OptionalGoldenLeaf : Optional<GoldenLeaf>
{
}

[Serializable]
public class OptionalGoldenKind : Optional<GoldenKind>
{
}

[Serializable]
public class GoldenReceiver : ISerializationCallbackReceiver
{
	public int raw;
	public int beforeCalls;
	public int afterCalls;

	public void OnBeforeSerialize()
	{
		beforeCalls++;
	}

	public void OnAfterDeserialize()
	{
		afterCalls++;
	}
}

[ContentType("goldenSerializer")]
public class GoldenContent : ContentObject
{
	// values
	public bool flag;
	public int number;
	public long big;
	public float single;
	public double precise;
	public decimal money;
	public short small;
	public byte tiny;
	public sbyte signedTiny;
	public ushort unsignedSmall;
	public uint unsignedNumber;
	public ulong unsignedBig;
	public char letter;
	public string text;
	public string nullText;
	public string escapedText;
	public GoldenKind kind;
	public GoldenFlags flags;

	// nullable
	public int? nullableSet;
	public int? nullableUnset;
	public GoldenPoint? nullablePoint;
	public GoldenKind? nullableKind;

	// optional
	public OptionalInt optionalSet;
	public OptionalInt optionalUnset;
	public OptionalInt optionalNull;
	public OptionalString optionalText;
	public OptionalGoldenLeaf optionalLeaf;
	public OptionalGoldenKind optionalKind;
	public OptionalListInt optionalList;

	// lists
	public List<int> ints;
	public string[] strings;
	public List<double> doubles;
	public List<GoldenKind> kinds;
	public List<GoldenLeaf> leaves;
	public GoldenLeaf[] leafArray;
	public int[][] grid;
	public List<int> nullList;
	public int[] nullArray;
	public List<int> emptyList;

	// objects
	public GoldenLeaf leaf;
	public GoldenLeaf nullLeaf;
	public GoldenBranch branch;
	public GoldenPlain plain;
	public GoldenPlain nullPlain;
	public GoldenNoDefault nullNoDefault;
	public GoldenPoint point;
	public Color color;
	public GoldenReceiver receiver;

	// maps
	public SerializableDictionaryStringToInt counts;
	public SerializableDictionaryStringToString words;
	public SerializableDictionaryStringToStringArray wordLists;
	public SerializableDictionaryStringToInt nullCounts;

	// references
	public CurrencyRef currencyRef;
	public CurrencyRef nullRef;
	public List<CurrencyRef> refs;
	public CurrencyLink currencyLink;
	public List<CurrencyLink> links;
	public CurrencyLink[] linkArray;
	public AssetReference asset;
	public AssetReference nullAsset;
	public AssetReferenceSprite sprite;

	// names
	[SerializeField] private int hiddenMarked;
	private int hiddenPlain = 7;
	[ContentField("renamed")] public int original;
	[ContentField("renamedWithFormer", "olderName")] public int renamedTwice;
	[IgnoreContentField] public int ignored;
	[field: SerializeField] public string Auto { get; set; }

	public void SetHiddenMarked(int value)
	{
		hiddenMarked = value;
	}

	public int GetHiddenMarked()
	{
		return hiddenMarked;
	}
}

/// <summary>
/// A small content type, so that a case can show all of its output.
/// </summary>
[ContentType("goldenSmall")]
public class GoldenSmallContent : ContentObject
{
	public int number;
	public string text;
	public OptionalInt bonus;
}

/// <summary>
/// Two fields that are written under one name. The serializer refuses to write such an object.
/// </summary>
[Serializable]
public class GoldenTwins
{
	public int a;
	[ContentField("a")] public int other;
}

/// <summary>
/// Two fields under one name, where one of them is an optional that is left out when it has no value.
/// </summary>
[Serializable]
public class GoldenTwinsWithOptional
{
	public OptionalInt a;
	[ContentField("a")] public int other;
}

[ContentType("goldenTwins")]
public class GoldenTwinContent : ContentObject
{
	public OptionalInt a;
	[ContentField("a")] public int other;
}

[ContentType("goldenTwinHolder")]
public class GoldenTwinHolderContent : ContentObject
{
	public GoldenTwins twins;
	public List<GoldenTwinsWithOptional> list;
}

/// <summary>
/// Whole numbers above <see cref="long.MaxValue"/>, at the top of a content object and inside an object of it.
/// </summary>
[Serializable]
public class GoldenLargeNumbers
{
	public ulong unsignedId;
	public double big;
	public List<ulong> ids;
}

[ContentType("goldenLargeNumbers")]
public class GoldenLargeNumberContent : ContentObject
{
	public ulong unsignedId;
	public double big;
	public List<ulong> ids;
	public GoldenLargeNumbers part;
	public List<GoldenLargeNumbers> parts;
}
