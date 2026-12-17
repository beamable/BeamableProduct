## Unreleased

### Breaking

- **Message Rail generated API.** `messageRailPostMessages` answers `sendId` (the send's own id) with `recipients` and `repeats`, instead of `trackId`; `SendMessagesRequest` loses `delaySeconds` (a send is due when accepted) and gains `clickUrl`. `messageRailGetStaging` filters by `sendId` instead of `trackId` and answers `sends` (`RailSendSummary`: size, pending, settled, open, deadline) instead of `perFederation` (`FederationStagingState`, `BatchState` removed). The funnel-report route and `ReportRailFunnelStageRequest` are removed. `UnregisterUserWithMessageRailRequest` gains `registrationData`.
- `journeysGet` takes `segment` between `realm` and `skip`: a caller passing `skip`, `sort`, `tag` or
  `gamertag` by position must pass `undefined` for `segment` first, or its value is read as the segment.
- `account.confirmPasswordUpdate` requires `email`, the address the reset code was sent to
  (`ConfirmPasswordUpdateParams`). The backend will soon reject password reset confirmations without it.
- **Offers are Beamable's, not a provider's.** `JourneyOfferService` (`beam.journeyOffer`) becomes
  `OffersService` (`beam.offers`), over the `/api/offers/grants` routes (a grant is named by its id in
  the path):
  - `getOffers({ states?, federationId?, cursor? })` lists every provider's offers in one call, newest
    first, a page at a time (`next` → `cursor`). By default it returns what the player can still use,
    `Granted` and `Claiming`; ask for `Redeemed`, `Revoked` or `Expired` to read history.
  - `redeem(grantId, params?)` needs only the grant id. There is no transaction id: a redeem asked again
    is the same delivery, never a second one. Retry on `status: 'pending'` (it replaces
    `purchase-pending`). `RedeemOfferOptions` is removed with its `transactionId`; `params` is the
    second positional argument.
  - `JourneyOfferFederationId` becomes `OfferFederationId`.
  - `JourneyOffer*` schemas become `PlayerOffer`, `PlayerOffersPage`, `RedeemOfferResult`,
    `OfferItem`, `OfferAmount`, `OfferReason` and `OfferText`; `JourneyOfferState` becomes the
    `OfferGrantState` enum; `RedeemJourneyOfferRequest` becomes `RedeemOfferRequest`, without
    `grantId` (it is in the route).
  - The federation type is `IFederatedVirtualOffer` (was `IFederatedJourneyVirtualOffer`). Its
    methods are `GrantOffers`, `RevokeGrants`, `RedeemGrant` and `GetGrantAvailability`.
  - `PlayerOffer` gains `publicProperties` (the grant's own data from its provider, which can change
    per read), `publicPropertiesTruncated` and `providerStatus` (why the provider gave no answer on
    this read).

- **The journey `Conditional` node is gone, and `AnalyticsGate` replaces it.** `NodeKind.Conditional`,
  `ConditionalBodyDto`, `ConditionDto` and `ConditionKind` are removed, and `NodeBodyDto.conditional`
  becomes `NodeBodyDto.analyticsGate` (`AnalyticsGateBodyDto { filter, observePid, maxWaitMs? }`).

- **The journey-offer contract was reshaped.** `getEntitlements` becomes
  `getJourneyOffers(federationId, states?)`, and the route it calls becomes
  `GET /api/journey-offer/journey-offers`. `states` filters by lifecycle — omit it for everything,
  pass `['Granted']` for what a store screen wants. "Unredeemed" was never a state: it would also
  include revoked and expired.
- `JourneyOfferEntitlement` → `JourneyOffer`; `JourneyOfferEntitlementsResponse` →
  `JourneyOffersResponse`. `state` is now a closed union (`'Granted' | 'Redeemed' | 'Revoked' |
  'Expired'`) rather than an open string, and it is **capitalised** — the platform owns this state
  machine, so a store cannot invent a fifth value.
- **`JourneyOfferListingRef` and `JourneyOfferPrice` are gone**, and `JourneyOfferReward` is now
  `JourneyOfferAmount`. An offer carries `cost` and `rewards` as two lists of the same shape, at the
  same level — the two halves of one trade. The price used to hang off a storefront-listing wrapper,
  which meant a provider without a storefront had nowhere to say what its offer cost at all.
  Read `offer.cost[0].symbol` / `.amount` where you read `offer.listings[0].price` before.
- `amount` is now always a real quantity. A loot roll is `1` roll, not `0` of a prize; a store that
  cannot enumerate its payout leaves `rewards` empty instead.

### Added

- Zone segment property types: `customersGetZonesSegmentsPropertyTypes` lists a zone's custom types
  (`PropertyType`: name, storage, spreadsheet-style `format`), and `customersPostZonesSegmentsPropertyTypes`
  sets and removes them in one batch, with a result per item. `ZoneStat.typeId` names the type a catalog
  stat reads through; `ZoneStatPreset` names its built-in preset.
- `journeysGet` takes `segment`: only the submitted journey versions that read that segment.

### Changed

- **Claiming IS the purchase.** The provider spends on the player's behalf, so `redeem` is one call —
  not a commerce purchase followed by a settle. A client that buys first now charges the player twice.
- **`available` is re-evaluated on every read.** A journey can gate an offer, and the gate is checked
  when the list is read — so an offer the player could not claim yesterday unlocks by itself, with no
  new message. Never cache the list across a session.
- `unavailableReasons[].properties` carries structured facts (`attribute`, `target`, `current`) so a
  client can render progress, or decide to hide a row rather than show it locked. Prefer them over
  `message`, which was authored for an operator.
- Responses carry `contractVersion`, so skew is detectable rather than discovered as a parse bug.

### Fixed

- A zone-scoped requester (`pid` `ZONE_…`) refreshes an expired token in its customer's scope. It
  sent the refresh with the zone scope, which the gateway refuses without a zone role, so every
  refresh answered 403 "Requires Set() but got Set()". Realm-scoped refreshes are unchanged.

# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- **The offer federation is now explicitly the *virtual* offer federation.**
  `IFederatedJourneyOffer` is renamed `IFederatedJourneyVirtualOffer` and the default provider's
  id `beamable_store` becomes `beamable_virtual_store`. Real-money offers become a separate
  federation with its own contract, because they need platform product ids, a native purchase flow,
  receipt verification and an external settlement callback — none of which a soft-currency offer
  has any use for, and all of which every virtual provider was inheriting as fields it could not
  fill.

  Consequently `JourneyOfferPrice` drops `realPriceCents`, `currencyCode` and `productIds`: a
  price is now a currency `symbol` and `amount`. The gateway route, the reserved journey payload
  keys and the `JourneyOffer*` type names are unchanged — those are shared dispatch vocabulary
  across offer federations, in the same way one message-rail route serves push, email and ingame.

- **A journey condition has one evaluator: the platform.** `VerifyConditions` is removed from
  `IFederatedJourneyVirtualOffer` (four methods now), along with `JourneyConditionCheck` /
  `JourneyConditionVerdict` and the Portal's `offer-condition` extension site. A condition could name
  a federation of its own, which the gateway asked over HTTP; it bought a yes/no verdict about an
  opaque payload — no progress, no message of its own — and cost a method every provider had to
  implement, which Beamable's own store could only stub out as an empty verdict. **A store that wants a
  gate of its own reports it on `available` / `unavailableReasons`**, in `GetJourneyOffers` and
  `RedeemOffer`, where it can also say *why*.

  None of this is client-reachable: `VerifyConditions` was gateway→service only and was never a
  generated route, so `beam.journeyOffer` is unaffected. `conditionToken` still round-trips through a
  store opaquely, and an unmet gate's reason now carries `attribute`, `target` and `current`, so a
  client can render "Level 3 / 10" instead of only an operator's sentence — `current` travels only from
  a public stats namespace.

### Added

- `JourneyOfferService` (`beam.journeyOffer`) — the player half of the **virtual offer
  federation** (`IFederatedJourneyVirtualOffer`): `getEntitlements(federationId)` and
  `redeem(federationId, grantId)`, the only two journey-offer routes a player token can reach. The
  federation id is always a parameter; `'beamable_virtual_store'` is the default provider Beamable
  ships, not a special case. `redeem` resolves for a refused claim — check `success` on the body.
  Claiming does not pay out: a virtual offer is bought with soft currency through
  `POST /object/commerce/{playerId}/purchase`, and the claim settles the grant afterwards.
- `JourneyOfferEntitlement` now carries the offer inline: `offer`, `listings`, `available` and
  `unavailableReasons`. One `getEntitlements` call is enough to render a store screen, instead of
  a `GetOffer` fan-out per row. All optional — a provider may omit `offer` and the client falls
  back to the opaque `offerId`.
- `JourneyOfferReward` and `JourneyOfferItem.rewards` — what an offer actually gives the player,
  itemised, so a bundle can disclose its contents instead of reaching the player as a title and a
  price. `type` is an **open string** (`currency`, `item`, `entitlement`, `lootRoll`,
  or a store's own), so never switch on it exhaustively; render what you know and fall back to
  `title`/`symbol`. It is disclosure, not a receipt — never reconcile it against what landed, and
  an empty list means "this store cannot enumerate its payout", not "gives nothing".
- `JourneyOfferCatalogResponse.properties` — a catalog-level escape hatch, with two well-known keys
  (`withheldCount`, `withheldReason`). An empty `offers` list cannot distinguish "nothing authored yet"
  from "this store has listings but none it can offer here", and only the provider knows which; these
  let it say so in a sentence a surface renders verbatim. Absence means nothing was withheld.
- New journey-offer schemas: `JourneyOfferItem`, `JourneyOfferListingRef`, `JourneyOfferPrice`
  (a soft-currency `symbol` and `amount`, plus a display `label`), `JourneyOfferReason`,
  `JourneyOfferReward`, `JourneyOfferText`. Each of
  `JourneyOfferListingRef`, `JourneyOfferPrice`, `JourneyOfferReason` and `JourneyOfferReward`
  carries a `properties` escape hatch, so a third-party store can extend the contract without a
  version bump.
- `beam.on('segments.transition', handler)` — subscribe to segment membership changes. The handler
  receives a `SegmentMembershipChanged` (`segmentId`, `kind`, `cause`, `ruleVersion`, `timestamp`).
  It is an advisory signal to re-read, not a source of truth: delivery is best-effort, filtered
  server-side to players who appear connected, and not stored for an offline player — re-read the
  membership endpoints on receipt.
- `beam.on('offers.refresh', handler)` — the player's offers changed: new grants are visible, from a
  journey or the grant endpoint. The payload (`OffersChanged`) has no field; call `offers.getOffers()`
  on receipt. Best-effort and sent only to players who appear connected, so also read the offers when
  the store opens.
- `NotificationEventMap` / `SegmentMembershipChanged` types. `beam.on` / `beam.off` now accept both
  refreshable-service contexts and pass-through notification contexts. For a notification context
  the payload is handed to the handler as-is; no service `refresh()` is called.
- Native **React Native** build target (`dist/react-native`), selected automatically by Metro
  via the package `exports` `"react-native"` condition. Ships AsyncStorage-backed token,
  config, and content storage (`ReactNativeTokenStorage`, `ReactNativeConfigStorage`,
  `ReactNativeContentStorage`) as the built-in default — no explicit `tokenStorage` needed on
  React Native. Adds the `@beamable/sdk/react-native/polyfills` side-effect entry (installs the
  URL polyfill Hermes lacks) and optional peer deps `@react-native-async-storage/async-storage`
  and `react-native-url-polyfill`. Replaces the standalone `@beamable/sdk-react-native` adapter.
- `TokenStorage.hydrate()` — a concrete no-op hook (overridden by the React Native storage) the
  SDK awaits at the start of `connect()` so asynchronously-persisted tokens are loaded before
  the synchronous `isExpired` check.
- `BeamConfig.realtime.enabled` — opt out of the realtime websocket at init (defaults to `true`). Lets the SDK be used as a pure API client when there's no player to sustain a realtime session.
- `BeamConfig.realtime.connectTimeoutMs` — how long `Beam.init()` / `connectRealtime()` wait for
  the realtime socket to open before rejecting with a `BeamWebSocketError` (default `15000`, `0`
  disables it). The error names the socket host and says WebSockets may be blocked.
- `Beam.connectRealtime()` / `Beam.disconnectRealtime()` — public methods to start/stop the realtime websocket on demand (e.g. after creating a player via `beam.auth.loginAsGuest()`), and to cleanly tear the connection down.
- `BeamBaseConfig.host` — pass an explicit platform host URL to `Beam.init()` / `BeamServer.init()`.
  A built-in URL resolves to `dev`/`stg`/`prod` and any other URL becomes a custom environment,
  taking precedence over `environment`. This makes the CLI's `.beamable/config.beam.json`
  `{ cid, pid, host }` shape usable verbatim.
- `BeamEnvironmentRegistry.fromHost(host)` and `BeamEnvironmentRegistry.findByApiUrl(host)` —
  resolve a full `BeamEnvironmentConfig` from a host URL, trailing-slash-insensitive.
- `resolveBeamConfig()`, exported from the new Node-only `@beamable/sdk/node` entry point — walks
  up from a directory to the nearest `.beamable/config.beam.json` carrying both `cid` and `pid`,
  falling back to the `BEAM_CID` / `BEAM_PID` / `BEAM_HOST` env vars, and returns `{}` rather than
  throwing when nothing is found. Adds the `ResolvedBeamConfig` and `ResolveBeamConfigOptions` types.
- `beam.messageRail` / `beamServer.messageRail(playerId)` — a `MessageRailService` with
  `optIn(federationId, registrationData?)` and `optOut(federationId)` for player opt-in and
  opt-out on a message rail (`push`, `email`, `ingame`, or any deployed `IMessageRailFederation`
  id), plus the `MessageRailFederationId` type. Re-calling `optIn` refreshes a rotated push token.
- Generated API surface for journeys, data bindings, and the message rail: `JourneyApi`
  (draft, publish, status, funnel, deactivate, archive, reactivate), `DataBindingApi`,
  `MessageRailApi` (`register`, `unregister`, `messages`, `staging`), and segment property
  recompute on `SegmentsApi`.
- `beam.analytics` / `beamServer.analytics(playerId)` — an `AnalyticsService` with `track(event)`,
  `trackBatch(events)` and the never-throwing `trackSafely(event)`, plus the `AnalyticsEvent` type
  and the `FunnelStage` constant (`beam_delivered` / `beam_opened` / `beam_clicked` — the reserved
  names the journey funnel watches). The SDK could previously only *query* analytics
  (`analyticsPostQuery`) and had no way to emit at all, so a web or React Native game could not
  report journey funnel stages the way Unity and the native push SDKs do.
- `beam.mail` / `beamServer.mail(playerId)` — a `MailService` with `list(params)`, `get(id)`,
  `markAsRead(id)` and `update(params)`, plus the `MailState` constant object and the
  `MailStateValue`, `MailListParams` and `MailUpdateParams` types.
- Journey funnel `beam_opened` is now reported **automatically** when mail sent by a journey moves
  from `Unread` to `Read` through `MailService`, so a game writes no tracking code of its own.
  Push gets that stage from the handset echoing the notification payload back; in-game mail has no
  handset, so this is the equivalent interception point. Reporting is fire-and-forget and never
  fails the read — including when `AnalyticsService` was not registered, where reading
  `beam.analytics` throws rather than returning undefined. Register `MailService` and
  `AnalyticsService` together, or in-game journeys silently report zero engagement.
- `metadata` on the generated `Message`, `SendMailRequest` and `SendMailObjectRequest` schemas —
  the opaque per-message map a journey message rail stamps its `beam_outreach` / `trackId`
  attribution onto.

### Changed

- Bundle catalog APIs follow the reworked backend contract: `beamoGetBundlesHistory` is now
  `beamoGetBundlesReleases` (a paged release log) and `beamoPutBundlesChecksumsAcl` is now
  `beamoPutBundlesAcl`, since a bundle's visibility belongs to its name rather than to one
  published checksum.
- `beamoGetBundles` returns `BundleSummary[]` without the component arrays, bundle tags are a
  tag-to-checksum map, and `peerDependencies` is now `bundleDependencies`.
- `Beam.init()` now skips the realtime connection when `realtime.enabled` is `false` instead of always connecting.
- `getUserDeviceAndPlatform()` now detects React Native (`navigator.product === 'ReactNative'`) and
  reports `{ deviceType: 'Mobile', platform: 'React Native' }` instead of falling through to the
  Node/Desktop branch.
- `BeamServer.connect()` now awaits `tokenStorage.hydrate?.()` before reading token data, matching
  `Beam.connect()`.
- The package is no longer `sideEffects: false`; it declares `["**/react-native/polyfills*"]` so
  bundlers keep the polyfill import.

### Fixed

- Realtime subscriptions no longer stop firing after a reconnect. `beam.on` handlers were attached
  to the `WebSocket` instance current at subscribe time, and reconnecting replaces that instance —
  so every subscription silently died on the first dropped connection. `BeamWebSocket` now owns its
  message listeners (`addListener` / `removeListener`) and re-attaches them to the new socket.
- A throwing message handler no longer prevents other handlers for the same context from running.
- `Beam.init()` always settles. It used to hang forever when the realtime socket stayed
  CONNECTING (common behind corporate or TLS-intercepting proxies), when a reconnect was cut short
  by `disconnect()` (which left the socket stuck ignoring later close events), or when a close
  arrived during a reconnect. A failed initial connection now also stops retrying in the
  background, and `disconnect()` rejects a connect that is still pending.
- Realtime connection errors are actionable: a failed handshake reports the HTTP status the server
  returns for the handshake URL (e.g. 401 for a rejected token) instead of a generic "WebSocket
  error occurred", a failed refresh-token exchange includes its HTTP status, and a failure loading
  the realm's websocket config is no longer reported as a missing access token.
- The realtime websocket no longer fails with close 1006 on a device or emulator when the realm's
  client defaults advertise a loopback socket host. A `localhost` / `127.0.0.1` socket host is now
  retargeted to the configured `apiUrl` host, preserving the socket's own scheme and port.
- `BeamServerWebSocket` no longer rewrites `localhost` to `host.docker.internal` in the browser,
  which made the portal's socket target an unresolvable host and closed the connection with 1006.
  The Docker rewrite still applies to in-container Node microservices.
- Content manifest sync no longer sends the account id in the manifest `uid` query slot. Both the
  checksum and public-JSON manifest calls were one argument short, so `accountId` landed in `uid`
  instead of `gamertag`.

## [1.2.1] - 2026-06-03

### Fixed

- Content manifest fetch now treats a 404 response as an empty manifest instead of throwing, fixing portal extension startup when no content has been published.

## [1.2.0] - 2026-05-27

### Added

- Generated Stripe payment API calls: checkout sessions, webhook setup, and return URLs.

### Changed

- Updated auto-generated APIs and content manifest schemas to latest OpenAPI specs.

### Fixed

- Fixed useless regex escapes in `BeamJsonUtils`.
- Fixed session-start event for Athena pipeline.

## [1.1.1] - 2026-04-16

### Fixed

- `createStandaloneRequester` no longer requires a `pid`. When omitted, the `X-BEAM-SCOPE` header uses only the CID.

## [1.1.0] - 2026-04-16

### Added

- `codegen` script in `package.json` to regenerate TypeScript API types from OpenAPI specs via the CLI.
- New generated APIs: `BillingApi`, `CustomerApi`, `PlayerSessionApi`, `PlayerStatsApi`.
- `BeamWebSocket` now sends a `session-start` frame as the first message after connecting, carrying device and platform info that browsers cannot set via WebSocket upgrade headers.

### Fixed

- Code generator now quotes TypeScript property names that contain invalid identifier characters (e.g., `x5t#S256`).
- Code generator now produces distinct method names for PATCH endpoints instead of colliding with GET.
- `tsdown.config.ts` updated to use `import.meta.url` instead of `__dirname` for ES module compatibility.
- Code generator now correctly emits `w: true` (auth flag) for endpoints that require a bearer token. Previously, after the `ForcePlayerScopedAuth` OpenAPI processor renamed the security scheme from `user` to `auth` and `Reserailize` stripped reference info, `DetermineAuth` failed to detect auth requirements for all `basic` service endpoints — causing the SDK to omit the `Authorization` header on calls like `GET /basic/accounts/me`.
- HTTP response parsing now preserves precision for int64 values (e.g., player IDs, gamer tags). Previously `JSON.parse` rounded large integers before the reviver could convert them to `BigInt`, producing incorrect IDs like `70820408384930820` instead of `70820408384930816`. A new `BeamJsonUtils.parse` pre-quotes integers >10 digits before parsing so they reach the reviver as strings.

### Changed

- Updated auto-generated APIs and schemas to latest OpenAPI specs.
- Web code generator now only emits header parameters that `makeApiRequest` actually supports (currently `X-BEAM-GAMERTAG`); unsupported headers like `X-BEAM-TIMEOUT` are no longer added to generated method signatures.

## [1.0.0] - 2025-11-19

### Added

- Enable Beam SDK configs to register all client/server services during initialization.
- `Beam.use` and `BeamServer.use` now accept arrays of services or microservice clients for batch registration.

### Fixed

- Skip refresh token attempts when endpoints return known `BeamRequester` errors (`InvalidCredentialsError`, `InvalidRefreshTokenError`, `TokenValidationError`).

## [0.6.0] - 2025-09-15

### Added

- Thorium socket support.
- `BeamServerWebSocket` implementation for connecting to thorium sockets.
- Beamable server event types, with support for custom server event types.

### Changed

- `getExternalIdentityStatus` and `removeExternalIdentity` include a required `externalUserId` field.
- Improved code structure in `Beam`, `BeamServer`, `BeamRequester`, and `BeamUtils`.
- Updated `TokenStorage` implementation.

### Fixed

- New tokens were not being added to the Authorization header after a 401 refresh.

## [0.5.1] - 2025-09-02

### Fixed

- Removed unexpected dependencies.

## [0.5.0] - 2025-09-01

### Added

- `Content` service.
- `Content` types.
- `ContentStorage` for persisting manifests and content to IndexedDB or the file system.
- `content.refresh` added to list of refreshable events.
- In-memory cache for `Content` to optimize retrieval.

### Changed

- Updated auto-generated APIs and schemas.

## [0.4.1] - 2025-08-12

### Fixed

- Invalid credential when `loginWithEmail` triggered a refresh token and retried.

## [0.4.0] - 2025-08-06

### Added

- Initialization via `Beam.init()` and `BeamServer.init()`.
- Environment-variable support via `BeamBase.env`, `Beam.env`, and `BeamServer.env`.
- `use()` service locator and SDK mixin to register client and server services.
- Authentication via email/password, third-party providers, and external identity.
- `federationIds` in generated Microservice web client for federated authentication.

### Changed

- Normalized built-in Beamable environment names (`dev`, `stg`, `prod`) to lowercase.

## [0.3.2] - 2025-07-24

### Added

- Web client generation for Beamable C# Microservices.

## [0.3.1] - 2025-07-18

### Changed

- Switched from API classes to functions.
- Access SDK APIs via `beamable-sdk/api`.

### Removed

- `BeamApi` class.

## [0.3.0] - 2025-07-14

### Added

- Signed Requests implementation.
- `Leaderboard` service.
- `BeamServer` class for server-side integration with the Beam SDK.

## [0.2.0] - 2025-06-30

### Added

- WebSocket implementation.
- `Announcements` service.
- `Stats` service.
- Access to SDK schema types via `beamable-sdk/schema`.

## [0.1.7] - 2025-06-19

### Changed

- Separate build configs for various bundle formats.

## [0.1.6] - 2025-06-19

### Changed

- Package renamed.

## [0.1.5] - Unpublished

### Changed

- Split bundle based on platform.

## [0.1.4] - Unpublished

### Added

- File storage for token persistence in Node environments.

### Changed

- TokenStorage implementations upgraded.
- Reduced bundle size of generated API classes.

### Fixed

- `TokenStorage.isExpired` always returning true.
- `BeamRequester` token refresh functionality.

## [0.1.3] - Unpublished

### Changed

- Minor updates to API classes.

## [0.1.2] - Unpublished

### Changed

- `Beam.ready()` is idempotent; repeated calls have no additional effect after initialization.

## [0.1.1] - Unpublished

### Added

- `ready` function to initialize the SDK.
- Initial `Auth`, `Account`, and `Player` services.

## [0.1.0] - Unpublished

### Added

- Autogenerated schemas and APIs for the Beam web SDK.
- `BeamRequester` class for serializing and deserializing API requests and responses.
- `TokenStorage` interface and implementations for browser and Node environments.
- Automatic token refresh and Beam API request retry.

## [0.0.2] - Unpublished

### Added

- Initial core implementation with default requester using the Fetch API.

## [0.0.1] - Unpublished

### Added

- Initial project setup for the Web SDK.
