// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace XenoAtom.UI.Generators.Analyzers;

/// <summary>XUI005: a renderer keeps a control in a field, but one instance of it serves all controls.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RendererStateAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The id of the diagnostic.</summary>
    public const string Id = "XUI005";

    private static readonly DiagnosticDescriptor s_rule = new(
        Id,
        "A renderer keeps a control",
        "The renderer '{0}' keeps a control in '{1}', but one renderer serves all controls. Use the control that each method gets.",
        UITypes.Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/analyzers.md#xui005");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [s_rule];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static context =>
        {
            if (UITypes.Find(context.Compilation) is { } types)
            {
                context.RegisterSymbolAction(context => Analyze(context, types), SymbolKind.NamedType);
            }
        });
    }

    private static void Analyze(SymbolAnalysisContext context, UITypes types)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (!types.IsRenderer(type))
        {
            return;
        }

        foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
        {
            // The field of an automatic property has no name in the source.
            var member = field.AssociatedSymbol ?? field;
            if (Keeps(field.Type, types) && member.Locations.FirstOrDefault(static location => location.IsInSource) is { } location)
            {
                context.ReportDiagnostic(Diagnostic.Create(s_rule, location, type.Name, member.Name));
            }
        }
    }

    /// <summary>Gets whether a type is a visual, or a collection with visuals. A weak reference or a table with weak keys keeps nothing.</summary>
    private static bool Keeps(ITypeSymbol type, UITypes types) => type switch
    {
        IArrayTypeSymbol array => Keeps(array.ElementType, types),
        INamedTypeSymbol { IsGenericType: true } collection when IsCollection(collection) => collection.TypeArguments.Any(argument => Keeps(argument, types)),
        _ => types.IsVisual(type),
    };

    private static bool IsCollection(INamedTypeSymbol type)
        => type.ContainingNamespace is { Name: "Generic" or "Concurrent" or "Immutable" or "Frozen", ContainingNamespace: { Name: "Collections", ContainingNamespace.Name: "System" } };
}
