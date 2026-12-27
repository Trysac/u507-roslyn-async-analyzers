using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Trysac.RoslynAsyncAnalyzers;

/// <summary>Identifies the task types and the blocking members the rules reason about, by symbol.</summary>
internal static class TaskSymbols
{
    private static readonly ImmutableHashSet<string> TaskTypes = new[]
    {
        "System.Threading.Tasks.Task",
        "System.Threading.Tasks.Task`1",
        "System.Threading.Tasks.ValueTask",
        "System.Threading.Tasks.ValueTask`1",
    }.ToImmutableHashSet(StringComparer.Ordinal);

    private static readonly ImmutableHashSet<string> ResultOwners = new[]
    {
        "System.Threading.Tasks.Task`1",
        "System.Threading.Tasks.ValueTask`1",
    }.ToImmutableHashSet(StringComparer.Ordinal);

    private static readonly ImmutableHashSet<string> WaitOwners = new[]
    {
        "System.Threading.Tasks.Task",
    }.ToImmutableHashSet(StringComparer.Ordinal);

    private static readonly ImmutableHashSet<string> AwaiterTypes = new[]
    {
        "System.Runtime.CompilerServices.TaskAwaiter",
        "System.Runtime.CompilerServices.TaskAwaiter`1",
        "System.Runtime.CompilerServices.ValueTaskAwaiter",
        "System.Runtime.CompilerServices.ValueTaskAwaiter`1",
        "System.Runtime.CompilerServices.ConfiguredTaskAwaitable+ConfiguredTaskAwaiter",
        "System.Runtime.CompilerServices.ConfiguredTaskAwaitable`1+ConfiguredTaskAwaiter",
        "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable+ConfiguredValueTaskAwaiter",
        "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable`1+ConfiguredValueTaskAwaiter",
    }.ToImmutableHashSet(StringComparer.Ordinal);

    /// <summary>Builds the namespace-qualified metadata name of the original definition of a type, nested types joined with '+'.</summary>
    /// <param name="type">The type to name.</param>
    /// <returns>For example <c>System.Threading.Tasks.Task`1</c>.</returns>
    internal static string QualifiedMetadataName(INamedTypeSymbol type)
    {
        var original = type.OriginalDefinition;
        var builder = new StringBuilder(original.MetadataName);
        for (var outer = original.ContainingType; outer is not null; outer = outer.ContainingType)
        {
            builder.Insert(0, '+').Insert(0, outer.MetadataName);
        }

        var containingNamespace = original.ContainingNamespace;
        if (containingNamespace is not null && !containingNamespace.IsGlobalNamespace)
        {
            builder.Insert(0, '.').Insert(0, containingNamespace.ToDisplayString());
        }

        return builder.ToString();
    }

    /// <summary>Tells whether a type is Task, Task&lt;T&gt;, ValueTask, ValueTask&lt;T&gt; or derives from one of them.</summary>
    /// <param name="type">The type to test, may be null.</param>
    /// <returns>True for task types.</returns>
    internal static bool IsTaskType(ITypeSymbol? type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current is INamedTypeSymbol named && TaskTypes.Contains(QualifiedMetadataName(named)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Tells whether a symbol is a blocking member of a task: Result, Wait or an awaiter's GetResult.</summary>
    /// <param name="symbol">The resolved member symbol.</param>
    /// <returns>True when the member blocks the calling thread on a task.</returns>
    internal static bool IsBlockingMember(ISymbol symbol)
    {
        if (symbol.ContainingType is not { } owner)
        {
            return false;
        }

        var ownerName = QualifiedMetadataName(owner);
        return symbol switch
        {
            IPropertySymbol { Name: "Result" } => ResultOwners.Contains(ownerName),
            IMethodSymbol { Name: "Wait" } => WaitOwners.Contains(ownerName),
            IMethodSymbol { Name: "GetResult" } => AwaiterTypes.Contains(ownerName),
            _ => false,
        };
    }
}
