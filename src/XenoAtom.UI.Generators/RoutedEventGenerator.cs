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

/// <summary>Writes the events with <c>[RoutedEvent]</c>, which take their handlers from the tree, and the methods such as <c>slider.OnValueChanged(...)</c>.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class RoutedEventGenerator : IIncrementalGenerator
{
    /// <summary>The step that the tests look at.</summary>
    internal const string TypesStep = "RoutedTypes";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // One file for each class: a change writes the file of its class again, and no other one.
        var types = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                RoutedEventModel.AttributeName,
                static (node, _) => node is VariableDeclaratorSyntax { Parent.Parent: EventFieldDeclarationSyntax routed } && routed.Modifiers.Any(SyntaxKind.PartialKeyword),
                static (context, cancellationToken) => RoutedEventModel.Create((IEventSymbol)context.TargetSymbol, context.Attributes[0], cancellationToken))
            .Where(static routed => routed is not null)
            .Select(static (routed, _) => routed!)
            .Collect()
            .SelectMany(static (events, _) => GroupByType(events))
            .WithTrackingName(TypesStep);

        context.RegisterSourceOutput(types, static (context, type) =>
        {
            context.AddSource($"{type.FileName}.Events.g.cs", SourceText.From(RoutedEventWriter.WriteEvents(type.Events), Encoding.UTF8));
            if (RoutedEventWriter.WriteMethods(type.Events) is { } methods)
            {
                context.AddSource($"{type.FileName}.FluentEvents.g.cs", SourceText.From(methods, Encoding.UTF8));
            }
        });
    }

    private static IEnumerable<(string FileName, EquatableArray<RoutedEventModel> Events)> GroupByType(ImmutableArray<RoutedEventModel> events)
    {
        // For the compiler two files are the same when their names differ only in the case, and it would refuse all of them.
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var type in events.GroupBy(static routed => routed.Type))
        {
            var fileName = type.Key.FileName;
            counts.TryGetValue(fileName, out var count);
            counts[fileName] = ++count;
            yield return (count == 1 ? fileName : $"{fileName}.{count}", new EquatableArray<RoutedEventModel>([.. type]));
        }
    }
}
