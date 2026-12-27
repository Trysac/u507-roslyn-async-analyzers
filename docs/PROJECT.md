# Project record

## Objective

Roslyn analyzers that find sync-over-async calls, async void methods and missing ConfigureAwait in C# code, with exact locations. Blocking on a task can deadlock, and an `async void` method hides its exceptions.

## Scope

- In scope: the public API described in [README.md](../README.md): `SyncOverAsyncAnalyzer`, `AsyncVoidAnalyzer`, `ConfigureAwaitAnalyzer` and `SyncOverAsyncCodeFix`.
- Out of scope: Visual Basic; data-flow analysis across methods; other concurrency rules; packaging for Visual Studio's analyzer host; publishing to a registry.

## Timeline

| Date | Event                                                 |
| ---- | ----------------------------------------------------- |
| 2026 | Repository created from the factory utility template. |

## Effort metrics

Measured values only; a value that has not been measured stays "pending measurement".

| Metric                  | Value               |
| ----------------------- | ------------------- |
| Tokens (input / output) | 474474 / 125523     |
| Hours (human)           | pending measurement |
| Cost (USD)              | 0.8912              |
