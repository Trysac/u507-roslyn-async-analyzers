using Microsoft.CodeAnalysis;
using Xunit;

namespace Trysac.RoslynAsyncAnalyzers.Tests;

/// <summary>Tests of ASY001.</summary>
public sealed class SyncOverAsyncAnalyzerTests
{
    private static readonly SyncOverAsyncAnalyzer Analyzer = new();

    [Theory]
    [InlineData("Task<int> task = Task.FromResult(1); int value = task.Result;", "Result")]
    [InlineData("Task task = Task.CompletedTask; task.Wait();", "Wait")]
    [InlineData("Task task = Task.CompletedTask; task.GetAwaiter().GetResult();", "GetResult")]
    [InlineData("Task<int> task = Task.FromResult(1); task.Wait();", "Wait")]
    [InlineData("Task task = Task.CompletedTask; task.Wait(10);", "Wait")]
    [InlineData("Task<int> task = Task.FromResult(1); int value = task.GetAwaiter().GetResult();", "GetResult")]
    [InlineData("ValueTask<int> task = new ValueTask<int>(1); int value = task.Result;", "Result")]
    [InlineData("ValueTask<int> task = new ValueTask<int>(1); int value = task.GetAwaiter().GetResult();", "GetResult")]
    [InlineData("ValueTask task = default; task.GetAwaiter().GetResult();", "GetResult")]
    [InlineData("Task<int> task = Task.FromResult(1); int value = task.ConfigureAwait(false).GetAwaiter().GetResult();", "GetResult")]
    [InlineData("ValueTask<int> task = default; int value = task.ConfigureAwait(false).GetAwaiter().GetResult();", "GetResult")]
    [InlineData("Task<int> task = Task.FromResult(1); int? value = task?.Result;", "Result")]
    public async Task ReportsBlockingCallsOnTheMemberName(string body, string name)
    {
        var diagnostics = await Harness.AnalyzeAsync(Harness.InMethod(body), Analyzer);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("ASY001", diagnostic.Id);
        Assert.Equal(name, Harness.SpanText(diagnostic));
    }

    [Theory]
    [InlineData("Task<T>", "Task<int> task = Task.FromResult(1); int value = task.Result;")]
    [InlineData("ValueTask<T>", "ValueTask<int> task = default; int value = task.Result;")]
    public async Task ReportsResultOnGenericTaskTypes(string kind, string body)
    {
        var diagnostic = Assert.Single(await Harness.AnalyzeAsync(Harness.InMethod(body), Analyzer));

        Assert.EndsWith("<T>", kind, StringComparison.Ordinal);
        Assert.Equal("Result", Harness.SpanText(diagnostic));
    }

    [Fact]
    public async Task PlacesTheDiagnosticOnTheExactMemberName()
    {
        var source = Harness.InMethod("Task<int> task = Task.FromResult(1); int value = task.Result;");

        var diagnostic = Assert.Single(await Harness.AnalyzeAsync(source, Analyzer));

        var expectedStart = source.IndexOf("task.Result", StringComparison.Ordinal) + "task.".Length;
        Assert.Equal(expectedStart, diagnostic.Location.SourceSpan.Start);
        Assert.Equal("Result".Length, diagnostic.Location.SourceSpan.Length);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
    }

    [Fact]
    public async Task ReportsEveryBlockingCallOfASourceSeparately()
    {
        var source = Harness.InMethod("Task<int> task = Task.FromResult(1); task.Wait(); int a = task.Result; int b = task.GetAwaiter().GetResult();");

        var diagnostics = await Harness.AnalyzeAsync(source, Analyzer);

        Assert.Equal(3, diagnostics.Count);
        Assert.Equal("Wait", Harness.SpanText(diagnostics[0]));
        Assert.Equal("Result", Harness.SpanText(diagnostics[1]));
        Assert.Equal("GetResult", Harness.SpanText(diagnostics[2]));
    }

    [Fact]
    public async Task DecidesBySymbolSoAUserClassWithItsOwnResultGivesNoDiagnostic()
    {
        const string Members = "public class Box { public int Result => 1; public void Wait() { } public Box GetAwaiter() => this; public void GetResult() { } } public struct TaskAwaiter { public void GetResult() { } } public int M() { var box = new Box(); box.Wait(); box.GetAwaiter().GetResult(); var awaiter = new TaskAwaiter(); awaiter.GetResult(); return box.Result; }";

        var diagnostics = await Harness.AnalyzeAsync(Harness.InClass(Members), Analyzer);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task NonBlockingMembersOfATaskAreNotReported()
    {
        var source = Harness.InMethod("Task<int> task = Task.FromResult(1); bool done = task.IsCompleted; var awaiter = task.GetAwaiter(); var next = task.ContinueWith(t => 1); string text = task.ToString();");

        var diagnostics = await Harness.AnalyzeAsync(source, Analyzer);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task AwaitingATaskIsNotReported()
    {
        var source = Harness.InAsyncMethod("Task<int> task = Task.FromResult(1); int value = await task;");

        var diagnostics = await Harness.AnalyzeAsync(source, Analyzer);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void ExposesItsDescriptor()
    {
        Assert.Equal("ASY001", SyncOverAsyncAnalyzer.DiagnosticId);
        Assert.Equal("ASY001", SyncOverAsyncAnalyzer.Rule.Id);
        Assert.True(SyncOverAsyncAnalyzer.Rule.IsEnabledByDefault);
        Assert.Same(SyncOverAsyncAnalyzer.Rule, Assert.Single(Analyzer.SupportedDiagnostics));
    }

    [Fact]
    public void InitializeRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => Analyzer.Initialize(null!));
    }
}
