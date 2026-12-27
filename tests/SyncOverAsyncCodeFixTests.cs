using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace Trysac.RoslynAsyncAnalyzers.Tests;

/// <summary>Tests of the ASY001 code fix.</summary>
public sealed class SyncOverAsyncCodeFixTests
{
    [Theory]
    [InlineData("public async Task M() { Task<int> task = Task.FromResult(1); int value = task.Result; }", "await task")]
    [InlineData("public async Task<int> M(Task<int> task) { return task.Result; }", "await task")]
    [InlineData("public async Task M(Task<int> task) { Console.WriteLine(task.Result); }", "await task")]
    [InlineData("public async Task<int> M(Task<int> task) => task.Result;", "await task")]
    [InlineData("public async Task M(ValueTask<int> task) { int value = task.Result; }", "await task")]
    [InlineData("public async Task M(Task<int> task) { int value; value = task.Result; }", "await task")]
    [InlineData("public async Task M(Task<int> task) { int value = 1; value += task.Result; }", "await task")]
    [InlineData("public async Task M(Task<int> task) { string text = task.Result.ToString(); }", "(await task)")]
    [InlineData("public async Task M(Task<int> task) { int value = task.Result + 1; }", "(await task)")]
    [InlineData("public async Task M(Task<int> task) { int value = /* keep */ task.Result; /* tail */ }", "await task")]
    [InlineData("public void M(Task<int> task) { async Task<int> Local() { return task.Result; } Local(); }", "await task")]
    [InlineData("public void M(Task<int> task) { Func<Task<int>> run = async () => { return task.Result; }; run(); }", "await task")]
    public async Task ChangesTaskResultToAwaitInsideAnAsyncFunction(string members, string replacement)
    {
        var source = Harness.InClass(members);

        var fixes = await Harness.ApplyFixesAsync(source);

        var fixedText = Assert.Single(fixes);
        Assert.Equal(source.Replace("task.Result", replacement, StringComparison.Ordinal), fixedText);
    }

    [Theory]
    [InlineData("public int M(Task<int> task) { return task.Result; }")]
    [InlineData("public Sample(Task<int> task) { int value = task.Result; }")]
    [InlineData("public async Task M(Task<int> task) { Func<int> run = () => task.Result; run(); }")]
    [InlineData("private static readonly Task<int> Source = Task.FromResult(1); private readonly int value = Source.Result;")]
    [InlineData("public async Task M(Task<int> task) { object gate = new object(); lock (gate) { int value = task.Result; } }")]
    [InlineData("public class Src { public Src Select(Func<int, int> f) => this; } public async Task M(Task<int> task, Src items) { var query = from item in items select task.Result + item; }")]
    [InlineData("public async Task M(Task<int> task) { try { } catch (Exception) when (task.Result > 0) { } }")]
    [InlineData("public Task<int> Child = Task.FromResult(1); public async Task M(Sample? other) { int? value = other?.Child.Result; }")]
    public async Task OffersNoFixOutsideAnAsyncFunction(string members)
    {
        var source = Harness.InClass(members);

        var diagnostics = await Harness.AnalyzeAsync(source, new SyncOverAsyncAnalyzer());
        var fixes = await Harness.ApplyFixesAsync(source);

        Assert.NotEmpty(diagnostics);
        Assert.Empty(fixes);
    }

    [Theory]
    [InlineData("public async Task M(Task task) { task.Wait(); }")]
    [InlineData("public async Task M(Task task) { task.GetAwaiter().GetResult(); }")]
    public async Task OffersNoFixForWaitAndGetResult(string members)
    {
        var source = Harness.InClass(members);

        Assert.NotEmpty(await Harness.AnalyzeAsync(source, new SyncOverAsyncAnalyzer()));
        Assert.Empty(await Harness.ApplyFixesAsync(source));
    }

    [Fact]
    public async Task IgnoresADiagnosticThatIsNotOnAResultMemberAccess()
    {
        var onClassName = Harness.InClass("public async Task M() { }");
        var classNameStart = onClassName.IndexOf("Sample", StringComparison.Ordinal);
        var onDeclaration = Harness.InClass("public async Task M() { int Result = 1; int copy = Result; }");
        var declarationStart = onDeclaration.LastIndexOf("Result", StringComparison.Ordinal);
        var onReceiver = Harness.InClass("public async Task M() { int[] Result = new int[1]; int n = Result.Length; }");
        var receiverStart = onReceiver.IndexOf("Result.Length", StringComparison.Ordinal);

        Assert.Empty(await Harness.ApplyFixesAsync(onClassName, new TextSpan(classNameStart, 6)));
        Assert.Empty(await Harness.ApplyFixesAsync(onDeclaration, new TextSpan(declarationStart, 6)));
        Assert.Empty(await Harness.ApplyFixesAsync(onReceiver, new TextSpan(receiverStart, 6)));
    }

    [Fact]
    public void ExposesItsMetadata()
    {
        var provider = new SyncOverAsyncCodeFix();

        Assert.Equal("ASY001", Assert.Single(provider.FixableDiagnosticIds));
        Assert.Same(WellKnownFixAllProviders.BatchFixer, provider.GetFixAllProvider());
        Assert.NotEmpty(typeof(SyncOverAsyncCodeFix).GetCustomAttributes(typeof(ExportCodeFixProviderAttribute), false));
    }
}
