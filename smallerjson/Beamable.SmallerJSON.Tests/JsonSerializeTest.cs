using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Beamable.SmallerJSON.Tests;

// Ported from client/Packages/com.beamable/Tests/Editor/SmallerJSON/JsonSerializeTest.cs.
// The Unity version compares against UnityEngine.JsonUtility. That is not available here, so the
// expected strings below are the JsonUtility output written out by hand.
public class JsonSerializeTest
{
	[Test]
	public void CustomComplexClassTest()
	{
		var instance = new CustomComplexClass();
		instance.DisplayName = "Super Girl";
		instance.FirstName = "Kate";
		instance.LastName = "Super";
		var smallerJsonSerialized = Json.Serialize(instance, new StringBuilder());
		Assert.AreEqual("{\"_displayName\":\"Super Girl\",\"_firstName\":\"Kate\",\"_lastName\":\"Super\"}", smallerJsonSerialized);
	}

	[Test]
	public void ClassWithEnumTest()
	{
		var instance = new TestClassWithEnum();
		instance.testInt = 45;
		instance.myTestEnum = MyTestEnum.Three;
		instance.testString = "Super instance";
		var smallerJsonSerialized = Json.Serialize(instance, new StringBuilder());
		Assert.AreEqual("{\"testString\":\"Super instance\",\"myTestEnum\":2,\"testInt\":45}", smallerJsonSerialized);
	}

	[Test]
	public void DictionaryWithHashSet_Long()
	{
		var dict = new Dictionary<string, object>
		{
			["fish"] = new HashSet<long>
			{
				1,2,3,1,2,3
			}
		};
		var json = Json.Serialize(dict, new StringBuilder());
		Assert.That(json, Is.EqualTo("{\"fish\":[1,2,3]}"));
	}

	[Test]
	public void DictionaryWithHashSet_Ints()
	{
		var dict = new Dictionary<string, object>
		{
			["fish"] = new HashSet<int>
			{
				1,2,3,1,2,3
			}
		};
		var json = Json.Serialize(dict, new StringBuilder());
		Assert.That(json, Is.EqualTo("{\"fish\":[1,2,3]}"));
	}

	[Test]
	public void DictionaryWithHashSet_Strings()
	{
		var dict = new Dictionary<string, object>
		{
			["fish"] = new HashSet<string>
			{
				"tuna", "salmon", "tuna"
			}
		};
		var json = Json.Serialize(dict, new StringBuilder());
		Assert.That(json, Is.EqualTo("{\"fish\":[\"tuna\",\"salmon\"]}"));
	}

	[Serializable]
	public class CustomComplexClass
	{
		public string DisplayName
		{
			get => _displayName;
			set => _displayName = value;
		}
		public string FirstName
		{
			get => _firstName;
			set => _firstName = value;
		}
		public string LastName
		{
			get => _lastName;
			set => _lastName = value;
		}

		[SerializeField] private string _displayName;
		[SerializeField] private string _firstName;
		[SerializeField] private string _lastName;
	}

	[Serializable]
	public class TestClassWithEnum
	{
		public string testString;
		public MyTestEnum myTestEnum;
		public int testInt;
	}

	[Serializable]
	public enum MyTestEnum
	{
		One,
		Two,
		Three
	}
}
