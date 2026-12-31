// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace XenoAtom.UI.Generators;

/// <summary>
/// Writes <c>VisitProperties</c> for each visual that has properties with <c>[Bindable]</c>, so that tools find them by name without reflection. It also tells which
/// properties of a base class begin with another value, because the constructor sets them.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class VisitPropertiesGenerator : IIncrementalGenerator
{
    /// <summary>The step that the tests look at.</summary>
    internal const string TypesStep = "VisitedTypes";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var defaults = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => InheritedDefaults.CanHave(node), static (context, cancellationToken) => InheritedDefaults.Find(context, cancellationToken))
            .SelectMany(static (properties, _) => properties)
            .Collect();

        // One file for each class: a change writes the file of its class again, and no other one.
        var types = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "XenoAtom.Reactive.BindableAttribute",
                static (node, _) => node is PropertyDeclarationSyntax property && property.Modifiers.Any(SyntaxKind.PartialKeyword),
                static (context, cancellationToken) => VisitedPropertyModel.Create((IPropertySymbol)context.TargetSymbol, context.SemanticModel, cancellationToken))
            .Where(static property => property is not null)
            .Select(static (property, _) => property!)
            .Collect()
            .Combine(defaults)
            .SelectMany(static (properties, _) => GroupByType(properties.Left.AddRange(properties.Right.Distinct())))
            .WithTrackingName(TypesStep);

        context.RegisterSourceOutput(types, static (context, type) => context.AddSource(
            $"{type.FileName}.Visit.g.cs",
            SourceText.From(VisitPropertiesWriter.Write(type.Properties), Encoding.UTF8)));
    }

    private static IEnumerable<(string FileName, EquatableArray<VisitedPropertyModel> Properties)> GroupByType(ImmutableArray<VisitedPropertyModel> properties)
    {
        // For the compiler two files are the same when their names differ only in the case, and it would refuse all of them.
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var type in properties.GroupBy(static property => property.Type))
        {
            var fileName = type.Key.FileName;
            counts.TryGetValue(fileName, out var count);
            counts[fileName] = ++count;
            yield return (count == 1 ? fileName : $"{fileName}.{count}", new EquatableArray<VisitedPropertyModel>([.. type]));
        }
    }
}
