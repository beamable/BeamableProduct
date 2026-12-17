using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Beamable.SmallerJSON.Tests;

// Regression coverage for the JsonUtility -> SmallerJSON deserializer swap (commit 74dcc190e3).
// Unity's JsonUtility.FromJson<T> never leaves reference fields null: missing strings become "",
// missing arrays/lists become empty, and missing [Serializable] classes become default-constructed
// instances. Json.Deserialize<T> (ObjectMapper.ConvertToType) must preserve those same non-null
// guarantees so existing SDK/game code does not start throwing NullReferenceException.
public class SmallerJsonDefaultsTests
{
	public class Nested
	{
		public string label;
		public int count;
	}

	public class Model
	{
		public string name;
		public int[] ids;
		public List<string> tags;
		public Dictionary<string, string> lookup;
		public Nested child;
		public int number;
	}

	[Serializable]
	public class AutoPropertyModel
	{
		[field: SerializeField] public int A { get; set; }
		[field: SerializeField] public string B { get; set; }
		public int Ignored { get; set; }
	}

	[Test]
	public void SerializedAutoPropertyBackingFields_RoundTrip()
	{
		var result = Json.Deserialize<AutoPropertyModel>(
			"{\"<A>k__BackingField\":7,\"<B>k__BackingField\":\"test string\",\"<Ignored>k__BackingField\":9}");

		Assert.That(result.A, Is.EqualTo(7));
		Assert.That(result.B, Is.EqualTo("test string"));
		Assert.That(result.Ignored, Is.EqualTo(0));

		var serialized = Json.Serialize(result, new StringBuilder());
		Assert.That(serialized, Does.Contain("\"<A>k__BackingField\":7"));
		Assert.That(serialized, Does.Contain("\"<B>k__BackingField\":\"test string\""));
		Assert.That(serialized, Does.Not.Contain("<Ignored>k__BackingField"));
	}

	[Test]
	public void MissingReferenceFields_DefaultToNonNull()
	{
		// Only the value-type field is present; every reference field is absent from the JSON.
		var result = Json.Deserialize<Model>("{\"number\":5}");

		Assert.That(result, Is.Not.Null);
		Assert.That(result.number, Is.EqualTo(5));
		Assert.That(result.name, Is.EqualTo(""));                 // string => ""
		Assert.That(result.ids, Is.Not.Null.And.Empty);           // array => empty
		Assert.That(result.tags, Is.Not.Null.And.Empty);          // List<T> => empty
		Assert.That(result.lookup, Is.Not.Null.And.Empty);        // Dictionary<,> => empty
		Assert.That(result.child, Is.Not.Null);                   // nested class => instance
		Assert.That(result.child.label, Is.EqualTo(""));          // ...with its own fields defaulted
		Assert.That(result.child.count, Is.EqualTo(0));
	}

	[Test]
	public void EmptyObject_DefaultsEveryReferenceField()
	{
		var result = Json.Deserialize<Model>("{}");

		Assert.That(result.name, Is.EqualTo(""));
		Assert.That(result.ids, Is.Not.Null.And.Empty);
		Assert.That(result.tags, Is.Not.Null.And.Empty);
		Assert.That(result.child, Is.Not.Null);
		Assert.That(result.number, Is.EqualTo(0));
	}

	[Test]
	public void ExplicitNullString_DefaultsToEmptyString()
	{
		var result = Json.Deserialize<Model>("{\"name\":null}");
		Assert.That(result.name, Is.EqualTo(""));
	}

	[Test]
	public void ExplicitNullCollections_DefaultToEmpty()
	{
		var result = Json.Deserialize<Model>("{\"ids\":null,\"tags\":null,\"lookup\":null}");
		Assert.That(result.ids, Is.Not.Null.And.Empty);
		Assert.That(result.tags, Is.Not.Null.And.Empty);
		Assert.That(result.lookup, Is.Not.Null.And.Empty);
	}

	[Test]
	public void ExplicitNullNestedObject_DefaultsToInstance()
	{
		var result = Json.Deserialize<Model>("{\"child\":null}");
		Assert.That(result.child, Is.Not.Null);
		Assert.That(result.child.label, Is.EqualTo(""));
	}

	[Test]
	public void PresentValues_ArePreserved()
	{
		var result = Json.Deserialize<Model>(
			"{\"name\":\"hi\",\"ids\":[1,2],\"tags\":[\"a\"],\"child\":{\"label\":\"L\",\"count\":3},\"number\":9}");

		Assert.That(result.name, Is.EqualTo("hi"));
		Assert.That(result.ids, Is.EqualTo(new[] { 1, 2 }));
		Assert.That(result.tags, Is.EqualTo(new List<string> { "a" }));
		Assert.That(result.child.label, Is.EqualTo("L"));
		Assert.That(result.child.count, Is.EqualTo(3));
		Assert.That(result.number, Is.EqualTo(9));
	}

	[Test]
	public void EmptyStringValue_IsPreservedAndNotNull()
	{
		var result = Json.Deserialize<Model>("{\"name\":\"\"}");
		Assert.That(result.name, Is.EqualTo(""));
	}

	public class SelfReferential
	{
		public string value;
		public SelfReferential next;
	}

	[Test]
	public void SelfReferentialType_DoesNotStackOverflow()
	{
		// 'next' is absent, so it is defaulted via a recursive nested-instance chain that must be
		// bounded by MaxDefaultDepth rather than recursing forever.
		var result = Json.Deserialize<SelfReferential>("{\"value\":\"root\"}");
		Assert.That(result, Is.Not.Null);
		Assert.That(result.value, Is.EqualTo("root"));
	}

	[Test]
	public void SelfReferentialType_GetsAChainOfTenDefaults()
	{
		// what the chain looked like before a limit on the number of instances was added.
		var result = Json.Deserialize<SelfReferential>("{\"value\":\"root\"}");

		int links = 0;
		for (var link = result.next; link != null; link = link.next)
		{
			Assert.That(link.value, Is.EqualTo(""));
			links++;
		}

		Assert.That(links, Is.EqualTo(10));
	}

	public class Branching
	{
		public Branching a;
		public Branching b;
		public Branching c;
		public Branching d;
	}

	private static int CountNodes(Branching node)
	{
		return node == null ? 0 : 1 + CountNodes(node.a) + CountNodes(node.b) + CountNodes(node.c) + CountNodes(node.d);
	}

	[Test]
	public void TypeWithSeveralFieldsOfItsOwnType_GetsALimitedNumberOfDefaults()
	{
		// without a limit, each missing field would get (4^10 - 1) / 3 instances: 349,525 of them,
		// four times over.
		var result = Json.Deserialize<Branching>("{}");

		Assert.That(result.a, Is.Not.Null);
		Assert.That(result.d, Is.Not.Null);
		Assert.That(CountNodes(result), Is.LessThanOrEqualTo(1 + 4 * 4096));
	}
}
