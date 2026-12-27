using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Trysac.RoslynAsyncAnalyzers;

/// <summary>
/// Reports <c>ASY002</c> for <c>async void</c> methods, local functions and for async lambdas or anonymous methods
/// converted to a void-returning delegate. Methods and lambdas shaped like an event handler,
/// <c>(object sender, EventArgs e)</c> or a type derived from <c>EventArgs</c>, are not reported.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncVoidAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The diagnostic ID reported by this analyzer.</summary>
    public const string DiagnosticId = "ASY002";

    /// <summary>The descriptor of <c>ASY002</c>.</summary>
    public static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid async void",
        "The {0} is async void; return Task so that its exceptions can be observed",
        "Reliability",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "An exception thrown from an async void member cannot be caught by the caller and can crash the process. Return Task instead, except for event handlers.");

    private static readonly ImmutableArray<DiagnosticDescriptor> SupportedRules = ImmutableArray.Create(Rule);

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => SupportedRules;

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
        context.RegisterSyntaxNodeAction(AnalyzeLocalFunction, SyntaxKind.LocalFunctionStatement);
        context.RegisterSyntaxNodeAction(
            AnalyzeLambda,
            SyntaxKind.SimpleLambdaExpression,
            SyntaxKind.ParenthesizedLambdaExpression,
            SyntaxKind.AnonymousMethodExpression);
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
    {
        var node = (MethodDeclarationSyntax)context.Node;
        CheckDeclared(context, node, node.Modifiers, node.Identifier, "method");
    }

    private static void AnalyzeLocalFunction(SyntaxNodeAnalysisContext context)
    {
        var node = (LocalFunctionStatementSyntax)context.Node;
        CheckDeclared(context, node, node.Modifiers, node.Identifier, "local function");
    }

    private static void CheckDeclared(
        SyntaxNodeAnalysisContext context,
        SyntaxNode node,
        SyntaxTokenList modifiers,
        SyntaxToken identifier,
        string kind)
    {
        if (!AsyncSyntax.TryGetAsyncModifier(modifiers, out _))
        {
            return;
        }

        if (context.SemanticModel.GetDeclaredSymbol(node, context.CancellationToken) is not IMethodSymbol method
            || !method.ReturnsVoid
            || IsEventHandlerShape(method))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, identifier.GetLocation(), $"{kind} '{method.Name}'"));
    }

    private static void AnalyzeLambda(SyntaxNodeAnalysisContext context)
    {
        var node = (AnonymousFunctionExpressionSyntax)context.Node;
        if (!AsyncSyntax.TryGetAsyncModifier(node.Modifiers, out var asyncToken))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(node, context.CancellationToken).Symbol is not IMethodSymbol lambda
            || !lambda.ReturnsVoid
            || IsEventHandlerShape(lambda))
        {
            return;
        }

        var kind = node is AnonymousMethodExpressionSyntax ? "anonymous method" : "lambda expression";
        context.ReportDiagnostic(Diagnostic.Create(Rule, asyncToken.GetLocation(), kind));
    }

    private static bool IsEventHandlerShape(IMethodSymbol method)
    {
        return method.Parameters.Length == 2
            && method.Parameters[0].Type.SpecialType == SpecialType.System_Object
            && DerivesFromEventArgs(method.Parameters[1].Type);
    }

    private static bool DerivesFromEventArgs(ITypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.Name == "EventArgs"
                && current.ContainingNamespace is { Name: "System", ContainingNamespace.IsGlobalNamespace: true })
            {
                return true;
            }
        }

        return false;
    }
}
