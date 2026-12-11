using Beamable.Common.Api.Auth;
using Beamable.Experimental.Api.Matchmaking;
using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Beamable.Editor.Tests.SmallerJson
{
	/// <summary>
	/// Reads the same response text with <see cref="JsonUtility"/> and with SmallerJSON and compares the objects.
	/// This is the evidence behind <c>PlatformRequester.UseSmallerJsonParser</c>: it shows where the two
	/// readers agree, and pins the places where they do not.
	///
	/// The readers differ in three ways:
	/// <list type="bullet">
	/// <item>A text field or a list that is missing from the JSON stays <c>null</c> in JsonUtility;
	/// SmallerJSON fills it with an empty text or an empty list.</item>
	/// <item>A fraction sent for a whole-number field is cut by JsonUtility and rounded by SmallerJSON.</item>
	/// <item>An enum sent as its name is ignored by JsonUtility and read by SmallerJSON.</item>
	/// </list>
	/// </summary>
	public class JsonUtilityParityTests
	{
		public enum Kind
		{
			First,
			Second,
			Third
		}

		[Serializable]
		public class Inner
		{
			public int id;
			public string label;
		}

		[Serializable]
		public class Sample
		{
			public int number;
			public long big;
			public float single;
			public double precise;
			public bool flag;
			public string text;
			public Kind kind;
			public Inner inner;
			public List<Inner> list;
			public int[] numbers;
			public string[] words;
			[SerializeField] private int hidden;
			[NonSerialized] public int skipped;
		}

		private const string COMPLETE_SAMPLE = "{\"number\":1,\"big\":9007199254740993,\"single\":1.5,\"precise\":0.1,\"flag\":true,\"text\":\"t\",\"kind\":1,\"inner\":{\"id\":2,\"label\":\"l\"},\"list\":[{\"id\":3,\"label\":\"a\"},{\"id\":4,\"label\":\"b\"}],\"numbers\":[1,2],\"words\":[\"x\",\"y\"],\"hidden\":5}";
		private const string COMPLETE_TICKET = "{\"ticketId\":\"t1\",\"status\":\"SEARCHING\",\"created\":\"2020-01-02T03:04:05Z\",\"expires\":\"2020-01-02T03:05:05Z\",\"players\":[\"1\",\"2\"],\"matchType\":\"game_types.default\",\"matchId\":\"m1\"}";
		private const string COMPLETE_TOKEN = "{\"access_token\":\"a\",\"token_type\":\"token\",\"expires_in\":86400000,\"refresh_token\":\"r\",\"scopes\":[\"*\"]}";
		private const string COMPLETE_USER = "{\"id\":123,\"email\":\"a@b.c\",\"language\":\"en\",\"scopes\":[\"tester\"],\"thirdPartyAppAssociations\":[\"google\"],\"deviceIds\":[\"d1\"],\"external\":[{\"providerNamespace\":\"n\",\"providerService\":\"s\",\"userId\":\"u\"}]}";

		[TestCase(typeof(Sample), COMPLETE_SAMPLE, TestName = "sample")]
		[TestCase(typeof(Ticket), COMPLETE_TICKET, TestName = "ticket")]
		[TestCase(typeof(TokenResponse), COMPLETE_TOKEN, TestName = "token")]
		[TestCase(typeof(User), COMPLETE_USER, TestName = "user")]
		public void CompleteResponse_IsReadTheSame(Type type, string json)
		{
			Assert.AreEqual(ReadWithJsonUtility(type, json, false), ReadWithSmallerJson(type, json, false));
		}

		[TestCase(typeof(Sample), "{}", TestName = "sample: empty object")]
		[TestCase(typeof(Sample), "{\"text\":null,\"inner\":null,\"list\":null,\"numbers\":null,\"words\":null}", TestName = "sample: nulls")]
		[TestCase(typeof(Sample), "{\"text\":\"\",\"list\":[],\"numbers\":[],\"words\":[]}", TestName = "sample: empty collections")]
		[TestCase(typeof(Sample), "{\"number\":1,\"unknown\":{\"a\":[1,2]}}", TestName = "sample: unknown field")]
		[TestCase(typeof(Sample), "{\"number\":\"5\"}", TestName = "sample: number as text")]
		[TestCase(typeof(Sample), "{\"text\":5}", TestName = "sample: text as number")]
		[TestCase(typeof(Sample), "{\"single\":2,\"precise\":3}", TestName = "sample: whole number into float")]
		[TestCase(typeof(Sample), "{\"flag\":1}", TestName = "sample: bool as number")]
		[TestCase(typeof(Sample), "{\"list\":[{\"id\":1},null],\"words\":[\"x\",null]}", TestName = "sample: null in a list")]
		[TestCase(typeof(Sample), "{\"inner\":{}}", TestName = "sample: inner without fields")]
		[TestCase(typeof(Sample), "{\"skipped\":3}", TestName = "sample: not serialized field")]
		[TestCase(typeof(Sample), "{\"text\":\"quote \\\" newline \\n unicode \\u00e9\"}", TestName = "sample: escapes")]
		[TestCase(typeof(Ticket), "{\"ticketId\":\"t1\",\"status\":\"SEARCHING\",\"players\":[\"1\"],\"matchType\":\"game_types.default\"}", TestName = "ticket: without match")]
		[TestCase(typeof(Ticket), "{\"ticketId\":\"t1\",\"status\":\"SEARCHING\",\"players\":[\"1\"],\"matchType\":\"game_types.default\",\"matchId\":null,\"expires\":null}", TestName = "ticket: null match")]
		[TestCase(typeof(Ticket), "{\"ticketId\":\"t1\",\"players\":[1,2]}", TestName = "ticket: players as numbers")]
		[TestCase(typeof(TokenResponse), "{\"access_token\":\"a\",\"token_type\":\"token\",\"expires_in\":86400000}", TestName = "token: without refresh")]
		[TestCase(typeof(User), "{\"id\":123}", TestName = "user: minimal")]
		public void PartialResponse_IsReadTheSame_ApartFromMissingTextAndLists(Type type, string json)
		{
			Assert.AreEqual(ReadWithJsonUtility(type, json, true), ReadWithSmallerJson(type, json, true));
		}

		[Test]
		public void MissingTextAndLists_StayNullInJsonUtility_AndAreEmptyInSmallerJson()
		{
			var unity = JsonUtility.FromJson<Sample>("{}");
			var smaller = Json.Deserialize<Sample>("{}");

			Assert.IsNull(unity.text);
			Assert.IsNull(unity.words);
			Assert.IsNull(unity.numbers);

			Assert.AreEqual("", smaller.text);
			Assert.IsEmpty(smaller.words);
			Assert.IsEmpty(smaller.numbers);
		}

		[Test]
		public void MissingMatchId_IsNullInJsonUtility_AndEmptyInSmallerJson()
		{
			// the reason the matchmaking update still reads its ticket with JsonUtility.
			const string json = "{\"ticketId\":\"t1\",\"status\":\"SEARCHING\",\"players\":[\"1\"]}";

			Assert.IsNull(JsonUtility.FromJson<Ticket>(json).matchId);
			Assert.AreEqual("", Json.Deserialize<Ticket>(json).matchId);
		}

		[Test]
		public void FractionForWholeNumber_IsCutByJsonUtility_AndRoundedBySmallerJson()
		{
			const string json = "{\"number\":1.5}";

			Assert.AreEqual(1, JsonUtility.FromJson<Sample>(json).number);
			Assert.AreEqual(2, Json.Deserialize<Sample>(json).number);
		}

		[Test]
		public void EnumName_IsIgnoredByJsonUtility_AndReadBySmallerJson()
		{
			const string json = "{\"kind\":\"Second\"}";

			Assert.AreEqual(Kind.First, JsonUtility.FromJson<Sample>(json).kind);
			Assert.AreEqual(Kind.Second, Json.Deserialize<Sample>(json).kind);
		}

		private static string ReadWithJsonUtility(Type type, string json, bool emptyIsNull)
		{
			return Describe(JsonUtility.FromJson(json, type), emptyIsNull);
		}

		private static string ReadWithSmallerJson(Type type, string json, bool emptyIsNull)
		{
			// the same call PlatformRequester makes when UseSmallerJsonParser is on.
			return Describe(Json.Deserialize(json, type), emptyIsNull);
		}

		/// <summary>
		/// Writes a value out field by field, so two objects can be compared as text.
		/// With <paramref name="emptyIsNull"/>, an empty text and an empty list are written as null.
		/// </summary>
		private static string Describe(object value, bool emptyIsNull)
		{
			switch (value)
			{
				case null:
					return "null";
				case string text:
					return emptyIsNull && text.Length == 0 ? "null" : "\"" + text + "\"";
				case bool flag:
					return flag ? "true" : "false";
				case float single:
					return single.ToString("R", CultureInfo.InvariantCulture);
				case double number:
					return number.ToString("R", CultureInfo.InvariantCulture);
				case Enum constant:
					return constant.ToString();
				case IFormattable formattable when value.GetType().IsPrimitive:
					return formattable.ToString(null, CultureInfo.InvariantCulture);
				case IList list:
					if (emptyIsNull && list.Count == 0)
					{
						return "null";
					}

					return "[" + string.Join(", ", list.Cast<object>().Select(x => Describe(x, emptyIsNull))) + "]";
				default:
					var fields = value.GetType()
						.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
						.OrderBy(f => f.Name, StringComparer.Ordinal)
						.Select(f => f.Name + "=" + Describe(f.GetValue(value), emptyIsNull));
					return "{" + string.Join(", ", fields) + "}";
			}
		}
	}
}
