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
