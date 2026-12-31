// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace XenoAtom.UI.Generators;

/// <summary>Finds the properties of the base classes that a class gives another default: each of its constructors sets them to the same constant.</summary>
internal static class InheritedDefaults
{
    /// <summary>Gets whether a class can have some. It looks only at the syntax, because the compiler asks for each node of each file.</summary>
    public static bool CanHave(SyntaxNode node) => node is ClassDeclarationSyntax { BaseList: not null } type
        && IsPartial(type)
        && type.Members.OfType<ConstructorDeclarationSyntax>().Any(static constructor => GetAssignments(constructor).Any());

    /// <summary>Finds them. A class with several declarations can come more than once, with the same answer.</summary>
    public static EquatableArray<VisitedPropertyModel> Find(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        if (context.SemanticModel.GetDeclaredSymbol((ClassDeclarationSyntax)context.Node, cancellationToken) is not { } type
            || VisitedTypeModel.Create(type, context.SemanticModel.Compilation, cancellationToken) is not { } model)
        {
            return new EquatableArray<VisitedPropertyModel>([]);
        }

        List<VisitedPropertyModel>? all = null;
        var changed = new HashSet<string>();
        foreach (var symbol in type.InstanceConstructors)
        {
            if (symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is not ConstructorDeclarationSyntax constructor)
            {
                // A primary constructor sets none of them.
                return new EquatableArray<VisitedPropertyModel>([]);
            }

            if (constructor.Initializer is { RawKind: (int)SyntaxKind.ThisConstructorInitializer })
            {
                // The other one has set them. What this one sets after it is another value.
                changed.UnionWith(GetNames(constructor));
                continue;
            }

            var found = Find(model, type, constructor, context.SemanticModel.Compilation.GetSemanticModel(constructor.SyntaxTree), cancellationToken);
            all = all is null ? found : [.. all.Intersect(found)];
        }

        return new EquatableArray<VisitedPropertyModel>([.. (all ?? []).Where(property => !changed.Contains(property.Name))]);
    }

    private static List<VisitedPropertyModel> Find(VisitedTypeModel model, INamedTypeSymbol type, ConstructorDeclarationSyntax constructor, SemanticModel semantics, CancellationToken cancellationToken)
    {
        var found = new List<VisitedPropertyModel>();
        var assignments = GetAssignments(constructor).ToArray();
        foreach (var (name, value) in assignments)
        {
            // Set twice, or also in an if: then nobody knows which one counts.
            if (GetNames(constructor).Count(other => other == name.Identifier.ValueText) == 1
                && semantics.GetSymbolInfo(name, cancellationToken).Symbol is IPropertySymbol property
                && !SymbolEqualityComparer.Default.Equals(property.ContainingType, type)
                && VisitedPropertyModel.IsShown(property)
                && VisitedPropertyModel.CreateInherited(model, property, value, semantics, cancellationToken) is { } inherited)
            {
                found.Add(inherited);
            }
        }

        return found;
    }

    /// <summary>Gets what the statements of a constructor set, without those in an <c>if</c> or a loop.</summary>
    private static IEnumerable<(IdentifierNameSyntax Name, ExpressionSyntax Value)> GetAssignments(ConstructorDeclarationSyntax constructor)
    {
        var expressions = constructor.Body is { } body
            ? body.Statements.OfType<ExpressionStatementSyntax>().Select(static statement => statement.Expression)
            : constructor.ExpressionBody is { } arrow ? [arrow.Expression] : [];
        foreach (var expression in expressions)
        {
            if (expression is not AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment)
            {
                continue;
            }

            if (assignment is { Left: TupleExpressionSyntax names, Right: TupleExpressionSyntax values } && names.Arguments.Count == values.Arguments.Count)
            {
                for (var i = 0; i < names.Arguments.Count; i++)
                {
                    if (GetName(names.Arguments[i].Expression) is { } part)
                    {
                        yield return (part, values.Arguments[i].Expression);
                    }
                }
            }
            else if (GetName(assignment.Left) is { } name)
            {
                yield return (name, assignment.Right);
            }
        }
    }

    /// <summary>Gets the names of all that a constructor sets, wherever it does.</summary>
    private static List<string> GetNames(ConstructorDeclarationSyntax constructor) => [.. constructor.DescendantNodes()
        .OfType<AssignmentExpressionSyntax>()
        .Where(static assignment => assignment.Parent is not InitializerExpressionSyntax)
        .SelectMany(static assignment => assignment.Left is TupleExpressionSyntax names ? names.Arguments.Select(static argument => argument.Expression) : [assignment.Left])
        .Select(static left => GetName(left)?.Identifier.ValueText)
        .OfType<string>()];

    // A property has a capital letter, and most fields have none. That spares the compiler many questions.
    private static IdentifierNameSyntax? GetName(ExpressionSyntax expression)
    {
        var name = expression switch
        {
            IdentifierNameSyntax own => own,
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax own } => own,
            _ => null,
        };
        return name is { Identifier.ValueText: { Length: > 0 } text } && char.IsUpper(text[0]) ? name : null;
    }

    private static bool IsPartial(ClassDeclarationSyntax type)
        => type.AncestorsAndSelf().OfType<TypeDeclarationSyntax>().All(static declaration => declaration.Modifiers.Any(SyntaxKind.PartialKeyword));
}
