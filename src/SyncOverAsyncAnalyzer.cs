using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Trysac.RoslynAsyncAnalyzers;

/// <summary>
/// Reports <c>ASY001</c> for <c>Result</c>, <c>Wait()</c> and <c>GetAwaiter().GetResult()</c> on
/// <c>Task</c>, <c>Task&lt;T&gt;</c>, <c>ValueTask</c> and <c>ValueTask&lt;T&gt;</c>. The decision is made by symbol,
/// the diagnostic is placed on the member name.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SyncOverAsyncAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The diagnostic ID reported by this analyzer.</summary>
    public const string DiagnosticId = "ASY001";

    /// <summary>The descriptor of <c>ASY001</c>.</summary>
    public static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Do not block on tasks",
        "Blocking call '{0}' on a task can deadlock; await the task instead",
        "Reliability",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Reading Result or calling Wait or GetResult on a task blocks the calling thread and can deadlock when a synchronization context is present.");

    private static readonly ImmutableArray<DiagnosticDescriptor> SupportedRules = ImmutableArray.Create(Rule);

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => SupportedRules;

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeMemberAccess, SyntaxKind.SimpleMemberAccessExpression);
        context.RegisterSyntaxNodeAction(AnalyzeMemberBinding, SyntaxKind.MemberBindingExpression);
    }

    private static void AnalyzeMemberAccess(SyntaxNodeAnalysisContext context)
    {
        var node = (MemberAccessExpressionSyntax)context.Node;
        Report(context, node.Name);
    }

    private static void AnalyzeMemberBinding(SyntaxNodeAnalysisContext context)
    {
        var node = (MemberBindingExpressionSyntax)context.Node;
        Report(context, node.Name);
    }

    private static void Report(SyntaxNodeAnalysisContext context, SimpleNameSyntax name)
    {
        var identifier = name.Identifier.ValueText;
        if (identifier != "Result" && identifier != "Wait" && identifier != "GetResult")
        {
            return;
        }

        var symbol = context.SemanticModel.GetSymbolInfo(name, context.CancellationToken).Symbol;
        if (symbol is null || !TaskSymbols.IsBlockingMember(symbol))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, name.GetLocation(), identifier));
    }
}
