using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Trysac.RoslynAsyncAnalyzers.Tests;

/// <summary>Runs the analyzers and the code fix against the real Roslyn compiler, in memory.</summary>
internal static class Harness
{
    private static readonly string[] ReferenceFiles =
    [
        "System.Private.CoreLib.dll",
        "System.Runtime.dll",
        "System.Threading.Tasks.dll",
        "System.Threading.dll",
        "System.Collections.dll",
        "System.Linq.dll",
        "System.Console.dll",
    ];

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    private static readonly Lazy<ImmutableArray<MetadataReference>> LazyReferences = new(LoadReferences);

    internal static ImmutableArray<MetadataReference> References => LazyReferences.Value;

    /// <summary>Wraps class members in a compilation unit with a class named Sample.</summary>
    internal static string InClass(string members) => $$"""
        using System;
        using System.Threading.Tasks;

        public class Sample
        {
        {{members}}
        }
        """;

    /// <summary>Wraps statements in a synchronous method.</summary>
    internal static string InMethod(string body) => InClass("public void M() { " + body + " }");

    /// <summary>Wraps statements in an async Task method.</summary>
    internal static string InAsyncMethod(string body) => InClass("public async Task M() { " + body + " }");

    internal static CSharpCompilationOptions Options(string? enabledId)
    {
        var options = new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Enable);
        if (enabledId is null)
        {
            return options;
        }

        return options.WithSpecificDiagnosticOptions(
            ImmutableDictionary<string, ReportDiagnostic>.Empty.Add(enabledId, ReportDiagnostic.Warn));
    }

    internal static async Task<List<Diagnostic>> AnalyzeAsync(string source, DiagnosticAnalyzer analyzer, string? enabledId = null)
    {
        var tree = CSharpSyntaxTree.ParseText(source, ParseOptions, "Test.cs");
        var compilation = CSharpCompilation.Create("TestAssembly", [tree], References, Options(enabledId));
        var errors = compilation.GetDiagnostics(CancellationToken.None)
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(d => d.ToString())
            .ToList();
        if (errors.Count > 0)
        {
            throw new InvalidOperationException("The test source does not compile: " + string.Join(" | ", errors));
        }

        var diagnostics = await compilation
            .WithAnalyzers(ImmutableArray.Create(analyzer))
            .GetAnalyzerDiagnosticsAsync(CancellationToken.None);
        var failure = diagnostics.FirstOrDefault(d => d.Id == "AD0001");
        if (failure is not null)
        {
            throw new InvalidOperationException("An analyzer threw: " + failure.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        }

        return diagnostics.OrderBy(d => d.Location.SourceSpan.Start).ToList();
    }

    internal static List<Diagnostic> Analyze(string source, DiagnosticAnalyzer analyzer, string? enabledId = null)
    {
        return Task.Run(() => AnalyzeAsync(source, analyzer, enabledId), CancellationToken.None).GetAwaiter().GetResult();
    }

    internal static string SpanText(Diagnostic diagnostic)
    {
        var tree = diagnostic.Location.SourceTree ?? throw new InvalidOperationException("The diagnostic has no source location.");
        return tree.GetText(CancellationToken.None).ToString(diagnostic.Location.SourceSpan);
    }

    /// <summary>Applies every code action offered for the ASY001 diagnostics of a source, each on its own, and returns the new texts.</summary>
    internal static async Task<List<string>> ApplyFixesAsync(string source, TextSpan? fabricatedSpan = null)
    {
        using var workspace = new AdhocWorkspace();
        var projectId = ProjectId.CreateNewId();
        var documentId = DocumentId.CreateNewId(projectId);
        var solution = workspace.CurrentSolution
            .AddProject(projectId, "TestProject", "TestProject", LanguageNames.CSharp)
            .WithProjectCompilationOptions(projectId, Options(null))
            .WithProjectParseOptions(projectId, ParseOptions)
            .AddMetadataReferences(projectId, References)
            .AddDocument(documentId, "Test.cs", SourceText.From(source));
        var document = solution.GetDocument(documentId) ?? throw new InvalidOperationException("The test document was not created.");
        var diagnostics = await FindDiagnosticsAsync(document, fabricatedSpan);

        var provider = new SyncOverAsyncCodeFix();
        var results = new List<string>();
        foreach (var diagnostic in diagnostics)
        {
            var actions = new List<CodeAction>();
            var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);
            await provider.RegisterCodeFixesAsync(context);
            foreach (var action in actions)
            {
                var operations = await action.GetOperationsAsync(CancellationToken.None);
                var apply = operations.OfType<ApplyChangesOperation>().Single();
                var changed = apply.ChangedSolution.GetDocument(documentId) ?? throw new InvalidOperationException("The fixed document is missing.");
                var text = await changed.GetTextAsync(CancellationToken.None);
                results.Add(text.ToString());
            }
        }

        return results;
    }

    private static async Task<ImmutableArray<Diagnostic>> FindDiagnosticsAsync(Document document, TextSpan? fabricatedSpan)
    {
        if (fabricatedSpan is { } span)
        {
            var tree = await document.GetSyntaxTreeAsync(CancellationToken.None) ?? throw new InvalidOperationException("The document has no syntax tree.");
            return ImmutableArray.Create(Diagnostic.Create(SyncOverAsyncAnalyzer.Rule, Location.Create(tree, span)));
        }

        var compilation = await document.Project.GetCompilationAsync(CancellationToken.None) ?? throw new InvalidOperationException("The project has no compilation.");
        return await compilation
            .WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new SyncOverAsyncAnalyzer()))
            .GetAnalyzerDiagnosticsAsync(CancellationToken.None);
    }

    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string
            ?? throw new InvalidOperationException("The runtime did not provide its platform assemblies.");
        var wanted = new HashSet<string>(ReferenceFiles, StringComparer.OrdinalIgnoreCase);
        var builder = ImmutableArray.CreateBuilder<MetadataReference>();
        foreach (var path in platformAssemblies.Split(Path.PathSeparator))
        {
            if (wanted.Contains(Path.GetFileName(path)))
            {
                builder.Add(MetadataReference.CreateFromFile(path));
            }
        }

        return builder.ToImmutable();
    }
}
