# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Added the ASY001 (sync-over-async), ASY002 (async void) and ASY003 (missing ConfigureAwait, disabled by default) Roslyn analyzers and the SyncOverAsyncCodeFix code fix, with in-memory compiler tests and a dotnet build integration test.
- Initial project structure from the factory utility template.
