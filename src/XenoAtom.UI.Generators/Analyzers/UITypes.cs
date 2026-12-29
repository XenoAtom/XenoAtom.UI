// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace XenoAtom.UI.Generators.Analyzers;

/// <summary>The types of the framework that the analyzers look for in a compilation.</summary>
internal sealed class UITypes
{
    /// <summary>The category of all analyzers.</summary>
    public const string Category = "XenoAtom.UI";

    private readonly INamedTypeSymbol _visual;
    private readonly INamedTypeSymbol _renderer;
    private readonly INamedTypeSymbol _rendererOfControl;
    private readonly INamedTypeSymbol _bindable;
    private readonly INamedTypeSymbol _reactiveValue;
    private readonly INamedTypeSymbol? _control;
    private readonly INamedTypeSymbol? _window;

    private UITypes(INamedTypeSymbol visual, INamedTypeSymbol renderer, INamedTypeSymbol rendererOfControl, INamedTypeSymbol bindable, INamedTypeSymbol reactiveValue, Compilation compilation)
    {
        _visual = visual;
        _renderer = renderer;
        _rendererOfControl = rendererOfControl;
        _bindable = bindable;
        _reactiveValue = reactiveValue;
        _control = compilation.GetTypeByMetadataName("XenoAtom.UI.Controls.Control");
        _window = compilation.GetTypeByMetadataName("XenoAtom.UI.Window");
    }

    /// <summary>Finds the types, or returns <see langword="null"/> when the compilation does not use the framework.</summary>
    public static UITypes? Find(Compilation compilation)
        => compilation.GetTypeByMetadataName("XenoAtom.UI.Visual") is { } visual
            && compilation.GetTypeByMetadataName("XenoAtom.UI.Rendering.ControlRenderer") is { } renderer
            && compilation.GetTypeByMetadataName("XenoAtom.UI.Rendering.ControlRenderer`1") is { } rendererOfControl
            && compilation.GetTypeByMetadataName("XenoAtom.Reactive.BindableAttribute") is { } bindable
            && compilation.GetTypeByMetadataName("XenoAtom.Reactive.ReactiveValue") is { } reactiveValue
            ? new UITypes(visual, renderer, rendererOfControl, bindable, reactiveValue, compilation)
            : null;

    public bool IsVisual(ITypeSymbol? type) => IsOrDerivesFrom(type, _visual);

    public bool IsRenderer(ITypeSymbol? type) => IsOrDerivesFrom(type, _renderer);

    /// <summary>Gets whether a type belongs to the core, which tells its runs itself about a change.</summary>
    public bool IsCore(ITypeSymbol type) => Same(type, _visual) || Same(type, _control) || Same(type, _window) || Same(type, _renderer) || Same(type, _rendererOfControl);

    /// <summary>Gets whether a member comes from the framework itself, so that it is known what it does.</summary>
    public bool IsFramework(ISymbol member) => SymbolEqualityComparer.Default.Equals(member.ContainingAssembly, _visual.ContainingAssembly);

    public bool IsBindable(ISymbol symbol) => symbol.GetAttributes().Any(attribute => Same(attribute.AttributeClass, _bindable));

    /// <summary>Gets whether a value tells a run about its changes itself, such as <c>State&lt;T&gt;</c>.</summary>
    public bool IsReactive(ITypeSymbol? type) => IsOrDerivesFrom(type, _reactiveValue) || Same(type?.ContainingNamespace, _reactiveValue.ContainingNamespace);

    /// <summary>Gets whether a method measures, arranges or draws: an override of one of the methods of a visual or of a renderer.</summary>
    public bool IsPhase(ISymbol symbol)
    {
        if (symbol is not IMethodSymbol { IsOverride: true } method)
        {
            return false;
        }

        while (method.OverriddenMethod is { } overridden)
        {
            method = overridden;
        }

        return method.Name switch
        {
            "OnMeasure" or "OnArrange" or "OnRender" => Same(method.ContainingType, _visual),
            "Measure" or "Arrange" or "Render" or "RenderFocus" => Same(method.ContainingType, _rendererOfControl),
            _ => false,
        };
    }

    private static bool IsOrDerivesFrom(ITypeSymbol? type, INamedTypeSymbol baseType)
    {
        if (type is ITypeParameterSymbol parameter)
        {
            return parameter.ConstraintTypes.Any(constraint => IsOrDerivesFrom(constraint, baseType));
        }

        for (; type is not null; type = type.BaseType)
        {
            if (Same(type, baseType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Same(ISymbol? left, ISymbol? right) => left is not null && SymbolEqualityComparer.Default.Equals(left.OriginalDefinition, right);
}
