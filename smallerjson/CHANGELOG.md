# Changelog

All notable changes to the `Beamable.SmallerJSON` package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

This package is released together with the Beamable CLI and the other Beamable NuGet packages, and has their version.

## [Unreleased]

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
- `JsonTape` and `JsonTapeKind`: a document as a flat list of its values, for reading it without the tree of
  dictionaries and lists. A value is made from the text when it is asked for.
- `JsonSerializable.ToJson` writes a `Gradient`, in the shape `JsonSerializable.Serialize` already used.
- A limit of 256 on how deep arrays and objects may be nested. Reading a document that is nested deeper throws
  `FormatException`, and writing a value that is nested deeper, or that contains itself, throws
  `CannotSerializeException`. Before, both ended the process with a stack overflow.
- The compiled field accessors of the `net8.0` build can be turned off, so that every field is read and written
  through reflection: with the `AppContext` switch `Beamable.SmallerJSON.DisableCompiledAccessors`, or with the define
  `BEAMABLE_JSON_NO_COMPILED_ACCESSORS`.

### Changed

- A whole number above `long.MaxValue`, up to `ulong.MaxValue`, is read as a `ulong`: by `Json.Deserialize`, in the
  tree of a `JsonSerializable` stream, and by `JsonTape.ToObject`. Before, it was read as a `double`, which holds 15
  to 17 of its digits, so `9223372036854775809` came back as `9223372036854775808`. Every typed read is exact with
  it, and writing the tree again gives the same digits. Code that takes a number of the tree with a cast, such as
  `(double)tree["id"]`, throws `InvalidCastException` for such a number; `Convert.ToDouble` and `Convert.ToUInt64`
  take every number, and so do `ArrayDict.TryGetDouble` and `TryGetString`. Apart from being exact, such a number
  is read as it was when it was a `double`: an enum that is not an enum of ulongs refuses it. A number with a
  fraction or an exponent, one above `ulong.MaxValue` and one below `long.MinValue` are a `double`, as before.
- `Json.Serialize` and `Json.Deserialize<T>` no longer use reflection to list the fields of an object each time they
  see it. The list is built on the first use of a type and reused. The JSON that is written and the objects that are
  read are the same as before.
- Strings are written and read in runs of plain characters, in place of one character at a time, and writing a
  string no longer copies it into a `char[]` first. The output is the same as before.
- `Json.Deserialize<T>` works out once for each type whether it is a semantic type (`IBeamSemanticType<T>`). Before,
  it looked through the interfaces of the type for every value it read.
- `JsonSerializable.FromJson<T>`, `FromJsonArray<T>` and `Json.Deserialize<T>` read from a `JsonTape`. The tree of
  dictionaries and lists is no longer made first. The objects that are read are the same as before.
- `LoadStream.curDict`, and every dictionary a load stream gives for an object of the document, reads its object
  from the text when it is first used. An object of the document still has one dictionary, whoever asks for it and
  in whatever order, so a change made through one reference is seen through every other. A serializer that reads
  from `curDict` directly costs a second parse of that object.
  A change that a serializer makes to such a dictionary, or to a list in it, is seen by every later read, also by a
  read of a dictionary, list or array that is under way when the change is made. Such a read goes on in the
  dictionary or list it began with, as a read of a tree that was made first does: when the member is given another
  value while its elements are read, that value is what the next read of the member finds.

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
- `Json.Deserialize(byte[])` reads an escaped surrogate pair such as `"\ud83d\ude00"` as one character. Before, it
  gave six replacement characters, so every emoji that `Json.Serialize` wrote was lost when it was read from bytes.
- `-9223372036854775808`, the smallest `long`, is read as a `long`. Before, it was read as a `double`.
- A document that starts with a byte order mark is read. Before, it gave `null`.
- `Json.Deserialize<T>` reads `short`, `ushort`, `byte`, `sbyte`, `uint`, `ulong` and `char`, which `Json.Serialize`
  writes. Before, it threw `InvalidOperationException`. A number for an enum is no longer cut to an `int` first.
- A `ulong` is read back as the number that was written, up to `ulong.MaxValue`: by `Json.Deserialize<T>`,
  `Json.Populate`, `Json.ConvertToType` and `JsonSerializable.FromJson`. Before, the stream readers gave a different
  number above `long.MaxValue` and threw `OverflowException` for `ulong.MaxValue`.
- `Json.Deserialize<T>` fills a class that is derived from `List<T>` or from `Dictionary<string, T>`, and reads a
  dictionary whose keys are numbers or enums from the names of the members. Before, such a dictionary was left empty
  and such a list threw `ArgumentException`.
- `Json.Populate` fills an object that exists already at every depth. Before, an object more than ten levels down
  was replaced by a new one, and the fields the JSON did not mention were lost. A struct field is filled in the same
  way, and a target that is a list, a dictionary or a string is refused with `ArgumentException`.
- `Json.ConvertToType` and `Json.Populate` take a tree of any `IDictionary<string, object>`, not only of `ArrayDict`.
- The first `Json.Serialize` of an `ArrayDict` no longer compares every key with every other key. With 60,000 keys
  that took minutes.
- A converter that is removed from `Json.Converters` while another thread looks a type up can no longer stay in use.
- `JsonSerializable.ToJson` writes a `decimal` with a point in every culture, writes a `Guid`, a `char`, a `TimeSpan`
  and a `DateTimeOffset` in quotes, and writes `null` for a null in a list of nullable numbers. Before, each of these
  gave a document that does not parse. It also writes an untyped dictionary of any type, such as the `ArrayDict` a
  load stream reads, and a null one. Before, those threw `NotSupportedException`.
- Reading a list of nullable numbers with the load stream reads the numbers. Before, only the nulls were read.
- Reading a dictionary that holds a `null` with the load stream gives null, or zero, for that entry, and reading an
  array with an element of the wrong kind leaves that element empty and logs an error. Before, both threw
  `NullReferenceException`.
- `ClassPool<T>.Recycle` on an instance that is in the pool already logs an error and does nothing. Before, it threw
  `InvalidOperationException`, after `OnRecycle` had run a second time. `OnRecycle` no longer runs inside the lock of
  the pool.
- The source copy for Unity compiles in Unity 7, which runs scripts on .NET 10 and defines `NET8_0_OR_GREATER`. The
  `Modern` folder is now copied to Unity, and each of its files is wrapped in `#if NET8_0_OR_GREATER`.
- `JsonSerializable` reads an array whose elements are dictionaries, such as `MapOfObject[]`: each object becomes a map with
  its values as they are. Before, each element was left `null`.

### Known issues

These were found while recording the current behaviour for the tests. They are not new. They are left as they are in
this version, because a fix changes output that existing data or code may depend on.

- Reading a JSON number into a `string` field, or a JSON string into a number field, uses the culture of the current
  thread. With a culture that writes a decimal comma, `1.5` becomes `"1,5"`.
- A `decimal` is written as the `double` nearest to it and read through a `double`, so it keeps 15 digits. A
  whole number is the exception: it is read exactly, up to `ulong.MaxValue`.
- Many invalid documents are accepted. For example `[1,,2]` and `[1 2]` read as `[1,2]`, an unterminated string reads
  as a string, and most other invalid input reads as `null` instead of failing.
- `float.NaN` and the float infinities are written as `NaN` and `Infinity`, which is not JSON. The `double` ones throw
  `CannotSerializeException`.

In the stream serializers:

- `JsonSerializable.Serialize`, and with it `ToSmallerJson` and `Copy`, write a dictionary of numbers, booleans or
  strings as an empty dictionary. `ToJson` writes the entries.
- `JsonSerializable.ToJson` throws `NotSupportedException` for `SerializeILL`. `JsonSerializable.Serialize` throws
  `NotImplementedException` for `SerializeNestedJson`.
- Reading into a `StringBuilder` that is null throws `NullReferenceException`.
- Reading a list of lists, or a dictionary of lists, gives an empty result and logs an error.
- `NaN` and the infinities are written as `NaN` and `Infinity` by `ToJson`, for `float` and `double`. The document
  does not parse.
