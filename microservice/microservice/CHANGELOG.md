# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- A microservice can pull records from an outside provider into an analytics source with `PullSource.Run` (`Beamable.Server.PullSources`), which resumes from the source's saved cursor, sends each period once under an idempotency key, and records the run on the source. A batch of values that are reported again, such as a day's totals, is sent with no key (`keyed: false`) and lands on every run. A failed run's message is kept on the source only when it is a `PullSourceException`. A run with a batch above the 16 MiB the events inlet takes sends nothing and says which period is too large.

### Changed

- SmallerJSON (`Beamable.Serialization.SmallerJSON`) moved out of `Beamable.Common` and into its own NuGet package, `Beamable.SmallerJSON`, which is released together with `Beamable.Common` and has the same version. `Beamable.Common` depends on it and forwards the types, so microservices need no changes.
- `JsonSerializable`, `JsonString`, `ClassPool<T>` and `StringBuilderPool` moved to the `Beamable.SmallerJSON` package as well. Their namespaces are unchanged and `Beamable.Common` forwards the types, so microservices need no changes.
- Reading and writing content no longer uses reflection to list the fields of a content type each time. The list is built on the first use of a type and reused. The content that is read and written is the same as before.
- A websocket message is parsed once. The service reads only the envelope of a message (`id`, `path`, `method`, `from`, `status`, `scopes`, `headers`) when it arrives, and the body is parsed by the code that handles it. Before, the whole message was parsed into a `JsonDocument`, and a reply of the backend was then parsed a second time by the requester. `RequestContextExtensions.TryBuildRequestContext` has an overload that takes the UTF-8 text. A connection hands over the text when it implements the new `IRawMessageConnection`; any other `IConnection` hands over documents and is read from those, as before. The envelope is read where the message is received, in the order the messages arrive, so a message that is not JSON ends the connection before a later message is handled, as before. Which message ends the connection is what it was: text that is not JSON, and a compressed frame that holds no text, whether a handler is registered yet or not; a byte order mark in front of a message is skipped.
- Writing a content object takes less time and memory, and reading one no longer converts numbers through text. The JSON that is written, and so every content checksum, is the same as before.

### Fixed

- `JsonSerializable.ToJson` escapes keys, and writes control characters in a string as `\uXXXX`. Before, a key with a quote or a backslash, or a string with a control character, gave JSON that does not parse.
- Reading a list that holds a `null` through `JsonSerializable` no longer throws.
- `PresenceService.SetPlayerStatus` escapes the description. Before, a description with a quote or a backslash gave a request body that is not JSON.
- JSON that is nested deeper than 256 levels is refused with an exception. Before, reading or writing it ended the process with a stack overflow.
- `Json.Deserialize(byte[])` reads an escaped emoji such as `"\ud83d\ude00"` as one character, and a document that starts with a byte order mark is read. Before, the emoji became six replacement characters and the document with the mark came back as `null`.
- `Json.Deserialize<T>` reads `short`, `ushort`, `byte`, `sbyte`, `uint`, `ulong` and `char` fields. Before, it threw.
- A whole number above `long.MaxValue`, up to `ulong.MaxValue`, is read exactly, as a `ulong`. Before, it was read as a `double` and could come back as a different number. In an untyped JSON tree such a number is now a `ulong`, so take numbers of a tree with `Convert.ToDouble` or `Convert.ToUInt64` and not with a cast.
- `BatchAccountsHelper` takes a `ulong` as a stat value: as a whole number when it fits a `long`, as a `double` above that. Before, it threw `ArgumentException`.
- A zone microservice can use the requester outside a request, such as in its `[InitializeServices]` hook. Resolving `IBeamableRequester` there failed with `Service not found RequestContext`.
- A generated API model with an array of free-form objects, such as a dataset's `connector.recent`, reads each record with its values as they are. Reading one failed with `IndexOutOfRangeException`.

## [7.4.1]

### Fixed

- `ContentManifestEvent` now exists only in `Beamable.Tooling.Common`, so code that names it (e.g. `Subscribe<ContentManifestEvent>(...)`) builds again instead of failing with CS0433.

## [7.4.0]

### Added

- Added observation-only process health checks and incident details at `/health/process` and `/health/process/incident`. `/health` adds observation headers and keeps its status and body. Process replacement, self-exit, and automatic stack collection stay disabled.
- Process health reports `no_live_connections` and logs an error every 30 seconds while all connections are down. The process keeps reconnecting.
- Outbound platform requests time out after `BEAM_OUTBOUND_REQUEST_TIMEOUT_SECONDS` (30 seconds by default, 0 disables). Use `MicroserviceRequester.OverrideReplyTimeout(...)` for longer calls.
- WebSocket checks use `WS_SEND_TIMEOUT_SECONDS` (30 seconds) and `WS_STALL_TIMEOUT_SECONDS` (60 seconds). On .NET 9+, enable optional ping/pong keep-alives with `WS_KEEPALIVE_TIMEOUT_SECONDS`.
- `BEAM_SOCKET_RELIABILITY_ENFORCE=true` fails timed-out requests with `RequestTimeoutException` and replaces broken connections. The default records warnings and metrics.
- Added `beam.ws.*` metrics for timeouts, pending requests, lost connections, and unhealthy sockets.
- Use `IAuthApi.ConfirmPasswordUpdate(email, code, newPassword)` for password resets. The old overload is obsolete, and the backend will soon require the email.

### Fixed

- Serializers built with `UnitySerializationSettings` still call `ISerializationCallbackReceiver.OnBeforeSerialize` after a failed write.
- Requests with missing replies time out, and a dropped connection fails the requests sent on it.
- Replies and event acknowledgements go back over the originating connection without waiting for re-authentication.
- Missing `gateway/nonce` or `gateway/auth` replies no longer stall authentication.
- The runtime stops retrying sessions the gateway keeps rejecting after re-authentication.
- Failed or blocked WebSocket sends trigger a reconnect. Shutdown can finish while a send is blocked.
- Realm-wide content, config, requests, and events continue when the first instance loses its connection.
- The runtime logs failures in background tasks.
- A failed reconnect or registration retries with backoff and keeps other instances serving.
- Startup gives platform replies two minutes total, including eager manifest requests and retry delays. On timeout, the instance retries while a sibling serves. With no serving sibling, startup exits 12. Item downloads, user initialization, and custom event hooks keep their existing lifetimes.
- After socket loss, the replacement finishes pending eager preload before initialization hooks and traffic. Downloads that finish after the close count toward the two-minute reconnect window. If preload is complete, serving can resume during manifest refresh.
- Scheduled manifest retries log the manifest ID, status, next attempt, and delay.
- After a startup socket closes, reconnect attempts share two minutes for backoff, connection, and authentication before exit 12. If a replacement authenticates and then times out waiting for a platform reply while a sibling serves, it starts a fresh two-minute window.
- When a connection closes during setup, the runtime cancels that setup before its replacement proceeds.
- A reconnect that waits three minutes for a setup reply is replaced.
- Unsubscribing from a platform event while that event is being dispatched no longer skips other subscribers or throws. Each dispatch uses the subscribers registered when it started.

### Changed

#### Other changes

- Zone microservices can manage segments and realm overrides through `Services.Segments`. Use the same `managedBy` value to update segments owned by that system.
- `Services.Secrets` manages secrets in the service's realm or zone. Zone services can use `AssumeRealm(pid).Services.Secrets` for realm secrets.
- `Services.Auth.BatchAccounts(request)` looks up players, optionally filters by stat, and returns typed stat values. Requests over 500 players page automatically. Use `BatchAccountsHelper` to build the query and `GetStat` to read a value as text.
- Generated `IBeamAuthApi` clients expose `PostBatch` for `POST /api/accounts/batch`.
- **Breaking change.** Change the parameter of `IFederatedPlayerInit.CreatePlayer` from `Account` to `FederatedPlayerAccount`. Existing field names stay the same. The new type defines its own gamer tags, third parties, and external identities.
- Content downloads support `HOST` values with nested Beamable subdomains or ports.

##### Security

- Content downloads from `*.beamable.com` validate TLS certificates. Private-cloud domains still skip validation.
- Updated `Microsoft.OpenApi` and `Microsoft.OpenApi.Readers` to 1.6.31 to fix the YAML alias denial-of-service issue (GHSA-7pxr-59rr-hqj2).
- `Beamable.Tooling.Common` no longer depends on `System.ServiceModel.Primitives`, which brought in vulnerable versions of `System.Security.Cryptography.Xml` and `System.Security.Cryptography.Pkcs`. Services that use `System.ServiceModel` types must reference the package themselves.

## [7.3.0] - 2026-10-08

### Changed

- Replace `xunit` dependency with `xunit.v3.mtp-off` in version `4.0.1`.
- Update `Microsoft.CodeAnalysis.CSharp` dependencies to `4.8.0`.
- Update `Microsoft.CodeAnalysis.CSharp.Analyzer.Testing` dependencies to `1.1.3`.
- Update `Microsoft.CodeAnalysis.CSharp.CodeFix.Testing` dependencies to `1.1.3`.
- Update Microservices `OpenTelemetry` dependencies to `1.18.0`.

### Fixed

- Allow top-level `JSON arrays` (request bodies using [] rather than {}) in microservice requests when handlers have no body-bound parameters, including handlers with injected dependencies. Handlers can deserialize the array through `Context.Body`; handlers with body-bound parameters receive an explanatory `400 response`.
- `Services.Inventory.GetCurrent()` and `GetCurrent("")` now omit the empty scope query parameter, which could leave inventory requests pending on runtimes 7.1.0 through 7.2.3. `GetCurrent(null)` also treats the scope as omitted instead of throwing before sending the request.
- Generate valid OpenAPI component keys and references for tuple callable types, while preserving C# type metadata. Invalid generated schemas now report their validation errors directly.

## [7.2.3] - 2026-08-26

### Added

- Cache OpenAPI docs schema on first use.

## [7.2.1] - 2026-06-30

### Fixed
- Microservice content fetches now retry with bounded exponential backoff and jitter. This applies to both manifest and content entry fetches.

## [7.2.0] - 2026-05-23

### Changed
- `Context.Headers` are not case-sensitive
- Changed `Func<ILogger> IBeamServiceConfig.LogFactory` to `Action<ILoggingBuilder> IBeamServiceConfig.AddLoggerProvider`, which enables to override the C#MS logs to your own implementation of `ILoggerProvider`

### Fixed
 - Local running microservice failing to get otel credentials when otel is enabled for local development

## [7.0.0] - 2026-02-19
### Added
- `net10` support
- Zstandard (zstd) compression for WebSocket messages between microservices and the gateway, negotiated automatically during authentication

### Changed
- Lowered log level of `/docs` endpoint from `DEBUG` to `TRACE` [4461](https://github.com/beamable/BeamableProduct/issues/4461)

### Fixed
- Cannot add duplicate custom telemetry attributes [4352](https://github.com/beamable/BeamableProduct/issues/4352)
- Warning log is only printed _once_ when a Microservice sets the `DisableAllBeamableEvents` flag.  

## [6.1.0] - 2025-10-31
### Fixed
- Call for `Services.Stats.GetStats( StatsDomainType.Game, StatsAccessType.Private, Context.UserId)` no longer yields `NoReadAccess`error

### Changed
- New msbuild property `BeamLogProvider` allows microservice switch between Cloudwatch and Clickhouse logs providers.

## [6.0.0] - 2025-10-14

### Added
- Microservices can source `[Callable]` methods from multiple base classes
- Microservice initialization flow uses builder pattern
- Microservice support dynamic log level configurations per request 
- Microservices include Open Telemetry collector as part of the build process

### Fixed
- Project references without assembly names no longer cause `NRE`
- `StringBuilderPool` no longer throws rare concurrency exception in high traffic cases
- new projects include `.gitignore` and `.dockerignore`

### Changed
- Microservices use new Open Telemetry log system
- Local development uses the developer's access token to authenticate the Microservice
- `Log.Verbose` is obsolete. Please use `Log.Trace` instead.
- `Log.Fatal` is obsolete. Please use `Log.Critical` instead.
- Source generator no longer treats non-partial Microservice classes as an error.
- Source generator no longer treats multiple Microservice classes as an error.
- new projects no longer require `[Microservice]` attribute

## [5.4.0] - 2025-08-27
no changes

## [5.3.0] - 2025-08-05
no changes

## [5.2.0] - 2025-07-30
### Added
- `BeamableBootstrapper.AdjustWorkingDirectory<T>()` function will auto-correct working directory for Microservices

### Fixed
- `Lobby` type includes `.data` field when used in `[ClientCallable]` methods.


## [5.1.0] - 2025-07-23
### Fixed
- Non `async` Callables can return `Task` types [4156](https://github.com/beamable/BeamableProduct/issues/4156)

## [5.0.3] - 2025-06-24
no changes

## [5.0.2] - 2025-06-23
no changes

## [5.0.1] - 2025-06-18
no changes

## [5.0.0] - 2025-06-06

### Fixed
- Callable methods can have `void` signatures
- Scheduler can invoke callable methods that return `Promise` with more than 1 argument

### Added
- Beam scheduler jobs have a new `SuspendedAt` property
- `BeamScheduler.GetSuspendedJobs()` returns recently suspended jobs
- Beam scheduler jobs can be unique
- Add the ability to use remote storage in local microservices. Can be done by calling `MicroserviceBootstrapper.ForceUseRemoteDependencies<TMicroservice>()` in the `Program.cs` right after the call for `await MicroserviceBootstrapper.Prepare<TMicroservice>()`.
- Callable methods' `Context` field have access to `AccountId`, `GamePid`, and `BeamContext` properties.
- Microservices can emit open telemetry data when standard OTLP environment variables are enabled

### Changed
- `BeamScheduler.GetJobs` is obsolete and `GetAllJobs` should be used instead
- `BeamScheduler.GetJobActivity` is obsolete and `GetAllJobActivity` should be used instead
- Microservice logging uses `Zlogger` instead of `Serilog`

## [4.3.0] - 2025-05-08

### Added
- `[Callable]` methods have access to a `SignedRequester` property which may execute signed requests.

### Fixed
- `Analytics.SendAnalyticsEvent` calls now use signed requests 

## [4.2.0] - 2025-04-04
### Fixed
- Fix local routing key in ServiceCallBuilder

## [4.1.5] - 2025-03-26
### Fixed
- SSL bypass logic allows for custom host string containing `/` characters 

## [4.1.4] - 2025-03-20
no changes

## [4.1.3] - 2025-03-07

### Fixed
- Content preloading uses configured host string in SSL logic, rather than hard coding "beamable.com"

## [4.1.0] - 2025-02-20

### Fixed
- Content can be loaded from referenced assemblies [#3888](https://github.com/beamable/BeamableProduct/issues/3888)

## [4.0.0] - 2025-01-24

### Added
- Providing `BEAM_REQUIRE_PROCESS_ID` environment variable will cause microservice to quit when configured process terminates. [#3839](https://github.com/beamable/BeamableProduct/issues/3839)
- Player initialization support through `IFederatedPlayerInit` interface. [#3838](https://github.com/beamable/BeamableProduct/issues/3838)
- Added `CallableFlags` to all `Callable` attributes. You can now use this to opt-out of client-code generation for specific `Callables` (mostly used for hiding `AdminOnlyCallables` from client source). 

### Changed
- Updated MongoDb.Driver reference to 2.19.2 in accordance with [known security vulnerability](https://github.com/advisories/GHSA-7j9m-j397-g4wx)

### Removed
- No longer support net6.0 or net7.0

## [3.0.1] - 2024-12-09

### Fixed
- Fixed issue that caused the OAPI Generation to fail with an exception if you put `BeamGenerateSchema` on a type that was already used in a `Callable` signature.
  - This implies that you can now reuse `BeamGenerateSchema` types for both custom notifications AND `Callable` signatures.

## [3.0.0] - 2024-12-04

### Added
- `Net8.0` support
- Microservices can accept federation traffic locally without needing to be deployed
- Microservices can have local developer settings in the `.beamable/temp/localDev` folder
- Microservice federations must exist in a special config file, `federations.json`
- Added `BeamGenerateSchemaAttribute` that can be used to include custom types declared inside microservices in the service's OpenAPI spec's schema list.
  This includes the type in the list of types generated by client-code generation.
  This can be used to avoid having to sync schemas between Unreal (or any non-C# product) and the services/storages that use them.
- `admin/metadata` route will return sdk version and other metadata about a running service.

### Changed
- Dockerfiles are simplified. Deployment builds occur on the host machine and are copied into build image.
- Microservices classes must be marked with the `partial` keyword
- `IThirdPartyCloudId` renamed to `IFederationId`
- `IThirdPartyCloudId` subtypes require a `[FederationId]` attribute with a string argument equal to the old `.UniqueName` property
- Microservice projects should reference `Beamable.Microservice.SourceGen`
- Microservice uses `routingKey` instead of `prefix` for HTTP routing
- `AssumeUser` was renamed to `AssumeNewUser`
- `RequestDataHandler` was renamed to `UserRequestDataHandler`

### Fixed
- services running locally will use adaptive port bindings to avoid port collisions
- JoinTournaments api now propagates the tournamentId to the inner GetPlayerStatus call, which reduces the amount of data fetched
- calling `Context.Services.Inventory.GetItems()` will no longer break when items reference deleted content
- Microservices have improved thread-safety when sending messages to Beamable.
- `AssumeUser` now returns a disposable object, memory usage improvements
- `[Callable]` methods no longer produce `AccountNotFoundError` errors when emitting Beamable API calls with valid playerIds.
