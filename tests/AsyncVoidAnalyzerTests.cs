using Microsoft.CodeAnalysis;
using Xunit;

namespace Trysac.RoslynAsyncAnalyzers.Tests;

/// <summary>Tests of ASY002.</summary>
public sealed class AsyncVoidAnalyzerTests
{
    private static readonly AsyncVoidAnalyzer Analyzer = new();

    [Theory]
    [InlineData("public async void Save() { await Task.Delay(1); }", "Save")]
    [InlineData("public void M() { async void Local() { await Task.Delay(1); } Local(); }", "Local")]
    [InlineData("public async void OnClick(object sender, string e) { await Task.Delay(1); }", "OnClick")]
    [InlineData("public async void OnClick(object sender) { await Task.Delay(1); }", "OnClick")]
    [InlineData("public async void OnClick(EventArgs e, object sender) { await Task.Delay(1); }", "OnClick")]
    [InlineData("public void M() { Action action = async () => { await Task.Delay(1); }; action(); }", "async")]
    [InlineData("public void M() { Action<int> action = async x => { await Task.Delay(x); }; action(1); }", "async")]
    [InlineData("public void M() { Action action = async delegate { await Task.Delay(1); }; action(); }", "async")]
    public async Task ReportsAsyncVoid(string members, string spanText)
    {
        var diagnostics = await Harness.AnalyzeAsync(Harness.InClass(members), Analyzer);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("ASY002", diagnostic.Id);
        Assert.Equal(spanText, Harness.SpanText(diagnostic));
    }

    [Theory]
    [InlineData("public async Task Save() { await Task.Delay(1); }")]
    [InlineData("public async ValueTask Save() { await Task.Delay(1); }")]
    [InlineData("public void Save() { }")]
    [InlineData("public async void OnClick(object sender, EventArgs e) { await Task.Delay(1); }")]
    [InlineData("public class DataArgs : EventArgs { } public async void OnData(object sender, DataArgs e) { await Task.Delay(1); }")]
    [InlineData("public void M() { async void Local(object sender, EventArgs e) { await Task.Delay(1); } Local(null, EventArgs.Empty); }")]
    [InlineData("public class DataArgs : EventArgs { } public void M() { Action<object, DataArgs> h = async (s, e) => { await Task.Delay(1); }; h(null, null); }")]
    [InlineData("public void M() { Func<Task> func = async () => { await Task.Delay(1); }; func(); }")]
    [InlineData("public void M() { Func<int, Task> func = async x => { await Task.Delay(x); }; func(1); }")]
    [InlineData("public void M() { EventHandler handler = async (s, e) => { await Task.Delay(1); }; handler(null, EventArgs.Empty); }")]
    public async Task AcceptsTasksAndEventHandlers(string members)
    {
        var diagnostics = await Harness.AnalyzeAsync(Harness.InClass(members), Analyzer);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task AnAsyncLambdaConvertedToActionIsReportedButTheSameLambdaAsFuncTaskIsNot()
    {
        var asAction = Harness.InMethod("Action action = async () => { await Task.Delay(1); }; action();");
        var asFunc = Harness.InMethod("Func<Task> func = async () => { await Task.Delay(1); }; func();");

        Assert.Single(await Harness.AnalyzeAsync(asAction, Analyzer));
        Assert.Empty(await Harness.AnalyzeAsync(asFunc, Analyzer));
    }

    [Fact]
    public async Task MessageNamesTheKindOfMember()
    {
        var diagnostics = await Harness.AnalyzeAsync(Harness.InClass("public async void Save() { await Task.Delay(1); }"), Analyzer);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Contains("method 'Save'", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
    }

    [Fact]
    public void ExposesItsDescriptor()
    {
        Assert.Equal("ASY002", AsyncVoidAnalyzer.DiagnosticId);
        Assert.Equal("ASY002", AsyncVoidAnalyzer.Rule.Id);
        Assert.True(AsyncVoidAnalyzer.Rule.IsEnabledByDefault);
        Assert.Same(AsyncVoidAnalyzer.Rule, Assert.Single(Analyzer.SupportedDiagnostics));
    }

    [Fact]
    public void InitializeRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => Analyzer.Initialize(null!));
    }
}
