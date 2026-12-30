# SmallerJSON benchmark baseline

These are the first recorded results of `Beamable.SmallerJSON.Benchmarks`. They are the reference for later
performance work: run the benchmarks before and after a change, and compare with the tables here.

The numbers are from one machine, so compare runs made on the same machine. What carries over to another machine is
the ratio between two runs, not the times.

## How to run

From the repository root:

```bash
dotnet run -c Release --project smallerjson/Beamable.SmallerJSON.Benchmarks -- --filter '*'
```

That measures the `net8.0` build of the library. To measure the `netstandard2.0` build, which is the code Unity and
`Beamable.Common` run:

```bash
dotnet run -c Release --project smallerjson/Beamable.SmallerJSON.Benchmarks -p:SmallerJsonForceNetStandard=true -- --filter '*'
```

The two builds share an output folder. Delete `smallerjson/Beamable.SmallerJSON.Benchmarks/bin` and `obj` when you
switch from one to the other. The first lines of the output say which build of the library was loaded.

A full run takes about ten minutes. For a quick look while working, pass `short` as the first argument after the two
dashes (`-- short --filter '*Parse*'`); it takes about a tenth of the time and is good enough to see a change of 10%
or more. `--filter` takes the usual BenchmarkDotNet patterns.

The benchmarks run inside the benchmark process (`InProcessEmitToolchain`), on the .NET 8 runtime.

## What is measured

"Small" is one inventory item, about 500 bytes of JSON: the size of a typical request body. "Large" is an inventory of
500 such items, about 250 KB. One item in ten has text with escapes and characters outside ASCII. Run the project with
the argument `sizes` to print the exact numbers.

| Benchmark | What it does |
|---|---|
| `ParseString_*` | `Json.Deserialize(string)` into the untyped tree (`ArrayDict`, `List<object>`). |
| `ParseBytes_*` | `Json.Deserialize(byte[])`. The parser changes the array it is given, so each call first copies the input; the copy is part of the time. |
| `WriteTree_Large` | `Json.Serialize` of the untyped tree. |
| `WriteObject_*` | `Json.Serialize` of typed objects. This is where the type model is used. |
| `ReadObject_*` | `Json.Deserialize<T>` into typed objects: parse, then fill the fields. |
| `WriteString_Plain` | `Json.Serialize` of one string of 9,000 characters with nothing to escape. |
| `WriteString_Escaped` | The same with a quote, a line break, a tab and a non-ASCII character in every sentence. |
| `BuildModel_Cold` | Build the type model of one type in an empty cache: the cost of the first use of a type. |
| `Prewarm_Cold` | Build the models of a type and everything reachable from it (9 types). |
| `GetModel_Warm` | Ask the cache for a model it already has: the cost of every later use. |
| `GetFieldValue`, `SetFieldValue` | Read and write one `long` field through the model (reflection, with boxing). |

## Results

Recorded on 2026-12-08.

```
BenchmarkDotNet v0.14.0, macOS 26.5.2 [Darwin 25.5.0]
Apple M4 Pro, 14 logical and 14 physical cores
.NET SDK 10.0.100, host .NET 8.0.6, Arm64 RyuJIT AdvSIMD
Toolchain=InProcessEmitToolchain, default job
```

### Current code

Mean time for one call, with the standard deviation. The two builds run the same code today, so they are expected to
be close; the difference in `ReadObject_*` comes from the runtime's own reflection, which the `net8.0` build reaches
through newer APIs.

| Benchmark | netstandard2.0 build | net8.0 build | Allocated |
|---|---:|---:|---:|
| `ParseString_Small` | 1.68 μs ± 13.8 ns | 1.69 μs ± 10.9 ns | 3.7 KB |
| `ParseString_Large` | 854.58 μs ± 3.73 μs | 850.08 μs ± 3.58 μs | 1.32 MB |
| `ParseBytes_Small` | 1.76 μs ± 20.6 ns | 1.72 μs ± 8.5 ns | 4.6 KB |
| `ParseBytes_Large` | 860.07 μs ± 4.05 μs | 854.22 μs ± 2.07 μs | 1.32 MB |
| `WriteTree_Large` | 677.72 μs ± 2.09 μs | 698.16 μs ± 4.42 μs | 832.2 KB |
| `WriteObject_Small` | 1.42 μs ± 6.4 ns | 1.43 μs ± 15.8 ns | 1.6 KB |
| `WriteObject_Large` | 773.83 μs ± 4.41 μs | 774.82 μs ± 5.10 μs | 745.3 KB |
| `ReadObject_Small` | 8.18 μs ± 32.0 ns | 7.66 μs ± 29.0 ns | 9.2 KB |
| `ReadObject_Large` | 4.61 ms ± 13.57 μs | 4.31 ms ± 23.66 μs | 4.02 MB |
| `WriteString_Plain` | 4.39 μs ± 69.3 ns | 4.36 μs ± 14.6 ns | 17.6 KB |
| `WriteString_Escaped` | 9.59 μs ± 47.4 ns | 9.55 μs ± 56.3 ns | 28.2 KB |
| `BuildModel_Cold` | 1.70 μs ± 12.5 ns | 1.70 μs ± 8.9 ns | 4.5 KB |
| `Prewarm_Cold` | 9.67 μs ± 34.9 ns | 9.65 μs ± 28.6 ns | 20.2 KB |
| `GetModel_Warm` | 5.6 ns ± 0.1 ns | 5.6 ns ± 0.0 ns | 0 |
| `GetFieldValue` | 24.6 ns ± 0.1 ns | 24.1 ns ± 0.1 ns | 24 B |
| `SetFieldValue` | 20.9 ns ± 0.1 ns | 20.8 ns ± 0.1 ns | 24 B |

### What the type model and the scanning loops changed

"Before" is commit `134f94a1a`, where SmallerJSON had just moved into its own package and still worked as it always
had. "After" is the code this file was added with. Both are the `netstandard2.0` build, measured in the same session.

| Benchmark | Before | After | Change | Allocated before | Allocated after | Change |
|---|---:|---:|---:|---:|---:|---:|
| `ParseString_Small` | 1.80 μs | 1.68 μs | -7% | 3.7 KB | 3.7 KB | -0% |
| `ParseString_Large` | 970.25 μs | 854.58 μs | -12% | 1.32 MB | 1.32 MB | +0% |
| `ParseBytes_Small` | 1.76 μs | 1.76 μs | -0% | 4.7 KB | 4.6 KB | -0% |
| `ParseBytes_Large` | 888.42 μs | 860.07 μs | -3% | 1.32 MB | 1.32 MB | -0% |
| `WriteTree_Large` | 1.16 ms | 677.72 μs | -41% | 1.59 MB | 832.2 KB | -49% |
| `WriteObject_Small` | 4.28 μs | 1.42 μs | -67% | 9.4 KB | 1.6 KB | -83% |
| `WriteObject_Large` | 3.04 ms | 773.83 μs | -75% | 5.93 MB | 745.3 KB | -88% |
| `ReadObject_Small` | 9.88 μs | 8.18 μs | -17% | 9.5 KB | 9.2 KB | -3% |
| `ReadObject_Large` | 5.37 ms | 4.61 ms | -14% | 4.16 MB | 4.02 MB | -3% |
| `WriteString_Plain` | 9.94 μs | 4.39 μs | -56% | 35.2 KB | 17.6 KB | -50% |
| `WriteString_Escaped` | 14.63 μs | 9.59 μs | -34% | 46.5 KB | 28.2 KB | -40% |

Where the difference comes from:

- **`WriteObject_*`.** Before, writing an object asked reflection for its fields and for two attributes of each field,
  for every object, and built each field in a new `StringBuilder`. Now the fields of a type are looked up once
  (`GetModel_Warm`, a few nanoseconds) and every value is written into the one builder.
- **`WriteString_*`, `WriteTree_Large`.** Before, a string was copied into a `char[]` and appended one character at a
  time. Now runs of characters that need no escape are appended in one call.
- **`ReadObject_*`.** The same field lookup as for writing. Most of the time here is still spent in parsing into the
  untyped tree first, and in setting fields through reflection.
- **`Parse*`.** The parsers now take a run of plain characters in one step. The gain is small because most strings in
  this payload are short.

### Where the time goes now

Notes for whoever picks up the next round of work:

- `ReadObject_Large` takes five times as long as `ParseString_Large` on the same input. The difference is the object
  mapper: `Activator.CreateInstance`, boxing, and `FieldInfo.SetValue` for every field. Compiled accessors
  (`IFieldAccessorFactory`) and reading tokens straight into objects, without the tree in between, are the two
  largest steps left.
- `GetFieldValue` and `SetFieldValue` cost 20 to 25 ns and allocate, because they box. A typed accessor would not.
- Parsing allocates four times the size of the input. Most of that is the tree itself (`ArrayDict`, boxed numbers,
  one string for every value).
- The scanning loops in `JsonScan` handle one element at a time. On long strings a vectorized search would help;
  `WriteString_Plain` is the benchmark to watch.

## Round two: allocations

Recorded on 2026-12-08, same machine. This round added benchmarks and removed allocations in the code that both
builds share; it did not touch the scanning loops.

New benchmarks:

| Benchmark | What it does |
|---|---|
| `ToJson_*`, `FromJson_*` | `JsonSerializable.ToJson` and `FromJson` on the same payload: the path of every generated OpenAPI request and response. |
| `ParseString_Pretty` | The large payload with line breaks and indentation. |
| `ParseString_Numbers`, `WriteTree_Numbers` | 20,000 numbers: half whole, half with a fraction. |
| `ParseString_LongStrings`, `WriteTree_LongStrings` | Sixteen text values of 1 KB to 16 KB with nothing to escape. (In the table of round two they were eight values of 4 KB to 64 KB; see round three.) |
| `Stj_*` | System.Text.Json on the large payload. A point of reference, not a target: it does not follow Unity's field rules and writes different text. |

The numbers below are from short runs (`-- short --filter '*'`) of the `netstandard2.0` build, before and after the
change, in the same session. A short run is good for differences of 10% or more. The `ReadObject_*` numbers are lower
than in the first table above, because the typed conversion was reworked between the two recordings.

| Benchmark | Before | After | Change | Allocated before | Allocated after | Change |
|---|---:|---:|---:|---:|---:|---:|
| `ParseString_Small` | 1.64 μs | 1.06 μs | -35% | 3.7 KB | 1.9 KB | -50% |
| `ParseString_Large` | 829.88 μs | 557.19 μs | -33% | 1.32 MB | 948.2 KB | -30% |
| `ParseString_Pretty` | 1.14 ms | 853.98 μs | -25% | 1.32 MB | 948.2 KB | -30% |
| `ParseString_Numbers` | 2.24 ms | 1.52 ms | -32% | 1.80 MB | 1.75 MB | -3% |
| `ParseString_LongStrings` | 54.85 μs | 54.18 μs | -1% | 304.7 KB | 304.6 KB | -0% |
| `ParseBytes_Small` | 1.68 μs | 1.14 μs | -32% | 4.6 KB | 2.4 KB | -48% |
| `ParseBytes_Large` | 837.90 μs | 563.09 μs | -33% | 1.32 MB | 948.3 KB | -30% |
| `WriteTree_Large` | 674.80 μs | 392.31 μs | -42% | 831.9 KB | 539.7 KB | -35% |
| `WriteTree_Numbers` | 1.49 ms | 1.03 ms | -31% | 1.10 MB | 890.4 KB | -21% |
| `WriteTree_LongStrings` | 83.88 μs | 80.02 μs | -5% | 304.5 KB | 304.1 KB | -0% |
| `WriteObject_Small` | 1.39 μs | 1.14 μs | -18% | 1.6 KB | 1.3 KB | -15% |
| `WriteObject_Large` | 777.12 μs | 599.05 μs | -23% | 745.4 KB | 657.0 KB | -12% |
| `ReadObject_Small` | 2.97 μs | 2.35 μs | -21% | 4.5 KB | 2.7 KB | -41% |
| `ReadObject_Large` | 1.50 ms | 1.26 ms | -16% | 1.73 MB | 1.32 MB | -24% |
| `ToJson_Small` | 856.6 ns | 790 ns | -8% | 1.2 KB | 1.1 KB | -5% |
| `ToJson_Large` | 450.26 μs | 410.79 μs | -9% | 585.2 KB | 554.6 KB | -5% |
| `FromJson_Small` | 2.23 μs | 1.52 μs | -32% | 4.3 KB | 2.5 KB | -43% |
| `FromJson_Large` | 1.20 ms | 856.20 μs | -28% | 1.63 MB | 1.24 MB | -24% |
| `WriteString_Plain` | 4.54 μs | 4.35 μs | -4% | 17.6 KB | 17.6 KB | +0% |
| `WriteString_Escaped` | 9.61 μs | 8.76 μs | -9% | 28.2 KB | 21.9 KB | -22% |

For reference, System.Text.Json on the same large payload, same session: `Stj_ParseNode_Large` 496 μs / 601.6 KB,
`Stj_ReadObject_Large` 676 μs / 724.7 KB, `Stj_WriteObject_Large` 470 μs / 488.0 KB.

Where the difference comes from:

- **`Parse*`, `FromJson_*`, `ReadObject_*`.** Whole numbers of up to 18 digits, and numbers with a fraction of up to
  15 digits, are read straight from the input, without a string for their text. `true`, `false` and the whole numbers
  from -1 to 255 share one box each. The members of an object and the elements of an array are collected on a stack
  that is kept for each thread, and the object or list is then made at its exact size. Object keys come from a table
  that is kept from one parse to the next, so a document with the keys of the one before allocates none.
- **`WriteTree_*`.** An `ArrayDict` is written by index. Before, each object cost a copy of its keys and a search for
  the value of every key. Whole numbers are written without a string in between.
- **`WriteObject_*`, `ToJson_*`, `WriteString_Escaped`.** The same number writing, and `\uXXXX` without a string.

What is left, in the order it is planned:

- `ParseString_Numbers` still allocates as much as before: the numbers with 16 or 17 digits go the old way, and every
  number that is not small gets its own box. The `net8.0` build can read those from a span.
- `*_LongStrings`, `WriteString_Plain` and `ParseString_Pretty` are the benchmarks for the scanning loops, which
  still take one element at a time.
- `ReadObject_Large` and `FromJson_Large` still build the whole tree first.

## Round three: the scanning loops

Recorded on 2026-12-08, same machine, short runs.

The searches inside strings (`JsonScan`) now look at more than one character in a step:

- The portable build, which is the code Unity compiles, reads four characters (or eight bytes) as one 64-bit number
  and tests them together. This needs `unsafe`, which the project file and `SmallerJSON.asmdef` now allow.
- The `net8.0` build uses the vectorized searches of the runtime (`IndexOfAny`, `SearchValues`), and reads and writes
  the numbers that are not simple through spans, without a string for their text.

Both look at the first eight characters one by one, because most strings in a document end within those.

The long-string payload was made smaller for this round. With values of 64 KB every parse put strings on the large
object heap, and the collections of that heap moved the result by more than the code under test did.

The scan-heavy benchmarks, measured in one session. "Before" is the portable build with the scanning loops of round
two.

| Benchmark | Before | Portable build | Change | `net8.0` build | Change |
|---|---:|---:|---:|---:|---:|
| `ParseString_LongStrings` | 32.26 μs | 18.06 μs | -44% | 10.81 μs | -66% |
| `WriteTree_LongStrings` | 50.39 μs | 28.80 μs | -43% | 15.53 μs | -69% |
| `WriteString_Plain` | 4.39 μs | 2.35 μs | -46% | 1.23 μs | -72% |
| `WriteString_Escaped` | 8.62 μs | 9.75 μs | +13% | 8.94 μs | +4% |
| `ParseString_Pretty` | 834.62 μs | 870.59 μs | +4% | 715.61 μs | -14% |

The benchmarks of ordinary documents (`ParseString_Small`, `ParseString_Large`, `WriteTree_Large`, `ToJson_*`,
`FromJson_*`) did not move by more than a short run can show, in either build. Their strings are short.

The numbers, `net8.0` build against round two:

| Benchmark | Round two | `net8.0` build | Allocated in round two | Allocated now |
|---|---:|---:|---:|---:|
| `ParseString_Numbers` | 1.52 ms | 1.29 ms | 1.75 MB | 1.50 MB |
| `WriteTree_Numbers` | 1.03 ms | 990.94 μs | 869.5 KB | 403.0 KB |
| `ToJson_Large` | 410.79 μs | 407.60 μs | 541.6 KB | 488.9 KB |
| `WriteObject_Large` | 599.05 μs | 597.45 μs | 641.6 KB | 588.9 KB |

Notes:

- `WriteString_Escaped` has something to escape every dozen characters. Each search is then over before it has read
  a word, and what is left is the cost of calling a larger method: about a nanosecond for each search. Text like that
  is rare; text like `WriteString_Plain` is the usual case.
- `ParseString_Pretty` gains only in the `net8.0` build. The portable build still skips whitespace one character at a
  time: a test for "all four are whitespace" on a 64-bit number costs more than it saves on runs of this length.
- Not yet measured in Unity. On IL2CPP and Mono the gain of the portable loops may differ from what RyuJIT shows
  here. The loops read words only from aligned addresses, so no platform should object to them, but that has not
  been run on an ARMv7 device or in a WebGL build.

## Round four: typed reads and writes

Two changes, both for `Json.Deserialize<T>` and `Json.Serialize` of plain classes:

- **Reading in one pass (both builds).** `Json.Deserialize<T>` no longer builds the tree of dictionaries and lists
  first. An object, a list, an array or a dictionary with string keys is filled while its text is read. A value of
  any other kind (a field of type `object`, a type with a converter, a type whose fields have former names) is still
  parsed into a tree and converted from there. When the one-pass reading throws, the document is read again the old
  way, so a broken document gives what it always gave.
- **Compiled field access (`net8.0` build only, and only where the runtime can compile code).** A field is read and
  written through reflection for its first 64 uses and through a compiled delegate after that. Number and boolean
  fields are written to the output without a box. Unity keeps reflection: IL2CPP cannot compile at run time.

Also cached for both builds: the generic arguments of a list or dictionary type, whether a type has a default
constructor, and the constructor of a semantic type.

"Before" is round three. The machine was about 10% slower in this session than in the last one (see the unchanged
`ToJson_Large` and `FromJson_Large` rows), so the gains below are a little understated.

| Benchmark | Before | Portable build | Change | `net8.0` build | Change |
|---|---:|---:|---:|---:|---:|
| `ReadObject_Small` | 2.41 μs | 1.91 μs | -21% | 1.55 μs | -39% |
| `ReadObject_Large` | 1.26 ms | 955.36 μs | -24% | 769.33 μs | -41% |
| `WriteObject_Small` | 1.15 μs | 1.23 μs | +7% | 689.96 ns | -39% |
| `WriteObject_Large` | 584.33 μs | 654.58 μs | +12% | 379.40 μs | -36% |
| `GetFieldValue` | 24.18 ns | 26.16 ns | +8% | 4.72 ns | -80% |
| `SetFieldValue` | 21.95 ns | 22.68 ns | +3% | 5.96 ns | -78% |
| `ToJson_Large` (unchanged code) | 393.47 μs | 453.87 μs | +15% | 468.16 μs | +15% |
| `FromJson_Large` (unchanged code) | 873.72 μs | 943.50 μs | +8% | 937.61 μs | +12% |

Allocated, the same in both builds unless noted:

| Benchmark | Before | Now |
|---|---:|---:|
| `ReadObject_Small` | 2720 B | 1552 B |
| `ReadObject_Large` | 1.38 MB | 795.3 KB |
| `WriteObject_Small` (`net8.0`) | 1248 B | 1008 B |
| `WriteObject_Large` (`net8.0`) | 617.5 KB | 497.2 KB |

For scale, `System.Text.Json` in the same session: reading the large object 746.97 μs and 742.1 KB, writing it
529.70 μs and 499.4 KB.

Notes:

- The portable rows for writing and for field access did not change in code; their plus signs are the slower
  session.
- `GetFieldValue` and `SetFieldValue` still allocate 24 B: the benchmark asks for the value as an `object`. The
  serializer's own path for numbers does not.
- `FromJson` and `ToJson` (the `JsonSerializable` streams) are not touched by this round. `FromJson` is the subject
  of round five.
- Found while testing: a colon where an array expects a value (`[1,:]`) was read forever, one null after another,
  until memory ran out. That was so before this work too. Both parsers now give up on such an array as on any other
  broken text.
- Not yet measured in Unity.

## Round five: `FromJson` without the tree

`JsonSerializable.FromJson<T>` and `FromJsonArray<T>` no longer build the tree of dictionaries and lists. The
document is read onto a `JsonTape`: a flat list that notes, for each value, what it is and where it is in the text.
The tape is one array of numbers, kept for each thread and used again by the next document.

`LoadStream` reads from the tape directly:

- a number is read from the text into the field, without a box;
- a string is made only when it is asked for, and a member nobody asks for costs nothing more than its place on the
  tape;
- a nested object, a list or an array of serializable objects is read where it is;
- members are found by comparing the name with the text, starting after the member that was found last, so a
  class that asks for its members in the order of the document finds each one at once.

Everything else gets the value it always got: for a dictionary field, a merge by id, a factory, an object marked as
partial, a Unity type, a date or a value of an unexpected kind, that one member is made into its dictionary or list,
and the old code reads it. `LoadStream.Init(IDictionary, ...)` and everything that starts from a dictionary is
unchanged.

"Before" is round four, measured in the same hour.

| Benchmark | Before | Portable build | Change | `net8.0` build | Change |
|---|---:|---:|---:|---:|---:|
| `FromJson_Small` | 1.70 μs | 1.22 μs | -28% | 1.32 μs | -22% |
| `FromJson_Large` | 943.50 μs | 613.20 μs | -35% | 639.71 μs | -32% |

| Benchmark | Allocated before | Allocated now |
|---|---:|---:|
| `FromJson_Small` | 2552 B | 1.41 KB |
| `FromJson_Large` | 1.27 MB | 724.4 KB |

For scale, in the same session: `ParseString_Large`, which only builds the tree for the same text, takes 545.91 μs
and 948.2 KB, so the typed object now costs about what the tree alone does and takes less memory. `System.Text.Json`
reads the same object in 696.20 μs and 724.7 KB.

Notes:

- What is left of the allocation is the result itself and one box for each element of an array or list of numbers,
  which `SerializeArray` and `SerializeList` have always made.
- `LoadStream.curDict` is null while a stream reads from a tape. Nothing in this repository reads that field from
  outside the stream; code that does would have to use `GetValue` or `HasKey`, which work in both cases.
- Not yet measured in Unity.
