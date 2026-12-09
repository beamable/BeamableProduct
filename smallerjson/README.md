# Beamable.SmallerJSON

SmallerJSON is the JSON parser and serializer used by the Beamable Unity SDK and Beamable C# Microservices.
It is a small library that follows Unity's serialization rules, and it also works in plain C# projects.

```bash
dotnet add package Beamable.SmallerJSON
```

## Usage

```csharp
using Beamable.Serialization.SmallerJSON;
using System.Text;

// parse into a tree of ArrayDict / List<object> / string / long / double / bool / null
var tree = (ArrayDict)Json.Deserialize("{\"name\":\"tuna\",\"tags\":[1,2,3]}");
var name = (string)tree["name"];
var second = tree.JsonPath("tags[1]"); // 2

// parse into a type
var model = Json.Deserialize<MyModel>("{\"name\":\"tuna\"}");

// write
var json = Json.Serialize(model, new StringBuilder());
var pretty = Json.FormatJson(json);
```

### More ways in and out

```csharp
// JSON that is parsed already: turn the tree, or a part of it, into a type.
var tree = (ArrayDict)Json.Deserialize(json);
var payload = Json.ConvertToType<Payload>(tree["payload"]);

// Read into an object that exists. Fields the JSON does not have keep their value.
Json.Populate("{\"volume\":0.5}", settings);

// Read values out of a tree without casting.
if (tree.TryGetString("id", out var id) && tree.TryGetLong("version", out var version)) { }

// Write a document piece by piece. Commas and escaping are taken care of.
var writer = new JsonStringWriter();
writer.BeginObject()
      .Key("id").Value(id)
      .Key("tags").BeginArray().Value("a").Value("b").EndArray()
      .EndObject();
string body = writer.ToString();

// Put one text into JSON that is built by hand.
string status = "{\"status\":\"" + Json.EscapeString(text) + "\"}";

// Go over a whole tree, for example to print it with colours.
Json.Walk(tree, myVisitor);   // an IJsonTreeVisitor
```

### Your own types

A type that should not be read and written field by field gets a converter:

```csharp
public class MoneyConverter : IJsonTypeConverter
{
    public bool CanConvert(Type type) => type == typeof(Money);
    public object FromJson(object node, Type type) => Money.Parse((string)node);
    public object ToJson(object value) => value.ToString();   // a string, a number, a list, an ArrayDict...
}

Json.Converters.Add(new MoneyConverter());
```

A type that cannot be made with `new T()` gets an instance factory (`IJsonInstanceFactory`, registered with
`Json.Converters.AddInstanceFactory`). Its fields are then read as usual.

Register converters and factories once, at startup. They apply to every call on `Json`.

### Which fields are serialized

`Json` reads and writes fields, never properties. For a plain object, a field takes part when it is

- an instance field that the type declares, public or not, or
- a public, protected or internal instance field that the type inherits,

unless

- it is marked `[NonSerialized]` and not marked `[SerializeField]`, or
- the compiler made it (the backing field of an auto-property or of an event) and it is not marked `[SerializeField]`.

So a private field is serialized without any attribute, and a private field of a base class is not serialized, even
with `[SerializeField]`. To include an auto-property, mark it `[field: SerializeField]`; it is then written under the
name of its backing field, `<Name>k__BackingField`. These rules are close to the ones of `UnityEngine.JsonUtility`,
but not the same, so do not expect the two to agree on every type.

When reading into a type, a field that is missing from the JSON (or is `null` there) gets a non-null default where one
exists: `""` for a string, an empty array or collection, and a new instance for a class with a public constructor
without parameters.

A type that implements `ISerializationCallbackReceiver` gets `OnBeforeSerialize` and `OnAfterDeserialize` calls.
A type that implements `IRawJsonProvider` writes its own JSON.

`SerializeField` and `ISerializationCallbackReceiver` are the Unity types. In a plain C# project they come from the
`Beamable.UnityEngine` package, which holds stand-in versions of a few Unity types and is a dependency of this package.

## The type model

The rules above are not spread through the serializer. They live in one class, `UnityFieldConvention`, and the answer
for each type is built once and kept. The types are in the namespace `Beamable.Serialization.SmallerJSON.TypeModel`:

| Type | What it is |
|---|---|
| `ITypeModelConvention` | The rules: which fields a type has, in which order, and under which names. |
| `UnityFieldConvention` | The rules `Json` uses. |
| `SerializedTypeModel` | The answer for one type: its fields, its element type, how to make an instance. |
| `SerializedFieldModel` | One field: the name it is written under, the names it is read from, and a way to get and set it. |
| `TypeModelCache` | Builds the model of a type on first use and keeps it. Safe to use from several threads. |
| `IFieldAccessorFactory` | Makes the getter and setter of a field. The default uses reflection. |

`Json.TypeModels` is the cache `Json` uses.

```csharp
// pay for the reflection at startup, for a type and everything reachable from it
Json.TypeModels.Prewarm(typeof(PlayerData));

// give one type a model of your own
Json.TypeModels.Register(new SerializedTypeModel(typeof(PlayerData), myFields));
```

Other serializers can use the same machinery with their own rules. Write an `ITypeModelConvention` and give it to a
`TypeModelCache`:

```csharp
public class PublicFieldsInLowerCase : ITypeModelConvention
{
    public IReadOnlyList<SerializedFieldDescription> DescribeFields(Type type) =>
        type.GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Select(field => new SerializedFieldDescription(
                field,
                serializedName: field.Name.ToLowerInvariant(),
                formerlySerializedAs: new[] { field.Name }))   // still read the old spelling
            .ToArray();

    public Type GetElementType(Type type) => UnityFieldConvention.Instance.GetElementType(type);
}

var cache = new TypeModelCache(new PublicFieldsInLowerCase());
foreach (var field in cache.Get(typeof(PlayerData)).Fields)
{
    Console.WriteLine($"{field.SerializedName} = {field.GetValue(player)}");
}
```

Beamable's content serializer works this way: `Beamable.Common` has a `ContentFieldConvention` with the content rules
(`[ContentField]`, `[IgnoreContentField]`, `[FormerlySerializedAs]`), and reads its field lists from a `TypeModelCache`.

A convention is asked once for each type, so it may be slow, but it must give the same answer every time.

## The stream serializers

The package also holds `JsonSerializable` (namespace `Beamable.Serialization`), the serializer behind the classes that
are generated from the Beamable OpenAPI documents. A class says how it is written and read in one method, and the
same method serves both directions:

```csharp
public class Item : JsonSerializable.ISerializable
{
    public string id;
    public int amount;

    public void Serialize(JsonSerializable.IStreamSerializer s)
    {
        s.Serialize("id", ref id);
        s.Serialize("amount", ref amount);
    }
}

string json = JsonSerializable.ToJson(item);
Item copy = JsonSerializable.FromJson<Item>(json);
List<Item> many = JsonSerializable.FromJsonArray<Item>("[{\"id\":\"a\"},{\"id\":\"b\"}]");
```

No reflection is involved, which is why generated code uses it. `JsonSerializable.Serialize` and `Deserialize` do the
same with a dictionary in place of text, `TypeLookupFactory<T>` reads a list of mixed sub types by their `type` field,
and `JsonString` carries a piece of JSON through unparsed. `ClassPool<T>` and `StringBuilderPool`
(namespace `Beamable.Common.Pooling`) are the pools the streams use.

### Log messages

The library has no logger. When it meets something it does not throw for, such as a value in the JSON whose type
does not match the field, it reports it through `JsonLog`:

```csharp
JsonLog.ErrorHandler = message => myLogger.Error(message);
JsonLog.WarningHandler = message => myLogger.Warning(message);
```

A handler that is not set drops the message (in the Unity editor it goes to the console). `Beamable.Common` sets the
handlers to its `BeamableLogProvider`, unless you set them first.

## Repository layout

| Path | What |
|---|---|
| `Beamable.SmallerJSON/Runtime/` | The source. This folder is also copied into the Unity SDK. |
| `Beamable.SmallerJSON/Runtime/TypeModel/` | The type model: which fields a type has, and how to reach them. |
| `Beamable.SmallerJSON/Runtime/Internal/JsonScan.cs` | The scanning loops of the parsers and the serializer. |
| `Beamable.SmallerJSON/Streams/` | `JsonSerializable` and the pools. In Unity these files are part of the Common assembly; see below. |
| `Beamable.SmallerJSON/Modern/` | Code for .NET 8 and later. Copied to Unity with the rest; every file is wrapped in `#if NET8_0_OR_GREATER`, so only a Unity that runs scripts on .NET (version 7) compiles it. |
| `Beamable.SmallerJSON.Tests/` | NUnit tests. |
| `Beamable.SmallerJSON.UnityLayoutCheck/` | Compiles `Streams/` the way Unity does. Ships nothing; it exists to fail the build. |
| `Beamable.SmallerJSON.Benchmarks/` | BenchmarkDotNet benchmarks. Not packed, not part of CI gating. |
| `benchmarks/BASELINE.md` | Recorded benchmark results, and how to run the benchmarks. |
| `Directory.Build.props` | The package version (`SmallerJsonVersion`). |
| `CHANGELOG.md` | Release notes. |

### Two builds

The package holds two builds of the library:

- `netstandard2.0` is what Unity and `Beamable.Common` use.
- `net8.0` is what a modern .NET application gets. It exists so that code in the `Modern` folder can use APIs that
  `netstandard2.0` does not have, such as `System.Runtime.Intrinsics`.

Both builds have the same public API; `dotnet pack` fails when they do not (`EnablePackageValidation`). They do not
run the same code: the `net8.0` build takes the vectorized searches, the span-based number code and the compiled
field access from the `Modern` folder, and leaves the portable versions of those methods out.

Unity gets the `Modern` folder as source too. Unity 7 runs scripts on .NET 10 and defines `NET8_0_OR_GREATER`, so it
makes the same choice as the `net8.0` build; every Unity before it sees nothing in the folder. For that to hold,
**every file in `Modern/` is wrapped as a whole in `#if NET8_0_OR_GREATER`**. The `netstandard2.0` build compiles the
folder as well and fails on a file that is not wrapped.

Everything under `Runtime/` and `Streams/` must stay compatible with C# 8 and `netstandard2.0`, because the Unity
SDK compiles the same files from source. The `netstandard2.0` build enforces that.

### Where to do performance work

- **Scanning.** The loops that look at one byte or character after another are in `JsonScan`: skip whitespace, find
  the end of a run of plain text in a string, scan a number, find the next character that must be escaped. Each takes
  a start index and returns an index. To give one a vectorized body, wrap the portable method in
  `#if !NET8_0_OR_GREATER` and add a method with the same signature to the partial class in `Modern/`, inside that
  file's `#if NET8_0_OR_GREATER`.
- **Field access.** A `TypeModelCache` takes an `IFieldAccessorFactory`. The default reads and writes fields with
  reflection, which works everywhere, including IL2CPP. A factory that compiles delegates can take its place on
  runtimes with a JIT.
- **Building type models.** `TypeModelCache.Register` accepts a model that was built somewhere else, which is the
  way in for models generated at compile time.

Run the benchmarks before and after, and run the tests in both modes. The golden files must not change.

### How the Unity SDK gets this code

The Unity SDK (`com.beamable`) does not reference the NuGet package. It vendors the source:

- `Beamable.Common`'s NuGet package carries a copy of `Runtime/` under `content/sourceCode/Runtime/SmallerJSON`, and
  `beam unity download-all-nuget-packages` writes it to `client/Packages/com.beamable/Common/Runtime/SmallerJSON`.
- During local development, `dev.sh` copies the files straight from this folder through
  `beam unity release-shared-code ... --extra-source`.

The files under `Streams/` go to a different place. They are packed and copied to
`Common/Runtime/JsonSerializable` and `Common/Runtime/Pooling`, where they have always been, and Unity compiles them
into the Common assembly (`Unity.Beamable.Runtime.Common`), not into `Beamable.SmallerJSON`. A game's own assembly
that implements `JsonSerializable.ISerializable` references Common, so it keeps compiling.

| In this folder | In the Unity SDK | Unity assembly |
|---|---|---|
| `Runtime/` | `Common/Runtime/SmallerJSON/` | `Beamable.SmallerJSON` |
| `Streams/JsonSerializable/` | `Common/Runtime/JsonSerializable/` | `Unity.Beamable.Runtime.Common` |
| `Streams/Pooling/` | `Common/Runtime/Pooling/` | `Unity.Beamable.Runtime.Common` |

This has one consequence for the code: **a file under `Streams/` may use only the public API of the files under
`Runtime/`.** In the dotnet build both are one assembly and the compiler would allow an `internal` member; in Unity
it is a compile error. The project `Beamable.SmallerJSON.UnityLayoutCheck` compiles `Streams/` on its own against
the built library, so the mistake shows up here:

```bash
dotnet build smallerjson/Beamable.SmallerJSON.UnityLayoutCheck
```

A new file in `Runtime/` or `Streams/` needs its `.meta` file committed in `client/` after the first `dev.sh` run,
like any other shared file.

## Tests

```bash
dotnet test smallerjson/Beamable.SmallerJSON.Tests
```

A test run uses the `net8.0` build of the library. To test the `netstandard2.0` build, the one Unity and
`Beamable.Common` use:

```bash
dotnet test smallerjson/Beamable.SmallerJSON.Tests -p:SmallerJsonForceNetStandard=true
```

Both runs must pass. The pull request build and the release workflow run both, and build the layout check.

The files `Golden/*.golden.txt` in the test project record what the library produces for a large set of inputs:
parsing from a string and from bytes, writing values and objects, reading into types, and the order of callbacks.
They do not say what the output should be; they make sure a change that is meant to keep the output the same does so.
Some recorded outputs are known to be wrong (see the notes in `CHANGELOG.md`), and are recorded all the same.

`Streams/streams.golden.txt` does the same for the stream serializers: one value for every method of
`IStreamSerializer`, written as JSON, written as a dictionary, and read back, then the same for data that does not
match the field and for every list mode.

When a change to the output is intended, write the files again and review the diff:

```bash
SMALLERJSON_UPDATE_GOLDEN=1 dotnet test smallerjson/Beamable.SmallerJSON.Tests
```

## Releasing

The package has its own version and its own release workflow. Releasing the Beamable CLI does not publish it.

1. Bump `SmallerJsonVersion` in `smallerjson/Directory.Build.props`.
2. Add a `## [x.y.z] - YYYY-MM-DD` section to `smallerjson/CHANGELOG.md`. Its heading must match the version.
3. Merge, then run the **Release SmallerJSON** workflow (`.github/workflows/release-smallerjson.yml`) on that commit.
   Run it with `dryRun` first if you want to see the package without publishing. The workflow publishes to nuget.org
   and creates the tag `smallerjson-<version>`.
4. Release the CLI as usual. `Beamable.Common` depends on the `SmallerJsonVersion` that is committed at that point, so
   the CLI release workflow checks that this version is published and that the source has not changed since its tag.
