using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Trysac.RoslynAsyncAnalyzers;

/// <summary>Syntax helpers shared by the analyzers and the code fix.</summary>
internal static class AsyncSyntax
{
    /// <summary>Finds the <c>async</c> modifier in a modifier list.</summary>
    /// <param name="modifiers">The modifiers of a method, local function or lambda.</param>
    /// <param name="asyncToken">The <c>async</c> token when found.</param>
    /// <returns>True when the modifier list contains <c>async</c>.</returns>
    internal static bool TryGetAsyncModifier(SyntaxTokenList modifiers, out SyntaxToken asyncToken)
    {
        foreach (var modifier in modifiers)
        {
            if (modifier.IsKind(SyntaxKind.AsyncKeyword))
            {
                asyncToken = modifier;
                return true;
            }
        }

        asyncToken = default;
        return false;
    }

    /// <summary>Tells whether <c>await</c> is legal at a node: the closest function around it is async and the node is not in a lock or a query.</summary>
    /// <param name="node">The node to test.</param>
    /// <returns>True when an await expression can replace the node.</returns>
    internal static bool IsInsideAsyncFunction(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            switch (ancestor)
            {
                case LockStatementSyntax:
                case QueryExpressionSyntax:
                    return false;
                case MethodDeclarationSyntax method:
                    return TryGetAsyncModifier(method.Modifiers, out _);
                case LocalFunctionStatementSyntax local:
                    return TryGetAsyncModifier(local.Modifiers, out _);
                case AnonymousFunctionExpressionSyntax function:
                    return TryGetAsyncModifier(function.Modifiers, out _);
            }
        }

        return false;
    }
}
