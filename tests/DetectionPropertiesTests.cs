using System.Globalization;
using FsCheck.Xunit;

namespace Trysac.RoslynAsyncAnalyzers.Tests;

/// <summary>Property tests: the analyzers agree with a plain per-statement oracle on generated sources.</summary>
public sealed class DetectionPropertiesTests
{
    private const string Box = "public class Box { public int Result => 1; public void Wait() { } }";

    private static readonly (string Template, bool Expected)[] SyncPool =
    [
        ("Task<int> t{n} = Task.FromResult(1); int r{n} = t{n}.Result;", true),
        ("Task t{n} = Task.CompletedTask; t{n}.Wait();", true),
        ("Task t{n} = Task.CompletedTask; t{n}.GetAwaiter().GetResult();", true),
        ("ValueTask<int> t{n} = default; int r{n} = t{n}.Result;", true),
        ("ValueTask t{n} = default; t{n}.GetAwaiter().GetResult();", true),
        ("var b{n} = new Box(); int r{n} = b{n}.Result;", false),
        ("var b{n} = new Box(); b{n}.Wait();", false),
        ("Task<int> t{n} = Task.FromResult(1); bool d{n} = t{n}.IsCompleted;", false),
    ];

    private static readonly (string Template, bool Expected)[] VoidPool =
    [
        ("public async void A{n}() { await Task.Delay(1); }", true),
        ("public async Task A{n}() { await Task.Delay(1); }", false),
        ("public async void A{n}(object sender, EventArgs e) { await Task.Delay(1); }", false),
        ("public async void A{n}(object sender, int e) { await Task.Delay(1); }", true),
        ("public void A{n}() { Action a = async () => { await Task.Delay(1); }; a(); }", true),
        ("public void A{n}() { Func<Task> a = async () => { await Task.Delay(1); }; a(); }", false),
    ];

    private static readonly (string Template, bool Expected)[] AwaitPool =
    [
        ("Task t{n} = Task.CompletedTask; await t{n};", true),
        ("Task t{n} = Task.CompletedTask; await t{n}.ConfigureAwait(false);", false),
        ("await Task.Yield();", false),
        ("ValueTask v{n} = default; await v{n};", true),
        ("Task<int> t{n} = Task.FromResult(1); int r{n} = await t{n};", true),
        ("Task t{n} = Task.CompletedTask; await t{n}.ConfigureAwait(true);", false),
    ];

    [Property(MaxTest = 20)]
    public bool SyncOverAsyncMatchesTheStatementOracle(byte first, byte second, byte third)
    {
        var (body, expected) = Compose(SyncPool, first, second, third, " ");
        var source = Harness.InClass(Box + " public void M() { " + body + " }");

        return Harness.Analyze(source, new SyncOverAsyncAnalyzer()).Count == expected;
    }

    [Property(MaxTest = 20)]
    public bool AsyncVoidMatchesTheMemberOracle(byte first, byte second, byte third)
    {
        var (members, expected) = Compose(VoidPool, first, second, third, " ");
        var source = Harness.InClass(members);

        return Harness.Analyze(source, new AsyncVoidAnalyzer()).Count == expected;
    }

    [Property(MaxTest = 20)]
    public bool ConfigureAwaitMatchesTheStatementOracle(byte first, byte second, byte third)
    {
        var (body, expected) = Compose(AwaitPool, first, second, third, " ");
        var source = Harness.InAsyncMethod(body);

        return Harness.Analyze(source, new ConfigureAwaitAnalyzer(), "ASY003").Count == expected;
    }

    private static (string Joined, int Expected) Compose((string Template, bool Expected)[] pool, byte first, byte second, byte third, string separator)
    {
        var picks = new[] { first, second, third };
        var parts = new List<string>();
        var expected = 0;
        for (var i = 0; i < picks.Length; i++)
        {
            var (template, flagged) = pool[picks[i] % pool.Length];
            parts.Add(template.Replace("{n}", i.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));
            if (flagged)
            {
                expected++;
            }
        }

        return (string.Join(separator, parts), expected);
    }
}
