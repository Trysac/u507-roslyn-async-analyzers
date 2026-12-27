using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Trysac.RoslynAsyncAnalyzers;

/// <summary>
/// Reports <c>ASY003</c> when a <c>Task</c>, <c>Task&lt;T&gt;</c>, <c>ValueTask</c> or <c>ValueTask&lt;T&gt;</c> is awaited
/// without <c>ConfigureAwait</c>. The rule is disabled by default; enable it with
/// <c>dotnet_diagnostic.ASY003.severity = warning</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ConfigureAwaitAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The diagnostic ID reported by this analyzer.</summary>
    public const string DiagnosticId = "ASY003";

    /// <summary>The descriptor of <c>ASY003</c>, disabled by default.</summary>
    public static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Await tasks with ConfigureAwait",
        "The awaited {0} has no ConfigureAwait; state the context choice explicitly",
        "Reliability",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: false,
        description: "Library code should call ConfigureAwait on every awaited task so that it does not depend on the caller's synchronization context.");

    private static readonly ImmutableArray<DiagnosticDescriptor> SupportedRules = ImmutableArray.Create(Rule);

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => SupportedRules;

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeAwait, SyntaxKind.AwaitExpression);
    }

    private static void AnalyzeAwait(SyntaxNodeAnalysisContext context)
    {
        var node = (AwaitExpressionSyntax)context.Node;
        var type = context.SemanticModel.GetTypeInfo(node.Expression, context.CancellationToken).Type;
        if (!TaskSymbols.IsTaskType(type))
        {
            return;
        }

        var name = type!.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        context.ReportDiagnostic(Diagnostic.Create(Rule, node.AwaitKeyword.GetLocation(), name));
    }
}
