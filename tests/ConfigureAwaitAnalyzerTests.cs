using Microsoft.CodeAnalysis;
using Xunit;

namespace Trysac.RoslynAsyncAnalyzers.Tests;

/// <summary>Tests of ASY003.</summary>
public sealed class ConfigureAwaitAnalyzerTests
{
    private static readonly ConfigureAwaitAnalyzer Analyzer = new();

    [Theory]
    [InlineData("Task task = Task.CompletedTask; await task;")]
    [InlineData("Task<int> task = Task.FromResult(1); int value = await task;")]
    [InlineData("ValueTask task = default; await task;")]
    [InlineData("ValueTask<int> task = default; int value = await task;")]
    [InlineData("await Task.Delay(1);")]
    public async Task IsDisabledByDefault(string body)
    {
        var diagnostics = await Harness.AnalyzeAsync(Harness.InAsyncMethod(body), Analyzer);

        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData("Task task = Task.CompletedTask; await task;")]
    [InlineData("Task<int> task = Task.FromResult(1); int value = await task;")]
    [InlineData("ValueTask task = default; await task;")]
    [InlineData("ValueTask<int> task = default; int value = await task;")]
    [InlineData("await Task.Delay(1);")]
    public async Task ReportsAnAwaitWithoutConfigureAwaitWhenEnabled(string body)
    {
        var diagnostics = await Harness.AnalyzeAsync(Harness.InAsyncMethod(body), Analyzer, "ASY003");

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("ASY003", diagnostic.Id);
        Assert.Equal("await", Harness.SpanText(diagnostic));
    }

    [Theory]
    [InlineData("Task task = Task.CompletedTask; await task.ConfigureAwait(false);")]
    [InlineData("Task task = Task.CompletedTask; await task.ConfigureAwait(true);")]
    [InlineData("ValueTask task = default; await task.ConfigureAwait(false);")]
    [InlineData("Task<int> task = Task.FromResult(1); int value = await task.ConfigureAwait(false);")]
    [InlineData("await Task.Yield();")]
    public async Task AcceptsConfigureAwaitAndTaskYield(string body)
    {
        var diagnostics = await Harness.AnalyzeAsync(Harness.InAsyncMethod(body), Analyzer, "ASY003");

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task OnlyTheUnconfiguredAwaitIsReported()
    {
        const string Body = "Task task = Task.CompletedTask; await task.ConfigureAwait(false); await Task.Yield(); await task;";

        var diagnostics = await Harness.AnalyzeAsync(Harness.InAsyncMethod(Body), Analyzer, "ASY003");

        var diagnostic = Assert.Single(diagnostics);
        Assert.Contains("Task", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
    }

    [Fact]
    public void ExposesItsDescriptorDisabledByDefault()
    {
        Assert.Equal("ASY003", ConfigureAwaitAnalyzer.DiagnosticId);
        Assert.Equal("ASY003", ConfigureAwaitAnalyzer.Rule.Id);
        Assert.False(ConfigureAwaitAnalyzer.Rule.IsEnabledByDefault);
        Assert.Same(ConfigureAwaitAnalyzer.Rule, Assert.Single(Analyzer.SupportedDiagnostics));
    }

    [Fact]
    public void InitializeRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => Analyzer.Initialize(null!));
    }
}
