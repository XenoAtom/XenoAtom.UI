// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace XenoAtom.UI.Generators.Analyzers;

/// <summary>XUI003: a phase creates a function with a capture, a sequence of LINQ or a string each time it runs.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PhaseAllocationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The id of the diagnostic.</summary>
    public const string Id = "XUI003";

    private static readonly DiagnosticDescriptor s_rule = new(
        Id,
        "A phase allocates",
        "'{0}' creates {1} each time it runs. Create it where the value changes, and keep it.",
        UITypes.Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/analyzers.md#xui003");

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
                    if (types.IsPhase(context.OwningSymbol))
                    {
                        foreach (var block in context.OperationBlocks)
                        {
                            // Behind the test of a cache it is not known how often the code runs.
                            Visit(context, block, FindCacheTest(block));
                        }
                    }
                });
            }
        });
    }

    private static void Visit(OperationBlockAnalysisContext context, IOperation operation, int end)
    {
        if (operation.Syntax.SpanStart >= end || operation.ConstantValue.HasValue || IsRare(operation))
        {
            return;
        }

        if (GetAllocation(operation) is { } allocation)
        {
            // One warning is enough for what is in it too.
            var syntax = operation.Parent is ITranslatedQueryOperation query ? query.Syntax : operation.Syntax;
            context.ReportDiagnostic(Diagnostic.Create(s_rule, syntax.GetLocation(), context.OwningSymbol.Name, allocation));
            return;
        }

        if (operation is not IAnonymousFunctionOperation)
        {
            foreach (var child in operation.ChildOperations)
            {
                Visit(context, child, end);
            }
        }
    }

    private static string? GetAllocation(IOperation operation) => operation switch
    {
        IAnonymousFunctionOperation function when HasCapture(function) => "a function that captures values",
        IInvocationOperation { TargetMethod: var method } when IsSequence(method) => "a sequence of LINQ",
        IInvocationOperation { TargetMethod: var method } when IsNewString(method) => "a string",
        IInterpolatedStringOperation => "a string",
        IBinaryOperation { OperatorKind: BinaryOperatorKind.Add, Type.SpecialType: SpecialType.System_String } => "a string",
        ICompoundAssignmentOperation { OperatorKind: BinaryOperatorKind.Add, Type.SpecialType: SpecialType.System_String } => "a string",
        _ => null,
    };

    /// <summary>Gets whether an operation runs only sometimes, or is no code of the method: a failure, a cache, a name, the handler of a string.</summary>
    private static bool IsRare(IOperation operation) => operation switch
    {
        IThrowOperation or ICatchClauseOperation or INameOfOperation or ICoalesceAssignmentOperation or IInterpolatedStringHandlerCreationOperation => true,
        IConditionalOperation or ICoalesceOperation or ISwitchOperation or ISwitchExpressionOperation => operation.Descendants().Any(IsStore),
        IInvocationOperation call => call.TargetMethod.GetAttributes().Any(static attribute => attribute.AttributeClass is { Name: "ConditionalAttribute", ContainingNamespace.Name: "Diagnostics" }),
        _ => false,
    };

    /// <summary>Finds the first test of a member that the method also writes, as in <c>if (width == _width) return _hints;</c>.</summary>
    private static int FindCacheTest(IOperation block)
    {
        var written = new HashSet<ISymbol>(
            block.Descendants().OfType<IAssignmentOperation>().SelectMany(static assignment => GetMembers(assignment.Target)),
            SymbolEqualityComparer.Default);
        return block.Descendants()
            .OfType<IConditionalOperation>()
            .Where(conditional => GetMembers(conditional.Condition).Any(written.Contains))
            .Select(static conditional => conditional.Syntax.SpanStart)
            .DefaultIfEmpty(int.MaxValue)
            .Min();
    }

    private static IEnumerable<ISymbol> GetMembers(IOperation operation)
        => operation.DescendantsAndSelf().OfType<IMemberReferenceOperation>().Select(static reference => reference.Member);

    /// <summary>Gets whether an operation keeps a value for a later run.</summary>
    private static bool IsStore(IOperation operation) => operation switch
    {
        IAssignmentOperation assignment => GetMembers(assignment.Target).Any(),
        IInvocationOperation call => call.TargetMethod.Name is "Add" or "TryAdd" or "AddOrUpdate" or "GetOrAdd" or "Set",
        _ => false,
    };

    private static bool HasCapture(IAnonymousFunctionOperation function)
    {
        return !function.Symbol.IsStatic && function.Body.Descendants().Any(operation => operation switch
        {
            IInstanceReferenceOperation instance => instance.ReferenceKind == InstanceReferenceKind.ContainingTypeInstance,
            ILocalReferenceOperation { Local.IsConst: false } reference => IsOutside(reference.Local),
            IParameterReferenceOperation reference => IsOutside(reference.Parameter),
            _ => false,
        });

        bool IsOutside(ISymbol symbol) => symbol.DeclaringSyntaxReferences.All(reference
            => reference.SyntaxTree != function.Syntax.SyntaxTree || !function.Syntax.Span.Contains(reference.Span));
    }

    /// <summary>Gets whether a method of LINQ returns a new object. Others, such as <c>Any</c>, can do without one.</summary>
    private static bool IsSequence(IMethodSymbol method)
        => method.ContainingType is { Name: "Enumerable", ContainingNamespace: { Name: "Linq", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } }
            && method.Name is not ("Empty" or "AsEnumerable" or "Cast")
            && method.OriginalDefinition.ReturnType is INamedTypeSymbol { IsReferenceType: true } or IArrayTypeSymbol;

    private static bool IsNewString(IMethodSymbol method)
    {
        if (method.ReturnType.SpecialType != SpecialType.System_String)
        {
            return false;
        }

        if (method.ContainingType.SpecialType == SpecialType.System_String)
        {
            return method is { IsStatic: true, Name: "Format" or "Concat" or "Join" or "Create" };
        }

        return method.Name == "ToString" && method.ContainingType.SpecialType switch
        {
            SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal or SpecialType.System_DateTime => true,

            // The runtime keeps the strings of small numbers.
            >= SpecialType.System_SByte and <= SpecialType.System_UInt64 => method.Parameters.Any(static parameter => parameter.Type.SpecialType == SpecialType.System_String),
            _ => false,
        };
    }
}
