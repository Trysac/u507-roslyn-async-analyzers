# Stack

## Used

| Tool | Why |
|---|---|
| .NET 10 + C# 14 | `net10.0` target with nullable reference types. |
| Microsoft.CodeAnalysis.CSharp.Workspaces 5.0.0 | Roslyn APIs for analyzers and the code fix; the only dependency, within the allowed range `>=5.0,<5.1`. |
| dotnet CLI and MSBuild | Standard build and test; one solution `Library.sln`. |
| xUnit and FsCheck | Example-based and property-based tests. |
| NuGet lock files | `packages.lock.json` restored in locked mode. |

## Discarded

| Tool | Why not |
|---|---|
| `AnalysisMode` All | Many style-only rules that do not find bugs. |
| StyleCop.Analyzers | `.editorconfig` and `dotnet format` cover layout. |
