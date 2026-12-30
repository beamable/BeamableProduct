using Beamable.Common.Content;
using Beamable.Content;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// The fixtures keep fields that nothing reads.
#pragma warning disable CS0169, CS0414, CS0649, CS0067

namespace tests.ContentFieldModelTests;

public class FixtureBaseContent : ContentObject
{
	public int basePublic;
	protected int baseProtected;
	[SerializeField] protected int baseProtectedMarked;
	private int basePrivate;
	[SerializeField] private int basePrivateMarked;
	[ContentField("baseRenamed")] private int basePrivateContentField;
	[field: SerializeField] public string BaseAuto { get; set; }
}

public class FixtureContent : FixtureBaseContent
{
	public string publicField;
	private string privatePlain;
	[SerializeField] private string privateMarked;
	[NonSerialized] public string publicNonSerialized;
	public Action publicDelegate;
	public Func<int> publicFunc;
	public event Action SomeEvent;
	public static string staticField;
	public string AutoProperty { get; set; }
	[field: SerializeField] public string MarkedAuto { get; set; }
	[field: ContentField("renamedAuto")] public string RenamedAuto { get; set; }
	[ContentField("renamed")] public string originalName;
	[ContentField("renamedWithFormer", "olderName", "oldestName")] public string renamedTwice;
	[ContentField(FormerlySerializedAs = new[] { "onlyFormer" })] public string keepsName;
	[FormerlySerializedAs("unityFormer")] public string unityRenamed;
	[FormerlySerializedAs("unityFormerA"), FormerlySerializedAs("unityFormerB")] public string unityRenamedTwice;
	[ContentField("contentWins", "contentFormer"), FormerlySerializedAs("unityLoses")] public string bothAttributes;
	[IgnoreContentField] public string ignoredPublic;
	[IgnoreContentField, SerializeField] private string ignoredPrivate;
	public OptionalInt optional;
	public List<FixtureNested> nestedList;
	public FixtureNested[] nestedArray;
	public Optional<FixtureNested> optionalNested;
	public SerializableDictionaryStringToInt dictionary;
	public FixtureStruct? nullableStruct;
}

/// <summary>
/// Names chosen so that an ordinal sort and the sort of a culture give different orders.
/// </summary>
public class FixtureOrdering : ContentObject
{
	public int b;
	public int A;
	public int a;
	public int _underscore;
	public int B;
	public int Zebra;
	public int apple;
	public int item10;
	public int item2;
	[ContentField("a")] public int sameNameAsA;
}

[Serializable]
public class FixtureNested
{
	public int id;
	[SerializeField] private string secret;
	private string hidden;
	public FixtureDeep deep;
}

[Serializable]
public class FixtureDeep
{
	public string value;
	public FixtureNested back;
}

[Serializable]
public struct FixtureStruct
{
	public int x;
	[SerializeField] private int y;
	private int z;
}

public enum FixtureEnum
{
	One,
	Two
}

/// <summary>
/// Implements the interface directly on top of object. The old code gave such a type no fields.
/// </summary>
public class FixtureDirectContent : IContentObject
{
	public int value;
	public string Id { get; private set; }
	public string Version { get; private set; }
	public string[] Tags { get; private set; }
	public string ManifestID { get; private set; }
	public long LastChanged { get; set; }
	public ContentCorruptedException ContentException { get; set; }

	public void SetIdAndVersion(string id, string version)
	{
	}

	public string ToJson() => "{}";
}

public class FixtureDirectContentChild : FixtureDirectContent
{
	public int childValue;
	[SerializeField] private int childPrivate;
}

public interface IFixtureInterface
{
}

public abstract class FixtureAbstract
{
	public int a;
	[SerializeField] private int b;
}

public class FixtureGeneric<T>
{
	public T value;
	[SerializeField] private List<T> values;
}

public static class FixtureStatic
{
	public static int value;
}
