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

### Which fields are serialized

The rules match `UnityEngine.JsonUtility`:

- public instance fields are serialized, unless they are marked `[NonSerialized]`;
- private instance fields are serialized only when they are marked `[SerializeField]`;
- auto-property backing fields are serialized only when the property is marked `[field: SerializeField]`;
- properties are not serialized;
- a type that implements `ISerializationCallbackReceiver` gets `OnBeforeSerialize` and `OnAfterDeserialize` calls.

`SerializeField` and `ISerializationCallbackReceiver` are the Unity types. In a plain C# project they come from the
`Beamable.UnityEngine` package, which holds stand-in versions of a few Unity types and is a dependency of this package.

A type that implements `IRawJsonProvider` writes its own JSON.

## Repository layout

| Path | What |
|---|---|
| `Beamable.SmallerJSON/Runtime/` | The source. This folder is also copied into the Unity SDK. |
| `Beamable.SmallerJSON.Tests/` | NUnit tests. |
| `Directory.Build.props` | The package version (`SmallerJsonVersion`). |
| `CHANGELOG.md` | Release notes. |

The source must stay compatible with C# 8 and `netstandard2.0`, because the Unity SDK compiles the same files.

### How the Unity SDK gets this code

The Unity SDK (`com.beamable`) does not reference the NuGet package. It vendors the source:

- `Beamable.Common`'s NuGet package carries a copy of `Runtime/` under `content/sourceCode/Runtime/SmallerJSON`, and
  `beam unity download-all-nuget-packages` writes it to `client/Packages/com.beamable/Common/Runtime/SmallerJSON`.
- During local development, `dev.sh` copies the files straight from this folder through
  `beam unity release-shared-code ... --extra-source`.

A new file in `Runtime/` needs its `.meta` file committed in `client/` after the first `dev.sh` run, like any other
shared file.

## Tests

```bash
dotnet test smallerjson/Beamable.SmallerJSON.Tests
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
