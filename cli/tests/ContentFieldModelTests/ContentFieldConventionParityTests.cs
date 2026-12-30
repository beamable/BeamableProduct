using Beamable.Common.Content;
using Beamable.Serialization.SmallerJSON.TypeModel;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace tests.ContentFieldModelTests;

/// <summary>
/// The field rules of content moved out of TypeFieldInfoReflectionCache, into
/// ContentFieldConvention and the SmallerJSON type model. These tests check that the move changed
/// no answer: for a large set of types, the new code and a frozen copy of the old code must list
/// the same fields, in the same order, with the same names.
/// </summary>
public class ContentFieldConventionParityTests
{
	private static readonly Type[] FixtureTypes =
	{
		typeof(FixtureBaseContent), typeof(FixtureContent), typeof(FixtureOrdering), typeof(FixtureNested),
		typeof(FixtureDeep), typeof(FixtureStruct), typeof(FixtureStruct?), typeof(FixtureEnum),
		typeof(FixtureDirectContent), typeof(FixtureDirectContentChild), typeof(IFixtureInterface),
		typeof(FixtureAbstract), typeof(FixtureGeneric<>), typeof(FixtureGeneric<int>), typeof(FixtureStatic),
		typeof(object), typeof(string), typeof(int), typeof(int[]), typeof(List<int>), typeof(Dictionary<string, int>),
		typeof(ContentObject), typeof(UnityEngine.ScriptableObject), typeof(IContentObject), typeof(Action),
		typeof(DateTime), typeof(Guid), typeof(ValueTuple<int, string>), typeof(Tuple<int, string>),
	};

	/// <summary>
	/// Every type of the Beamable assemblies the tests can see, the fixtures, and every type that
	/// can be reached from those through fields.
	/// </summary>
	private static List<Type> AllTypes()
	{
		var seeds = new List<Type>(FixtureTypes);
		var assemblies = new[]
		{
			typeof(ContentObject).Assembly, // Beamable.Common
			typeof(Beamable.Serialization.SmallerJSON.Json).Assembly,
			typeof(UnityEngine.ScriptableObject).Assembly, // the UnityEngine stubs
			typeof(cli.App).Assembly,
			typeof(ContentFieldConventionParityTests).Assembly,
		};
		foreach (var assembly in assemblies)
		{
			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException ex)
			{
				types = ex.Types.Where(t => t != null).ToArray();
			}

			seeds.AddRange(types);
		}

		var all = new HashSet<Type>();
		var pending = new Stack<Type>(seeds);
		const BindingFlags everyField = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		while (pending.Count > 0)
		{
			var type = pending.Pop();
			if (type == null || type.IsPointer || type.IsByRef || type.IsGenericParameter || !all.Add(type))
			{
				continue;
			}

			// only follow fields of Beamable types; the framework's own graph is of no interest.
			if (!assemblies.Contains(type.Assembly))
			{
				continue;
			}

			try
			{
				foreach (var field in type.GetFields(everyField))
				{
					pending.Push(field.FieldType);
				}
			}
			catch (Exception ex) when (ex is TypeLoadException || ex is System.IO.FileNotFoundException || ex is BadImageFormatException)
			{
				// a field of a type from an assembly that is not there at test time. Neither the
				// old nor the new code can describe such a type, so it is left out.
				all.Remove(type);
			}
		}

		return all.OrderBy(t => t.FullName ?? t.Name, StringComparer.Ordinal).ToList();
	}

	private static string Describe(IEnumerable<LegacyFieldInfoAlgorithm.LegacyField> fields)
	{
		return string.Join("\n", fields.Select(f =>
			$"{f.RawField.DeclaringType?.FullName}::{f.RawField.Name} serialized=[{f.SerializedName}] field=[{f.FieldName}] " +
			$"former=[{string.Join("|", f.FormerlySerializedAs)}] type=[{f.FieldType}]"));
	}

	private static string Describe(IEnumerable<TypeFieldInfoReflectionCache.FieldInfoWrapper> fields)
	{
		return string.Join("\n", fields.Select(f =>
			$"{f.RawField.DeclaringType?.FullName}::{f.RawField.Name} serialized=[{f.SerializedName}] field=[{f.FieldName}] " +
			$"former=[{string.Join("|", f.FormerlySerializedAs)}] type=[{f.FieldType}]"));
	}

	private static TypeFieldInfoReflectionCache NewCache() => new TypeFieldInfoReflectionCache(new ContentTypeReflectionCache());

	private static void AssertParity(IReadOnlyCollection<Type> types, out int compared, out int withFields, out int legacyThrew)
	{
		var cache = NewCache();
		compared = 0;
		withFields = 0;
		legacyThrew = 0;
		var problems = new List<string>();
		foreach (var type in types)
		{
			foreach (var withIgnored in new[] { false, true })
			{
				List<LegacyFieldInfoAlgorithm.LegacyField> legacy;
				try
				{
					legacy = LegacyFieldInfoAlgorithm.GetFieldInfos(type, withIgnored);
				}
				catch (NullReferenceException)
				{
					// the old code walked the base types of an interface into a null. The new code
					// gives such a type no fields.
					legacyThrew++;
					Assert.IsTrue(type.IsInterface, $"the old code is only expected to throw for interfaces. type=[{type}]");
					Assert.IsEmpty(cache.GetFieldInfos(type, withIgnored), $"an interface has no fields. type=[{type}]");
					continue;
				}

				var current = cache.GetFieldInfos(type, withIgnored);
				compared++;
				if (legacy.Count > 0)
				{
					withFields++;
				}

				var expected = Describe(legacy);
				var actual = Describe(current);
				if (expected != actual)
				{
					problems.Add($"type=[{type}] withIgnored=[{withIgnored}]\nexpected:\n{expected}\nactual:\n{actual}");
				}
				else if (!legacy.Select(f => f.RawField).SequenceEqual(current.Select(f => f.RawField)))
				{
					problems.Add($"type=[{type}] withIgnored=[{withIgnored}] the fields have the same description, but are not the same FieldInfo");
				}
			}
		}

		Assert.IsEmpty(problems, $"{problems.Count} type(s) differ from the old algorithm.\n" + string.Join("\n\n", problems.Take(10)));
	}

	[Test]
	public void EveryType_HasTheSameFieldsAsTheOldAlgorithm()
	{
		var types = AllTypes();
		AssertParity(types, out var compared, out var withFields, out var legacyThrew);

		TestContext.WriteLine($"types=[{types.Count}] comparisons=[{compared}] with-fields=[{withFields}] legacy-threw=[{legacyThrew}]");
		// a guard against the test passing because it compared nothing.
		Assert.Greater(types.Count, 500, "the test should see the types of Beamable.Common");
		Assert.Greater(withFields, 500, "many of the types should have serialized fields");
	}

	[TestCase("en-US")]
	[TestCase("pl-PL")]
	[TestCase("tr-TR")]
	[TestCase("sv-SE")]
	[TestCase("")]
	public void Fixtures_HaveTheSameOrderAsTheOldAlgorithm_InCulture(string culture)
	{
		// the old code ordered fields by name with the comparison of the current culture, and the
		// new code must make the same choice, whatever the culture is.
		var previous = Thread.CurrentThread.CurrentCulture;
		try
		{
			Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo(culture);
			AssertParity(FixtureTypes, out _, out _, out _);
		}
		finally
		{
			Thread.CurrentThread.CurrentCulture = previous;
		}
	}

	[Test]
	[SetCulture("")]
	public void FixtureContent_ListsTheExpectedFields()
	{
		// the parity tests compare two implementations. This one states the answer outright, so
		// that a mistake shared by both would still be seen.
		var cache = NewCache();
		string Line(TypeFieldInfoReflectionCache.FieldInfoWrapper f) =>
			$"{f.SerializedName} <- {f.FieldName}" + (f.FormerlySerializedAsLength == 0 ? "" : " | " + string.Join(" | ", f.FormerlySerializedAs));

		var withIgnored = cache.GetFieldInfos(typeof(FixtureContent), true).Select(Line).ToArray();
		var expected = new[]
		{
			"BaseAuto <- <BaseAuto>k__BackingField | BaseAuto",
			"basePrivateMarked <- basePrivateMarked",
			"baseProtectedMarked <- baseProtectedMarked",
			"basePublic <- basePublic",
			"baseRenamed <- baseRenamed",
			"contentWins <- contentWins | contentFormer",
			"dictionary <- dictionary",
			"ignoredPrivate <- ignoredPrivate",
			"ignoredPublic <- ignoredPublic",
			"keepsName <- keepsName | onlyFormer",
			"MarkedAuto <- <MarkedAuto>k__BackingField | MarkedAuto",
			"name <- name", // a public field of ScriptableObject
			"nestedArray <- nestedArray",
			"nestedList <- nestedList",
			"nullableStruct <- nullableStruct",
			"optional <- optional",
			"optionalNested <- optionalNested",
			"privateMarked <- privateMarked",
			"publicField <- publicField",
			"renamed <- renamed",
			"renamedAuto <- renamedAuto",
			"renamedWithFormer <- renamedWithFormer | olderName | oldestName",
			"unityRenamed <- unityRenamed | unityFormer",
			"unityRenamedTwice <- unityRenamedTwice | unityFormerA | unityFormerB",
		};
		CollectionAssert.AreEqual(expected, withIgnored, "actual:\n" + string.Join("\n", withIgnored));

		var notIgnored = cache.GetFieldInfos(typeof(FixtureContent)).Select(Line).ToArray();
		CollectionAssert.AreEqual(expected.Where(line => !line.StartsWith("ignored")).ToArray(), notIgnored);
	}

	[Test]
	public void StopTypes_HaveNoFields()
	{
		var cache = NewCache();
		Assert.IsEmpty(cache.GetFieldInfos(typeof(object), true));
		Assert.IsEmpty(cache.GetFieldInfos(typeof(ContentObject), true));
		Assert.IsEmpty(cache.GetFieldInfos(typeof(UnityEngine.ScriptableObject), true));
		Assert.IsEmpty(cache.GetFieldInfos(typeof(FixtureDirectContent), true), "implements IContentObject directly on object");
		Assert.IsEmpty(cache.GetFieldInfos(typeof(IContentObject), true), "an interface used to throw; now it has no fields");
		Assert.IsNotEmpty(cache.GetFieldInfos(typeof(FixtureDirectContentChild), true), "a subclass of such a type has fields again");
		Assert.Throws<ArgumentNullException>(() => cache.GetFieldInfos(null));
	}

	[Test]
	public void GetFieldInfos_KeepsTheResult()
	{
		var cache = NewCache();
		var first = cache.GetFieldInfos(typeof(FixtureContent));
		Assert.AreSame(first, cache.GetFieldInfos(typeof(FixtureContent)), "the old code built a new list on every call");
		Assert.AreSame(first, cache.GetFieldInfos(typeof(FixtureContent), false, true));
		Assert.AreNotSame(first, cache.GetFieldInfos(typeof(FixtureContent), true), "the type has ignored fields, so the two lists differ");

		var nested = cache.GetFieldInfos(typeof(FixtureNested));
		Assert.AreSame(nested, cache.GetFieldInfos(typeof(FixtureNested), true), "without ignored fields, one list serves both");
	}

	[Test]
	public void AddToCache_BuildsTheTypesTheFieldsUse()
	{
		var cache = NewCache();
		_ = cache.GetFieldInfos(typeof(FixtureContent));
		Assert.IsTrue(cache.Models.TryGetCached(typeof(FixtureContent), out _));
		Assert.IsFalse(cache.Models.TryGetCached(typeof(FixtureNested), out _), "without addToCache only the type itself is built");

		_ = cache.GetFieldInfos(typeof(FixtureContent), false, true);
		foreach (var reached in new[]
		         {
			         typeof(FixtureNested), // through List<T>, T[] and Optional<T>
			         typeof(FixtureDeep), // through a field of FixtureNested, which points back
			         typeof(FixtureStruct), // through Nullable<T>
			         typeof(OptionalInt), typeof(List<FixtureNested>), typeof(SerializableDictionaryStringToInt),
		         })
		{
			Assert.IsTrue(cache.Models.TryGetCached(reached, out _), $"type=[{reached}] should have been reached");
		}
	}

	[Test]
	public void ElementTypes()
	{
		var convention = ContentFieldConvention.Instance;
		Assert.AreEqual(typeof(int), convention.GetElementType(typeof(OptionalInt)));
		Assert.AreEqual(typeof(FixtureNested), convention.GetElementType(typeof(Optional<FixtureNested>)));
		Assert.AreEqual(typeof(int), convention.GetElementType(typeof(SerializableDictionaryStringToInt)));
		Assert.AreEqual(typeof(string), convention.GetElementType(typeof(List<string>)));
		Assert.AreEqual(typeof(string), convention.GetElementType(typeof(string[])));
		Assert.AreEqual(typeof(int), convention.GetElementType(typeof(int?)));
		Assert.IsNull(convention.GetElementType(typeof(Optional)), "abstract: no instance to ask");
		Assert.IsNull(convention.GetElementType(typeof(Optional<>)), "open generic: no instance to ask");
		Assert.IsNull(convention.GetElementType(typeof(string)));
		Assert.IsNull(convention.GetElementType(typeof(FixtureNested)));
		Assert.IsNull(convention.GetElementType(null));
	}

	[Test]
	public void Wrapper_ReadsAndWritesThroughTheModel()
	{
		var cache = NewCache();
		var fields = cache.GetFieldInfos(typeof(FixtureNested));
		var id = fields.Single(f => f.SerializedName == "id");
		var secret = fields.Single(f => f.SerializedName == "secret");
		var instance = new FixtureNested();

		Assert.IsTrue(id.TrySetValue(instance, 5));
		Assert.AreEqual(5, instance.id);
		Assert.AreEqual(5, id.GetValue(instance));
		Assert.IsFalse(id.TrySetValue(instance, "not a number"), "a value of the wrong type is refused");
		Assert.IsFalse(id.TrySetValue(instance, null), "null is refused, as before");
		Assert.AreEqual(5, instance.id);

		Assert.IsTrue(secret.TrySetValue(instance, "s"), "private fields can be written");
		Assert.AreEqual("s", secret.GetValue(instance));

		// the public constructor still works on its own, without a model behind it.
		var manual = new TypeFieldInfoReflectionCache.FieldInfoWrapper(
			"id", typeof(FixtureNested).GetField("id")!, null, new List<string>().AsReadOnly());
		Assert.IsTrue(manual.TrySetValue(instance, 6));
		Assert.AreEqual(6, manual.GetValue(instance));
	}

	[Test]
	public void Wrapper_FindsThePropertyByNameOrFormerName()
	{
		var cache = NewCache();
		var fields = cache.GetFieldInfos(typeof(FixtureContent));
		var renamedTwice = fields.Single(f => f.SerializedName == "renamedWithFormer");
		var markedAuto = fields.Single(f => f.SerializedName == "MarkedAuto");

		Assert.IsTrue(renamedTwice.TryGetPropertyForField(new[] { "x", "renamedWithFormer" }, out var key));
		Assert.AreEqual("renamedWithFormer", key);
		Assert.IsTrue(renamedTwice.TryGetPropertyForField(new[] { "oldestName", "x" }, out key));
		Assert.AreEqual("oldestName", key);
		Assert.IsFalse(renamedTwice.TryGetPropertyForField(new[] { "renamedTwice" }, out _), "the C# name is not a serialized name");

		Assert.IsTrue(markedAuto.TryGetPropertyForField(new[] { "MarkedAuto" }, out key), "the property name works as a former name");
		Assert.AreEqual("MarkedAuto", key);
		Assert.IsTrue(markedAuto.TryGetPropertyForField(new[] { "MarkedAuto", "<MarkedAuto>k__BackingField" }, out key));
		Assert.AreEqual("<MarkedAuto>k__BackingField", key, "the backing field name wins when both are present");
	}

	[Test]
	public void GetFieldInfos_FromManyThreads_GivesOneAnswer()
	{
		var types = FixtureTypes.Where(t => !t.IsInterface).ToArray();
		for (var round = 0; round < 20; round++)
		{
			var cache = NewCache();
			var results = new System.Collections.Concurrent.ConcurrentBag<(Type type, object list)>();
			Parallel.For(0, 64, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i =>
			{
				var type = types[i % types.Length];
				results.Add((type, cache.GetFieldInfos(type, i % 2 == 0, i % 3 == 0)));
				results.Add((type, cache.GetFieldInfos(type)));
			});

			foreach (var type in types)
			{
				var expected = cache.GetFieldInfos(type);
				var expectedWithIgnored = cache.GetFieldInfos(type, true);
				foreach (var result in results.Where(r => r.type == type))
				{
					Assert.IsTrue(ReferenceEquals(result.list, expected) || ReferenceEquals(result.list, expectedWithIgnored),
					              $"every thread should get the kept list. type=[{type}]");
				}
			}
		}
	}

	[Test]
	public void Models_UseTheContentConvention()
	{
		var cache = NewCache();
		Assert.AreSame(ContentFieldConvention.Instance, cache.Models.Convention);
		SerializedTypeModel model = cache.Models.Get(typeof(FixtureContent));
		Assert.AreEqual(cache.GetFieldInfos(typeof(FixtureContent), true).Select(f => f.RawField), model.AllFields.Select(f => f.RawField));
		Assert.AreEqual(2, model.AllFields.Count(f => f.IsIgnored));
	}
}
