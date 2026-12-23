# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed

- Fixed slow `beam deploy plan` and local `beam deploy release` builds on clean checkouts with portal extensions. The CLI now restores missing NuGet imports before checking which services support batched portal client generation. CI no longer needs a separate restore step to enable batching.
- Eligible services now share OpenAPI generation on clean builds as they do on incremental builds. Federation discovery and portal clients use the same specifications, avoiding repeated builds of shared libraries. Projects with unsupported targets and plans that omit portal dependencies still use MSBuild's generation hooks.
- Fixed deployment plans hanging after restore or publish when MSBuild workers kept output streams open. Solution paths containing spaces now work during publish.
- Portal clients and federation discovery now follow custom output paths supplied by restored packages. When build outputs may overlap Docker inputs, the CLI now finishes packaging Release images before running Debug builds. This protects shared libraries and extra files copied by custom Dockerfiles.
- Fixed portal client generation writing clients with missing or outdated TypeScript declarations. On a clean checkout, available clients and their types are generated together. If a dependency is missing and existing files could be affected, the CLI preserves them and warns how to regenerate.
- Fixed duplicate portal client generation during deployment with older runtimes such as 7.2.3. When a service or shared project has a portal generation target the CLI cannot disable, MSBuild retains control of generation.

### Changed

- **Breaking: the Message Rail federation contract (`IFederatedMessageRail<T>`).** `SendMessage` is gone: the platform only calls `SendMessageBatch`. An answer is one `MessageRailResult` per outreach id in `MessageRailSendResponse.results`, with a status from the closed set in `MessageRailContract` (`sent`, `optedOut`, `invalid`, `notConfigured`, `network`, `overCapacity`); the platform decides retries, so `retriable`, `sentPlayers`, `errorPlayersWithStatus`, `sentPayloadFed` and `params` are gone, and `durable` replaces `params["delivery"]`. `MessageRailPayload.content` (a JSON object) replaces `extraDataFed`, `trackId` is the page's group id and `externalSystemTrackId` is gone. `UnregisterUserWithMessageRail` takes `registrationData` (empty removes everything). A player never registered with a channel is `optedOut`; `unknown` is gone. `MessageRailResults` and `MessageRailPayload.ContentFor` are optional helpers. The `beam-message-rail-federation` skill describes the new contract.
- `beam local setup` sizes the local stack like dev: the Scala gateway's pool of connections to microservices is 16 (passed as `-DserviceClient.http.maxConnections=16`; the code default of 4 made local federation load tests fail), and the Scala mail and notification services get a 2 GB heap unless a larger `-Xmx` is already set. Existing stacks pick it up with `beam local setup --only settings --force`.
- `beam local setup` runs the worker as one process per entry of its service list on six ports, in the list's order: `worker` 5045, `worker-federation` 5030, `worker-analytics` 5020, `worker-stats` 5070, `worker-datasets` 5065, `worker-bundles` 5060. The analytics loader, dataset runtime and bundle runtime steps are written only for a BeamableAPI checkout whose worker list lacks their module, and `:remote-ms` gives its deploy settings to the worker process that runs bundles. Existing stacks pick it up with `beam local setup --only settings --force`.
- The `beam_opened` that `AbsMailApi` reports for journey mail no longer carries `funnelType`. Every Message Rail channel has the same funnel; BI tells them apart by the event's `federationId`.
- Stopping a `beam local run <stack>:remote-ms` stack, with `beam local stop` or Ctrl+C, deletes the microservices it deployed to Fargate. The next `beam deploy release` recreates them.
- SmallerJSON (`Beamable.Serialization.SmallerJSON`) moved out of `Beamable.Common` and into its own NuGet package, `Beamable.SmallerJSON`, which is released together with `Beamable.Common` and has the same version. `Beamable.Common` depends on it and forwards the types, so existing code and compiled assemblies keep working.
- `JsonSerializable`, `JsonString`, `ClassPool<T>` and `StringBuilderPool` moved to the `Beamable.SmallerJSON` package as well. Their namespaces are unchanged and `Beamable.Common` forwards the types. `OptionalJsonString` stays in `Beamable.Common`.
- `beam unity release-shared-code` accepts `--extra-source srcDir=relativeDst` to copy a source folder that lives outside the project folder.
- The rules that decide which fields of a content type are serialized moved out of `TypeFieldInfoReflectionCache` and into the new `ContentFieldConvention`, on top of the type model of `Beamable.SmallerJSON`. `TypeFieldInfoReflectionCache.GetFieldInfos` gives the same fields, names and order as before.
- `TypeFieldInfoReflectionCache.GetFieldInfos` now keeps the field list of every type it is asked for. Before, the list was built again with reflection on every call, for every content object that was read or written. The class is now safe to use from several threads.
- `ContentSerializer` writes a content object into one buffer, instead of a separate text for every nested value that is then copied into its parent. In a local measurement, writing a content object with many fields took about a third less time and a third of the memory. The JSON, and so every content checksum, is the same as before.
- `ContentSerializer` converts a number or a boolean it has read straight to the type of the field. Before, it wrote the value to text and parsed it again.

### Fixed

- `JsonSerializable.ToJson` escapes keys, and writes control characters in a string as `\uXXXX`. Before, a key with a quote or a backslash, or a string with a control character, gave JSON that does not parse.
- `Json.FormatJson` no longer removes a comma inside a string, and no longer breaks lines at brackets or escaped quotes inside a string.
- Reading a list that holds a `null`, a `Gradient`, or a field written with `SerializeKnownList` through `JsonSerializable` no longer throws.
- `beam unity release-shared-code` no longer fails on macOS and Linux when the copy has to create a folder that does not exist yet.
- `TypeFieldInfoReflectionCache.GetFieldInfos` no longer throws a `NullReferenceException` for an interface type. An interface has no serialized fields.
- `PresenceService.SetPlayerStatus` escapes the description. Before, a description with a quote or a backslash gave a request body that is not JSON.
- `BeamContentId.ToJson`, `BeamContentManifestId.ToJson`, `BeamPid.ToJson` and `BeamStats.ToJson` escape the value.
- JSON that is nested deeper than 256 levels is refused with an exception. Before, reading or writing it ended the process with a stack overflow.
- `Json.Deserialize(byte[])` reads an escaped emoji such as `"\ud83d\ude00"` as one character, and a document that starts with a byte order mark is read. Before, the emoji became six replacement characters and the document with the mark came back as `null`.
- `Json.Deserialize<T>` reads `short`, `ushort`, `byte`, `sbyte`, `uint`, `ulong` and `char` fields. Before, it threw.
- A whole number above `long.MaxValue`, up to `ulong.MaxValue`, is read exactly, as a `ulong`. Before, it was read as a `double` and could come back as a different number. In an untyped JSON tree such a number is now a `ulong`, so take numbers of a tree with `Convert.ToDouble` or `Convert.ToUInt64` and not with a cast. In content, a `ulong` field reads `ulong.MaxValue`, which threw before, and a `decimal` or `string` field that is given such a number gets its digits.
- `beam unity release-shared-code` refuses an `--extra-source` destination, or a package relative path, that leads outside its target folder.
- `content history` and `content snapshot` no longer hang forever on a zero-byte content, history or changelist file. A file that stays empty or locked is read five times, 250 ms apart, and then the command fails with an error that names the file. `content ps` already gave up after five reads; it now waits 250 ms between them instead of 25 ms.
- Stopping a stack operation that is still running from the local stack page no longer fails now and then on Windows with "The handle is invalid".
- Stop on the local stack page no longer starts while the command it interrupts is still running. When that command, or a process it started, cannot be ended, or has not exited after 5 seconds, Stop is refused with the reason and the command stays the current operation.

### Added

- `MessageRailRecipient.clickTrackingUrl` — the per-recipient call-to-action URL the platform mints and signs for the click stage, next to `openTrackingUrl`. An email rail links its button to it so clicks are recorded; empty when tracking is off.

## [7.4.1]

### Fixed

- `ContentManifestEvent` now exists only in `Beamable.Tooling.Common`, so code that names it (e.g. `Subscribe<ContentManifestEvent>(...)`) builds again instead of failing with CS0433.

## [7.4.0]

### Added

- `content save` accepts `--original-files` and `--model-properties` to preserve JSON fields outside the engine's model. Use `--expected-file-hashes` for reviewed replacements. Unsafe edits exit with code 7. Files changed since load return code 8.
- Added incoming-change classification and `--no-auto-sync` for `content ps` and `content history`. Reconciliation previews reject stale local or realm revisions.

### Fixed

- `content save` returns exit code 8 when a reviewed file's hash no longer matches or the file was deleted after loading or review.
- `content history` returns all entries when `--manifest-uids` is omitted.
- `content ps` fetches the latest realm manifest on startup. During Local Mode exit, the watcher subscribes before checking for incoming changes and leaves files untouched until activation.
- `beam project open` supports .NET 11 by adding only missing projects to the solution.
- `beam server serve` no longer leaks about 2 MB per command or slows down over time. Commands keep the server's logger intact.
- CLI commands that don't need Java skip Java 8 discovery, saving about 18 ms at startup. In benchmarks, warm server commands fell from about 46 ms to 10 ms. `--java-path` help no longer probes for Java.
- `beam server serve` streams results to Unity about 3× faster with a third of the allocations in benchmarks. The response format stays the same, and disconnecting cancels the command even without a logger.
- Discovery reports the running CLI version, including development revisions. Telemetry collector startup and shutdown leave unrelated commands running.
- Fixed content history pagination, watcher cancellation and cleanup, shutdown acknowledgement retries, and recovery after partial reconciliation failures.
- `MustBeComparatorString` validates per field through `ComparatorStringKind`. Stat rules also accept `neq`, `gte`, `lte`, and long-form names (`equal`, `notequal`, `greaterthan`, `greaterthanequal`, `lessthan`, `lessthanequal`). Offer purchase rules accept `eq`, `ne`, `gt`, `ge`, `lt`, and `le`. Cohort rules accept only `eq` and `ne`. Use `ne` for nonmembers.

### Changed

- `content save` validates before writing and keeps files and timestamps intact when properties are equivalent. It writes changes one item at a time. Write failures exit with code 5.
- Publishing requires a local or realm choice in `content resolve` for incoming changes and unverified history. Keep `referenceManifestId` in JSON. Empty or null values need review. Files without it fail to load.

#### Other changes

- `beam local run` moves services to a free port when an external process holds their port and updates routes. Detached reruns reuse reassigned ports. Docker ports, Caddy's port 8080, and stale stack processes still report conflicts. Requires matching BeamableAPI routing and Compose changes.
- `beam local run` adds Grafana and forwards logs for all stacks, including existing ones. Use `:no-logs` to opt out. Requires a BeamableAPI checkout.
- Local stacks with C# hosts now apply BeamableAPI's ClickHouse migrations so microservice telemetry reaches the portal. Existing stacks pick up the step automatically.
- `beam local run <stack>:remote-ms` sets up a shared AWS tunnel on macOS and Linux. Microservices deployed to Fargate with `beam deploy release` can call back to the stack. Their logs reach the local portal. Requires AWS access and BeamableAPI's `remote-ms.json`. Use `--dry-run` to check prerequisites. Override defaults with `remoteMsRoleArn`, `remoteMsSettingsParameter`, and `remoteMsName`.
- `beam portal --console` opens the new Portal signed in as the CLI user. Use `--portal-url` to target another deployment.
- Implement `IMessageRailFederation<T>` for push, email, or in-game campaign delivery and user registration. The contract supports per-player results, provider batch limits via `maxBatchSize`, and retriable rejections via `OverCapacityStatus`.
- `MailMessage.metadata` and the generated mail models carry journey attribution (`beam_outreach` and `trackId`). Ordinary mail leaves it null.
- `AbsMailApi` reports `beam_opened` when journey mail is marked read, using `outreachId` and including `trackId` when present. Tracking failures leave the read state intact.
- In `MessageRailSendResponse.params`, use `MessageRailContract.DeliveryModeKey` with `DeliveryDurable` to record `Delivered` alongside `Sent` for messages that need no separate receipt.
- Journey publishing uses `IFederatedMessageRail<T>.CheckMessageRailConfig()` to catch missing or invalid provider configuration. An unreadable configuration returns `UNKNOWN` and allows publishing.
- `beam local logs --forward` sends OpenTelemetry severity so Loki can classify lines without a level keyword.
- `beam project run` binds generated zone Portal extension clients to `BeamZoneSdk`, matching `generate-portal-extension-clients`.

##### Security

- Updated `Microsoft.OpenApi` and `Microsoft.OpenApi.Readers` to 1.6.31 to fix the YAML alias denial-of-service issue (GHSA-7pxr-59rr-hqj2).
- The CLI no longer ships vulnerable versions of `System.Security.Cryptography.Xml` and `System.Security.Cryptography.Pkcs`, which `System.ServiceModel.Primitives` brought in.

## [7.3.0] - 2026-10-08

### Changed

- CLI HTTP requests now retry `429 Too Many Requests` up to 5 times with jittered exponential back-off instead of failing the caller.
- CLI startup network calls (alias/cid resolution and token refresh) are now bounded to 8 seconds and non-fatal, so an unreachable or half-up backend warns and continues offline instead of hanging every command.
- `beam project run --with-group` now staggers its service fan-out, so parallel `generate-env` calls no longer trip the gateway's rate limiter.
- Portal extension "open in browser" landing URLs now honor the `--portal-url` override.
- Update `MongoDB.Driver` dependency to `3.11.2`.
- Update `SharpCompress` dependency to `0.50.4`.
- Update CLI `OpenTelemetry` dependencies to `1.18.0`.

### Fixed

- `content ps --watch` now recovers from filesystem watcher overflow by performing an authoritative full rescan instead of leaving consumers with an incomplete local content state.
- A portal extension whose rebuild throws no longer takes down the whole `beam project run` process. `FileSystemWatcher` callbacks run on thread-pool threads, so an escaping exception killed every service and extension in the group rather than just the failing one; the failure is now logged and the rebuild stays a failed rebuild. Concurrent rebuilds are also serialized, since two file-change events could reach the builder at once and collide writing `metadata.json`.
- Improve OpenAPI schema population
- `beam project run` no longer hangs silently when a portal extension or embedded-Mongo service fails to start. Those faults were unobservable behind infinite sibling tasks; they now log, emit a terminal stream update, and release the waiting consumer.
- `beam project run` progress no longer freezes at "Bundling Beamable Properties…" when a service dies during `generate-env`; both the structured and plain-text milestone tables are now consulted on both transports.
- A failing `POST /basic/auth/token` no longer mutually recurses into a stack overflow, because auth-token requests are excluded from the token-refresh retry path. Timeout retries are also no longer an unbounded fixed-delay loop, since the retry count is now carried through the internal retry instead of being reset.
- Web SDK code generation fixes: colliding generated method names are disambiguated with a `By{Param}And{Param}` suffix (they previously emitted duplicate top-level declarations, a `SyntaxError` in the ESM build); duplicate `export type` declarations are collapsed by name and the static type collections are cleared after each generation, so types no longer leak across microservices or across repeated generations in a long-lived process such as the MCP server; and `oneOf` members are routed through the type mapper, fixing a null reference on inline, primitive, and nullable schemas.
- Content checksums use definite ordering by way of `Ordinal` sorting as a tie-breaker on `OrdinalIgnoreCase` sorting, and always recalculate checksums of incoming content items in case the published content has a differently-calculated checksum. This prevents identical entries from showing as different.
- Improved Microservice ID calculation to reduce container image rebuilds when the code is identical.
- Allow tuples in C# Microservice callable parameters.
- Improved output sequencing for concurrent CLI commands so that errors and command output reach Unity intact.
- Preserve log context across Promise `await` boundaries.
- Generate valid OpenAPI component IDs for tuple callables and preserve their C# types in generated clients, including nested tuples and tuple collections.
- Report failed MSBuild targets as failed builds, including when compiler diagnostics are empty or missing. Project builds now return a nonzero exit and surface the underlying build output in Unity.

## [7.2.3] - 2026-08-26

### Added

- Added `beam unity verify-package-metas <packagePath>`, which fails when a Unity package contains an importable directory with no sibling `.meta` file.

### Fixed

- Fixed `beam unity download-all-nuget-packages` deleting folder `.meta` files before the replacement source was downloaded, which shipped Unity packages containing folders Unity then ignored. The generated files are now deleted, the replacement source is downloaded, missing folder metas are backfilled, and only then are still-empty folders pruned. The same sequence is used by `beam unity release-shared-code`.
- Fixed generated Unity `.meta` guids being derived from the absolute output path, so the same file now gets the same guid on a build machine and in a local checkout. Guids already present in the Unity tree are reused rather than recomputed.
- Fixed generated folder `.meta` files using the script `MonoImporter` template instead of `folderAsset: yes` with `DefaultImporter`.
- Fix logging unexpected curly-brace expressions.
- Portal extension scanning no longer excludes sym linked package files
- Fixed orphaned Unity .meta files left behind when cleaning generated Beamable source directories.

## [7.2.2] - 2026-07-16

### Fixed

- Fixed an issue where SmallerJson was not serializing/deserializing null fields to default values.

## [7.2.1] - 2026-06-30

### Changed

- Validation of the content no longer can automatically try to update the content value

## [7.2.0] - 2026-06-16

### Added
- New Commands `project add-replacement-type`, `project list-replacement-type`, `project remove-replacement-type` to manage Unreal replacement types.
- Unreal Types for Microservices FColor, FVector, FLinearColor, FIntVector, FGameplayTag, FGameplayTagCOntainer, FSoftObjectPath.
- Semantic Types for Beamable Classes with custom serialization and deserialization
- A `.beamroot` file will stop the CLI's search for a `.beamable` folder. 
- Added internal `content history` command suite to power engine integrations for inspecting history of content changes to a realm.
- MCP Server Configuration for Beamable CLI. Use `beam mcp setup` to configure in your project.
- Agentic AI Skills for working with beamable. Use `beam install-ai-skill` to install it in your project.

### Changed
- Update `AbsInventoryApi` and `MicroserviceInventoryApi` to use new Auto-generated IInventoryApi with Inventory filtering support.
- Update `deploy release` and `deploy plan` with new optional parameter `--max-parallel-count` to control the max number of services that can be built simultaneously. This is to help with out-of-memory issues on machines with low resources.
- Removed 5% sample rating for OTEL traces so we can get all traces from portal extensions and errors that happens in the CLI.
- Improved Content Publish command performance by adding size-aware batching and retry.
- Refactored calculation of directory size, 2x performance improvement.
- Refactored generation of local manifest data, 20x performance improvement.
- Added support to Max Concurrent Upload for `deploy release`.

### Fixed
- Resolved issues in the token refresh flow where the CLI did not properly refresh, and persist the access token.
- Concurrency issue in `Promise` code that could lead to deadlock scenario in multi-threaded code
- Fixed issue that considered types used in ServerCallable methods on Microservices to be generated to client code.
- Creating microservices when CultureInfo is expecting `,` instead of `.` as the decimal separator.
- Fix an issue where some summary tag were missing the closing tag, which produced a truncated summary tag.
- Setting environment variable ``BEAM_NO_TELEMETRY`` or the ``BeamCliAllowTelemetry`` config now prevents collector ps process from starting
- Fixed .NET framework argument parsing issues related to culture and locale handling.

## [7.0.1] - 2026-04-02
### Fixed
- Fix an issue where some summary tag were missing the closing tag, which produced a truncated summary tag.
- Fixed an issue where some MSBuild version could not properly build because of some MSBuild static methods not available in that environment, now are replaced for lower-common-denominator equivalents.

## [7.0.0] - 2026-02-19
### Added
- `net10` support
- typed `ResolveAll` method for resolving content refs

### Fixed
- support for Docker API 1.52. 
- possible `IndexOutOfBounds` error when running `beam project ps` due to nameless docker containers
- common projects no longer attempt to resolve Beamable Otel Collector
- do not log into archived realm as default selection with --ignore-pid is given to `beam init` [4245](https://github.com/beamable/BeamableProduct/issues/4245)
- setup.sh was relying on a fixed Go version; we now support Go 1.24.x.
- CLI server evicts manifest cache after paths-to-ignore or extra-paths have been modified. 
- `beam otel logs` command renders log attributes [4493](https://github.com/beamable/BeamableProduct/issues/4493)
- `beam config --set` will properly delete values from local overrides
- `PackageVersion` greater than and less than comparison now works when difference comes to patch level

### Changed
- Autogenerated API layer uses new type name and fields for the new Realms API
- Use `ForceRemoteStorage` on C#MS builder instead of `MicroserviceBootstrapper.ForceUseRemoteDependencies`
- Deprecated `LocalEnvCustomArgs`, use the `LocalEnvModifier` instead. 
- Newer Beam Auth API schemas use AuthV2 prefix.


### Issues
- Newly created content published by other developers working on the same realm as you will appear as deleted instead of automatically being downloaded.

## [6.2.2] - 2025-12-15
### Changed
- Content Snapshots now produce sorted content ids and also sorts the properties; this makes viewing snapshots in VCS-diff-viewers easier.   

## [6.2.1] - 2025-11-20
### Fixed
- Reverted content serialization caching

## [6.2.0] - 2025-11-19
### Changed
- `project ps` command now also outputs storage object dependencies for services that has them.
- Improved ContentTypeCache to avoid unnecessary allocations and improve performance.

### Fixed
- Fixed an issue where Unity's `AssetReference` type fields were set to null instead of their default value when creating new content.

## [6.1.0] - 2025-10-31
### Added
- New Option to Restore Snapshots in additional mode (It will keep all local content and just replace or add new contents to it)
- Otel Metrics enabled for CLI

### Changed
- CLI requests are no longer retried more than once for invalid token
- The Content Manager now correctly updates reference manifest UIDs for all outdated content, including contents copied from folders.
- Updated Beamable docs reference for the new documentation page

### Fixed
- Fixed an issue when generating MakeAuthenticatedBlueprintRequestProcessor for Unreal was missing context parameter.
- Fixed an issue where `.gitignore` files were not being packed into Beamable dotnet templates.

## [6.0.0] - 2025-10-14
### Added
- CLI reports telemetry data to Beamable
- `beam telemetry` command suite for managing Open Telemetry collectors, log data, and configuration
- `beam deploy plan` includes new `--docker-compose-dir` option to generate a docker compose project that can be used to run services locally
- `beam project generate-env` no longer includes realm secret by default. Pass `--include-secret` to opt into realm secret. 
- `beam project generate-env` can write a `.env` file of required environment variables by passing a `.env` file path to the command. 
- Added `microServiceId` field to `MicroserviceServiceProviderRequest` to enable backend service grouping for proper microservice instance counting

### Changed
- `snapshots` for content now support multiple per realm snapshots for contents instead of only one main snapshot folder.
- Event subscriptions use the developer's access token for authentication instead of the realm secret. 
- `beam services` command suite is marked as internal
- Rider IDE will be forced to re-run Beamable targets on project builds
- `EnableUnrealBlueprintCompatibility` property is now added automatically to any `.csproj` created in a Beamable project that is linked to an Unreal project.
- Default project template's `.gitignore` explicitly includes the `.csproj` and `.sln` files. 
- CLI no longer indefinitely retries all HTTP requests that failed with a 50x response

### Fixed
- `content ps` allows non-`.json` files in any of your content folders.
- `beam unreal init` command allows path to the Unreal Sdk had a `.` in it.
- C#MS Static Analyzer no longer adds `EnableUnrealBlueprintCompatibility` incorrectly.
- C#MS Static Analyzer with `EnableUnrealBlueprintCompatibility` enabled allows generic types with (`Promises`).  
- Improved error message when user is not logged into CLI.
- `beam project ps` no longer reports remote storages incorrectly
- Issue that `beam project logs` were skipping logs

## [5.4.3] - 2025-12-04
### Fixed
- `content ps -w` no longer hangs forever when invoked from CLI server
- validation case issue for rewards in `game_types` content

## [5.4.2] - 2025-09-24
### Fixed
 - Issue when deserializing content with any fields that have the Attribute `[IgnoreContentField]` 

## [5.4.1] - 2025-08-29
### Fixed
 - Fixed an issue with how `beam content publish` command retrieves information from the developer user. This resolves potential lockups that could occur in certain realms during content publishing.

## [5.4.0] - 2025-08-27
### Added
- Support `ts` and `js` shorthand for the `--lang` option in the `project generate web-client` command.
- `beam content snapshot` command creates a new snapshot based on your local contents.
- `beam content restore` command takes `--name` to restore your local content based on the snapshot path or name. It can also take `--delete-after-restore` to delete the snapshot after restoring it.
- `beam content snapshot-list` command list all snapshots under the local and shared folders with the changes for each content.
- New utilities in the Lobby that helps handling server provisioning and updates in the player/global data.
- `IFederatedGameServer`'s `ServerInfo` schema now allows for modifying other lobby properties than just player/global data.  

### Changed
- Changed how `beam fed list` finds the implemented federations. Now `federation.json` is obsolete and replaced by the OpenApi specifications. 
- Changed how federations are detected. Federation.json is not needed anymore, instead the federations are found by openApi specs.
- Removed CodeAnalyzers and CodeFixers that were validating federation from Federation.json

### Fixed
- Projects using the `project-root-path.json` file can now use `beam services run` again, [4323](https://github.com/beamable/BeamableProduct/issues/4232)
- Announcements deserialization issue which weren't correctly deserializing Announcements gift [4228](https://github.com/beamable/BeamableProduct/issues/4228)

### Removed
- `beam fed add` Command as it isn't being used anymore
- `beam fed remove` Command as it isn't being used anymore
- `beam fed set` Command as it isn't being used anymore

## [5.3.1] - 2025-08-06
### Fixed
- `beam project share-code` copies all dll dependencies into Unity, and adds debug logging.

## [5.3.0] - 2025-08-05
### Added
- `beam project` commands that take `--ids` also take a `--exact-ids` option to pass an explicitly _empty_ list of ids. 
- `beam project add-paths` command to add paths to the `project-paths-to-ignore.json` and `additional-project-paths.json` files. 

### Changed
- `generate-client-oapi` command can generate a subset of services using the `--ids` flag.

### Fixed
- `beam deploy plan` no longer breaks when `publish.json` file does not exist due to an empty workspace folder.

## [5.2.0] - 2025-07-30
### Added
- Added a new command `project generate web-client `, which generates typescript/javascript web client code for calling c# microservices.
- New Static Analyzer for Generic Types on `Microservice` classes; 

### Fixed
- `beam deploy` commands handle non JSON `docker build` logs, which fixes error where builds couldn't find the docker image id of successfully built services. 
- `beam publish` commands now updates published content reference manifest UID for the published one
- `beam checks scan` MongoDB validator for `MongoDB.Driver 3.3.0` no longer adds incorrect xml to `.csproj` files

### Changed
- `beam content sync` command emits a progress event on initial content downloads

## [5.1.0] - 2025-07-23
### Added
  - `developer-user-manager ps` command that watches your developer users files to check if there's any user created/removed/updated.
  - `developer-user-manager create-user-batch` command that create multiple developer users in a batch, it can received a list of templates to copy from.
  - `developer-user-manager create-user` command that can create one developer user.
  - `developer-user-manager remove-user` command that remove the user from the local files (it will not remove from the portal).
  - `developer-user-manager save-user` command that can save a new developer user in the local files.
  - `developer-user-manager update-info` command to edit the local files informations like alias, description and etc.
- Improved diagnostic information for failures in `beam project generate-client --logs v` and better error messaging  
- `beam org games` command will fetch list of available games
- `beam content` commands for handling multiple content manifest ids

### Changed
- `beam services run` command now forces cpu architecture to be linux amd64 by default, with `-pfcpu` option to make it use the user's machine
- `beam deploy release` requires explicit typing `yes` to deploy, unless the `--quiet | -q` flag is given. [4101](https://github.com/beamable/BeamableProduct/issues/4101)

### Fixed
- Fixed issue in the `beam checks scan -f *` command that would cause the fixed code to break serialization of federations.
- Fixed issue in `beam project generate-client` command (for Unreal's code-generation) that caused internal `AdminRoutes`'s Callables (health-check/docs every microservice has) to be seen by the UE generation.
- `beam project ps` shows remote running storage objects [4146](https://github.com/beamable/BeamableProduct/issues/4146)
- `beam init` no longer tries to use old PID when switching CID [4178](https://github.com/beamable/BeamableProduct/issues/4178)
- Content serializer will not serialize `null` Optional values as default values of optional type.

## [5.0.4] - 2025-07-02
### Fixed
- Added check to verify that users actually have the required permissions for the various `ps` commands to work. At the moment, due to a backend bug, the permissions must be set per-realm as an Admin.
- Beamable content downloads ignore SSL when networking with the known Beamable CDN

## [5.0.3] - 2025-06-24
### Fixed
- Fixed issue with `content publish` when a content has a `link` field (this would cause the publish to fail).

## [5.0.2] - 2025-06-23
### Fixed
 - Fixed issue with the `content replace-local` command that wasn't replacing the manifest id reference after copy the content from a realm to another.

## [5.0.1] - 2025-06-18
### Fixed
- Fixed issue with the `project logs` command that could cause the command to fail to exit cleanly when the service process was killed. 
- Fixed issue a performance issue with the `content ps`, the watcher wasn't recognizing actions for batch execution.
- `Promise.Recover` no longer hangs forever when callback throws an exception
- CLI no longer throws internal argument exceptions on large log messages
- Fix `unreal init`, it wasn't triggering the re-generate uproject when called by the `beam_init_game_maker.sh`.
- `init` and `login` commands won't attempt to retry new passwords with `--quiet` flag
- `login` and `me` commands emit data and error streams

### Added
- Added a new command `content tag set`, which can be used to replace tags in the contents.
- Added `DefaultToInstanced`, `EditInlineNew` tags for Unreal serializable types. That helps to use those types as serializables in the content window.
- `me` command includes realm role permissions


## [5.0.0] - 2025-06-06
### Added
- New Code Analyzer to return compile time error for async void Callable methods.
- New Code Fixer to fix async void Callable methods on IDE.
- New Code Analyzer to validate Federations.
- New Code Fixer to Implement possible fixes for Federations.
- New Code Fixer to Solve Microservice classes missing Attribute or Partial keyword. 
- New Code Analyzer to Check if Microservice Callable Methods return are inside Microservice Scope (Needs to be enabled by adding `<BeamValidateCallableTypesExistInSharedLibraries>true</BeamValidateCallableTypesExistInSharedLibraries>` to MS C# project)
- New Code Analyzer and Fixer for Microservice ID non matches the `<BeamId>` csproj property.
- New Code Analyzer and Fixer for non-readonly static fields on Microservice classes.
- Added support for Int32 and FString on Enum deserialization in Unreal code generation.
- Enums in the Unreal code gen is now EBeam[ENUM_NAME] instead of E[ENUM_NAME]. We decided to update our enums to avoid potential conflicts with external code enums.
- New Microservice Client Code Generator for Unity that used OAPI for the generation.
- `MicroserviceBootstrapper` creates OAPI document after building the Microservice
- Added support for generating `FDateTime` instead of `FString` in Unreal code generation.
- Added `beam config --set [--no-overrides]` command to enable local overrides to config variables like `PID`.
  The intended usage of this command is to allow a user to select their current realm WITHOUT changing the `configuration-defaults.json` file which is committed to version control.
- Added `beam org realms` command that prints out a list of all available realms for the requesting user.
- New `beam content` command pallet for SAMS and Engine-integration usage.
- CLI can emit open telemetry data when `BEAM_TELEMETRY` environment variable is enabled.
 
### Changed
- Logging uses `ZLogger` instead of `Serilog`
- Revise the categorization of all generated Blueprint nodes to enhance discoverability in Unreal Engine.
- `OptionalString` overrides `.ToString()` for easier print debugging.
- `beam me` command now also gives you back your active token information, but no longer gives you the `deviceIds` for a user
- `beam init -q --cid my-game --username my@email.com --password my_password` now honors the quiet flag correctly. It'll auto-select the realm as the oldest development realm.
- `IAccessToken`, the interface representing a Beamable access/refresh token pair, now exposes the `IssuedAt`/`ExpiresIn` data in addition to the `ExpiresAt` date.
- `beam checks scan` includes fixes for CLI 5 upgrade
- `beam org new` no longer creates an organization directly on the CLI. Instead it opens the browser to the Beamable portal registrations page
- `beam project generate-client` is no longer the default post-build action. Use `beam project generate-client-oapi` instead

### Fixed
- Fixed an issue in which running `beam deploy release` when CID was an alias resulted in an error in execution.
- Fixed `useLocal: true` in Scheduler Microservice invocation when the C#MS is remotely deployed.

## [4.3.8] - 2026-06-24

### Fixed
- Backported microservice content resilience: manifest and content-entry fetches now retry transient failures (timeouts, 429, 5xx, transport errors) with bounded exponential backoff and jitter, and a failed fetch no longer poisons the in-memory content cache.

## [4.3.7] - 2026-04-10

### Fixed
- Backported possible `IndexOutOfBounds` error when running `beam project ps` due to nameless docker containers

## [4.3.6] - 2026-03-13

### Fixed
- Backported content serialization performance improvements [4123](https://github.com/beamable/BeamableProduct/issues/4123)

## [4.3.5] - 2026-03-03
### Fixed
- Concurrency issue in `Promise` code that could lead to deadlock scenario in multi-threaded code

### Changed
- Lowered log level of `/docs` endpoint from `DEBUG` to `Verbose` [4461](https://github.com/beamable/BeamableProduct/issues/4461)

## [4.3.4] - 2025-08-01
### Fixed
- (backported from 5.2.0) - `beam deploy` commands handle non JSON `docker build` logs, which fixes error where builds couldn't find the docker image id of successfully built services.

## [4.3.3] - 2025-07-23
### Fixed
- `beam deploy release` Task completion error.

## [4.3.1] - 2025-06-05

no changes

## [4.3.0] - 2025-05-08
### Added
- `.beamignore` files may be used to ignore services and storages from the `beam deploy` commands.
- Hidden `--ignore-beam-ids` option can be used to ignore beam ids similar in addition to `.beamignore` files. [#4019](https://github.com/beamable/BeamableProduct/issues/4019)

### Fixed
- `beam deploy` commands no longer attempt to build non-existent source when `--merge` flag is used.

## [4.2.0] - 2025-04-04
### Changed
- `beam deploy` commands use solution level building instead of per-project [#3952](https://github.com/beamable/BeamableProduct/issues/3952)
- `beam project open` command can create a `.slnf` file to show a subset of projects based on the Unity project perspective.
- Refactor on `IstatsApi` and `IMicroserviceStatsApi` to now have new methods to handle Stats with better naming and usability. Older methods were flagged as `Obsolete`

### Fixed
- `beam project generate-client` creates clients with correct `ISupportsFederation` style interfaces directly from the CLI by loading available `IFederationId` types [#3958](https://github.com/beamable/BeamableProduct/issues/3958)
- `beam project open` works with Visual Studio
- `beam init` will save extra path files even when reinitializing a `.beamable` folder

### Added
- `beam deploy release` shows CID/PID information as part of release confirmation [#3954](https://github.com/beamable/BeamableProduct/issues/3954)
- `beam checks scan` command recognizes missing `.dockerignore` configuration where "!**/beamApp" is required as final line.
- `beam project generate-client` supports `--output-unity-projects` flag to specify custom Unity project output paths in addition to linked projects

## [4.1.5] - 2025-03-26
### Fixed
- Microservices Docker images can be larger than 2GB. [#3926](https://github.com/beamable/BeamableProduct/issues/3926)
- `beam deploy` commands use `--disable-build-servers` to prevent file locking
- `beam deploy` commands check that `docker` is running before starting
- `beam deploy` commands set `CopyToLinkedProjects` to `false` to avoid duplicate project copies.
- multi-threading issue `beam deploy` commands that led to `"local service does not exist"` error.

### Added
- `beam deploy` commands support new `--build-sequentially` option to run builds in sequence instead of all together

## [4.1.4] - 2025-03-20

### Fixed
- Improved DateTime deserialization.

## [4.1.3] - 2025-03-07

no changes

## [4.1.2] - 2025-03-06

### Changed
- Microservice docker builds use their project folder as a Docker Build Context, instead of the `.beamable` root folder.

### Fixed
- Deleting local storage objects now marks them as "archived" in remote deployment

## [4.1.1] - 2025-02-24

### Changed
- Autogenerated API uses correct `long` type for Mail time and expiration fields

## [4.1.0] - 2025-02-20

### Added
- `beam content pull` now accepts `content-ids "some.content.id,some.other.content.id"` option [#3878](https://github.com/beamable/BeamableProduct/issues/3878)
- `beam project remote-logs` command exists for advanced use cases
- `beam checks scan` command for finding known issues after CLI upgrades

### Fixed
- Unity project not being added to SAMS if it is a child of the SAMS
- `additional-project-paths` and `project-paths-to-ignore` being overwritten when calling `beam init`
- various CLI commands no longer break when the `.beamable` workspace is
  located in a directory with spaces in the path string. [#3866](https://github.com/beamable/BeamableProduct/issues/3866)
- beam fed add - fails to add inventory federation after adding login federation [#3873](https://github.com/beamable/BeamableProduct/issues/3873)

## [4.0.0] - 2025-01-24

### Added
- `project run` command includes `--require-process-id` option that will cause microservices to exit when given process terminates. [#3839](https://github.com/beamable/BeamableProduct/issues/3839)
- `beam token new-guest` internal command supports `-k` and `-v` pairs for initProperties for player init federation

### Fixed
- Fixed issue in `unreal init` command that could cause the Target file to fail being modified.
- `project generate-client` no longer fails on projects referencing `Microsoft.Extensions.Caching.Memory`, [#3844](https://github.com/beamable/BeamableProduct/issues/3844)
- CLI commands use local microservice federation unless the new `--prefer-remote-federation` flag is provided.

### Changed
- nuget package license and icon use baked files instead of links.
- re-running `beam init` in an existing beamable workspace will prompt for new CID and PID information. [#3456](https://github.com/beamable/BeamableProduct/issues/3456)

## [3.0.2] - 2024-12-17

### Fixed
  - Fix .gitignore not being created when passing cid/pid to the Init command

## [3.0.1] - 2024-12-09

### Fixed
- Source Generator analyzer would incorrectly accuse multiple partial implementations of being different classes. It no longer does that.
- Fixed issue in `beam_init_game_maker.sh` (`unreal init` command) when `OnlineSubsystemBeamable` was already installed in the project.
- Fixed issue in the Microservice Client Generation that would incorrectly generate a type that was already inside the `BeamableCore` generated types (from `AutoGenerated` namespace in Microservices).

## [3.0.0] - 2024-12-04

### Added

- `beam project enable` and `beam project disable` commands will set the `<BeamEnabled>` setting.
- `beam services build` uses Docker Buildkit to build Standalone Microservice images
- `oapi download` flag `--combine-into-one-document` for combining OpenAPI documents into one
- `beam deploy` command suite for planning and releasing deployments
- `beam portal` command suite for opening Portal
- `beam player` command suite for inspecting player data
- `beam logout` command removes auth tokens
- `beam fed` command suite for managing service federations
- `beam deploy` command suite for planning and releasing service deployments
- `--docker-cli-path` option overrides docker cli location used for Buildkit
- `--unmask-logs` option will show full tokens in verbose logs
- `--no-log-file` option will prevent verbose logs from being written to temp file
- `--emit-log-streams` option will send all logs as a raw payload with the type, `logs`
- `--no-redirect` option will prevent global tool invocations from redirecting to local tool invocations

### Changed

- `beam project ps --raw` includes an `executionVersion` representing the version of the Beamable SDK being used in the service
- `beam project ps --raw` includes an `processId` and `routingKeys` representing the locally running OS process id, if any, and the list of routing keys currently registered with the Beamable backend for that service.
- `beam project run` args modified: `--watch` is no longer supported due to underlying .NET issues. Added `--detach` to make it so that, after the service starts, we exit the command (the service stays running as a background process; stopped by `beam project stop` command).
- `beam project open-swagger` now takes in `--routing-key` as opposed to `--remote`. Not passing `--routing-key` gives you the same behavior as passing `--remote`.
- `beam temp clear logs` command will clear old log files in the `.beamable/temp/logs` folder.
- `beam version update` updates the local tool installation
- service deployments use buildkit via Docker CLI instead of Docker API.
- log files are kept in the `.beamable/temp/logs` folder and are cleared after each day if the total number of log files exceeds 250
- use local dotnet tool installation by default instead of global installation
- global invocations of `beam` will automatically redirect to local tool installations

### Fixed
- JSON output will correctly render optional types
- DockerHub 4.31 is supported via microservices using `host.docker.internal` instead of `gateway.docker.internal` to communicate to `localhost`

### Removed
- `beam services deploy` has been replaced in favor of `beam deploy`

## [2.0.3] - 2025-03-24

### Fixed
- `beam services deploy` retries local health check for services up to 5 minutes per service.

## [2.0.2] - 2024-09-25

### Added
- `matchType` field of the `Lobby` struct used by `IFederatedGameServer`

## [2.0.1] - 2024-06-17

### Added
- `--no-filter` option to `beam listen server`

### Fixed
- `beam project stop` will stop services running in docker
- `beam service ps`  was not working when calling it because it was trying to get the ImageId of storage objects
- common lib handling uses `.` as a default path instead of the empty string
- `UpdateDockerfile` update to fix common lib handling for docker builds

### Changed

- `beam service ps` now doesn't have the `--remote` flag and always return information updated with both local and remote

## [2.0.0] - 2024-05-24

### Added

- `--raw` option will output commands in machine readable JSON format
- `beam listen player` command monitors notifications sent to the logged in CLI user
- `beam listen server` command monitors server events
- `beam project run` command will run a dotnet project
- `beam project stop` will stop running dotnet projects
- `beam project build` will build a dotnet project
- Unreal Microservice client generation now correctly generates non-primitives used in C#MS signatures, including containers and nested containers.
- Unreal Microservice client generation now happens for all microservices at once and support shared code.
- `BEAM_DOCKER_URI` environment variable will override docker connection uri
- Added Bulk Edit Content command to the CLI (`beam content bulk-edit`)

### Changed

- Updates the Serilog and Spectre dependencies.
- Updated dotnet framework dependencies to maximize and enforce compatibility (minimum dotnet 6)
- Commands will use `--raw` output automatically when piped to another process
- Root commands with no action will automatically print `--help`
- `docs`, `profile`, `generate-interface` and http commands are marked as `[INTERNAL]`
- Commands automatically save the latest log to the temp path.
- Commands will log single outputs as JSON by default.
- Console logging no longer includes log level and timestamp.
- Logs containing GUID based tokens will be masked and only the last 4 characters will be shown.
- Unreal Microservice Client Code generation no longer appends the microservice name to serializable types.
- Microservices install with current CLI version
- Standalone Microservices no longer have a `LoadEnvironmentVariables` method, and connection strings are handled in the existing `Prepare` method.
- `beam project generate-env` command writes a blank `.env` file and returns connection strings over STDOUT instead.
- Generating microservice clients for Unreal now outputs them to a Plugin called `[ProjectName]MicroserviceClients` instead of placing it in some existing module.
- Internal commands are hidden unless `--help-all` is passed.

### Fixed

- `project add` Dockerfile path fixes.
- `project new-storage` path fixes.
- Progress bars and logs do not appear side by side.
- Fixed issue that caused incorrect code-gen of Unreal wrapper types in SAMS-Client code
- Docker will not connect at common unix home directory if `/var/run/docker.sock` is not available

### Removed

- `beam content` no longer directly opens content folder.

## [1.19.23] - 2024-10-23
no changes

## [1.19.22] - 2024-07-19
no changes

## [1.19.21] - 2024-06-18

### Changed
- config files use indented JSON

## [1.19.17] - 2024-04-04
### Changed
- `BEAM_DOCKER_URI` environment variable will override docker connection uri
- Standalone Microservices no longer have a `LoadEnvironmentVariables` method, and connection strings are handled in the existing `Prepare` method.
- `beam project generate-env` command writes a blank `.env` file and returns connection strings over STDOUT instead.
- Docker will not connect at common unix home directory if `/var/run/docker.sock` is not available

## [1.19.16] - 2024-03-2
no changes

## [1.19.15] - 2024-03-07
### Fixed
- Progress bars and logs do not appear side by side.
- Unreal Microservice client generation now correctly generates non-primitives used in C#MS signatures

## [1.19.14] - 2024-02-06

### Fixed
- Docker path issue when adding storage objects

## [1.19.13] - 2024-02-05
no changes

## [1.19.12] - 2024-01-22

### Added
- Better validation and error messages for add-unreal-project command code-path;
- Unreal Microservice client generation now correctly identifies whether or not the OSS UE Plugin is there and, if so, it'll add the microservices code to that module instead.
- Unreal Microservice client generation now checks whether or not the linked project is using the OnlineSubsystemBeamable plugin and, if so, checks if it is configured correctly. This catches the case where people add the OSS after the Microservice was already added to the project modules;
- CLI will now check if its necessary to run Unreal's Generate VS Project Files command after generating client code and, if so, will run and wait for it as part of the generate-client command (it is needed when new client callables are added/removed);

### Fixed
- Fixed issue that caused paths not to be stored relative to the `.beamable` folder correctly
- Fixed issue that caused incorrect `\\` to be used instead of `/`
- Fixed serializer generation to correctly use `TCHAR` as opposed to `wchar_t`
- Fixed `FGuid` serialization to always serialize with digits + hyphen + lower case;

## [1.19.11] - 2024-01-12

### Added
- `beam config realm` command suite for working with realm config via the CLI.

### Fixed
- Stack traces from Dependency Injection, `GetService`, show inner stack trace instead of Reflection based stack trace.

## [1.19.10] - 2024-01-05

### Fixed
- fixed issue an issue that would cause an NRE if an existing service had no federated component when running services deploy command

## [1.19.9] - 2023-12-20

no changes

## [1.19.8] - 2023-12-15

### Fixed

- OpenAPI generation fixes.

## [1.19.7] - 2023-11-29

no changes

## [1.19.6] - 2023-11-22

no changes

## [1.19.5] - 2023-11-15

### Added

- Auto generation handles trials and session services.

### Changed

- API code-gen now generates structs with properly initialized fields.

## [1.19.4] - 2023-11-02

### Fixed
- `--reporter-use-fatal` channel supports JSON strings

## [1.19.3] - 2023-10-26

no changes

## [1.19.2] - 2023-10-11

### Fixed
- `beam services deploy` no longer times out.

### Changed
- Templates update with refactor to improve it receiving updates and fixes in the future.

## [1.19.1] - 2023-09-22

no changes

## [1.19.0] - 2023-09-20

### Added

- `content tag`, `content tag add/rm` commands. We are supporting passing content ids as list seperated by commas or as a regex pattern.
- Improved `CliRequester` error logs.

### Fixed

- Fixed if older version of templates are installed, allow `beam project new` continue without installing latest templates
- Detect no services found scenario in `beam services ps`.
- Fixed Powershell users having blue-on-blue text when selecting options.
- When executing a microservice that depends on a storage through the IDE, the storage was not booting up in docker.
- Add more information logs when executing C#MS through the IDE.

## [1.18.0] - 2023-09-01

### Added

- Support for storing local content from multiple namespaces.
- Filter out storage objects from `beam services enable` selection wizard.
- `beam project new` now have --disable flag to create service as disabled on publish.
- Ability to retry again if alias or username or password is entered incorrectly.
- Commands which require config to work will be cancelled if no config is available.

### Fixed

- `beam services deploy` fetches current realm snapshot before deploy, allowing publication of new services without old services.
- Validate cid and resolve alias to cid on Microservice deploy.
- Standalone microservices now write federated components to the manifest when deployed.
- Creating a new project with NET 6.0 no longer fails to install templates.

### Changed

- `run-nbomber` cli command accepts a json file as body for request instead of an argument.

## [1.17.3] - 2023-08-21

### Added

- Add `Beamable.Common` as dependency to SAMS Common project

### Changed

- `beam project {new/add}` does update SAMS Beamable dependencies during project creation.
- `beam project update-unity-beam-package` command for installing and updating Beam packages in Unity projects.
- Requests commands (`beam {get/put/post/delete/me}`) always output result to console.

### Fixed

- Fix issue with archived realms showing in options when selecting realm
- Rerunning `beam services run` will detect code changes
- New projects created with `beam project new` will include the required `Microsoft.OpenApi.Readers` package
- If an internal `dotnet` command fails, `beam` will now emit the logs of the failed command
- Improved installed templates detection

## [1.17.2] - 2023-08-10

### Added

- Added missing XML documentation to CLI related code, enable `TreatWarningsAsErrors` in CLI project.

### Fixed

- `--log` option correctly changes desired log level.
- `beam project {new/add}` commands work if called from other directory than the one with Beamable config.

## [1.17.1] - 2023-08-10

### Added

- `beam services run` takes a `--force-amd-cpu-arch` flag that will force the built CPU architecture to `linux/amd64`
- Auto install Beamable templates
- Add `beam services stop` to stop locally running container for selected Beamo services
- Add refresh token to open-swagger url

### Fixed

- Fix issue with cli crash when linking unity/unreal project that scans over protected folder
- Fix `beam project open-swagger` and `beam project open-mongo` when service name or storage is not specified
- Fix `beam project open-swagger` and `beam project open-mongo` when multiple service name or storage exist in the same directory, user can now select the service name or storage to use
- `beam services deploy` will force build services to `linux/amd64` CPU architecture for usage on Beamable Cloud
- Fix `beam open-mongo` returning wrong command to execute when storage is not running
- Fix open-swagger case sensitivity problem

### Changed

- newly created service will have `ShouldBeEnabledOnRemote` as true in `BeamoServiceDefinition`
- when creating new storage, service dependencies are all selected by default

## [1.17.0] - 2023-07-27

### Added

- `beam project generate-ignore-file` command to generate an ignore file in config folder for given VCS
- `beam services get-connection-string my-storage-name` retrieves the local connection string
  for the specified micro-storage
- `beam services get-connection-string my-storage-name --remote` retrieves the remote connection string
  for the specified micro-storage
- Add `--quiet` to ignore confirmation step when retrieving connection string

## [1.16.2] - 2023-07-12

### Added

- create default `.gitignore` file during `beam init` if none is present
- `beam version` commands to manage CLI version install
- Add NET 7.0 as second target for CLI

### Fixed

- Fix issues with `ShowLoading` helper function caused by rethrowing
- Pull `mongo-express` in `project open-mongo` command if needed

### Changed

- If there is only one Microservice, `beam project open-swagger` work without passing Microservice ID
- If there is only one Storage, `beam project open-mongo` work without passing Storage ID

## [1.16.1] - 2023-06-28

### Added

- `beam services deploy` accepts an optional `--docker-registry-url`

### Fixed

- `CliRequester` incorrectly assuming token needs refreshing instead of failed request
- `beam services deploy` uses docker registry endpoint derived from call to `/basic/beamo/registry`

## [1.16.0] - 2023-06-27

### Added

- `beam org new` creates a new Beamable organization
- `beam project logs` tails service logs
- `CLIException` now return error codes with valuable semantics (unknown and reportable errors are error code `1`;
  anything above 1 is a usage error that a user should be able fix)
- `beam docs` creates and uploads CLI documentation to Readme.com
- Added `project add` command that allows to create new project and add it to an existing solution

### Changed

- fix path issues in `project new` with different names for solution and project
- Split `services deploy [--remote]` command into `services deploy` (for remote) and `services run` for running services
  in local docker
- Autogenerated SDK for Unity now includes proto-actor API.
- fix issues with failing `project new` command
- `beam project open-mongo` opens the browser to `localhost` instead of `0.0.0.0`

### Fixed

- `beam project generate-env` loads `.dll` files into new context, allowing for multiple versions of similar libraries

## [1.15.2] - 2023-05-18

### Added

- Project commands such as `project new`
- Basic app structure
