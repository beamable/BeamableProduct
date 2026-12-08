using Beamable.Serialization.SmallerJSON;
using Beamable.Serialization.SmallerJSON.TypeModel;
using Beamable.SmallerJSON.Tests.Golden;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

#pragma warning disable CS0169, CS0414, CS0649

namespace Beamable.SmallerJSON.Tests.TypeModel;

public class UnityFieldConventionTests
{
	private static string[] Names(Type type) =>
		UnityFieldConvention.Instance.DescribeFields(type).Select(d => d.SerializedName).ToArray();

	[Test]
	public void DeclaredFields_AllButNonSerializedAndCompilerMade()
	{
		CollectionAssert.AreEqual(new[]
		{
			"publicField",
			"privatePlain", // private fields need no attribute
			"privateMarked",
			// publicNonSerialized and privateNonSerialized are left out
			"markedAndNonSerialized", // [SerializeField] wins over [NonSerialized]
			"protectedField",
			"internalField",
			"readonlyField",
			// AutoProperty has a backing field made by the compiler, which is left out
			"<MarkedAutoProperty>k__BackingField", // [field: SerializeField] brings it back, under the field's own name
			// the event's backing field is made by the compiler as well
			"callback", // delegates are not special
		}, Names(typeof(FieldRules)));
	}

	[Test]
	public void InheritedFields_PublicProtectedInternal_AfterTheDeclaredOnes()
	{
		CollectionAssert.AreEqual(new[] { "derivedPublic", "derivedPrivate", "basePublic", "baseProtected", "baseInternal" },
		                          Names(typeof(DerivedRules)),
		                          "private fields of the base class are not reported, with or without [SerializeField]");
	}

	[Test]
	public void HiddenField_IsListedTwice()
	{
		CollectionAssert.AreEqual(new[] { "basePublic", "basePublic", "baseProtected", "baseInternal" }, Names(typeof(HidingRules)));
	}

	[Test]
	public void Description_UsesTheFieldNameForEveryName()
	{
		foreach (var description in UnityFieldConvention.Instance.DescribeFields(typeof(FieldRules)))
		{
			Assert.AreEqual(description.Field.Name, description.SerializedName);
			Assert.AreEqual(description.Field.Name, description.ReadName);
			Assert.IsEmpty(description.FormerlySerializedAs);
			Assert.IsFalse(description.IsIgnored);
		}
	}

	[Test]
	public void TypesWithoutFields()
	{
		Assert.IsEmpty(Names(typeof(object)));
		Assert.IsEmpty(Names(typeof(IDisposable)));
		Assert.Throws<ArgumentNullException>(() => UnityFieldConvention.Instance.DescribeFields(null));
	}

	[Test]
	public void IsSerialized_OneFieldAtATime()
	{
		FieldInfo Field(string name) => typeof(FieldRules).GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;

		Assert.IsTrue(UnityFieldConvention.IsSerialized(Field("privatePlain")));
		Assert.IsFalse(UnityFieldConvention.IsSerialized(Field("publicNonSerialized")));
		Assert.IsTrue(UnityFieldConvention.IsSerialized(Field("markedAndNonSerialized")));
		Assert.IsFalse(UnityFieldConvention.IsSerialized(Field("<AutoProperty>k__BackingField")));
		Assert.IsTrue(UnityFieldConvention.IsSerialized(Field("<MarkedAutoProperty>k__BackingField")));
		Assert.IsFalse(UnityFieldConvention.IsSerialized(Field("SomeEvent")));
	}

	[TestCase(typeof(int[]), typeof(int))]
	[TestCase(typeof(List<string>), typeof(string))]
	[TestCase(typeof(Dictionary<string, Inner>), typeof(Inner))]
	[TestCase(typeof(int?), typeof(int))]
	[TestCase(typeof(List<List<int>>), typeof(List<int>))]
	[TestCase(typeof(string), null)]
	[TestCase(typeof(Inner), null)]
	[TestCase(typeof(HashSet<int>), null)]
	[TestCase(null, null)]
	public void ElementType(Type type, Type expected)
	{
		Assert.AreEqual(expected, UnityFieldConvention.Instance.GetElementType(type));
	}
}

public class FieldNamingTests
{
	[TestCase("<Name>k__BackingField", "Name")]
	[TestCase("<a>i__Field", "a")]
	[TestCase("<>c", "")]
	public void PropertyName(string fieldName, string expected)
	{
		Assert.IsTrue(FieldNaming.TryGetPropertyName(fieldName, out var propertyName));
		Assert.AreEqual(expected, propertyName);
	}

	[TestCase("name")]
	[TestCase("<name")]
	[TestCase("na<me>")]
	[TestCase("")]
	[TestCase(null)]
	public void NotABackingField(string fieldName)
	{
		Assert.IsFalse(FieldNaming.TryGetPropertyName(fieldName, out var propertyName));
		Assert.IsNull(propertyName);
	}

	[Test]
	public void BackingFieldName_MatchesTheCompiler()
	{
		var expected = typeof(FieldRules).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
		                                 .Single(f => f.Name.Contains("MarkedAutoProperty")).Name;
		Assert.AreEqual(expected, FieldNaming.GetBackingFieldName(nameof(FieldRules.MarkedAutoProperty)));
	}
}

public class SerializedFieldModelTests
{
	private class Target
	{
		public int number;
		private string secret = "s";
		public readonly string fixedText = "f";
		public string Secret => secret;
	}

	private struct ValueTarget
	{
		public int number;
	}

	private static FieldInfo Field<T>(string name) =>
		typeof(T).GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;

	[Test]
	public void Description_Defaults()
	{
		var description = new SerializedFieldDescription(Field<Target>("number"));
		Assert.AreEqual("number", description.SerializedName);
		Assert.AreEqual("number", description.ReadName);
		Assert.IsEmpty(description.FormerlySerializedAs);
		Assert.IsFalse(description.IsIgnored);

		var renamed = new SerializedFieldDescription(Field<Target>("number"), "n");
		Assert.AreEqual("n", renamed.SerializedName);
		Assert.AreEqual("n", renamed.ReadName, "the read name follows the serialized name");

		Assert.Throws<ArgumentNullException>(() => new SerializedFieldDescription(null));
		Assert.Throws<ArgumentException>(() => new SerializedFieldModel(default));
	}

	[Test]
	public void ReadsAndWrites_PublicPrivateAndReadonly()
	{
		var target = new Target();
		var number = new SerializedFieldModel(new SerializedFieldDescription(Field<Target>("number")));
		var secret = new SerializedFieldModel(new SerializedFieldDescription(Field<Target>("secret")));
		var fixedText = new SerializedFieldModel(new SerializedFieldDescription(Field<Target>("fixedText")));

		Assert.AreEqual(typeof(int), number.FieldType);
		number.SetValue(target, 4);
		Assert.AreEqual(4, number.GetValue(target));

		secret.SetValue(target, "changed");
		Assert.AreEqual("changed", target.Secret);

		fixedText.SetValue(target, "changed");
		Assert.AreEqual("changed", target.fixedText, "reflection writes readonly instance fields");
	}

	[Test]
	public void SetValue_OnABoxedStruct_ChangesTheBox()
	{
		var number = new SerializedFieldModel(new SerializedFieldDescription(Field<ValueTarget>("number")));
		object boxed = new ValueTarget();
		number.SetValue(boxed, 9);
		Assert.AreEqual(9, ((ValueTarget)boxed).number);
	}

	[Test]
	public void TrySetValue_RefusesWrongTypesAndNull()
	{
		var target = new Target();
		var number = new SerializedFieldModel(new SerializedFieldDescription(Field<Target>("number")));
		var secret = new SerializedFieldModel(new SerializedFieldDescription(Field<Target>("secret")));

		Assert.IsTrue(number.TrySetValue(target, 3));
		Assert.IsFalse(number.TrySetValue(target, 3L), "a long is not an int; nothing is converted");
		Assert.IsFalse(number.TrySetValue(target, "3"));
		Assert.IsFalse(number.TrySetValue(target, null));
		Assert.IsFalse(secret.TrySetValue(target, null), "null is never an instance of the field type");
		Assert.AreEqual(3, target.number);
		Assert.AreEqual("s", target.Secret);

		Assert.Throws<ArgumentException>(() => number.SetValue(target, "3"), "SetValue does not check; the accessor throws");
	}

	[Test]
	public void TryRead_ReadNameFirst_ThenFormerNamesInOrder()
	{
		var field = new SerializedFieldModel(new SerializedFieldDescription(
			                                     Field<Target>("number"), "written", "read", new[] { "old1", "old2" }));

		Assert.AreEqual("written", field.SerializedName);
		Assert.AreEqual("read", field.ReadName);
		CollectionAssert.AreEqual(new[] { "old1", "old2" }, field.FormerlySerializedAs);

		Assert.IsTrue(field.TryRead(new ArrayDict { { "old2", 2L }, { "old1", 1L }, { "read", 0L } }, out var value));
		Assert.AreEqual(0L, value);
		Assert.IsTrue(field.TryRead(new ArrayDict { { "old2", 2L }, { "old1", 1L } }, out value));
		Assert.AreEqual(1L, value);
		Assert.IsTrue(field.TryRead(new ArrayDict { { "old2", null } }, out value), "a null value is still found");
		Assert.IsNull(value);
		Assert.IsFalse(field.TryRead(new ArrayDict { { "written", 5L }, { "number", 6L } }, out value),
		               "neither the serialized name nor the C# name is read, unless the description says so");
		Assert.IsNull(value);

		Assert.IsTrue(field.IsReadFrom("read"));
		Assert.IsTrue(field.IsReadFrom("old2"));
		Assert.IsFalse(field.IsReadFrom("written"));
		Assert.IsFalse(field.IsReadFrom("Read"), "names are compared exactly");
	}

	[Test]
	public void FormerNames_AreCopied()
	{
		var names = new List<string> { "old" };
		var field = new SerializedFieldModel(new SerializedFieldDescription(Field<Target>("number"), formerlySerializedAs: names));
		names.Add("later");
		CollectionAssert.AreEqual(new[] { "old" }, field.FormerlySerializedAs, "a later change to the list given does not reach the model");
	}
}

public class SerializedTypeModelTests
{
	private class Plain
	{
		public int a;
		public int b;
		public int c;
	}

	private class WithCallbacks : ISerializationCallbackReceiver
	{
		public void OnBeforeSerialize() { }
		public void OnAfterDeserialize() { }
	}

	private static SerializedFieldModel Field(string name, string serializedName = null, bool ignored = false) =>
		new SerializedFieldModel(new SerializedFieldDescription(typeof(Plain).GetField(name)!, serializedName, isIgnored: ignored));

	[Test]
	public void IgnoredFields_AreOnlyInAllFields()
	{
		var model = new SerializedTypeModel(typeof(Plain), new[] { Field("a"), Field("b", ignored: true), Field("c") });
		CollectionAssert.AreEqual(new[] { "a", "b", "c" }, model.AllFields.Select(f => f.SerializedName));
		CollectionAssert.AreEqual(new[] { "a", "c" }, model.Fields.Select(f => f.SerializedName));

		var nothingIgnored = new SerializedTypeModel(typeof(Plain), new[] { Field("a") });
		Assert.AreSame(nothingIgnored.AllFields, nothingIgnored.Fields, "one list serves both when nothing is ignored");
	}

	[Test]
	public void NoFields()
	{
		var model = new SerializedTypeModel(typeof(Plain));
		Assert.IsEmpty(model.Fields);
		Assert.IsEmpty(model.AllFields);
		Assert.IsNull(model.ElementType);
		Assert.IsFalse(model.TryGetField("a", out _));
		Assert.Throws<ArgumentNullException>(() => new SerializedTypeModel(null));
		Assert.Throws<ArgumentException>(() => new SerializedTypeModel(typeof(Plain), new SerializedFieldModel[] { null }));
	}

	[Test]
	public void TryGetField_BySerializedName_FirstWins()
	{
		var first = Field("a", "same");
		var second = Field("b", "same", ignored: true);
		var model = new SerializedTypeModel(typeof(Plain), new[] { first, second, Field("c") });

		Assert.IsTrue(model.TryGetField("same", out var found));
		Assert.AreSame(first, found);
		Assert.IsTrue(model.TryGetField("c", out _));
		Assert.IsFalse(model.TryGetField("a", out _), "the C# name is not the serialized name here");
		Assert.IsFalse(model.TryGetField("C", out _));
	}

	[Test]
	public void FactsAboutTheType()
	{
		Assert.IsTrue(new SerializedTypeModel(typeof(WithCallbacks)).HasSerializationCallbacks);
		Assert.IsFalse(new SerializedTypeModel(typeof(Plain)).HasSerializationCallbacks);

		Assert.IsTrue(new SerializedTypeModel(typeof(Plain)).HasDefaultConstructor);
		Assert.IsFalse(new SerializedTypeModel(typeof(NoDefaultConstructor)).HasDefaultConstructor);
		Assert.IsFalse(new SerializedTypeModel(typeof(AbstractThing)).HasDefaultConstructor, "the constructor of an abstract class is not public");
		Assert.IsFalse(new SerializedTypeModel(typeof(PointStruct)).HasDefaultConstructor, "a struct declares none");

		Assert.IsInstanceOf<Plain>(new SerializedTypeModel(typeof(Plain)).CreateInstance());
		Assert.IsInstanceOf<PointStruct>(new SerializedTypeModel(typeof(PointStruct)).CreateInstance());
		Assert.Throws<MissingMethodException>(() => new SerializedTypeModel(typeof(NoDefaultConstructor)).CreateInstance());
		Assert.Throws<MissingMethodException>(() => new SerializedTypeModel(typeof(AbstractThing)).CreateInstance());

		Assert.AreEqual(typeof(int), new SerializedTypeModel(typeof(List<int>), null, typeof(int)).ElementType);
	}
}

public class TypeModelCacheTests
{
	private class Root
	{
		public string text;
		public int number;
		public Branch branch;
		public List<Leaf> leaves;
		public Dictionary<string, Twig> twigs;
		public Bud[] buds;
		public Seed? seed;
	}

	private class Branch
	{
		public Root back; // a cycle
		public Branch self;
	}

	private class Leaf { public int a; }
	private class Twig { public int a; }
	private class Bud { public int a; }
	private struct Seed { public int a; }
	private class NotReached { public int a; }

	/// <summary>
	/// An example of a convention: public fields only, written in lower case, and the old
	/// spelling accepted when reading.
	/// </summary>
	private class LowerCaseConvention : ITypeModelConvention
	{
		public int Calls;

		public IReadOnlyList<SerializedFieldDescription> DescribeFields(Type type)
		{
			Interlocked.Increment(ref Calls);
			return type.GetFields(BindingFlags.Public | BindingFlags.Instance)
			           .Select(field => new SerializedFieldDescription(
				                   field,
				                   serializedName: field.Name.ToLowerInvariant(),
				                   formerlySerializedAs: new[] { field.Name },
				                   isIgnored: field.Name.StartsWith("Skip")))
			           .ToArray();
		}

		public Type GetElementType(Type type) => UnityFieldConvention.Instance.GetElementType(type);
	}

	private class Cased
	{
		public int First;
		public int SkipMe;
		private int hidden;
	}

	private class CountingAccessorFactory : IFieldAccessorFactory
	{
		public readonly List<FieldInfo> Created = new List<FieldInfo>();
		public int Reads;

		public IFieldAccessor Create(FieldInfo field)
		{
			Created.Add(field);
			return new Accessor(this, ReflectionFieldAccessorFactory.Instance.Create(field));
		}

		private class Accessor : IFieldAccessor
		{
			private readonly CountingAccessorFactory _owner;
			private readonly IFieldAccessor _inner;

			public Accessor(CountingAccessorFactory owner, IFieldAccessor inner)
			{
				_owner = owner;
				_inner = inner;
			}

			public object GetValue(object target)
			{
				_owner.Reads++;
				return _inner.GetValue(target);
			}

			public void SetValue(object target, object value) => _inner.SetValue(target, value);
		}
	}

	[Test]
	public void Get_BuildsOnce()
	{
		var convention = new LowerCaseConvention();
		var cache = new TypeModelCache(convention);
		Assert.AreSame(convention, cache.Convention);
#if SMALLERJSON_NETSTANDARD
		Assert.AreSame(ReflectionFieldAccessorFactory.Instance, cache.AccessorFactory);
#else
		// the build for modern .NET compiles delegates for the fields that are used often.
		Assert.AreNotSame(ReflectionFieldAccessorFactory.Instance, cache.AccessorFactory);
		Assert.AreSame(new TypeModelCache(convention, ReflectionFieldAccessorFactory.Instance).AccessorFactory, ReflectionFieldAccessorFactory.Instance);
#endif
		Assert.AreEqual(0, cache.Count);
		Assert.IsFalse(cache.TryGetCached(typeof(Cased), out _));

		var model = cache.Get(typeof(Cased));
		Assert.AreSame(model, cache.Get(typeof(Cased)));
		Assert.AreEqual(1, convention.Calls);
		Assert.AreEqual(1, cache.Count);
		Assert.IsTrue(cache.TryGetCached(typeof(Cased), out var cached));
		Assert.AreSame(model, cached);
		Assert.IsFalse(cache.TryGetCached(null, out _));

		Assert.AreEqual(typeof(Cased), model.Type);
		CollectionAssert.AreEqual(new[] { "first", "skipme" }, model.AllFields.Select(f => f.SerializedName));
		CollectionAssert.AreEqual(new[] { "first" }, model.Fields.Select(f => f.SerializedName));
		CollectionAssert.AreEqual(new[] { "First" }, model.Fields[0].FormerlySerializedAs);
	}

	[Test]
	public void NullArguments()
	{
		var cache = new TypeModelCache(UnityFieldConvention.Instance);
		Assert.Throws<ArgumentNullException>(() => new TypeModelCache(null));
		Assert.Throws<ArgumentNullException>(() => cache.Get(null));
		Assert.Throws<ArgumentNullException>(() => cache.Prewarm((Type)null));
		Assert.Throws<ArgumentNullException>(() => cache.Prewarm((IEnumerable<Type>)null));
		Assert.Throws<ArgumentNullException>(() => cache.Register(null));
		Assert.IsFalse(cache.Remove(null));
	}

	[Test]
	public void Register_Remove_Clear()
	{
		var convention = new LowerCaseConvention();
		var cache = new TypeModelCache(convention);
		var own = new SerializedTypeModel(typeof(Cased));

		cache.Register(own);
		Assert.AreSame(own, cache.Get(typeof(Cased)), "a registered model is returned in place of the convention's");
		Assert.AreEqual(0, convention.Calls);

		var built = cache.Get(typeof(Leaf));
		cache.Register(own);
		Assert.AreEqual(2, cache.Count, "registering the same type again replaces the model");

		Assert.IsTrue(cache.Remove(typeof(Cased)));
		Assert.IsFalse(cache.Remove(typeof(Cased)));
		Assert.AreNotSame(own, cache.Get(typeof(Cased)), "after Remove the convention is asked");
		Assert.AreEqual(2, convention.Calls);

		cache.Clear();
		Assert.AreEqual(0, cache.Count);
		Assert.AreNotSame(built, cache.Get(typeof(Leaf)));
	}

	[Test]
	public void Prewarm_FollowsFieldsAndElementTypes_AndStopsOnCycles()
	{
		var cache = new TypeModelCache(UnityFieldConvention.Instance);
		cache.Prewarm(typeof(Root));

		foreach (var reached in new[]
		         {
			         typeof(Root), typeof(Branch), typeof(Leaf), typeof(Twig), typeof(Bud), typeof(Seed),
			         typeof(List<Leaf>), typeof(Dictionary<string, Twig>), typeof(Bud[]), typeof(Seed?)
		         })
		{
			Assert.IsTrue(cache.TryGetCached(reached, out _), $"type=[{reached}] should have been reached");
		}

		foreach (var skipped in new[] { typeof(string), typeof(int), typeof(object), typeof(NotReached) })
		{
			Assert.IsFalse(cache.TryGetCached(skipped, out _), $"type=[{skipped}] should not have a model");
		}

		var count = cache.Count;
		cache.Prewarm(new[] { typeof(Root), typeof(Branch), null });
		Assert.AreEqual(count, cache.Count, "prewarming again adds nothing");
	}

	[Test]
	public void Prewarm_KeepsRegisteredModels()
	{
		var cache = new TypeModelCache(UnityFieldConvention.Instance);
		var own = new SerializedTypeModel(typeof(Branch));
		cache.Register(own);
		cache.Prewarm(typeof(Root));
		Assert.AreSame(own, cache.Get(typeof(Branch)));
	}

	[Test]
	public void AccessorFactory_IsAskedOnceForEachField()
	{
		var factory = new CountingAccessorFactory();
		var cache = new TypeModelCache(UnityFieldConvention.Instance, factory);
		Assert.AreSame(factory, cache.AccessorFactory);

		var model = cache.Get(typeof(Leaf));
		_ = cache.Get(typeof(Leaf));
		Assert.AreEqual(1, factory.Created.Count);
		Assert.AreEqual("a", factory.Created[0].Name);

		Assert.AreEqual(3, model.Fields[0].GetValue(new Leaf { a = 3 }));
		Assert.AreEqual(1, factory.Reads, "the model reads through the accessor it was given");
	}

	[Test]
	public void Get_FromManyThreads_GivesOneModel()
	{
		var types = new[] { typeof(Root), typeof(Branch), typeof(Leaf), typeof(Twig), typeof(Bud), typeof(Seed), typeof(Cased) };
		for (var round = 0; round < 50; round++)
		{
			var cache = new TypeModelCache(new LowerCaseConvention());
			var seen = new SerializedTypeModel[256];
			using (var start = new ManualResetEventSlim(false))
			{
				var tasks = Enumerable.Range(0, seen.Length).Select(i => Task.Run(() =>
				{
					start.Wait();
					seen[i] = cache.Get(types[i % types.Length]);
				})).ToArray();
				start.Set();
				Task.WaitAll(tasks);
			}

			for (var i = 0; i < seen.Length; i++)
			{
				Assert.AreSame(cache.Get(types[i % types.Length]), seen[i],
				               "two threads may both build a model, but every caller gets the one that was kept");
			}

			Assert.AreEqual(types.Length, cache.Count);
		}
	}

	[Test]
	public void Prewarm_And_Get_FromManyThreads()
	{
		var cache = new TypeModelCache(UnityFieldConvention.Instance);
		Parallel.For(0, 64, i =>
		{
			if (i % 2 == 0)
			{
				cache.Prewarm(typeof(Root));
			}
			else
			{
				_ = cache.Get(i % 4 == 1 ? typeof(Branch) : typeof(List<Leaf>));
			}
		});
		Assert.IsTrue(cache.TryGetCached(typeof(Seed), out _));
	}
}

/// <summary>
/// <see cref="Json"/> takes its field lists from <see cref="Json.TypeModels"/>.
/// </summary>
[NonParallelizable]
public class JsonTypeModelsTests
{
	private class Subject
	{
		public string kept = "k";
		public string renamed = "r";
		public string dropped = "d";
	}

	private class Fresh
	{
		public int a = 1;
	}

	[Test]
	public void UsesTheUnityConvention()
	{
		Assert.AreSame(UnityFieldConvention.Instance, Json.TypeModels.Convention);
	}

	[Test]
	public void Serialize_And_Deserialize_FillTheCache()
	{
		Json.TypeModels.Remove(typeof(Fresh));
		Assert.AreEqual("{\"a\":1}", Json.Serialize(new Fresh(), new StringBuilder()));
		Assert.IsTrue(Json.TypeModels.TryGetCached(typeof(Fresh), out var model));
		_ = Json.Deserialize<Fresh>("{\"a\":2}");
		Assert.IsTrue(Json.TypeModels.TryGetCached(typeof(Fresh), out var again));
		Assert.AreSame(model, again);
	}

	[Test]
	public void RegisteredModel_DecidesWhatIsWrittenAndRead()
	{
		var kept = new SerializedFieldDescription(typeof(Subject).GetField("kept")!);
		var renamed = new SerializedFieldDescription(typeof(Subject).GetField("renamed")!, "newName", formerlySerializedAs: new[] { "renamed" });
		var model = new SerializedTypeModel(typeof(Subject), new[] { new SerializedFieldModel(renamed), new SerializedFieldModel(kept) });

		try
		{
			Json.TypeModels.Register(model);
			Assert.AreEqual("{\"newName\":\"r\",\"kept\":\"k\"}", Json.Serialize(new Subject(), new StringBuilder()),
			                "order, names and the set of fields come from the model");

			var read = Json.Deserialize<Subject>("{\"newName\":\"1\",\"kept\":\"2\",\"dropped\":\"3\"}");
			Assert.AreEqual("1", read.renamed);
			Assert.AreEqual("2", read.kept);
			Assert.AreEqual("d", read.dropped, "a field outside the model is left as the constructor made it");

			Assert.AreEqual("old", Json.Deserialize<Subject>("{\"renamed\":\"old\"}").renamed, "former names are read");
		}
		finally
		{
			Json.TypeModels.Remove(typeof(Subject));
		}

		Assert.AreEqual("{\"kept\":\"k\",\"renamed\":\"r\",\"dropped\":\"d\"}", Json.Serialize(new Subject(), new StringBuilder()),
		                "without the registered model the convention is back");
	}
}
