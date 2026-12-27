using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Trysac.RoslynAsyncAnalyzers;

/// <summary>
/// Code fix for <c>ASY001</c>: changes <c>task.Result</c> to <c>await task</c>, only inside an async method,
/// local function or lambda. Elsewhere, and for Wait and GetResult, it offers no fix.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(SyncOverAsyncCodeFix))]
public sealed class SyncOverAsyncCodeFix : CodeFixProvider
{
    private const string Title = "Await the task instead of reading Result";

    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(SyncOverAsyncAnalyzer.DiagnosticId);

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return;
        }

        var document = context.Document;
        foreach (var diagnostic in context.Diagnostics)
        {
            var access = FindResultAccess(root, diagnostic);
            if (access is null || !AsyncSyntax.IsInsideAsyncFunction(access) || IsInsideConditionalAccess(access)
                || IsInvalidAwaitContext(access))
            {
                continue;
            }

            var replacement = BuildReplacement(access);
            var action = CodeAction.Create(
                Title,
                _ => Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(access, replacement))),
                Title);
            context.RegisterCodeFix(action, diagnostic);
        }
    }

    private static MemberAccessExpressionSyntax? FindResultAccess(SyntaxNode root, Diagnostic diagnostic)
    {
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (node is not IdentifierNameSyntax name
            || name.Identifier.ValueText != "Result"
            || name.Parent is not MemberAccessExpressionSyntax access
            || access.Name != name)
        {
            return null;
        }

        return access;
    }

    private static bool IsInvalidAwaitContext(MemberAccessExpressionSyntax access)
    {
        if (access.Parent is AssignmentExpressionSyntax assignment && assignment.Left == access)
        {
            return true;
        }

        if (access.Parent is ArgumentSyntax argument && !argument.RefKindKeyword.IsKind(SyntaxKind.None))
        {
            return true;
        }

        return access.Ancestors().Any(a => a is CatchFilterClauseSyntax or UnsafeStatementSyntax);
    }

    private static bool IsInsideConditionalAccess(MemberAccessExpressionSyntax access)
    {
        foreach (var conditional in access.Ancestors().OfType<ConditionalAccessExpressionSyntax>())
        {
            if (conditional.WhenNotNull.Span.Contains(access.Span))
            {
                return true;
            }
        }

        return false;
    }

    private static ExpressionSyntax BuildReplacement(MemberAccessExpressionSyntax access)
    {
        var awaitToken = SyntaxFactory.Token(SyntaxKind.AwaitKeyword).WithTrailingTrivia(SyntaxFactory.Space);
        ExpressionSyntax awaited = SyntaxFactory.AwaitExpression(awaitToken, access.Expression.WithoutTrivia());
        if (NeedsParentheses(access))
        {
            awaited = SyntaxFactory.ParenthesizedExpression(awaited);
        }

        return awaited.WithTriviaFrom(access);
    }

    private static bool NeedsParentheses(MemberAccessExpressionSyntax access)
    {
        return access.Parent switch
        {
            EqualsValueClauseSyntax => false,
            ReturnStatementSyntax => false,
            ExpressionStatementSyntax => false,
            ArgumentSyntax => false,
            ArrowExpressionClauseSyntax => false,
            ParenthesizedExpressionSyntax => false,
            AssignmentExpressionSyntax assignment => assignment.Right != access,
            _ => true,
        };
    }
}
