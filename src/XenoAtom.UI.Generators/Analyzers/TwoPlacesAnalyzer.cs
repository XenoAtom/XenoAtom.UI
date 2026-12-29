// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace XenoAtom.UI.Generators.Analyzers;

/// <summary>XUI004: a method puts a visual into the tree twice, which throws. It follows locals through one block, where this is certain.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TwoPlacesAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The id of the diagnostic.</summary>
    public const string Id = "XUI004";

    private static readonly DiagnosticDescriptor s_rule = new(
        Id,
        "A visual is used in two places",
        "'{0}' is in another visual already. Remove it there first, or create a second one.",
        UITypes.Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/analyzers.md#xui004");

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
                context.RegisterOperationBlockAction(context =>
                {
                    foreach (var block in context.OperationBlocks)
                    {
                        Analyze(context, block, types);
                    }
                });
            }
        });
    }

    private static void Analyze(OperationBlockAnalysisContext context, IOperation block, UITypes types)
    {
        var places = block.Descendants()
            .OfType<ILocalReferenceOperation>()
            .Where(reference => types.IsVisual(reference.Type))
            .Select(reference => Place.Find(reference, types))
            .OfType<Place>()
            .GroupBy(static place => place.Local, SymbolEqualityComparer.Default);
        foreach (var local in places)
        {
            var ordered = local.OrderBy(static place => place.Reference.Syntax.SpanStart).ToList();
            if (ordered.Count < 2 || Variables.IsWritten(block, local.Key!))
            {
                continue;
            }

            for (var i = 1; i < ordered.Count; i++)
            {
                var (first, second) = (ordered[i - 1], ordered[i]);

                // The same visual again as the content of the same control changes nothing.
                var isCertain = first.IsPanel || second.IsPanel || (first.Holder is { } one && second.Holder is { } other && one != other);
                if (isCertain && !CanBeRemoved(block, first, second, types))
                {
                    context.ReportDiagnostic(Diagnostic.Create(s_rule, second.Reference.Syntax.GetLocation(), local.Key!.Name));
                }
            }
        }
    }

    /// <summary>Gets whether something between two places can take the visual out of the first one.</summary>
    private static bool CanBeRemoved(IOperation block, Place first, Place second, UITypes types)
    {
        var (start, end) = (first.Reference.Syntax.Span.End, second.Reference.Syntax.SpanStart);
        return block.Descendants().Any(operation =>
        {
            // The call that the second place belongs to starts before it, and its name tells what it does.
            var position = operation.Syntax.Span.End;
            if (position <= start || operation.Syntax.SpanStart >= end || operation == first.Operation || operation == second.Operation)
            {
                return false;
            }

            return operation switch
            {
                ISimpleAssignmentOperation { Target: IPropertyReferenceOperation target } => types.IsVisual(target.Type) && operation.Syntax.SpanStart >= start,
                IInvocationOperation call => !IsHarmless(call.TargetMethod, call.Instance, call.Arguments),
                IObjectCreationOperation { Constructor: { } constructor } creation => !IsHarmless(constructor, null, creation.Arguments),
                IDynamicInvocationOperation or IFunctionPointerInvocationOperation => true,
                _ => false,
            };
        });

        bool IsHarmless(IMethodSymbol method, IOperation? instance, ImmutableArray<IArgumentOperation> arguments)
        {
            if (types.IsFramework(method))
            {
                return !method.Name.StartsWith("Remove", StringComparison.Ordinal) && !method.Name.StartsWith("Clear", StringComparison.Ordinal);
            }

            // A method of the app can take a visual out of a panel that it knows, also when it gets none here.
            return Place.IsFluent(method)
                || ((method.MethodKind == MethodKind.Constructor || method.ContainingNamespace?.ToDisplayString().StartsWith("System", StringComparison.Ordinal) == true)
                    && !arguments.Any(argument => argument.Value.DescendantsAndSelf().Any(value => types.IsVisual(value.Type))));
        }
    }

    /// <summary>A place in the tree that a local gets, and that it gets for sure when its block runs.</summary>
    /// <param name="Reference">Where the code names the local.</param>
    /// <param name="Operation">What puts it there.</param>
    /// <param name="IsPanel">Whether it is one of many visuals there, and not the only one.</param>
    /// <param name="Holder">What creates the visual around, when this is known.</param>
    private sealed record Place(ILocalReferenceOperation Reference, IOperation Operation, bool IsPanel, IOperation? Holder)
    {
        public ILocalSymbol Local => Reference.Local;

        public static Place? Find(ILocalReferenceOperation reference, UITypes types)
        {
            // new TextBlock("a").Margin(4) is still the same visual.
            IOperation value = reference;
            while (true)
            {
                if (value.Parent is IConversionOperation { OperatorMethod: null } or IParenthesizedOperation)
                {
                    value = value.Parent;
                }
                else if (value.Parent is IInvocationOperation call && GetSelf(call) == value)
                {
                    value = call;
                }
                else if (value.Parent is IArgumentOperation { Parent: IInvocationOperation extension } && GetSelf(extension) == value)
                {
                    value = extension;
                }
                else
                {
                    break;
                }
            }

            var place = Find(reference, value, types);
            return place is not null && RunsWithTheBlockOf(reference.Local, place.Operation) ? place : null;
        }

        /// <summary>Gets whether a method is one of those that set a property and return the visual.</summary>
        public static bool IsFluent(IMethodSymbol method)
        {
            for (var type = method.ContainingType; type is not null; type = type.ContainingType)
            {
                if (type.IsStatic && type.Name.EndsWith("Fluent", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static Place? Find(ILocalReferenceOperation reference, IOperation value, UITypes types)
        {
            if (value.Parent is ISimpleAssignmentOperation { Target: IPropertyReferenceOperation { Property.Name: "Content" } target } assignment
                && assignment.Value == value
                && types.IsFramework(target.Property))
            {
                return new Place(reference, assignment, IsPanel: false, GetHolder(target.Instance));
            }

            // Several visuals are in a collection, written or not.
            var isInCollection = false;
            while (value.Parent is ICollectionExpressionOperation or IArrayInitializerOperation or IArrayCreationOperation || (isInCollection && value.Parent is IConversionOperation))
            {
                isInCollection = true;
                value = value.Parent;
            }

            return value.Parent is not IArgumentOperation { Parent: { } parent } ? null : parent switch
            {
                IObjectCreationOperation { Constructor: { } constructor } creation when types.IsFramework(constructor) && types.IsVisual(creation.Type)
                    => new Place(reference, creation, isInCollection, creation),
                IInvocationOperation { TargetMethod: { Name: "Add" or "Insert" or "AddChild" or "InsertChild" } method } call when types.IsFramework(method) && types.IsVisual(method.ContainingType)
                    => new Place(reference, call, IsPanel: true, GetHolder(call.Instance)),
                _ => null,
            };
        }

        /// <summary>Finds what has created the visual that gets another one.</summary>
        private static IOperation? GetHolder(IOperation? instance)
        {
            if (instance is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ImplicitReceiver })
            {
                for (var parent = instance.Parent; parent is not null; parent = parent.Parent)
                {
                    if (parent is IObjectCreationOperation)
                    {
                        return parent;
                    }
                }
            }

            if (instance is not ILocalReferenceOperation { Local: var local } || Variables.IsWritten(instance, local))
            {
                return null;
            }

            var root = instance;
            while (root.Parent is { } parent)
            {
                root = parent;
            }

            var value = root.Descendants()
                .OfType<IVariableDeclaratorOperation>()
                .FirstOrDefault(declarator => SymbolEqualityComparer.Default.Equals(declarator.Symbol, local))?
                .GetVariableInitializer()?.Value;
            while (value is IConversionOperation or IInvocationOperation)
            {
                value = value is IConversionOperation conversion ? conversion.Operand : GetSelf((IInvocationOperation)value);
            }

            return value as IObjectCreationOperation;
        }

        /// <summary>Gets the visual that a fluent method returns again.</summary>
        private static IOperation? GetSelf(IInvocationOperation call)
            => !IsFluent(call.TargetMethod) ? null : call.Instance ?? call.Arguments.FirstOrDefault(static argument => argument.Parameter?.Ordinal == 0)?.Value;

        /// <summary>Gets whether an operation runs once each time the block runs that declares a local: it is in no condition, loop or function.</summary>
        private static bool RunsWithTheBlockOf(ILocalSymbol local, IOperation operation)
        {
            for (var current = operation; current is not null; current = current.Parent)
            {
                switch (current)
                {
                    case IBlockOperation block:
                        return block.Locals.Contains(local, SymbolEqualityComparer.Default);
                    case IArgumentOperation or IInvocationOperation or IObjectCreationOperation or IConversionOperation or IParenthesizedOperation:
                    case ISimpleAssignmentOperation or IObjectOrCollectionInitializerOperation or IMemberInitializerOperation:
                    case ICollectionExpressionOperation or IArrayCreationOperation or IArrayInitializerOperation:
                    case IExpressionStatementOperation or IReturnOperation:
                    case IVariableInitializerOperation or IVariableDeclaratorOperation or IVariableDeclarationOperation or IVariableDeclarationGroupOperation:
                        continue;
                    default:
                        return false;
                }
            }

            return false;
        }
    }
}
