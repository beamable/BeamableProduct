# SmallerJSON: `main`, the package branch and the performance branch

Three versions of the library, measured with the same scenarios in a .NET process (what a C# microservice runs) and
in a built Unity player (what a game runs).

| Name here | Branch | Commit | What it is |
|---|---|---|---|
| main | `main` | `d7c0bc520` | The library as source files inside Beamable.Common. |
| package | `feature/smallerjson-package` | `ff92a2da8` | The library as its own package, with new features, before any speed work. |
| perf | `feature/smallerjson-perf-pass` | `8b0911dc9` | The package after the performance work. |

Measured on 2026-12-08 on one machine (Apple M4 Pro, macOS). The results below describe the commits listed above.

## Summary

Change of perf against main. Negative is better.

| What a caller does | .NET 8 time | .NET 8 memory | Unity (Mono) time | Unity memory |
|---|---:|---:|---:|---:|
| Parse a response into the untyped tree (`Parse_Large`) | -38% | -30% | -30% | -30% |
| Read a response into a generated model (`FromJson_Large`) | -45% | -57% | -41% | -58% |
| Write a generated model as a request body (`ToJson_Large`) | -24% | -14% | -7% | -13% |
| Read a plain class through reflection (`ReadObject_Large`) | -86% | -82% | -87% | -92% |
| Write a plain class through reflection (`WriteObject_Large`) | -87% | -92% | -85% | -95% |
| Write the untyped tree (`WriteTree_Large`) | -59% | -70% | -42% | -73% |
| Parse long strings (`Parse_LongStrings`) | -93% | 0% | -68% | 0% |
| Parse numbers (`Parse_Numbers`) | -60% | -64% | -56% | -64% |

What the numbers say:

- **perf is faster than main and than package in every scenario, in both environments.** It allocates less in every
  scenario except the ones where the result is nothing but large strings, which cost what they cost.
- **The package branch on its own changed speed in three places**: reading and writing plain classes through
  reflection (3 to 5 times faster than main, from its cached type model), writing a tree (half the memory), and long
  strings (its scanning loops). Parsing, `FromJson` and `ToJson` are the same code as on main: in Unity they measure
  the same, and on .NET they are 2% to 12% faster only because the package ships a `net8.0` build where main ships
  `netstandard2.0`. Everything else in the perf column comes from the performance branch.
- **The paths every SDK call takes** (`Parse`, `FromJson`, `ToJson`) gain 30% to 45% in time and 30% to 58% in
  memory when reading, and 7% to 24% when writing. Writing gains least: `ToJson` was already close to the size of its
  output.
- **Unity is 3 to 8 times slower than .NET 8 on the same code and the same machine**, in all three versions. That is
  Mono's JIT against RyuJIT. The relative gain of perf is about the same in both, a little smaller in Unity, because
  Unity gets the portable code (word-at-a-time loops, reflection) and .NET gets the `net8.0` build (vectorized loops,
  compiled field access).
- **Two things hardly moved in Unity**: `WriteTree_Numbers` (-3%), where Mono's formatting of a `double` is nearly
  all of the time, and `ToJson` (-7%).
- **Unity 7 (alpha, CoreCLR) is a different story**, told in its own section below: it runs every version at the
  speed of .NET 10, and the perf branch needs a fix to compile there.
- Unity 2021.3 and Unity 6 give the same numbers within a few percent. .NET 10 is faster than .NET 8 for every
  version, and the gaps between the versions stay about the same.

## After the review (2026-12-15)

The tables in this document describe commit `8b0911dc9`. The branch changed after that: fixes before the review, and
the changes the review of the pull request asked for (one dictionary for each object of a document, `Populate` at
every depth, a nesting limit, a linear check for repeated keys). This section says what those changes cost and what
the tables above leave out. It was measured on the same machine in a session of its own, on .NET 10 only; the Unity
players were not built again.

**What the review changes cost.** `e3df33f23` is the commit that was reviewed. Times are the median, memory is
allocated per call.

| Scenario | reviewed | now | time | reviewed | now | memory |
|---|---:|---:|---:|---:|---:|---:|
| `Parse_Large` | 514.2 μs | 520.3 μs | +1% | 995.1 KB | 995.1 KB | 0% |
| `Parse_Numbers` | 206.6 μs | 202.6 μs | -2% | 312.7 KB | 312.7 KB | 0% |
| `FromJson_Small` | 1.23 μs | 1.26 μs | +3% | 1.7 KB | 1.8 KB | +9% |
| `FromJson_Medium` | 22.9 μs | 23.7 μs | +4% | 35.2 KB | 36.5 KB | +4% |
| `FromJson_Large` | 601.2 μs | 634.5 μs | +6% | 869.0 KB | 892.8 KB | +3% |
| `ReadObject_Large` | 722.3 μs | 710.3 μs | -2% | 796.1 KB | 796.2 KB | 0% |
| `ToJson_Large` | 338.3 μs | 344.7 μs | +2% | 500.3 KB | 500.3 KB | 0% |
| `WriteObject_Large` | 281.6 μs | 282.6 μs | 0% | 485.6 KB | 485.6 KB | 0% |
| `WriteTree_Large` | 295.0 μs | 289.3 μs | -2% | 485.6 KB | 485.6 KB | 0% |
| `ContentEntries250_Read` | 151.3 μs | 139.6 μs | -8% | 311.9 KB | 259.5 KB | -17% |
| `Svc_Request_Typical` | 65.8 μs | 64.9 μs | -1% | 123.5 KB | 125.7 KB | +2% |
| `Svc_Request_Heavy` | 675.9 μs | 679.7 μs | +1% | 1.00 MB | 1.02 MB | +2% |

- Parsing and writing are where they were. Differences of one or two percent are what a second run changes.
- **`FromJson` pays for the one fix that touches its path**: 3% to 6% in time, 3% to 9% in memory. A load stream
  now keeps the dictionary it hands out for each object, so that a serializer which changes one sees the change
  through every other reference, as on main. Against main, `FromJson_Large` is at -43% time and -47% memory
  (1116.6 μs and 1673.9 KB on main).
- Reading 250 content definitions got faster and lighter. Most likely that is the stream no longer parsing an
  object a second time when a serializer asks for a value with `GetValue`, as `SerializeEnum` does.
- A whole request is unchanged in time and allocates 2% more.

**The summary above is too good for two rows, and has been since before the review.** Between `8b0911dc9` and the
reviewed commit, fixes made the tree and the stream read allocate more. With today's numbers against main, on
.NET 10:

| | in the summary | now |
|---|---:|---:|
| `Parse_Large`, memory | -30% | **-26.4%** (995.1 KB against 1.32 MB) |
| `FromJson_Large`, memory | -57% | **-47%** (892.8 KB against 1673.9 KB) |
| `FromJson_Large`, time | -45% | -43% |

So untyped parsing is short of a 30% cut in allocation: -26.4% on .NET, which is also what the reviewer measured
on an i7-13700HX, with an estimated -25.5% on Mono there. What is left is the tree itself: an `ArrayDict` with its
two arrays for each object, and a box for each number. Reading into a generated model is past 30%.

**Writing a tree for the first time.** `WriteTree_Large` writes the same tree again and again. The first write of an
`ArrayDict` checks whether a key is there twice, and keeps the answer, so the rows above measure writes after that
check. Two scenarios parse a new tree for every write; the parse of the same document is measured next to them and
taken away:

| First write of a new tree | main | reviewed | now | now against main |
|---|---:|---:|---:|---:|
| 500 items (`WriteTree_Fresh_Large` less `Parse_Large`) | 0.67 ms | | 0.39 ms | -43% |
| One object with 4096 keys (`WriteTree_Fresh_WideObject` less `Parse_WideObject`) | 10.29 ms | 10.00 ms | 0.31 ms | 33 times faster |
| The same 500 items, written before (`WriteTree_Large`) | 0.60 ms | | 0.27 ms | -55% |

At the reviewed commit the first write of a wide object compared every key with every other key, as main does on
every write. It now uses a set above 16 keys, and a tree that comes from a `JsonTape` knows the answer already. The
set costs memory on that first write: 744 KB for parse and write of the 4096 keys, against 429 KB at the reviewed
commit and 938 KB on main.

**Not measured.** The payload of these benchmarks has not been run on Android with IL2CPP, or in a WebGL player.
The builds for those platforms pass. Until those runs exist, the Unity columns of this document stand for Mono on a
desktop only.

## Unity 7 (CoreCLR, .NET 10)

Unity 7000.0.0a23 is an alpha. Its desktop player has no Mono: it runs scripts on CoreCLR, here .NET 10.0.10. It is
a category of its own, because three things are different from every Unity before it.

Change of perf against main, with the Mono player of Unity 6 beside it for scale:

| Scenario | Unity 6 (Mono), main | Unity 7, main | Unity 7, perf | Unity 7: perf vs main | perf: Unity 7 vs Unity 6 |
|---|---:|---:|---:|---:|---:|
| `Parse_Large` | 2.90 ms | 880.25 μs | 548.61 μs | -38% | 3.8 times faster |
| `FromJson_Large` | 4.21 ms | 1.13 ms | 618.65 μs | -45% | 4.0 times faster |
| `ToJson_Large` | 2.26 ms | 503.58 μs | 353.31 μs | -30% | 6.0 times faster |
| `ReadObject_Large` | 43.81 ms | 3.02 ms | 668.73 μs | -78% | 8.2 times faster |
| `WriteObject_Large` | 18.69 ms | 2.54 ms | 316.44 μs | -88% | 9.5 times faster |
| `WriteTree_Numbers` | 3.59 ms | 691.49 μs | 346.01 μs | -50% | 10.0 times faster |
| `Parse_LongStrings` | 341.90 μs | 239.28 μs | 19.57 μs | -92% | 5.8 times faster |

- **Unity 7 gives a game roughly the speed of a .NET 10 process.** Every version of the library runs 3 to 14 times
  faster in the Unity 7 player than in the Mono player of Unity 6, with one exception: writing long strings with
  perf, which is only 1.3 times faster. Reading is within a few percent of the .NET 10 column of the microservice
  run. Writing a large document is 10% to 25% slower than there, and `WriteTree_LongStrings` with perf takes 90 μs
  against 18 μs: making one large string seems to cost more in the player. That was not looked into.
- **The change of runtime is worth more than the change in the library.** main on Unity 7 beats perf on Mono in
  every scenario except the two with long strings.
- **The gain of perf over main is the same as on .NET**: 34% to 45% on parsing and `FromJson`, about 80% on
  reflection, and the same memory numbers as the .NET tables to the byte.
- **The perf branch at `8b0911dc9` does not compile in Unity 7 as it is copied to Unity.** Unity 7 defines
  `NET8_0_OR_GREATER`. The shared code then leaves out its portable loops and expects the ones in the `Modern`
  folder, which was not copied to Unity (errors such as `'JsonScan' does not contain a definition for
  'IndexOfQuoteOrBackslash'`). The package branch compiles, because it has no such split yet.
  **Fixed after these measurements**, in the working tree and not yet committed: the `Modern` folder is copied to
  Unity, and each of its files is wrapped in `#if NET8_0_OR_GREATER`. With that, the same source builds and runs in
  Unity 7 (with the numbers of the perf column: `Parse_Large` 543.75 μs, `FromJson_Large` 616.25 μs), in Unity 6 and
  in Unity 2021.3 (where the folder compiles to nothing and the numbers are those of the Mono tables).
- **Both ways out were measured** (second table in the full results). With `Modern`, Unity 7 gets the vectorized
  loops and compiled field access: that is the perf column above. With the portable code kept, parsing and `FromJson`
  are the same within noise, and what is lost is writing plain classes (`WriteObject_Large` 536.66 μs against
  316.44 μs), long strings, indented documents and numbers when writing (9% to 41%). So `Modern` is worth copying,
  but the portable code is already most of the way there on this runtime.
- **A build setting to watch.** Built from the command line, the alpha compiled the scripts as debug code (JIT
  optimizations off) although the build was not a development build, and the player was then slower than Mono at
  parsing (3.68 ms for `Parse_Large` on main). The numbers here are from a build that sets
  `CompilationPipeline.codeOptimization` to `Release` first. A real project on this alpha should check the same.

## A microservice request

The scenarios above are single calls of the library. A microservice request is a chain of JSON steps, and
SmallerJSON does only some of them. This part replays that chain in one process, with the same library for each
step as the microservice uses, to answer what a request gains.

| Step of one request | Library | Where in the microservice |
|---|---|---|
| Parse the incoming message, read the envelope, clone body and headers | System.Text.Json | `EasyWebSocket.cs`, `RequestContextExtensions.cs` |
| Headers to a dictionary | Newtonsoft | `MicroserviceRequestContext.cs` |
| Cut the `payload` array into arguments | System.Text.Json | `ParameterProviders.cs` |
| A `string` argument | **SmallerJSON** | `ServiceMethodHelper.DeserializeStringParameter` |
| Any other argument | Newtonsoft | `ServiceMethodHelper.cs` |
| Backend call, body: generated client | **SmallerJSON** (`JsonSerializable.ToJson`) | `OpenApi/*.gs.cs` |
| Backend call, body: hand-written API, and `{}` for every GET | Newtonsoft | `MicroserviceRequester.cs` |
| Backend call, envelope | **SmallerJSON** (`Json.Serialize` of an `ArrayDict`) | `MicroserviceRequester.cs` |
| Backend reply: parse the message, clone the body, body back to a string | System.Text.Json | as the first row |
| Backend reply to a type: generated client | **SmallerJSON** (`JsonSerializable.FromJson`) | `*Common.gs.cs` |
| Backend reply to a type: hand-written API | Newtonsoft | `MicroserviceRequester.cs` |
| Response of the callable | Newtonsoft | `ResponseSerializer.cs` |

The replayed request is "grant a reward": a call from a client with a string and a class as arguments, then
three calls to the backend (read the inventory and update it through the generated client, read stats through
the hand-written API), then the response. Two sizes: **Typical**, 40 items, an inventory reply of 8 KB; and
**Heavy**, 500 items, 101 KB. Every version produces the same bytes: one hash over all messages a request sends
is equal for main, package and perf.

Four versions are compared here. main, package and perf are the three versions of the library, each with the
service as it is on main. **perf + lean requester** is perf with the service change of commit `fb79aed35`
("read only the envelope of a websocket message"): the envelope is read with `Utf8JsonReader`, the body stays a
slice of the received bytes, and a reply of the backend is parsed once, by its own parser. The replay follows that
code when `COMPARE_SINGLE_PARSE=1`.

**The service change is not part of this branch.** It is in a pull request of its own, stacked on this one
(`feature/microservice-envelope-single-parse`), because it changes the microservice and not the library. So the
gain of this branch is the **perf** column, and the **perf + lean requester** column is what the two give together.
The replay stays here because most of what it measures is the library.

perf is this branch as of 2026-12-09 (`afdff7b61`), not the commit of the library tables further down. main, perf
and perf + lean requester were measured in one session; the package numbers are from a session a few hours
earlier on the same machine.

A page that explains every scenario of this report, with the places in the SDK that do the same work, is in
[COMPARISON.html](COMPARISON.html) (made by `compare/make-page.py`).

### What a request gains

.NET 10, one request on one thread (`Svc_Request_*`), and the steps of SmallerJSON alone (`Svc_SJOnly_*`):

| | main | package | perf | perf + lean requester | perf vs main | both vs main |
|---|---:|---:|---:|---:|---:|---:|
| Typical request, time | 78.1 μs | 71.4 μs | 65.7 μs | 60.9 μs | -16% | **-22%** |
| Typical request, allocated | 160.9 KB | 159.1 KB | 123.5 KB | 93.8 KB | -23% | **-42%** |
| of the time, SmallerJSON | 38.5 μs | 35.2 μs | 28.7 μs | 30.0 μs | -26% | |
| Heavy request, time | 830 μs | 772 μs | 692 μs | 558 μs | -17% | **-33%** |
| Heavy request, allocated | 1.38 MB | 1.38 MB | 1.00 MB | 713 KB | -27% | **-50%** |
| of the time, SmallerJSON | 431 μs | 401 μs | 323 μs | 333 μs | -25% | |

- **SmallerJSON is about half of the JSON work of this request on main** (38.5 of 78.1 μs). The other half is
  System.Text.Json and Newtonsoft. So a quarter less in the library is about a sixth less for the request.
- **The requester change is worth as much again, and more for large replies.** On main the service parses every
  backend reply whole, clones the body, turns it back into a string and parses that again. Reading only the
  envelope takes the Heavy request from 692 to 558 μs and from 1.00 MB to 713 KB. Both changes together halve
  what a Heavy request allocates.
- **Almost all of it is one step: a backend call with a large reply** (`Svc_InventoryGet`: 64.5 μs on main,
  54.2 with perf, 47.0 with both). The stats call and the response do not change with the library.
- **Receiving the call of a client is not faster with the lean requester**, and on .NET 8 it is 11% slower
  (3.60 to 3.99 μs): a client call needs its body as a parsed element anyway, so nothing is saved there and the
  headers are parsed on their own. This is 0.4 μs in a request of 64.

### Under load

The same request, started at a fixed rate on the thread pool, with 5 ms of waiting after each backend call (so
15 ms in every request), in a process told it has 2 processors. .NET 10, 20 seconds per run, median of 3 runs.

- **At a moderate rate, latency is the same in every version.** Typical at 200, 500 and 1000 requests per
  second: a median of 15 to 17 ms and a 99th percentile of 17 to 22 ms, nearly all of it the 15 ms of waiting.
- **What changes is memory and time in collections.** Heavy at 500 requests per second: the process is paused
  for 388 ms per 1000 requests on main, 206 ms with perf and 144 ms with both (-63%). With the server collector:
  128, 89 and 59 ms.
- **Headroom is where the versions part.** As fast as possible on 2 processors: Typical 22,900 requests per
  second on main, 27,000 with perf (+18%), 31,800 with both (+39%). Heavy: 1,490, 2,170 (+46%) and 2,750 (+84%).
  The Heavy request is limited by collections of large objects, so less allocation raises its ceiling more than
  the time per call suggests.
- **Near the limit the difference is large, and it is the limit that makes it so.** Heavy at 1000 requests per
  second is past what main can do on 2 processors: its three runs gave a median latency of 0.4, 1.4 and 2.5
  seconds. perf held 20 ms in all three and perf + lean requester 19 ms. This says they have more room, not that
  they are a hundred times faster.

### Limits of this part

- A replay, not a running service: no socket, no compression (the service compresses messages of 200 bytes and
  more), no logging, no telemetry, and none of the callable's own work. Each of these makes the share of
  SmallerJSON in a real request smaller than the half measured here.
- The lean requester is measured through the replay's copy of its code (`ReadEnvelopeOnly` in
  `compare/DotNet/Microservice/ServiceRequest.cs`), not through the service. The copy leaves out the checks for a
  malformed message. The receive loop of the service changed in the same commit (a pooled array in place of a
  `MemoryStream`); that part is not in the replay.
- One request shape. A service that mostly calls hand-written APIs (stats, leaderboards, mail) gains little from
  the library, since those go through Newtonsoft; the requester change helps them too (`Svc_Stats`, -9%).
- Content objects are parsed by SmallerJSON too, but the service caches them, so they are not in the request.
- Newtonsoft runs with a fields-only contract resolver written for the harness, not the service's settings with
  their converters for Beamable types.
- The load runs are on one desktop machine with the processor count set by `DOTNET_PROCESSOR_COUNT=2`, which is
  not a container limit. The simulated wait is `Task.Delay(5)`.
- In the load runs, allocated bytes per request include about 1 KB for starting the request.

To run it again (`<work dir>` holds the checkouts `wt-main`, `wt-package`, `wt-perf` and `wt-single`, the last
two the same checkout):

```bash
COMPARE_ONLY=Svc_ smallerjson/benchmarks/compare/run-dotnet.sh <work dir> net10.0 main package perf single
```

```bash
smallerjson/benchmarks/compare/run-load.sh <work dir> net10.0 main package perf single
```

```bash
python3 smallerjson/benchmarks/compare/aggregate.py <work dir>
```

### Full results of the microservice request

#### .NET (.NET 8.0.6 (8.0.624.26715), Apple M4 Pro): time, then allocated per call

| Scenario | main | package | perf | perf + lean requester | perf + lean requester vs main | perf vs package | main | package | perf | perf + lean requester | perf + lean requester vs main |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `Svc_Request_Typical` | 82.65 μs | 80.58 μs | 73.12 μs | 63.57 μs | -23% | -9% | 160.8 KB | 159.1 KB | 123.5 KB | 93.8 KB | -42% |
| `Svc_SJOnly_Typical` | 42.91 μs | 40.53 μs | 32.02 μs | 32.08 μs | -25% | -21% | 82.2 KB | 80.6 KB | 44.8 KB | 44.8 KB | -45% |
| `Svc_Request_Heavy` | 885.85 μs | 868.84 μs | 739.43 μs | 594.24 μs | -33% | -15% | 1.38 MB | 1.38 MB | 1.00 MB | 713.4 KB | -50% |
| `Svc_SJOnly_Heavy` | 480.67 μs | 454.39 μs | 352.07 μs | 356.38 μs | -26% | -23% | 861.1 KB | 859.5 KB | 472.0 KB | 472.0 KB | -45% |
| `Svc_Inbound` | 3.60 μs | 3.58 μs | 3.59 μs | 3.99 μs | +11% | +1% | 10.4 KB | 10.4 KB | 10.2 KB | 10.0 KB | -4% |
| `Svc_InventoryGet` | 67.77 μs | 65.97 μs | 57.39 μs | 49.53 μs | -27% | -13% | 124.1 KB | 123.7 KB | 88.9 KB | 61.4 KB | -50% |
| `Svc_InventoryPut` | 1.85 μs | 1.64 μs | 1.49 μs | 1.31 μs | -29% | -9% | 4.9 KB | 4.1 KB | 3.6 KB | 3.2 KB | -35% |
| `Svc_Stats` | 7.13 μs | 7.06 μs | 7.20 μs | 6.70 μs | -6% | +2% | 18.5 KB | 18.0 KB | 17.8 KB | 16.2 KB | -13% |
| `Svc_Response` | 610 ns | 610 ns | 610 ns | 607 ns | -1% | -0% | 2.2 KB | 2.2 KB | 2.2 KB | 2.2 KB | +0% |

#### .NET (.NET 10.0.0 (10.0.25.52411), Apple M4 Pro): time, then allocated per call

| Scenario | main | package | perf | perf + lean requester | perf + lean requester vs main | perf vs package | main | package | perf | perf + lean requester | perf + lean requester vs main |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `Svc_Request_Typical` | 78.09 μs | 71.36 μs | 65.74 μs | 60.94 μs | -22% | -8% | 160.9 KB | 159.1 KB | 123.5 KB | 93.8 KB | -42% |
| `Svc_SJOnly_Typical` | 38.50 μs | 35.20 μs | 28.65 μs | 30.03 μs | -22% | -19% | 82.2 KB | 80.5 KB | 44.8 KB | 44.8 KB | -45% |
| `Svc_Request_Heavy` | 829.50 μs | 772.30 μs | 691.58 μs | 558.49 μs | -33% | -10% | 1.38 MB | 1.38 MB | 1.00 MB | 713.4 KB | -50% |
| `Svc_SJOnly_Heavy` | 430.63 μs | 400.97 μs | 323.27 μs | 332.52 μs | -23% | -19% | 861.1 KB | 859.4 KB | 472.0 KB | 472.0 KB | -45% |
| `Svc_Inbound` | 3.42 μs | 3.18 μs | 3.27 μs | 3.49 μs | +2% | +3% | 10.4 KB | 10.4 KB | 10.2 KB | 10.0 KB | -4% |
| `Svc_InventoryGet` | 64.49 μs | 59.64 μs | 54.22 μs | 46.96 μs | -27% | -9% | 124.1 KB | 123.7 KB | 88.9 KB | 61.5 KB | -50% |
| `Svc_InventoryPut` | 1.74 μs | 1.39 μs | 1.33 μs | 1.20 μs | -31% | -4% | 4.9 KB | 4.1 KB | 3.5 KB | 3.2 KB | -35% |
| `Svc_Stats` | 6.36 μs | 5.92 μs | 5.99 μs | 5.79 μs | -9% | +1% | 18.5 KB | 18.0 KB | 17.9 KB | 16.2 KB | -13% |
| `Svc_Response` | 563 ns | 537 ns | 546 ns | 569 ns | +1% | +2% | 2.3 KB | 2.3 KB | 2.3 KB | 2.3 KB | +0% |

#### Load, .NET 10.0.0, 2 processors, median of 3 runs

At a fixed rate, with 5 ms of waiting after each of the three backend calls (15 ms in every request). Median latency:

| Request | Rate | GC | main | package | perf | perf + lean requester |
|---|---:|---|---:|---:|---:|---:|
| Typical | 200/s | workstation | 16.5 ms | 16.6 ms | 16.6 ms | 16.7 ms |
| Typical | 500/s | workstation | 15.3 ms | 15.2 ms | 15.5 ms | 15.4 ms |
| Typical | 1000/s | workstation | 15.6 ms | 15.2 ms | 15.4 ms | 15.6 ms |
| Heavy | 500/s | server | 16.6 ms | 16.3 ms | 15.9 ms | 15.9 ms |
| Heavy | 200/s | workstation | 17.4 ms | 18.1 ms | 17.0 ms | 16.9 ms |
| Heavy | 500/s | workstation | 17.8 ms | 17.1 ms | 16.3 ms | 16.1 ms |
| Heavy | 1000/s | workstation | 1357.7 ms | 47.5 ms | 20.0 ms | 18.9 ms |

99th percentile of latency:

| Request | Rate | GC | main | package | perf | perf + lean requester |
|---|---:|---|---:|---:|---:|---:|
| Typical | 200/s | workstation | 21.6 ms | 19.3 ms | 21.2 ms | 21.3 ms |
| Typical | 500/s | workstation | 18.0 ms | 17.5 ms | 16.9 ms | 17.4 ms |
| Typical | 1000/s | workstation | 17.2 ms | 17.1 ms | 17.1 ms | 16.9 ms |
| Heavy | 500/s | server | 22.7 ms | 22.2 ms | 18.8 ms | 18.7 ms |
| Heavy | 200/s | workstation | 20.3 ms | 21.5 ms | 19.3 ms | 20.1 ms |
| Heavy | 500/s | workstation | 24.0 ms | 22.8 ms | 20.1 ms | 19.0 ms |
| Heavy | 1000/s | workstation | 3385.5 ms | 164.0 ms | 29.2 ms | 27.5 ms |

Allocated per request:

| Request | Rate | GC | main | package | perf | perf + lean requester | perf + lean requester vs main |
|---|---:|---|---:|---:|---:|---:|---:|
| Typical | 200/s | workstation | 161.9 KB | 160.1 KB | 124.5 KB | 94.8 KB | -41% |
| Typical | 500/s | workstation | 161.9 KB | 160.1 KB | 124.5 KB | 94.8 KB | -41% |
| Typical | 1000/s | workstation | 161.9 KB | 160.1 KB | 124.5 KB | 94.8 KB | -41% |
| Heavy | 500/s | server | 1.38 MB | 1.38 MB | 1.00 MB | 714.9 KB | -50% |
| Heavy | 200/s | workstation | 1.38 MB | 1.38 MB | 1.00 MB | 715.0 KB | -50% |
| Heavy | 500/s | workstation | 1.38 MB | 1.38 MB | 1.00 MB | 715.2 KB | -50% |
| Heavy | 1000/s | workstation | 1.38 MB | 1.38 MB | 1.00 MB | 714.9 KB | -50% |

Time paused for collections, per 1000 requests:

| Request | Rate | GC | main | package | perf | perf + lean requester | perf + lean requester vs main |
|---|---:|---|---:|---:|---:|---:|---:|
| Typical | 200/s | workstation | 22 ms | 22 ms | 15 ms | 13 ms | -41% |
| Typical | 500/s | workstation | 10 ms | 6 ms | 7 ms | 5 ms | -46% |
| Typical | 1000/s | workstation | 15 ms | 11 ms | 10 ms | 8 ms | -44% |
| Heavy | 500/s | server | 128 ms | 111 ms | 89 ms | 59 ms | -54% |
| Heavy | 200/s | workstation | 319 ms | 257 ms | 186 ms | 160 ms | -50% |
| Heavy | 500/s | workstation | 388 ms | 338 ms | 206 ms | 144 ms | -63% |
| Heavy | 1000/s | workstation | 496 ms | 444 ms | 293 ms | 254 ms | -49% |

As fast as possible, one loop per processor, no waiting. Requests per second:

| Request | main | package | perf | perf + lean requester | perf vs main | perf + lean requester vs main |
|---|---:|---:|---:|---:|---:|---:|
| Typical | 22,943 | 25,840 | 27,037 | 31,792 | +18% | +39% |
| Heavy | 1,491 | 1,594 | 2,170 | 2,746 | +46% | +84% |

### Content scenarios

Added after the library tables below were recorded, and measured on .NET 10 only, with perf at `afdff7b61`:
the client manifest (12 and 4096 entries) and a publish request of 250 content definitions, each read into a
tree and into stream models.

#### Content scenarios, .NET (.NET 10.0.0 (10.0.25.52411), Apple M4 Pro): time, then allocated per call

| Scenario | main | package | perf | perf vs main | perf vs package | main | package | perf | perf vs main |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `ContentManifestSmall_Parse` | 6.03 μs | 3.71 μs | 2.83 μs | -53% | -24% | 11.4 KB | 11.4 KB | 8.9 KB | -22% |
| `ContentManifestSmall_Read` | 6.84 μs | 4.48 μs | 3.48 μs | -49% | -22% | 12.7 KB | 12.7 KB | 7.6 KB | -40% |
| `ContentManifestLarge_Parse` | 2.29 ms | 1.46 ms | 1.08 ms | -53% | -26% | 3.59 MB | 3.59 MB | 2.93 MB | -18% |
| `ContentManifestLarge_Read` | 2.84 ms | 2.01 ms | 1.33 ms | -53% | -34% | 3.99 MB | 3.99 MB | 2.52 MB | -37% |
| `ContentEntries250_Parse` | 169.66 μs | 142.59 μs | 126.48 μs | -25% | -11% | 347.7 KB | 347.7 KB | 300.2 KB | -14% |
| `ContentEntries250_Read` | 201.53 μs | 175.24 μs | 154.39 μs | -23% | -12% | 459.1 KB | 459.1 KB | 311.9 KB | -32% |

## What differs between the three versions

| | main | package | perf |
|---|---|---|---|
| Where the code lives | `Beamable.Common` (source in the Unity package, compiled into `Unity.Beamable.Runtime.Common.dll` for .NET) | `smallerjson/Beamable.SmallerJSON`, copied to Unity as source | the same |
| What a microservice loads | `netstandard2.0` code inside a 1.4 MB Common assembly | `Beamable.SmallerJSON.dll`, `net8.0` build, 83 KB | the same, 106 KB |
| What Unity compiles | the same source as .NET | the shared `Runtime/` and `Streams/` folders (C# 8) | the same, with `unsafe` allowed in the SmallerJSON assembly |
| Lines of C# (library, without tests) | 6,068 | 8,495 | 12,092 |
| Typed reading | `Json.Deserialize<T>`, no cache | cached type model, converters, populate, semantic types | the same, read in one pass without the tree |
| Other API | parse, serialize, `JsonSerializable` streams | adds `JsonStringWriter`, `JsonTreeWalker`, converters, `FromJsonArray`, `JsonLog` | adds `JsonTape`, `Json.AppendNumber`, `ArrayDict.KeyAt` / `ValueAt` |
| Scanning loops | one character at a time, inline | one character at a time, in one file (`JsonScan`) | 8 bytes at a time in the shared code, vectorized in the `net8.0` build |
| Numbers | substring, `TryParse`, box; whole numbers written with `ToString` in the current culture | the same | read from the text, shared boxes for small values, written without a string and the same in every culture |
| Tests | 24, in three Unity editor test files | 186, with golden files, run for both builds | 224, including tape against tree and one-pass against tree on broken documents |

Behaviour that differs, all of it in perf:

- A colon where an array expects a value (`[1,:]`) makes main and package read forever until memory runs out. perf
  gives null for that array.
- Whole numbers are written the same in every culture.
- While `JsonSerializable.FromJson` runs, `LoadStream.curDict` is null, because the stream reads from a tape and not
  from a dictionary. `HasKey` and `GetValue` work as before.

## How it was measured

The shared scenarios in [compare/Shared](compare/Shared) compile unchanged against each revision in both environments.
They use the APIs shared by all three revisions. Every scenario is checked once before it is
timed: its result has to be right (most are compared with the original text after a round trip).

The payload is an inventory of items as the SDK sends them: scalars, a nested object, a list, a dictionary and an
array for each item. Small is one item (0.5 KB), Medium is 20 items (9 KB), Large is 500 items (242 KB).
`LongStrings` is 16 strings of 1 to 16 KB; `Numbers` is 5000 ints and 5000 doubles.

The current harness also verifies and parses JSON client manifests with 12 and 4,096 items, plus a request
with 250 content definitions. The definitions include checksums, tags, and nested property data. Each payload
is parsed into an untyped tree and read into stream models.

**.NET (microservice).** BenchmarkDotNet 0.14, in-process, 6 warm-up and 12 measured iterations, with its memory
diagnoser. For main the harness references `cli/beamable.common`, which is `netstandard2.0`; for package and perf it
references `Beamable.SmallerJSON` and gets the `net8.0` build, as a microservice does through NuGet. Workstation GC.

**Unity (game).** A project with nothing in it but the library source of one version and the scenarios, built as a
macOS player: Mono scripting backend (CoreCLR in Unity 7, which has no other), not a development build, run with
`-batchmode -nographics`. Each scenario is
warmed up for 0.4 s and then timed in 15 batches of about 0.1 s; the table has the median batch, and the median of
three launches of the player. Memory is how much the managed heap grows over up to 2000 calls with the collector
switched off, because Mono's per-thread counter reads zero in a player. (On Unity 7 the counter works and is used,
so its memory numbers are exact.) That is a little higher than the true number
(the heap grows in blocks), which is part of why the Unity column is above the .NET column for the same code.

Limits, so the numbers are not read for more than they are:

- **Unity 7 is an alpha**, measured on 2026-12-09, a day after the rest. Its numbers can change before release, and
  what it does on a phone (where it may not use CoreCLR) was not measured.
- **Unity up to version 6 was measured with Mono on a desktop, not with IL2CPP and not on a phone.** The editors on this machine have
  no IL2CPP build support for macOS. Neither Mono nor IL2CPP gets the compiled field access: Unity always uses
  reflection. The loops that read 8 bytes at a time have not been run on a 32-bit ARM device or in WebGL.
- On main, the stream classes log through `BeamableLogger`. The Unity project replaces it with a small stand-in,
  which these scenarios never call.
- One machine, and one run of each .NET configuration. Differences of a few percent between main and package (for
  example `ToJson` in Unity, +3% to +6% for package) are within what a rerun changes.
- The scenarios measure the library only. In a real request the network and the rest of the SDK take most of the
  time; what a game notices first is the memory, since every byte here is garbage for the collector.

To run it again, with a checkout of each branch in `<work>/wt-main`, `<work>/wt-package` and `<work>/wt-perf`:

```
compare/run-dotnet.sh <work> net8.0
compare/run-unity.sh <work> 2021.3.58f1 main      # and package, perf
compare/run-unity.sh <work> 7000.0.0a23 perf      # with Modern; "perf-portable" keeps the portable code
python3 compare/aggregate.py <work>
```

The raw results of this run are in [compare/results](compare/results).

## Full results

In each table the first five number columns are time and the last four are memory allocated for each call.

### .NET (.NET 8.0.6 (8.0.624.26715), Apple M4 Pro): time, then allocated per call

| Scenario | main | package | perf | perf vs main | perf vs package | main | package | perf | perf vs main |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `Parse_Small` | 1.76 μs | 1.72 μs | 1.10 μs | -38% | -36% | 3.7 KB | 3.7 KB | 1.9 KB | -50% |
| `Parse_Medium` | 33.85 μs | 30.92 μs | 21.41 μs | -37% | -31% | 55.9 KB | 55.9 KB | 38.3 KB | -32% |
| `Parse_Large` | 921.22 μs | 855.99 μs | 573.53 μs | -38% | -33% | 1.32 MB | 1.32 MB | 948.2 KB | -30% |
| `Parse_Large_Pretty` | 1.26 ms | 1.18 ms | 706.06 μs | -44% | -40% | 1.32 MB | 1.32 MB | 948.2 KB | -30% |
| `Parse_Large_Bytes` | 883.69 μs | 871.87 μs | 570.69 μs | -35% | -35% | 1.32 MB | 1.32 MB | 948.3 KB | -30% |
| `Parse_LongStrings` | 229.61 μs | 47.82 μs | 16.34 μs | -93% | -66% | 273.6 KB | 273.6 KB | 272.7 KB | -0% |
| `Parse_Numbers` | 576.32 μs | 577.26 μs | 227.75 μs | -60% | -61% | 877.9 KB | 877.9 KB | 312.7 KB | -64% |
| `WriteTree_Large` | 889.49 μs | 753.15 μs | 361.56 μs | -59% | -52% | 1.59 MB | 831.8 KB | 485.5 KB | -70% |
| `WriteTree_Numbers` | 737.42 μs | 743.18 μs | 448.02 μs | -39% | -40% | 549.6 KB | 549.5 KB | 162.9 KB | -70% |
| `WriteTree_LongStrings` | 218.11 μs | 73.78 μs | 18.88 μs | -91% | -74% | 545.7 KB | 272.7 KB | 272.4 KB | -50% |
| `ReadObject_Small` | 9.91 μs | 3.11 μs | 1.55 μs | -84% | -50% | 9.5 KB | 4.5 KB | 1.5 KB | -84% |
| `ReadObject_Large` | 5.41 ms | 1.62 ms | 779.45 μs | -86% | -52% | 4.16 MB | 1.73 MB | 776.6 KB | -82% |
| `WriteObject_Small` | 4.39 μs | 1.49 μs | 691 ns | -84% | -53% | 9.4 KB | 1.6 KB | 1008 B | -90% |
| `WriteObject_Large` | 2.61 ms | 776.69 μs | 335.67 μs | -87% | -57% | 5.93 MB | 745.2 KB | 485.5 KB | -92% |
| `FromJson_Small` | 2.15 μs | 2.11 μs | 1.32 μs | -39% | -37% | 4.3 KB | 4.3 KB | 1.4 KB | -68% |
| `FromJson_Medium` | 41.33 μs | 39.04 μs | 24.91 μs | -40% | -36% | 69.1 KB | 69.1 KB | 29.4 KB | -57% |
| `FromJson_Large` | 1.16 ms | 1.11 ms | 641.53 μs | -45% | -42% | 1.63 MB | 1.63 MB | 724.4 KB | -57% |
| `ToJson_Small` | 955 ns | 857 ns | 806 ns | -16% | -6% | 1.2 KB | 1.2 KB | 1016 B | -15% |
| `ToJson_Medium` | 20.10 μs | 17.55 μs | 15.53 μs | -23% | -11% | 23.5 KB | 23.5 KB | 20.1 KB | -14% |
| `ToJson_Large` | 515.41 μs | 453.68 μs | 389.75 μs | -24% | -14% | 584.9 KB | 584.9 KB | 500.4 KB | -14% |

### .NET (.NET 10.0.0 (10.0.25.52411), Apple M4 Pro): time, then allocated per call

| Scenario | main | package | perf | perf vs main | perf vs package | main | package | perf | perf vs main |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `Parse_Small` | 1.65 μs | 1.54 μs | 995 ns | -40% | -35% | 3.7 KB | 3.7 KB | 1.9 KB | -50% |
| `Parse_Medium` | 31.86 μs | 27.38 μs | 19.20 μs | -40% | -30% | 55.9 KB | 55.9 KB | 38.3 KB | -32% |
| `Parse_Large` | 861.06 μs | 747.12 μs | 501.28 μs | -42% | -33% | 1.32 MB | 1.32 MB | 948.2 KB | -30% |
| `Parse_Large_Pretty` | 1.13 ms | 1.02 ms | 672.00 μs | -41% | -34% | 1.32 MB | 1.32 MB | 948.2 KB | -30% |
| `Parse_Large_Bytes` | 783.29 μs | 737.42 μs | 511.45 μs | -35% | -31% | 1.32 MB | 1.32 MB | 948.3 KB | -30% |
| `Parse_LongStrings` | 242.14 μs | 44.99 μs | 14.54 μs | -94% | -68% | 273.6 KB | 273.6 KB | 272.7 KB | -0% |
| `Parse_Numbers` | 491.05 μs | 475.13 μs | 204.35 μs | -58% | -57% | 877.9 KB | 877.9 KB | 312.7 KB | -64% |
| `WriteTree_Large` | 785.06 μs | 679.68 μs | 326.96 μs | -58% | -52% | 1.59 MB | 832.1 KB | 485.6 KB | -70% |
| `WriteTree_Numbers` | 719.73 μs | 680.59 μs | 425.91 μs | -41% | -37% | 549.6 KB | 549.6 KB | 162.9 KB | -70% |
| `WriteTree_LongStrings` | 179.56 μs | 59.26 μs | 17.97 μs | -90% | -70% | 545.8 KB | 272.7 KB | 272.4 KB | -50% |
| `ReadObject_Small` | 5.25 μs | 2.25 μs | 1.21 μs | -77% | -46% | 8.7 KB | 4.5 KB | 1.5 KB | -83% |
| `ReadObject_Large` | 2.89 ms | 1.12 ms | 600.47 μs | -79% | -47% | 3.76 MB | 1.71 MB | 776.6 KB | -80% |
| `WriteObject_Small` | 3.24 μs | 851 ns | 535 ns | -83% | -37% | 9.4 KB | 1.6 KB | 1008 B | -90% |
| `WriteObject_Large` | 2.08 ms | 565.24 μs | 277.15 μs | -87% | -51% | 5.93 MB | 745.2 KB | 485.6 KB | -92% |
| `FromJson_Small` | 2.01 μs | 1.86 μs | 1.23 μs | -39% | -34% | 4.3 KB | 4.3 KB | 1.4 KB | -68% |
| `FromJson_Medium` | 39.09 μs | 34.45 μs | 23.29 μs | -40% | -32% | 69.1 KB | 69.1 KB | 29.4 KB | -57% |
| `FromJson_Large` | 1.12 ms | 982.57 μs | 602.34 μs | -46% | -39% | 1.63 MB | 1.63 MB | 724.4 KB | -57% |
| `ToJson_Small` | 726 ns | 685 ns | 662 ns | -9% | -3% | 1.2 KB | 1.2 KB | 1016 B | -15% |
| `ToJson_Medium` | 15.08 μs | 13.76 μs | 12.67 μs | -16% | -8% | 23.5 KB | 23.5 KB | 20.1 KB | -14% |
| `ToJson_Large` | 408.66 μs | 371.97 μs | 333.93 μs | -18% | -10% | 585.0 KB | 585.0 KB | 500.4 KB | -14% |

### Unity 2021.3.58f1 player (OSXPlayer, Mono, debug=False, Apple M4 Pro): time, then allocated per call

| Scenario | main | package | perf | perf vs main | perf vs package | main | package | perf | perf vs main |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `Parse_Small` | 6.44 μs | 6.47 μs | 3.86 μs | -40% | -40% | 4.7 KB | 4.7 KB | 2.4 KB | -49% |
| `Parse_Medium` | 108.24 μs | 106.04 μs | 75.95 μs | -30% | -28% | 70.8 KB | 70.8 KB | 48.9 KB | -31% |
| `Parse_Large` | 2.90 ms | 2.87 ms | 2.04 ms | -30% | -29% | 1.68 MB | 1.68 MB | 1.18 MB | -30% |
| `Parse_Large_Pretty` | 3.35 ms | 3.17 ms | 2.35 ms | -30% | -26% | 1.68 MB | 1.68 MB | 1.18 MB | -30% |
| `Parse_Large_Bytes` | 3.03 ms | 2.97 ms | 2.05 ms | -32% | -31% | 1.67 MB | 1.68 MB | 1.18 MB | -29% |
| `Parse_LongStrings` | 334.66 μs | 146.54 μs | 105.81 μs | -68% | -28% | 321.5 KB | 321.6 KB | 320.4 KB | -0% |
| `Parse_Numbers` | 1.67 ms | 1.73 ms | 728.99 μs | -56% | -58% | 1.06 MB | 1.06 MB | 392.4 KB | -64% |
| `WriteTree_Large` | 3.21 ms | 2.65 ms | 1.88 ms | -42% | -29% | 1.98 MB | 1010.2 KB | 553.2 KB | -73% |
| `WriteTree_Numbers` | 3.53 ms | 3.57 ms | 3.43 ms | -3% | -4% | 632.6 KB | 632.7 KB | 398.6 KB | -37% |
| `WriteTree_LongStrings` | 430.18 μs | 220.44 μs | 128.14 μs | -70% | -42% | 596.8 KB | 276.2 KB | 276.0 KB | -54% |
| `ReadObject_Small` | 83.57 μs | 17.21 μs | 10.93 μs | -87% | -36% | 28.0 KB | 5.9 KB | 2.0 KB | -93% |
| `ReadObject_Large` | 41.14 ms | 7.99 ms | 5.52 ms | -87% | -31% | 12.74 MB | 2.23 MB | 1.01 MB | -92% |
| `WriteObject_Small` | 39.92 μs | 6.83 μs | 6.30 μs | -84% | -8% | 26.6 KB | 2.0 KB | 1.7 KB | -93% |
| `WriteObject_Large` | 19.61 ms | 3.35 ms | 2.98 ms | -85% | -11% | 14.20 MB | 836.3 KB | 708.8 KB | -95% |
| `FromJson_Small` | 9.41 μs | 9.62 μs | 4.97 μs | -47% | -48% | 5.5 KB | 5.5 KB | 1.7 KB | -69% |
| `FromJson_Medium` | 166.24 μs | 166.17 μs | 96.08 μs | -42% | -42% | 88.1 KB | 88.1 KB | 36.4 KB | -59% |
| `FromJson_Large` | 4.22 ms | 4.21 ms | 2.48 ms | -41% | -41% | 2.10 MB | 2.10 MB | 903.5 KB | -58% |
| `ToJson_Small` | 4.68 μs | 4.97 μs | 4.54 μs | -3% | -9% | 1.7 KB | 1.7 KB | 1.5 KB | -11% |
| `ToJson_Medium` | 89.63 μs | 93.46 μs | 82.88 μs | -8% | -11% | 27.1 KB | 27.1 KB | 23.6 KB | -13% |
| `ToJson_Large` | 2.27 ms | 2.38 ms | 2.11 ms | -7% | -11% | 662.9 KB | 662.9 KB | 576.4 KB | -13% |

### Unity 6000.0.71f1 player (OSXPlayer, Mono, debug=False, Apple M4 Pro): time, then allocated per call

| Scenario | main | package | perf | perf vs main | perf vs package | main | package | perf | perf vs main |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `Parse_Small` | 6.31 μs | 6.40 μs | 3.87 μs | -39% | -40% | 4.7 KB | 4.7 KB | 2.4 KB | -49% |
| `Parse_Medium` | 106.48 μs | 104.63 μs | 76.58 μs | -28% | -27% | 70.8 KB | 70.8 KB | 49.0 KB | -31% |
| `Parse_Large` | 2.90 ms | 2.88 ms | 2.07 ms | -29% | -28% | 1.68 MB | 1.68 MB | 1.18 MB | -29% |
| `Parse_Large_Pretty` | 3.33 ms | 3.16 ms | 2.36 ms | -29% | -25% | 1.68 MB | 1.68 MB | 1.18 MB | -30% |
| `Parse_Large_Bytes` | 3.05 ms | 2.99 ms | 2.04 ms | -33% | -32% | 1.67 MB | 1.67 MB | 1.18 MB | -29% |
| `Parse_LongStrings` | 341.90 μs | 151.92 μs | 114.03 μs | -67% | -25% | 321.5 KB | 321.6 KB | 320.4 KB | -0% |
| `Parse_Numbers` | 1.69 ms | 1.75 ms | 707.05 μs | -58% | -60% | 1.06 MB | 1.06 MB | 392.5 KB | -64% |
| `WriteTree_Large` | 3.14 ms | 2.62 ms | 1.85 ms | -41% | -29% | 1.98 MB | 1010.7 KB | 553.2 KB | -73% |
| `WriteTree_Numbers` | 3.59 ms | 3.60 ms | 3.47 ms | -3% | -4% | 632.7 KB | 632.6 KB | 398.6 KB | -37% |
| `WriteTree_LongStrings` | 436.59 μs | 195.46 μs | 116.11 μs | -73% | -41% | 596.8 KB | 276.2 KB | 276.0 KB | -54% |
| `ReadObject_Small` | 86.90 μs | 17.03 μs | 10.88 μs | -87% | -36% | 28.0 KB | 5.9 KB | 2.0 KB | -93% |
| `ReadObject_Large` | 43.81 ms | 7.90 ms | 5.47 ms | -88% | -31% | 12.73 MB | 2.25 MB | 1.01 MB | -92% |
| `WriteObject_Small` | 37.34 μs | 7.00 μs | 6.36 μs | -83% | -9% | 26.6 KB | 2.1 KB | 1.7 KB | -93% |
| `WriteObject_Large` | 18.69 ms | 3.41 ms | 3.00 ms | -84% | -12% | 14.20 MB | 837.1 KB | 709.0 KB | -95% |
| `FromJson_Small` | 9.25 μs | 9.45 μs | 4.94 μs | -47% | -48% | 5.5 KB | 5.5 KB | 1.7 KB | -69% |
| `FromJson_Medium` | 162.29 μs | 163.67 μs | 95.00 μs | -41% | -42% | 88.1 KB | 88.2 KB | 36.4 KB | -59% |
| `FromJson_Large` | 4.21 ms | 4.24 ms | 2.48 ms | -41% | -41% | 2.10 MB | 2.10 MB | 903.3 KB | -58% |
| `ToJson_Small` | 4.69 μs | 4.98 μs | 4.53 μs | -3% | -9% | 1.7 KB | 1.7 KB | 1.5 KB | -11% |
| `ToJson_Medium` | 89.11 μs | 92.72 μs | 82.57 μs | -7% | -11% | 27.1 KB | 27.1 KB | 23.6 KB | -13% |
| `ToJson_Large` | 2.26 ms | 2.35 ms | 2.12 ms | -6% | -10% | 663.0 KB | 662.8 KB | 576.5 KB | -13% |

### Unity 7000.0.0a23 player (OSXPlayer, .NET 10.0.10-dev, debug=False, Apple M4 Pro): time, then allocated per call

| Scenario | main | package | perf | perf vs main | perf vs package | main | package | perf | perf vs main |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `Parse_Small` | 1.70 μs | 1.66 μs | 1.12 μs | -34% | -33% | 3.7 KB | 3.7 KB | 1.9 KB | -50% |
| `Parse_Medium` | 33.39 μs | 30.38 μs | 20.39 μs | -39% | -33% | 55.9 KB | 55.9 KB | 38.3 KB | -32% |
| `Parse_Large` | 880.25 μs | 823.37 μs | 548.61 μs | -38% | -33% | 1.32 MB | 1.32 MB | 948.2 KB | -30% |
| `Parse_Large_Pretty` | 1.14 ms | 1.07 ms | 712.75 μs | -38% | -33% | 1.32 MB | 1.32 MB | 948.2 KB | -30% |
| `Parse_Large_Bytes` | 785.85 μs | 757.18 μs | 576.12 μs | -27% | -24% | 1.32 MB | 1.32 MB | 948.2 KB | -30% |
| `Parse_LongStrings` | 239.28 μs | 50.29 μs | 19.57 μs | -92% | -61% | 273.6 KB | 273.6 KB | 272.7 KB | -0% |
| `Parse_Numbers` | 512.52 μs | 513.02 μs | 225.11 μs | -56% | -56% | 877.9 KB | 877.9 KB | 312.7 KB | -64% |
| `WriteTree_Large` | 946.12 μs | 672.31 μs | 308.31 μs | -67% | -54% | 1.59 MB | 831.8 KB | 485.5 KB | -70% |
| `WriteTree_Numbers` | 691.49 μs | 706.53 μs | 346.01 μs | -50% | -51% | 549.6 KB | 549.5 KB | 162.8 KB | -70% |
| `WriteTree_LongStrings` | 200.74 μs | 102.59 μs | 90.27 μs | -55% | -12% | 545.7 KB | 272.6 KB | 272.4 KB | -50% |
| `ReadObject_Small` | 5.46 μs | 2.36 μs | 1.27 μs | -77% | -46% | 8.7 KB | 4.5 KB | 1.5 KB | -83% |
| `ReadObject_Large` | 3.02 ms | 1.20 ms | 668.73 μs | -78% | -44% | 3.76 MB | 1.71 MB | 776.7 KB | -80% |
| `WriteObject_Small` | 3.45 μs | 1.08 μs | 588 ns | -83% | -45% | 7.7 KB | 1.6 KB | 1008 B | -87% |
| `WriteObject_Large` | 2.54 ms | 750.01 μs | 316.44 μs | -88% | -58% | 4.65 MB | 745.1 KB | 485.5 KB | -90% |
| `FromJson_Small` | 2.08 μs | 2.03 μs | 1.28 μs | -39% | -37% | 4.3 KB | 4.3 KB | 1.4 KB | -68% |
| `FromJson_Medium` | 40.49 μs | 37.61 μs | 23.96 μs | -41% | -36% | 69.1 KB | 69.1 KB | 29.4 KB | -57% |
| `FromJson_Large` | 1.13 ms | 1.06 ms | 618.65 μs | -45% | -42% | 1.63 MB | 1.63 MB | 724.4 KB | -57% |
| `ToJson_Small` | 740 ns | 689 ns | 710 ns | -4% | +3% | 1.2 KB | 1.2 KB | 1016 B | -15% |
| `ToJson_Medium` | 14.95 μs | 14.00 μs | 13.58 μs | -9% | -3% | 23.5 KB | 23.5 KB | 20.1 KB | -14% |
| `ToJson_Large` | 503.58 μs | 449.76 μs | 353.31 μs | -30% | -21% | 584.9 KB | 584.8 KB | 500.2 KB | -14% |

### Unity 7000.0.0a23: perf with the portable code against perf with the `Modern` folder

| Scenario | main | perf, portable code | perf, with `Modern` | portable vs main | `Modern` vs portable |
|---|---:|---:|---:|---:|---:|
| `Parse_Small` | 1.70 μs | 1.11 μs | 1.12 μs | -35% | +1% |
| `Parse_Medium` | 33.39 μs | 21.44 μs | 20.39 μs | -36% | -5% |
| `Parse_Large` | 880.25 μs | 557.24 μs | 548.61 μs | -37% | -2% |
| `Parse_Large_Pretty` | 1.14 ms | 857.53 μs | 712.75 μs | -25% | -17% |
| `Parse_Large_Bytes` | 785.85 μs | 597.53 μs | 576.12 μs | -24% | -4% |
| `Parse_LongStrings` | 239.28 μs | 29.21 μs | 19.57 μs | -88% | -33% |
| `Parse_Numbers` | 512.52 μs | 220.50 μs | 225.11 μs | -57% | +2% |
| `WriteTree_Large` | 946.12 μs | 368.40 μs | 308.31 μs | -61% | -16% |
| `WriteTree_Numbers` | 691.49 μs | 436.31 μs | 346.01 μs | -37% | -21% |
| `WriteTree_LongStrings` | 200.74 μs | 99.51 μs | 90.27 μs | -50% | -9% |
| `ReadObject_Small` | 5.46 μs | 1.27 μs | 1.27 μs | -77% | -0% |
| `ReadObject_Large` | 3.02 ms | 688.27 μs | 668.73 μs | -77% | -3% |
| `WriteObject_Small` | 3.45 μs | 718 ns | 588 ns | -79% | -18% |
| `WriteObject_Large` | 2.54 ms | 536.66 μs | 316.44 μs | -79% | -41% |
| `FromJson_Small` | 2.08 μs | 1.20 μs | 1.28 μs | -42% | +6% |
| `FromJson_Medium` | 40.49 μs | 23.73 μs | 23.96 μs | -41% | +1% |
| `FromJson_Large` | 1.13 ms | 611.23 μs | 618.65 μs | -46% | +1% |
| `ToJson_Small` | 740 ns | 704 ns | 710 ns | -5% | +1% |
| `ToJson_Medium` | 14.95 μs | 13.73 μs | 13.58 μs | -8% | -1% |
| `ToJson_Large` | 503.58 μs | 435.34 μs | 353.31 μs | -14% | -19% |

