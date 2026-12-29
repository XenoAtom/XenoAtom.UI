// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace XenoAtom.UI.Generators.Analyzers;

/// <summary>
/// Finds out whether a change of a field or of an automatic property can stay unnoticed. It reads the source of the class by its names, because the
/// class can have several files and an analyzer has a semantic model only for its own.
/// </summary>
internal sealed class ChangeFinder(UITypes types)
{
    private const string Children = "Children";

    /// <summary>Gets whether something can change a value without a sign that a phase would see.</summary>
    /// <param name="storage">The field or the automatic property.</param>
    /// <param name="phase">The method that reads it.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    public bool CanChangeUnnoticed(ISymbol storage, IMethodSymbol phase, CancellationToken cancellationToken)
    {
        // What the phase or the measuring before it writes is a cache.
        var reader = GetClosure(GetDeclarations(phase, cancellationToken), phase.ContainingType, cancellationToken);
        var measure = GetSelfAndBases(phase.ContainingType)
            .SelectMany(type => type.GetMembers(phase.Name.StartsWith("On", StringComparison.Ordinal) ? "OnMeasure" : "Measure"))
            .Where(types.IsPhase)
            .Cast<IMethodSymbol>()
            .SelectMany(method => GetDeclarations(method, cancellationToken));
        if (Writes(reader, storage.Name) || Writes(GetClosure(measure, phase.ContainingType, cancellationToken), storage.Name))
        {
            return false;
        }

        var writers = GetLaterWriters(storage, cancellationToken).ToList();
        if (writers.Count == 0)
        {
            return IsWritableOutside(storage);
        }

        var seen = GetNames(reader);
        return writers.Any(writer => !HasSign(writer, storage.ContainingType, seen, cancellationToken));
    }

    private static IEnumerable<INamedTypeSymbol> GetSelfAndBases(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    private static bool IsWritableOutside(ISymbol storage)
        => (storage is IPropertySymbol property ? property.SetMethod!.DeclaredAccessibility : storage.DeclaredAccessibility) != Accessibility.Private;

    /// <summary>Gets what writes the value after the object was made, and while it is in a window.</summary>
    private static IEnumerable<SyntaxNode> GetLaterWriters(ISymbol storage, CancellationToken cancellationToken)
    {
        var members = storage.ContainingType.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(cancellationToken))
            .OfType<TypeDeclarationSyntax>()
            .SelectMany(static type => type.Members)
            .Where(static member => member is not BaseTypeDeclarationSyntax)
            .ToList();
        foreach (var member in members)
        {
            foreach (var name in GetWrites(member, storage.Name))
            {
                if (name.Parent is MemberAccessExpressionSyntax access && access.Name == name && access.Expression is not ThisExpressionSyntax)
                {
                    // It can be the member of another type.
                    continue;
                }

                var accessor = name.FirstAncestorOrSelf<AccessorDeclarationSyntax>();
                var isInFunction = name.Ancestors().TakeWhile(node => node != member).Any(static node => node is AnonymousFunctionExpressionSyntax);
                if (isInFunction || !(accessor.IsKind(SyntaxKind.InitAccessorDeclaration) || IsBeforeFirstRun(member, members)))
                {
                    yield return (SyntaxNode?)accessor ?? member;
                }
            }
        }
    }

    /// <summary>Gets whether a member runs only before the phases do: a constructor, or a visual that comes into a window.</summary>
    private static bool IsBeforeFirstRun(MemberDeclarationSyntax member, List<MemberDeclarationSyntax> members)
    {
        if (member is ConstructorDeclarationSyntax or BaseFieldDeclarationSyntax)
        {
            return true;
        }

        if (member is not MethodDeclarationSyntax method)
        {
            return false;
        }

        if (ComesOrLeaves(method))
        {
            return true;
        }

        if (method.Modifiers.Any(static modifier => modifier.Kind() is SyntaxKind.PublicKeyword or SyntaxKind.ProtectedKeyword or SyntaxKind.InternalKeyword))
        {
            return false;
        }

        var uses = members.SelectMany(static other => other.DescendantNodes().OfType<SimpleNameSyntax>())
            .Where(name => name.Identifier.ValueText == method.Identifier.ValueText)
            .ToList();
        return uses.Count > 0 && uses.All(static name =>
            (name.FirstAncestorOrSelf<ConstructorDeclarationSyntax>() is not null || (name.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { } caller && ComesOrLeaves(caller)))
            && name.FirstAncestorOrSelf<AnonymousFunctionExpressionSyntax>() is null
            && (name.Parent is InvocationExpressionSyntax || name.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax }));
    }

    /// <summary>Gets whether a method is called when a visual comes into a window or leaves it. All phases run again when it comes.</summary>
    private static bool ComesOrLeaves(MethodDeclarationSyntax method)
        => method.Identifier.ValueText is "OnAttached" or "OnDetached" && method.Modifiers.Any(SyntaxKind.OverrideKeyword);

    /// <summary>Gets whether a writer also changes something that the phase reads, or may do so in a place that is not known here.</summary>
    private bool HasSign(SyntaxNode writer, INamedTypeSymbol type, HashSet<string> seen, CancellationToken cancellationToken)
    {
        foreach (var name in GetClosure([writer], type, cancellationToken).SelectMany(static node => node.DescendantNodesAndSelf().OfType<SimpleNameSyntax>()))
        {
            var text = name.Identifier.ValueText;
            if (text is "AddChild" or "InsertChild" or "RemoveChild" or "SetOnlyChild" or "Content" && seen.Contains(Children))
            {
                return true;
            }

            var isOwn = name.Parent is not MemberAccessExpressionSyntax access || access.Name != name || access.Expression is ThisExpressionSyntax or BaseExpressionSyntax;
            if (!isOwn)
            {
                continue;
            }

            var member = FindMember(type, text);
            if (IsCall(name))
            {
                // A method that is not in the source can do anything, except for those of the core. A local function is in the writer.
                if (text.StartsWith("Invalidate", StringComparison.Ordinal)
                    || (member is IMethodSymbol { DeclaringSyntaxReferences.Length: 0 } && !types.IsCore(member.ContainingType) && !types.IsReactive(member.ContainingType)))
                {
                    return true;
                }
            }
            else if (seen.Contains(text)
                && ((IsWrite(name) && member is IPropertySymbol && types.IsBindable(member)) || types.IsReactive(GetTypeOf(member))))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets nodes together with the methods and accessors of the class that they use.</summary>
    private static List<SyntaxNode> GetClosure(IEnumerable<SyntaxNode> nodes, INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        var result = nodes.ToList();
        for (var i = 0; i < result.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var name in result[i].DescendantNodes().OfType<SimpleNameSyntax>().ToList())
            {
                if (name.Parent is MemberAccessExpressionSyntax access && access.Name == name && access.Expression is not (ThisExpressionSyntax or BaseExpressionSyntax))
                {
                    continue;
                }

                IMethodSymbol? method = FindMember(type, name.Identifier.ValueText) switch
                {
                    IMethodSymbol called when IsCall(name) => called,
                    IPropertySymbol property => IsWrite(name) ? property.SetMethod : property.GetMethod,
                    _ => null,
                };
                if (method is null)
                {
                    continue;
                }

                // All overloads, because the names do not tell which one it is.
                var methods = method.MethodKind == MethodKind.Ordinary ? method.ContainingType.GetMembers(method.Name).OfType<IMethodSymbol>() : [method];
                foreach (var declaration in methods.SelectMany(overload => GetDeclarations(overload, cancellationToken)))
                {
                    if (!result.Contains(declaration))
                    {
                        result.Add(declaration);
                    }
                }
            }
        }

        return result;
    }

    private static IEnumerable<SyntaxNode> GetDeclarations(IMethodSymbol method, CancellationToken cancellationToken)
        => method.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(cancellationToken));

    private static HashSet<string> GetNames(List<SyntaxNode> nodes)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in nodes.SelectMany(static node => node.DescendantNodes()))
        {
            if (node is SimpleNameSyntax name)
            {
                result.Add(name.Identifier.ValueText);
            }

            // Both read the visuals in this one.
            if (node is BaseExpressionSyntax or SimpleNameSyntax { Identifier.ValueText: "Content" })
            {
                result.Add(Children);
            }
        }

        return result;
    }

    private static ISymbol? FindMember(INamedTypeSymbol type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers(name).FirstOrDefault() is { } member)
            {
                return member;
            }
        }

        return null;
    }

    private static ITypeSymbol? GetTypeOf(ISymbol? member) => member switch
    {
        IFieldSymbol field => field.Type,
        IPropertySymbol property => property.Type,
        _ => null,
    };

    private static bool IsCall(SimpleNameSyntax name) => GetExpression(name).Parent is InvocationExpressionSyntax call && call.Expression == GetExpression(name);

    private static bool Writes(List<SyntaxNode> nodes, string name) => nodes.Any(node => GetWrites(node, name).Any());

    private static IEnumerable<SimpleNameSyntax> GetWrites(SyntaxNode node, string name)
        => node.DescendantNodes().OfType<SimpleNameSyntax>().Where(candidate => candidate.Identifier.ValueText == name && IsWrite(candidate));

    private static ExpressionSyntax GetExpression(SimpleNameSyntax name) => name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access : name;

    /// <summary>Gets whether a name stands where it gets a new value, also as a part of a tuple or for one element of an array.</summary>
    private static bool IsWrite(SimpleNameSyntax name)
    {
        SyntaxNode node = GetExpression(name);
        while (true)
        {
            switch (node.Parent)
            {
                case ParenthesizedExpressionSyntax or TupleExpressionSyntax:
                case ArgumentSyntax { Parent: TupleExpressionSyntax }:
                case ElementAccessExpressionSyntax element when element.Expression == node:
                case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression }:
                    node = node.Parent;
                    continue;
                case AssignmentExpressionSyntax { Parent: InitializerExpressionSyntax }:
                    // It belongs to a new object.
                    return false;
                case AssignmentExpressionSyntax assignment:
                    return assignment.Left == node;
                case ArgumentSyntax argument:
                    return argument.RefKindKeyword.Kind() is SyntaxKind.RefKeyword or SyntaxKind.OutKeyword;
                case RefExpressionSyntax:
                    return true;
                default:
                    return node.Parent?.Kind() is SyntaxKind.PostIncrementExpression or SyntaxKind.PostDecrementExpression
                        or SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression;
            }
        }
    }
}
