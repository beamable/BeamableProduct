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
