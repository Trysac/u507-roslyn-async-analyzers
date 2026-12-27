using System.Diagnostics.CodeAnalysis;

// The project file is fixed by the factory: it targets net10.0 and it cannot list release-tracking files.
// The code fix is part of the public API and lives in the same assembly as the analyzers. The DLL is loaded by
// `dotnet build` through an Analyzer item (see docs/ARCHITECTURE.md), so the packaging rules below do not apply.
[assembly: SuppressMessage("MicrosoftCodeAnalysisCorrectness", "RS1041:Compiler extensions should target netstandard2.0", Justification = "The fixed project file targets net10.0; the DLL is loaded by dotnet build through an Analyzer item.")]
[assembly: SuppressMessage("MicrosoftCodeAnalysisCorrectness", "RS1038:Compiler extensions should be implemented in assemblies with compiler-provided references", Justification = "The code fix is part of the public API and shares the assembly with the analyzers.")]
[assembly: SuppressMessage("MicrosoftCodeAnalysisCorrectness", "RS1036:Specify analyzer banned API enforcement setting", Justification = "The project file is fixed and cannot set EnforceExtendedAnalyzerRules.")]
[assembly: SuppressMessage("MicrosoftCodeAnalysisReleaseTracking", "RS2008:Enable analyzer release tracking", Justification = "The project file is fixed and cannot declare AnalyzerReleases files; releases are recorded in CHANGELOG.md.")]
