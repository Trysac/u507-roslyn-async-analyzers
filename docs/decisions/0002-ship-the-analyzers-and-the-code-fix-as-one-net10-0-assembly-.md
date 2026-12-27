# Ship the analyzers and the code fix as one net10.0 assembly, decided by symbol

Status: accepted (generated, pending human review)

## Context

The library must report sync-over-async calls, async void members and missing ConfigureAwait during dotnet build. The project file is fixed and targets net10.0, and the public API includes the code fix next to the analyzers. Name-based detection would report user types that merely have a member called Result or Wait.

## Decision

Each rule is a DiagnosticAnalyzer with syntax-node actions that resolve symbols through the semantic model. Task types and blocking members are identified by namespace-qualified metadata names. Generated code is skipped with GeneratedCodeAnalysisFlags.None. ASY003 is disabled by default. The code fix lives in the same assembly and only rewrites task.Result inside async functions. The Roslyn authoring rules RS1041, RS1038, RS1036 and RS2008 are suppressed at assembly level with justifications because the project file cannot be changed. Packaging for Visual Studio is documented as not covered.

## Consequences

Detection is accurate for user types and for both ValueTask and Task. The DLL works in dotnet build through an Analyzer item but is not laid out for the Visual Studio host, which expects netstandard2.0 and analyzers/dotnet/cs. The code fix covers only task.Result; Wait and GetResult stay manual. Release tracking files are not used, so releases are recorded in the changelog.
