# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- **Site data.** A `SiteDeclaration` gains the data it exchanges with its mounts, each part optional and
  each a `SiteSchema` (a small subset of JSON Schema the portal checks): `static` (what each mount
  declares in its manifest, read at load), `input` (owner → mount, reactive), `output` (functions the
  mount's bundle registers and the owner calls, with `args`, `result` and `timeoutMs`), `events`
  (mount → owner) and `definitions` (shapes reused through `$ref: "#/definitions/<name>"`). The portal
  validates every crossing in every mode; a declaration outside the subset renders no mounts.
- **`context.site`** (`ExtensionSite`): `static`, `input` (an `ExtensionObservable`) and `emit` for the
  site the instance renders in; `mounts(id | id[])` (an observable of `SiteMount`) for the sites it
  declares; `validateValue(schema, value)`, the portal's validator, for owners that keep schemas as data.
- **`useSite(context, id)`** returns `{ static, input, emit }` and re-renders on a new input without
  remounting. **`useSiteMounts(context, id | id[])`** returns the `SiteMount`s of the extension's own
  sites: `static` (with nothing mounted), `api` (after `activate()`), `on(event, fn)`, `render(el, input)`,
  `activate()`, `status`, `error` and the `site` id each matched.
- **`functions`** on `Portal.registerExtension` / `registerZoneExtension` and
  `registerReactExtension` / `registerReactZoneExtension`: the bundle's `output` functions per site id
  (`SiteFunctions`), published on the window registration. They get a `SiteFunctionContext` (the mount's
  `static`, ids and SDK; no DOM), so an owner calls them after `activate()` with nothing mounted.
- **`host` presentation.** The portal lays nothing out; the owner renders each mount itself with
  `render(el, input)`, one instance per element.
- **`SiteError`** and `SiteErrorKind`: the report of a crossing that doesn't fit — the side at fault, the
  site, the extension, the field path, what was expected and what arrived. Every `api` call rejects with
  one; `{ silent: true }` on a call keeps it from raising the portal's notification.
- **`ExtensionMountPoint.static`**: the mount's static, the value itself with one site id, keyed by site id
  with several.
- **`<BeamExtensionSite input>`**: the input every mount of that instance receives.
- **`BeamDatePicker` ranges.** `min` and `max` disable the days outside them; `range-start` /
  `range-end` mark the other end of a range picked with two pickers, shading the days between it and
  the value (or the day under the pointer); `show()` opens the calendar. A date-only picker now closes
  once a day is picked.
- **`BeamKpiCard` `loading`.** A skeleton stands in for the value, and the change is hidden, while it
  is computed.
- **`BeamSelect` search.** A search field shows in the dropdown from 8 options; `without-search` hides it.
- **`context.scope`.** Every mount context carries the scope of its Host: `'realm'` on
  `ExtensionContext`, `'zone'` on `ZoneExtensionContext`, the same value the window registration
  already carries. Narrow on it to reach `realm` or `zid`.
- **Declared sites.** `SiteDeclaration` (`id`, `presentation`, `description?`) and `SitePresentation`
  (`'stack' | 'tabs' | 'route-tabs'`) type the `beamable.sites` entries an extension writes in its
  package.json for the sites it renders. No code is generated from them; the portal resolves a site
  id against its owner's declaration at render.
- **`ExtensionMountPoint` gains `id?`, `siteIds`, `site?` and `filters?`.** `context.mount.id` is
  always set (declared, or derived from the first site id and page) and `context.mount.site` names
  the site id the instance renders in.
- **Unplaced pages and explicit hubs.** `ExtensionMountPoint.siteIds` is optional: a mount with a
  `page` and no `siteIds` is an unplaced page (`page: "config"`), with no URL and no menu entry until
  a hub includes it. `hub?: boolean` marks a hub mount (`page` is the hub id, one segment; never with
  `siteIds`), and `include?: HubInclude[]` on a hub copies unplaced pages under it (`"config"`, or
  `{ path, label?, navGroup?, order? }` to relabel or regroup it there). One page can show in several
  hubs without being declared several times.
- **`context.hub`** — the hub the instance renders in. `context.navigate('./player-profile')` resolves
  against it, so a page included by two hubs links inside the hub the user is in. An included page's
  `context.mount.page` is its effective page (`social/config`). Types only: `navigate` still takes a
  string, so bundles built against the previous RC keep working.

### Removed (breaking)
- **Inferred hubs.** A one-segment `extension-page` page no longer declares a hub, and a page under an
  undeclared hub no longer invents one: a hub exists only as a `hub: true` mount, and such pages are
  skipped with a dev warning.
- **`ExtensionMountPoint.selector`.** A mount lists the site ids it fills in `siteIds`
  (`["extension-page"]`, `["campaign-offer"]`): bare ids, no `#`, and no parent's Name in `page`.
  A mount shows in every instance of its sites. `page` is now optional: a URL pattern for
  `extension-page`, relative to the owner's route for a `route-tabs` site (`"stats"`), unused
  otherwise.
- **`<BeamExtensionSite selector mountKind>`.** It takes `site: string | string[]`, an id this
  extension declares; the presentation comes from the declaration only.
- **`siteData`.** `context.siteData` and the `siteData` prop on `<BeamExtensionSite>` and
  `<BeamChildExtension>` are gone. An owner passes JSON through `<BeamExtensionSite input>` and listens to
  the site's events with `useSiteMounts`; a mount reads `useSite(context, id)` (`static`, `input`, `emit`).
- **`ExtensionMountPoint.args`.** Everything a mount hands its owner is its `static`, declared by the
  site, validated at load and read with `useSite(...).static` or `useSiteMounts(...)[i].static`.

### Changed
- **Host-relative paths.** The `ExtensionNavigate` and `params` docs now describe paths relative to
  the Host the extension is mounted in, a realm or a zone. A zone extension's relative
  `context.navigate('foo')` resolves under `/<cid>/zones/<zid>/`, as the portal already did.
- **`CandidateMetadata.sites`** lists the site ids the candidate declares, and
  `getMountSiteCandidates` / `useMountSiteCandidates` take a site id: they return the mounts listing
  it in `siteIds`.

## [0.5.0] - 2026-08-04

### Added
- `beam-tab` gains `with-remove`, which shows a remove button and emits `wa-remove`. Web Awesome 3
  dropped the closable-tab feature Shoelace had, so a tab strip whose items can be deleted had
  nowhere to put the affordance. Same vocabulary as `beam-tag`'s `with-remove` / `wa-remove`.
- `beam-tag-input` — a text field that commits what you type into removable pills, with a real
  `string[]` value. Replaces the comma-separated-string pattern, where re-splitting the value on
  every keystroke makes the separator itself impossible to type.
- `beam-date-picker` — a calendar (and optional time) picker. The value format is identical to a
  native `datetime-local` / `date` input, so it is a drop-in replacement for one.

### Fixed
- **The five chart components (`BeamLineChart`, `BeamBarChart`, `BeamDonutChart`, `BeamFunnelChart`,
  `BeamSankeyChart`) are exported again.** They have hand-written forwarders in `react-custom.ts` but
  were absent from `REACT_HANDWRITTEN`, so codegen emitted a second copy of each; `react.ts`
  star-exports both modules, and a name exported by two `export *` sources is ambiguous, which ES
  semantics resolve by omitting it entirely. Consumers got "has no exported member 'BeamLineChart'"
  while the definition sat visibly in the shipped bundle.
- **`.d.ts` builds no longer drop declarations that reference the DOM `Element` type.**
  `react-elements.ts` emits inside `declare module 'react' { namespace JSX { … } }`, where a bare
  `Element` binds to React's `JSX.Element` rather than the DOM type and fails with TS4033. Such types
  are now emitted as `globalThis.Element`.
- `@types/react` / `@types/react-dom` / `@vitejs/plugin-react` are now devDependencies. Node and
  TypeScript resolve a package's imports from its real location, so without them a `npm link`ed
  toolkit could not typecheck its own React surface or load its Vite plugin — and the missing React
  types were silently degrading emitted prop types to ones without `children`.

### Changed
- Generated React prop types now include typed handlers for each component's custom events
  (`onWaRemove`, `onWaChange`, `onWaTabShow`, …). The codegen previously read only CEM attributes, so
  a component whose output was a custom event had no typed React surface at all and needed either a
  cast or a hand-written forwarder. Purely additive — every new prop is optional.

## [0.4.0] - 2026-07-13

### Added
- `useMountSiteCandidates` function can query available extensions for a given mount site
- `BeamExtensionSite` accepts `include` and `resolve` props for filtering and ordering available extensions

## [0.3.0] - 2026-07-10

### Added
- shared storage layer for extensions
- context site data for arbitrary data sharing between extensions

## [0.2.0] - 2026-06-23

### Added
- `ExtensionContext` gains new fields, `params`, `location`, `navigate`, `mount`, `config`, and `updateBadge()`
- Extensions can add badges to nav bar
- `definePortalExtensionConfig` vite extensions

## [0.1.10] - 2026-06-03

### Changed

- Also update peer dependencies with web sdk version `1.2.1`

## [0.1.9] - 2026-06-03

### Changed

- Properly update web sdk version to `1.2.1`

## [0.1.8] - 2026-06-03

### Changed

- Updated web sdk version to `1.2.1`

## [0.1.7] - 2026-06-03

### Added

- Add `BeamExtensionSite` and `BeamExtensionChild` components types

## [0.1.4] - 2026-06-03

### Added

- `portalExtensionPlugin({ react: true })` (Vite) and `portalExtensionRollup({ react: true })` (Rollup) options that externalize `react`, `react-dom`, `react-dom/client`, and `react/jsx-runtime` so React-based extensions can share the Portal host's React runtime via window globals.
- `react` and `react-dom` are declared as optional peer dependencies.
- `@beamable/portal-toolkit/react` types entry: a strict React JSX augmentation that adds per-component type information for `beam-*` web components (parallel to the existing `@beamable/portal-toolkit/svelte` entry).

### Removed

- `@beamable/portal-toolkit/svelte` types export and `svelte` peer/dev dependencies. Svelte template is no longer supported — React is the only portal extension template.

### Changed

- Uses beam web component definitions from in development portal.
