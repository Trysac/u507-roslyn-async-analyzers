using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace Trysac.RoslynAsyncAnalyzers.Tests;

/// <summary>Executes the README example as written.</summary>
public sealed class ReadmeExampleTests
{
    [Fact]
    public async Task TheReadmeExampleReportsAsyncVoid()
    {
        var tree = CSharpSyntaxTree.ParseText("class C { async void Save() { } }");
        var compilation = CSharpCompilation.Create("demo", [tree], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        var all = await compilation.WithAnalyzers([new AsyncVoidAnalyzer()]).GetAnalyzerDiagnosticsAsync(CancellationToken.None);

        Assert.Single(all);
        Assert.Contains("ASY002", all[0].ToString(), StringComparison.Ordinal);
    }
}
