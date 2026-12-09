# Changelog

All notable changes to the `Beamable.SmallerJSON` package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

This package is versioned on its own. Its version is not tied to the Beamable CLI or the Beamable Unity SDK.

## [Unreleased]

### Fixed

- The source copy for Unity compiles in Unity 7, which runs scripts on .NET 10 and defines `NET8_0_OR_GREATER`. The
  `Modern` folder is now copied to Unity, and each of its files is wrapped in `#if NET8_0_OR_GREATER`.

## [1.0.0] - Unreleased

### Added

- `Beamable.SmallerJSON` is now its own NuGet package. It holds the `Beamable.Serialization.SmallerJSON` types
  (`Json`, `ArrayDict`, `IRawJsonProvider`, `RawJsonProvider`, `CannotSerializeException`) that used to ship inside
  `Beamable.Common`. Namespaces and behaviour are unchanged, and `Beamable.Common` forwards the types to this package.
- A type model, in the namespace `Beamable.Serialization.SmallerJSON.TypeModel`: `ITypeModelConvention`,
  `UnityFieldConvention`, `SerializedTypeModel`, `SerializedFieldModel`, `SerializedFieldDescription`, `TypeModelCache`,
  `IFieldAccessor`, `IFieldAccessorFactory`, `ReflectionFieldAccessorFactory` and `FieldNaming`. It holds the reflection
  information about a type (its serialized fields, their names, and how to get and set them), built once for each type
  and kept. Other serializers can use it with their own rules.
- `Json.TypeModels`, the cache `Json` reads its field lists from. Use `Prewarm` to build models ahead of time, and
  `Register` to give a type a model of your own.
- The package has two builds, `netstandard2.0` and `net8.0`, with the same public API.
- `JsonSerializable` and the types nested in it (`ISerializable`, `IStreamSerializer`, `LoadStream`, `SaveStream`,
  `JsonSaveStream`, `DeleteStream`, `TypeLookupFactory<T>`, `ISerializableFactory`, `ListMode`), `ISerializableExtension`
  and `JsonString`, in the namespace `Beamable.Serialization`, and the pools `ClassPool<T>` and `StringBuilderPool`, in
  the namespace `Beamable.Common.Pooling`. They used to ship inside `Beamable.Common`. Namespaces and behaviour are
  unchanged, and `Beamable.Common` forwards the types to this package.
- `JsonLog`, where the library reports what it does not throw for. Set its handlers to receive the messages.
- `Json.ConvertToType<T>(tree)` and `Json.ConvertToType(tree, type)` turn a parsed tree into an instance of a type.
  It is the second half of `Json.Deserialize<T>`, for JSON that is parsed already.
- `Json.Populate(json, target)` and `Json.Populate(tree, target)` read a JSON object into an instance that exists
  already. Fields that the JSON does not have keep their value.
- `Json.Converters`, with `IJsonTypeConverter` to read and write a type in a way of its own, and
  `IJsonInstanceFactory` to make the objects of a type that has no constructor without parameters.
- `JsonStringWriter`, which writes a document from start to end into a `StringBuilder` and takes care of commas and
  escaping.
- `Json.EscapeString` and `Json.AppendString`, for code that puts a text into JSON by hand.
- `Json.Walk(tree, visitor)` and `IJsonTreeVisitor`, to go over a parsed tree in document order.
- `ArrayDict.TryGetString`, `TryGetLong`, `TryGetDouble`, `TryGetBool`, `TryGetObject` and `TryGetList`.
- `JsonSerializable.FromJsonArray<T>` reads a document that is an array. `FromJson<T>` only reads an object.
- `JsonSerializable.ToJson` writes a `Gradient`, in the shape `JsonSerializable.Serialize` already used.

### Changed

- `Json.Serialize` and `Json.Deserialize<T>` no longer use reflection to list the fields of an object each time they
  see it. The list is built on the first use of a type and reused. The JSON that is written and the objects that are
  read are the same as before.
- Strings are written and read in runs of plain characters, in place of one character at a time, and writing a
  string no longer copies it into a `char[]` first. The output is the same as before.
- `Json.Deserialize<T>` works out once for each type whether it is a semantic type (`IBeamSemanticType<T>`). Before,
  it looked through the interfaces of the type for every value it read.

### Fixed

These change output, but only where the output was wrong before.

- `Json.FormatJson` no longer removes a comma that is inside a string, no longer breaks a line at a bracket or brace
  that is inside a string, and reads an escaped quote (`\"`) as part of the string. It also no longer takes time that
  grows with the square of the length of the document. For a document without such strings the result is the same
  as before.
- `JsonSerializable.ToJson` escapes keys, and writes control characters below U+0020 in a string as `\uXXXX`. Before,
  a key with a quote or a backslash, or a string with a control character, gave a document that does not parse.
  Characters outside ASCII are still written as they are.
- Reading a `Gradient` with the load stream works. Before, it never read anything, and it sized the color keys by
  the number of alpha keys.
- Reading a `Color` from a value that is not a list of four numbers leaves the color alone. Before, it threw.
- Reading with `SerializeKnownList` works. Before, it threw `NotImplementedException`.
- Reading a list or an array that holds a `null` gives null for that element, or zero for a number. Before, it threw
  `NullReferenceException`.

### Known issues

These were found while recording the current behaviour for the tests. They are not new. They are left as they are in
this version, because a fix changes output that existing data or code may depend on.

- `Json.Deserialize(byte[])` turns an escaped surrogate pair such as `"\ud83d\ude00"` into six replacement
  characters. `Json.Deserialize(string)` reads it correctly.
- Reading a JSON number into a `string` field, or a JSON string into a number field, uses the culture of the current
  thread. With a culture that writes a decimal comma, `1.5` becomes `"1,5"`.
- Many invalid documents are accepted. For example `[1,,2]` and `[1 2]` read as `[1,2]`, an unterminated string reads
  as a string, and most other invalid input reads as `null` instead of failing.
- `Json.Deserialize<T>` does not read `char`, `short`, `byte`, `uint` or `ulong` fields. It throws
  `InvalidOperationException` for them.
- `float.NaN` and the float infinities are written as `NaN` and `Infinity`, which is not JSON. The `double` ones throw
  `CannotSerializeException`.

In the stream serializers:

- `JsonSerializable.Serialize`, and with it `ToSmallerJson` and `Copy`, write a dictionary of numbers, booleans or
  strings as an empty dictionary. `ToJson` writes the entries.
- `JsonSerializable.ToJson` throws `NotSupportedException` for `SerializeILL`, and for an untyped dictionary that is
  an `ArrayDict` or is null. `JsonSerializable.Serialize` throws `NotImplementedException` for `SerializeNestedJson`.
- Reading into a `StringBuilder` that is null throws `NullReferenceException`.
- Reading a list of lists, or a dictionary of lists, gives an empty result and logs an error.
- `NaN` and the infinities are written as `NaN` and `Infinity` by `ToJson`, for `float` and `double`. The document
  does not parse.
- A `ulong` above `long.MaxValue` is read through a `double`, so it can come back as a different number, and
  reading `ulong.MaxValue` throws `OverflowException`.
