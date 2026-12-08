# Changelog

All notable changes to the `Beamable.SmallerJSON` package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

This package is versioned on its own. Its version is not tied to the Beamable CLI or the Beamable Unity SDK.

## [Unreleased]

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

### Changed

- `Json.Serialize` and `Json.Deserialize<T>` no longer use reflection to list the fields of an object each time they
  see it. The list is built on the first use of a type and reused. The JSON that is written and the objects that are
  read are the same as before.
- Strings are written and read in runs of plain characters, in place of one character at a time, and writing a
  string no longer copies it into a `char[]` first. The output is the same as before.

### Known issues

These were found while recording the current behaviour for the tests. They are not new, and are not fixed in this
version, because a fix changes output.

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

- `JsonSerializable.ToJson` does not escape keys, and writes control characters below U+0020 in a string as they are.
  A key with a quote in it gives a document that does not parse.
- `JsonSerializable.Serialize`, and with it `ToSmallerJson` and `Copy`, write a dictionary of numbers, booleans or
  strings as an empty dictionary. `ToJson` writes the entries.
- `JsonSerializable.ToJson` throws `NotSupportedException` for a `Gradient`, for `SerializeILL`, and for an untyped
  dictionary that is an `ArrayDict` or is null. `JsonSerializable.Serialize` throws `NotImplementedException` for
  `SerializeNestedJson`.
- Reading with `SerializeKnownList` throws `NotImplementedException`.
- Reading a list that holds a `null` throws `NullReferenceException`, as does reading into a `StringBuilder` that is
  null.
- Reading a list of lists, or a dictionary of lists, gives an empty result and logs an error.
- `NaN` and the infinities are written as `NaN` and `Infinity` by `ToJson`, for `float` and `double`. The document
  does not parse.
- A `ulong` above `long.MaxValue` is read through a `double`, so it can come back as a different number, and
  reading `ulong.MaxValue` throws `OverflowException`.
