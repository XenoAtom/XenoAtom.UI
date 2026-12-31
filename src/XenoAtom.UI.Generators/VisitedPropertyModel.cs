// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace XenoAtom.UI.Generators;

/// <summary>A property that <c>VisitProperties</c> shows. It holds no symbol, so two equal ones give the same code.</summary>
/// <param name="Type">The class that has the property.</param>
/// <param name="Name">The name.</param>
/// <param name="Text">The expression that creates its <c>PropertyText</c>.</param>
/// <param name="IsInherited">Whether a base class has the property, and the constructor of this one gives it another default.</param>
internal sealed record VisitedPropertyModel(VisitedTypeModel Type, string Name, string Text, bool IsInherited = false)
{
    private const string Factory = "global::XenoAtom.UI.Inspection.PropertyText";

    private static readonly SymbolDisplayFormat s_nameFormat = new(
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>Creates the model of a property, or <see langword="null"/> when it is not shown.</summary>
    public static VisitedPropertyModel? Create(IPropertySymbol property, SemanticModel semantics, CancellationToken cancellationToken)
    {
        if (!IsShown(property))
        {
            return null;
        }

        return VisitedTypeModel.Create(property.ContainingType, semantics.Compilation, cancellationToken) is { } model
            ? new VisitedPropertyModel(model, property.Name, GetText(property.Type) + (GetDefault(property, semantics, cancellationToken) is { } value ? $".WithDefault({value})" : ""))
            : null;
    }

    /// <summary>Creates the model of a property of a base class that begins with another value in a class.</summary>
    /// <param name="type">The model of the class.</param>
    /// <param name="property">The property.</param>
    /// <param name="value">The value that the constructor gives it.</param>
    /// <param name="semantics">The model of the file with the constructor.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The model, or <see langword="null"/> when the value is only known when the code runs.</returns>
    public static VisitedPropertyModel? CreateInherited(VisitedTypeModel type, IPropertySymbol property, ExpressionSyntax value, SemanticModel semantics, CancellationToken cancellationToken)
        => WriteValue(value, property.Type, semantics, cancellationToken) is { } text
            ? new VisitedPropertyModel(type, property.Name, $"{GetText(property.Type)}.WithDefault({text})", IsInherited: true)
            : null;

    /// <summary>Gets whether the class of a property gets the method because of it.</summary>
    public static bool IsShown(IPropertySymbol property)
    {
        // What is not public belongs to the inside of a control. For a public one the binding knows whether the setter is public too.
        if (property is not { IsStatic: false, DeclaredAccessibility: Accessibility.Public, GetMethod.DeclaredAccessibility: Accessibility.Public, SetMethod: not null }
            || !IsBindable(property))
        {
            return false;
        }

        // The base class shows it already.
        for (var overridden = property.OverriddenProperty; overridden is not null; overridden = overridden.OverriddenProperty)
        {
            if (IsBindable(overridden))
            {
                return false;
            }
        }

        return true;

        static bool IsBindable(IPropertySymbol property) => property.GetAttributes()
            .Any(static attribute => attribute.AttributeClass is { Name: "BindableAttribute" } type && type.ContainingNamespace.ToDisplayString() == "XenoAtom.Reactive");
    }

    /// <summary>Gets the value with which a property begins, as code that means the same in another file, or <see langword="null"/> when there is none.</summary>
    private static string? GetDefault(IPropertySymbol property, SemanticModel semantics, CancellationToken cancellationToken)
    {
        // The constructor can set it, where the declaration has no value for the compiler.
        if (property.GetAttributes().FirstOrDefault(static attribute => attribute.AttributeClass is { Name: "DefaultValueAttribute" } type && type.ContainingNamespace.ToDisplayString() == "System.ComponentModel")
            is { } attribute)
        {
            return attribute.ConstructorArguments is { Length: 1 } stated && stated[0].Kind != TypedConstantKind.Array
                ? WriteStated(stated[0].Value, stated[0].Type, property.Type, semantics.Compilation)
                : null;
        }

        if (property.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is not PropertyDeclarationSyntax syntax)
        {
            return null;
        }

        return WriteValue(syntax.Initializer?.Value, property.Type, semantics, cancellationToken);
    }

    /// <summary>Writes the first value of a property, or <see langword="null"/> when it is only known when the code runs.</summary>
    private static string? WriteValue(ExpressionSyntax? value, ITypeSymbol propertyType, SemanticModel semantics, CancellationToken cancellationToken)
    {
        while (value is PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed)
        {
            value = suppressed.Operand;
        }

        if (value is null or LiteralExpressionSyntax { RawKind: (int)SyntaxKind.DefaultLiteralExpression })
        {
            return "default";
        }

        if (semantics.GetConstantValue(value, cancellationToken) is { HasValue: true, Value: var constant })
        {
            var type = semantics.GetTypeInfo(value, cancellationToken).Type;
            var written = WriteConstant(constant, type);

            // In an object, 1L is another value than 1. And a type of the app can convert a byte in another way than an int.
            return constant is sbyte or byte or short or ushort or uint or long or ulong && type is { TypeKind: not TypeKind.Enum } && !SymbolEqualityComparer.Default.Equals(type, propertyType)
                ? $"({type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})({written})"
                : written;
        }

        if (value is DefaultExpressionSyntax { Type: var named } && semantics.GetTypeInfo(named, cancellationToken).Type is { } itself)
        {
            return $"default({itself.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})";
        }

        // Such as ThemeColor.Accent or T.MaxValue: a value that a type has of itself. Another member can have a secret of the app, or another value later. And
        // another expression can need the usings of its file, or make a new object each time.
        if (semantics.GetSymbolInfo(value, cancellationToken).Symbol is not { IsStatic: true } member
            || member is not (IFieldSymbol { IsReadOnly: true } or IPropertySymbol { SetMethod: null }))
        {
            return null;
        }

        var owner = value is MemberAccessExpressionSyntax access && semantics.GetTypeInfo(access.Expression, cancellationToken).Type is ITypeParameterSymbol parameter
            ? parameter
            : (ITypeSymbol)member.ContainingType;
        if (!SymbolEqualityComparer.Default.Equals(owner, semantics.GetTypeInfo(value, cancellationToken).Type))
        {
            return null;
        }

        return $"{owner.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}.@{member.Name}";
    }

    /// <summary>Writes the value of an attribute, for which nobody has checked that it fits the property.</summary>
    private static string? WriteStated(object? value, ITypeSymbol? type, ITypeSymbol propertyType, Compilation compilation)
    {
        if (value is null || type is null)
        {
            return propertyType.IsReferenceType || propertyType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? "null" : null;
        }

        var written = WriteConstant(value, type);
        var conversion = compilation.ClassifyCommonConversion(type, propertyType);
        return written is null || !conversion.Exists || conversion.IsUserDefined ? null
            : conversion.IsImplicit ? written
            : type.IsValueType && propertyType.IsValueType ? $"unchecked(({propertyType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})({written}))"
            : null;
    }

    private static string? WriteConstant(object? value, ITypeSymbol? type) => value switch
    {
        not null when type is { TypeKind: TypeKind.Enum } => $"({type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})({WriteConstant(value, null)})",
        null => "null",
        double number when double.IsNaN(number) => "double.NaN",
        double number when double.IsInfinity(number) => number > 0 ? "double.PositiveInfinity" : "double.NegativeInfinity",
        double number => number.ToString("R", CultureInfo.InvariantCulture) + "D",
        float number when float.IsNaN(number) => "float.NaN",
        float number when float.IsInfinity(number) => number > 0 ? "float.PositiveInfinity" : "float.NegativeInfinity",
        float number => number.ToString("R", CultureInfo.InvariantCulture) + "F",
        decimal number => number.ToString(CultureInfo.InvariantCulture) + "M",
        string text => SymbolDisplay.FormatLiteral(text, quote: true),
        char letter => SymbolDisplay.FormatLiteral(letter, quote: true),
        bool isTrue => isTrue ? "true" : "false",
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => null,
    };

    private static string GetText(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            return $"{Factory}.NullableValue({GetText(nullable.TypeArguments[0])})";
        }

        // Without nullable annotations nobody knows, so null is allowed.
        if (type is { IsReferenceType: true, NullableAnnotation: not NullableAnnotation.NotAnnotated })
        {
            return $"{Factory}.NullableReference({GetText(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated))})";
        }

        var method = type switch
        {
            { TypeKind: TypeKind.Enum } => "Enum",
            ITypeParameterSymbol { HasValueTypeConstraint: true } parameter when GetConstraints(parameter, []).Any(static constraint => constraint.SpecialType == SpecialType.System_Enum) => "Enum",
            { SpecialType: not SpecialType.System_Char } when IsOfItself(type, "INumberBase", "System.Numerics") => "Number",
            _ when IsOfItself(type, "IParsable", "System") => "Parsable",
            _ => "DisplayOnly",
        };

        // What stands for a type parameter is known when the code runs.
        var name = type is ITypeParameterSymbol ? $"typeof({type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}).Name" : $"\"{type.ToDisplayString(s_nameFormat)}\"";
        if (method is "Parsable" or "Number" && type is ITypeParameterSymbol { IsValueType: false, NullableAnnotation: NullableAnnotation.Annotated })
        {
            // It can stand for a class or for a value type.
            return $"{Factory}.Nullable{method}<{type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(FluentTypeModel.NullableFormat)}>({name})";
        }

        return $"{Factory}.{method}<{type.ToDisplayString(FluentTypeModel.NullableFormat)}>({name})";
    }

    /// <summary>Gets whether a type implements an interface such as <c>IParsable&lt;T&gt;</c> with itself as the argument.</summary>
    private static bool IsOfItself(ITypeSymbol type, string name, string containingNamespace)
    {
        var interfaces = type is ITypeParameterSymbol parameter ? GetConstraints(parameter, []).SelectMany(GetAll) : type.TypeKind == TypeKind.Interface ? [] : type.AllInterfaces;
        return interfaces.Any(candidate => candidate.Name == name
            && candidate.TypeArguments.Length == 1
            && SymbolEqualityComparer.Default.Equals(candidate.TypeArguments[0], type)
            && candidate.ContainingNamespace.ToDisplayString() == containingNamespace);

        static IEnumerable<INamedTypeSymbol> GetAll(ITypeSymbol constraint)
            => constraint is INamedTypeSymbol { TypeKind: TypeKind.Interface } self ? self.AllInterfaces.Add(self) : constraint.AllInterfaces;
    }

    private static IEnumerable<ITypeSymbol> GetConstraints(ITypeParameterSymbol parameter, HashSet<ISymbol> seen)
        => seen.Add(parameter.OriginalDefinition)
            ? parameter.ConstraintTypes.SelectMany(constraint => constraint is ITypeParameterSymbol other ? GetConstraints(other, seen) : [constraint])
            : [];
}

/// <summary>A class that gets the method <c>VisitProperties</c>.</summary>
/// <param name="Namespace">The namespace, or an empty string.</param>
/// <param name="Name">The name of the class.</param>
/// <param name="Declarations">The declarations to repeat, from the outermost type to the class.</param>
/// <param name="FileName">The name of the generated file, without its extension.</param>
/// <param name="Modifiers">The modifiers of the method.</param>
/// <param name="CallsBase">Whether the method calls the one of the base class.</param>
internal sealed record VisitedTypeModel(string Namespace, string Name, EquatableArray<string> Declarations, string FileName, string Modifiers, bool CallsBase)
{
    public const string MethodName = "VisitProperties";
    public const string VisitorName = "XenoAtom.UI.Inspection.PropertyVisitor";

    private static readonly SymbolDisplayFormat s_declarationFormat = new(
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

    /// <summary>Creates the model of a class, or <see langword="null"/> when it gets no method.</summary>
    public static VisitedTypeModel? Create(INamedTypeSymbol type, Compilation compilation, CancellationToken cancellationToken)
    {
        string? modifiers;
        if (FindMethod(type) is { } own)
        {
            // The class has written the method itself, or only declares it, as Visual does.
            if (own is not { IsPartialDefinition: true, PartialImplementationPart: null }
                || own.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is not MethodDeclarationSyntax syntax)
            {
                return null;
            }

            modifiers = string.Join(" ", syntax.Modifiers.Select(static modifier => modifier.Text));
            return Create(type, modifiers, own.IsOverride);
        }

        modifiers = GetModifiers(type.BaseType, compilation);
        return modifiers is null ? null : Create(type, modifiers, callsBase: !IsBaseAbstract(type.BaseType));
    }

    private static VisitedTypeModel Create(INamedTypeSymbol type, string modifiers, bool callsBase)
    {
        var (containingNamespace, declarations, fileName) = GetPlace(type);
        return new VisitedTypeModel(containingNamespace, type.Name, declarations, fileName, modifiers, callsBase);
    }

    /// <summary>Gets what a file has to say to add members to a class.</summary>
    /// <returns>The namespace, the declarations of the class and those around it from the outside, and a name for the file.</returns>
    public static (string Namespace, EquatableArray<string> Declarations, string FileName) GetPlace(INamedTypeSymbol type)
    {
        var declarations = new List<string>();
        var fileName = "";
        for (var current = type; current is not null; current = current.ContainingType)
        {
            declarations.Insert(0, $"partial {GetKeyword(current)} {current.ToDisplayString(s_declarationFormat)}");
            fileName = fileName.Length == 0 ? current.MetadataName : $"{current.MetadataName}.{fileName}";
        }

        var containingNamespace = type.ContainingNamespace.IsGlobalNamespace ? "" : type.ContainingNamespace.ToDisplayString();
        return (containingNamespace, new EquatableArray<string>([.. declarations]), (containingNamespace.Length == 0 ? fileName : $"{containingNamespace}.{fileName}").Replace("@", ""));
    }

    /// <summary>
    /// Gets the modifiers of an override. C# wants the accessibility of the method that it overrides, but only <c>protected</c> when it does not see
    /// the internals of that assembly.
    /// </summary>
    private static string? GetModifiers(INamedTypeSymbol? baseType, Compilation compilation)
    {
        for (var current = baseType; current is not null; current = current.BaseType)
        {
            // Classes between that get their method from this generator have the same accessibility.
            if (FindMethod(current) is { } method)
            {
                return method switch
                {
                    { IsSealed: true } => null,
                    { DeclaredAccessibility: Accessibility.ProtectedOrInternal } when SeesInternals(method.ContainingAssembly, compilation.Assembly) => "protected internal override",
                    _ => "protected override",
                };
            }
        }

        // Not a visual.
        return null;
    }

    /// <summary>Gets whether the method of the base class has no code, and no class between gets one from this generator.</summary>
    private static bool IsBaseAbstract(INamedTypeSymbol? baseType)
    {
        for (var current = baseType; current is not null; current = current.BaseType)
        {
            if (FindMethod(current) is { } method)
            {
                return method.IsAbstract;
            }

            if (current.GetMembers().OfType<IPropertySymbol>().Any(static property => VisitedPropertyModel.IsShown(property)))
            {
                return false;
            }
        }

        return false;
    }

    private static bool SeesInternals(IAssemblySymbol assembly, IAssemblySymbol from)
        => SymbolEqualityComparer.Default.Equals(assembly, from) || assembly.GivesAccessTo(from);

    private static IMethodSymbol? FindMethod(INamedTypeSymbol type) => type.GetMembers(MethodName)
        .OfType<IMethodSymbol>()
        .FirstOrDefault(static method => method is { IsStatic: false, IsGenericMethod: false, Parameters.Length: 1 } && method.Parameters[0].Type.ToDisplayString() == VisitorName);

    private static string GetKeyword(INamedTypeSymbol type) => type switch
    {
        { IsRecord: true, TypeKind: TypeKind.Struct } => "record struct",
        { IsRecord: true } => "record",
        { TypeKind: TypeKind.Struct } => "struct",
        { TypeKind: TypeKind.Interface } => "interface",
        _ => "class",
    };
}
