// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace XenoAtom.UI.Generators;

/// <summary>What the generator needs to know about a property. It holds no symbol, so two equal ones give the same code.</summary>
/// <param name="Type">The class that has the property.</param>
/// <param name="Name">The name.</param>
/// <param name="PropertyType">The type with its full name.</param>
/// <param name="DocumentationId">The name for the documentation.</param>
/// <param name="Modifier">The accessibility of the methods.</param>
internal sealed record FluentMethodModel(FluentTypeModel Type, string Name, string PropertyType, string DocumentationId, string Modifier)
{
    /// <summary>Creates the model of a property, or <see langword="null"/> when it gets no methods.</summary>
    public static FluentMethodModel? Create(IPropertySymbol property)
    {
        // Others than the class itself cannot set it.
        if (property.IsStatic || property.GetMethod is null || property.SetMethod is not { IsInitOnly: false } setter || setter.DeclaredAccessibility != property.DeclaredAccessibility)
        {
            return null;
        }

        // The base class has the methods already, and with two of them no call would compile.
        if (property.IsOverride)
        {
            return null;
        }

        // For these x.Property(...) calls the value of the property.
        if (property.Type.TypeKind is TypeKind.Delegate or TypeKind.Dynamic)
        {
            return null;
        }

        return (IsVisual(property.ContainingType) || IsDockPane(property.ContainingType)) && GetAccessibility(property) is { } modifier
            ? new FluentMethodModel(FluentTypeModel.Create(property.ContainingType), property.Name, property.Type.ToDisplayString(FluentTypeModel.NullableFormat), property.GetDocumentationCommentId() ?? "", modifier)
            : null;
    }

    // It is no visual, but an app writes it into its view like one: what its tab shows follows the content.
    private static bool IsDockPane(INamedTypeSymbol type)
        => type is { Name: "DockPane", ContainingNamespace: { Name: "Docking", ContainingNamespace: { Name: "UI", ContainingNamespace: { Name: "XenoAtom", ContainingNamespace.IsGlobalNamespace: true } } } };

    public static bool IsVisual(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current is { Name: "Visual", ContainingNamespace: { Name: "UI", ContainingNamespace: { Name: "XenoAtom", ContainingNamespace.IsGlobalNamespace: true } } })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets who can call the methods, or <see langword="null"/> when they could not be written outside of the class.</summary>
    public static string? GetAccessibility(ISymbol symbol)
    {
        var modifier = "public";
        for (var current = symbol; current is not (null or INamespaceSymbol); current = current.ContainingType)
        {
            switch (current.DeclaredAccessibility)
            {
                case Accessibility.Public:
                    break;
                case Accessibility.Internal or Accessibility.ProtectedOrInternal:
                    modifier = "internal";
                    break;
                default:
                    return null;
            }
        }

        return modifier;
    }
}

/// <summary>The class that has a property.</summary>
/// <param name="Namespace">The namespace, or an empty string.</param>
/// <param name="FullName">The name in code.</param>
/// <param name="FluentName">The name of the class with the methods.</param>
/// <param name="FileName">The name of the generated file, without its extension.</param>
/// <param name="DocumentationId">The name for the documentation.</param>
/// <param name="Modifier">The accessibility.</param>
/// <param name="IsSealed">Whether no class can derive from it.</param>
/// <param name="TypeParameters">The type parameters, also those of the classes around it.</param>
internal sealed record FluentTypeModel(
    string Namespace,
    string FullName,
    string FluentName,
    string FileName,
    string DocumentationId,
    string Modifier,
    bool IsSealed,
    EquatableArray<TypeParameterModel> TypeParameters)
{
    public static readonly SymbolDisplayFormat NullableFormat = SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
        SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public static FluentTypeModel Create(INamedTypeSymbol type)
    {
        var (fluentName, fileName) = ("Fluent", "");
        var parameters = new List<TypeParameterModel>();
        for (var current = type; current is not null; current = current.ContainingType)
        {
            // A class with type parameters can stand beside one of the same name without them.
            var ofTypes = string.Concat(current.TypeParameters.Select(static parameter => $"Of{parameter.Name}"));
            fluentName = current.Name + ofTypes + (current == (object)type ? "" : "_") + fluentName;
            fileName = fileName.Length == 0 ? current.MetadataName : $"{current.MetadataName}.{fileName}";
            parameters.InsertRange(0, current.TypeParameters.Select(TypeParameterModel.Create));
        }

        var containingNamespace = type.ContainingNamespace.IsGlobalNamespace ? "" : type.ContainingNamespace.ToDisplayString();
        return new FluentTypeModel(
            containingNamespace,
            type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            fluentName,
            (containingNamespace.Length == 0 ? fileName : $"{containingNamespace}.{fileName}").Replace("@", ""),
            type.GetDocumentationCommentId() ?? "",
            FluentMethodModel.GetAccessibility(type) ?? "internal",
            type.IsSealed,
            new EquatableArray<TypeParameterModel>([.. parameters]));
    }
}

/// <summary>A type parameter of a class.</summary>
/// <param name="Name">The name in code.</param>
/// <param name="Constraints">What comes behind <c>where T :</c>, or an empty string.</param>
internal sealed record TypeParameterModel(string Name, string Constraints)
{
    public static TypeParameterModel Create(ITypeParameterSymbol parameter)
    {
        var constraints = new List<string>();
        if (parameter.HasUnmanagedTypeConstraint)
        {
            constraints.Add("unmanaged");
        }
        else if (parameter.HasValueTypeConstraint)
        {
            constraints.Add("struct");
        }
        else if (parameter.HasReferenceTypeConstraint)
        {
            constraints.Add(parameter.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated ? "class?" : "class");
        }
        else if (parameter.HasNotNullConstraint)
        {
            constraints.Add("notnull");
        }

        constraints.AddRange(parameter.ConstraintTypes.Select(static type => type.ToDisplayString(FluentTypeModel.NullableFormat)));
        if (parameter.HasConstructorConstraint)
        {
            constraints.Add("new()");
        }

        return new TypeParameterModel(parameter.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), string.Join(", ", constraints));
    }
}
