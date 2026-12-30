// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace XenoAtom.UI.Generators.Analyzers;

/// <summary>XUI006: an event has <c>[RoutedEvent]</c>, but the generator writes nothing for it.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RoutedEventAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The id of the diagnostic.</summary>
    public const string Id = "XUI006";

    private static readonly DiagnosticDescriptor s_rule = new(
        Id,
        "An event does not go through the tree",
        "The event '{0}' does not go through the tree: {1}",
        UITypes.Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/analyzers.md#xui006");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [s_rule];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static context =>
        {
            if (context.Compilation.GetTypeByMetadataName(RoutedEventModel.AttributeName) is { } attribute)
            {
                context.RegisterSymbolAction(context => Analyze(context, attribute), SymbolKind.Event);
            }
        });
    }

    private static void Analyze(SymbolAnalysisContext context, INamedTypeSymbol attribute)
    {
        var routed = (IEventSymbol)context.Symbol;
        if (routed.GetAttributes().Any(data => SymbolEqualityComparer.Default.Equals(data.AttributeClass, attribute)) && GetProblem(routed, context.CancellationToken) is { } problem)
        {
            context.ReportDiagnostic(Diagnostic.Create(s_rule, routed.Locations[0], routed.Name, problem));
        }
    }

    private static string? GetProblem(IEventSymbol routed, CancellationToken cancellationToken)
    {
        if (!FluentMethodModel.IsVisual(routed.ContainingType))
        {
            return "only a visual is in the tree.";
        }

        if (routed.IsStatic)
        {
            return "it is static.";
        }

        if (RoutedEventModel.GetArgumentType(routed) is null && !RoutedEventModel.IsOfFramework(routed.Type))
        {
            return "its type has to be EventHandler<T>, where T is a RoutedEventArgs.";
        }

        return routed.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax(cancellationToken).FirstAncestorOrSelf<EventFieldDeclarationSyntax>() is { } syntax && !syntax.Modifiers.Any(SyntaxKind.PartialKeyword))
            ? "it has to be partial."
            : null;
    }
}
