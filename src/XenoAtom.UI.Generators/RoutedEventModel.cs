// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace XenoAtom.UI.Generators;

/// <summary>What the generator needs to know about one event with <c>[RoutedEvent]</c>.</summary>
/// <param name="Type">The class, for the fluent method.</param>
/// <param name="Declarations">The declarations of the class and of those around it.</param>
/// <param name="Name">The name of the event.</param>
/// <param name="Modifiers">The modifiers of the event, which both of its parts have.</param>
/// <param name="Accessibility">Who can use the event.</param>
/// <param name="HandlerType">The type of the handlers.</param>
/// <param name="ArgumentType">The type of what the event says when its handlers are an <c>EventHandler&lt;T&gt;</c>, or <see langword="null"/>.</param>
/// <param name="Strategy">The name of the value of <c>RoutingStrategy</c>.</param>
/// <param name="DocumentationId">The id of the event for a <c>cref</c>.</param>
/// <param name="FluentModifier">Who can call the fluent method, or <see langword="null"/> when there is none.</param>
internal sealed record RoutedEventModel(
    FluentTypeModel Type,
    EquatableArray<string> Declarations,
    string Name,
    string Modifiers,
    string Accessibility,
    string HandlerType,
    string? ArgumentType,
    string Strategy,
    string DocumentationId,
    string? FluentModifier)
{
    public const string AttributeName = "XenoAtom.UI.Input.RoutedEventAttribute";

    /// <summary>Creates the model of an event, or <see langword="null"/> when nothing can be written for it. The analyzer says why.</summary>
    public static RoutedEventModel? Create(IEventSymbol routed, AttributeData attribute, CancellationToken cancellationToken)
    {
        if (routed.IsStatic || !FluentMethodModel.IsVisual(routed.ContainingType) || GetArgumentType(routed) is var argument && argument is null && !IsOfFramework(routed.Type))
        {
            return null;
        }

        var syntax = routed.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(cancellationToken).FirstAncestorOrSelf<EventFieldDeclarationSyntax>()).FirstOrDefault(static node => node is not null);
        if (syntax is null)
        {
            return null;
        }

        var strategy = attribute.ConstructorArguments.FirstOrDefault().Value as int? ?? 0;
        return new RoutedEventModel(
            FluentTypeModel.Create(routed.ContainingType),
            VisitedTypeModel.GetPlace(routed.ContainingType).Declarations,
            routed.Name,
            string.Join(" ", syntax.Modifiers.Select(static modifier => modifier.Text)),
            SyntaxFacts.GetText(routed.DeclaredAccessibility),
            routed.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(FluentTypeModel.NullableFormat),
            argument?.ToDisplayString(FluentTypeModel.NullableFormat),
            strategy switch { 1 => "Tunnel", 2 => "Direct", _ => "Bubble" },
            routed.GetDocumentationCommentId() ?? "",
            FluentMethodModel.GetAccessibility(routed));
    }

    /// <summary>Gets the type of what an event says, or <see langword="null"/> when <c>Raise</c> cannot raise it.</summary>
    public static ITypeSymbol? GetArgumentType(IEventSymbol routed)
    {
        if (routed.Type is not INamedTypeSymbol { Name: "EventHandler", TypeArguments.Length: 1, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } handler)
        {
            return null;
        }

        var argument = handler.TypeArguments[0];
        for (var type = argument is ITypeParameterSymbol parameter ? parameter.ConstraintTypes.FirstOrDefault() : argument; type is not null; type = type.BaseType)
        {
            if (type.ToDisplayString() == "XenoAtom.UI.Input.RoutedEventArgs")
            {
                return argument;
            }
        }

        return null;
    }

    // Only the window raises these.
    public static bool IsOfFramework(ITypeSymbol type)
        => type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString() is "XenoAtom.UI.Input.PointerEventHandler" or "XenoAtom.UI.Input.KeyEventHandler";
}
