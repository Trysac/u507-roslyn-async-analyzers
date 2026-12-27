# Security notes

## Threat model

`Trysac.RoslynAsyncAnalyzers` is a library without I/O. It runs inside the compiler and reads syntax trees and symbols that the compiler provides.

### Defended

- **Untrusted text**: the analyzers do not parse text themselves; they receive syntax trees from Roslyn. They do not deserialize data, start processes or open files.
- **Dependencies**: the only dependency is `Microsoft.CodeAnalysis.CSharp.Workspaces` 5.0.0, with a committed lock file restored in locked mode.
- **Secrets**: no credentials are needed or stored. Tokens must not be committed.

### Not defended

- A compromised Roslyn package or build SDK is not detected by the library itself.
- The analyzers trust the compiler; malicious analyzer code loaded through an `Analyzer` item runs with the build's privileges. Load only DLLs you built or trust.
- Denial of service through very large inputs is not limited by the code: the cost grows with the number of syntax nodes visited.
- Diagnostics are advisory; they do not prove the absence of deadlocks or exceptions.

To report a vulnerability, see [SECURITY.md](../SECURITY.md).
