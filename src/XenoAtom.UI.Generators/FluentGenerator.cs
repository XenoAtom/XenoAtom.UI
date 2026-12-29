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
/// Writes methods that set the properties with <c>[Bindable]</c> of a visual and return the visual. The generator of XenoAtom.Reactive writes the
/// properties themselves.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class FluentGenerator : IIncrementalGenerator
{
    /// <summary>The steps that the tests look at.</summary>
    internal const string PropertiesStep = "Properties";
    internal const string TypesStep = "Types";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // One file for each class: a change writes the file of its class again, and no other one.
        var types = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "XenoAtom.Reactive.BindableAttribute",
                static (node, _) => node is PropertyDeclarationSyntax property && property.Modifiers.Any(SyntaxKind.PartialKeyword),
                static (context, _) => FluentMethodModel.Create((IPropertySymbol)context.TargetSymbol))
            .Where(static method => method is not null)
            .Select(static (method, _) => method!)
            .WithTrackingName(PropertiesStep)
            .Collect()
            .SelectMany(static (methods, _) => GroupByType(methods))
            .WithTrackingName(TypesStep);

        context.RegisterSourceOutput(types, static (context, type) => context.AddSource(
            $"{type.FileName}.Fluent.g.cs",
            SourceText.From(FluentWriter.Write(type.Methods), Encoding.UTF8)));
    }

    private static IEnumerable<(string FileName, EquatableArray<FluentMethodModel> Methods)> GroupByType(ImmutableArray<FluentMethodModel> methods)
    {
        // For the compiler two files are the same when their names differ only in the case, and it would refuse all of them.
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var type in methods.GroupBy(static method => method.Type))
        {
            var fileName = type.Key.FileName;
            counts.TryGetValue(fileName, out var count);
            counts[fileName] = ++count;
            yield return (count == 1 ? fileName : $"{fileName}.{count}", new EquatableArray<FluentMethodModel>([.. type]));
        }
    }
}
