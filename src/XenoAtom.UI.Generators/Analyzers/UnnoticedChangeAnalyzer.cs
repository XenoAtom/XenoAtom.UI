// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace XenoAtom.UI.Generators.Analyzers;

/// <summary>XUI001: a phase reads a field or a property that does not tell about its changes, so the window would show an old value.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnnoticedChangeAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The id of the diagnostic.</summary>
    public const string Id = "XUI001";

    private static readonly DiagnosticDescriptor s_rule = new(
        Id,
        "A phase reads a value that is not bindable",
        "'{0}' reads '{1}', and does not run again when it changes. Make it a property with [Bindable], or one that cannot change.",
        UITypes.Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/analyzers.md#xui001");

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
                context.RegisterOperationBlockAction(context => Analyze(context, types));
            }
        });
    }

    private static void Analyze(OperationBlockAnalysisContext context, UITypes types)
    {
        if (!types.IsPhase(context.OwningSymbol))
        {
            return;
        }

        var phase = (IMethodSymbol)context.OwningSymbol;
        var finder = new ChangeFinder(types);
        var done = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var read in context.OperationBlocks.SelectMany(static block => block.Descendants()).OfType<IMemberReferenceOperation>())
        {
            var member = read.Member.OriginalDefinition;
            if (read.Instance is null
                || !(types.IsVisual(member.ContainingType) || types.IsRenderer(member.ContainingType))
                || types.IsCore(member.ContainingType)
                || IsWrittenOnly(read)
                || IsNotPartOfTheRun(read)
                || GetStorage(member, context.CancellationToken) is not { } storage
                || !done.Add(member)
                || !finder.CanChangeUnnoticed(storage, phase, context.CancellationToken))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(s_rule, read.Syntax.GetLocation(), phase.Name, member.Name));
        }

        ISymbol? GetStorage(ISymbol member, CancellationToken cancellationToken) => member switch
        {
            { DeclaringSyntaxReferences.Length: 0 } => null,
            IFieldSymbol { IsReadOnly: false, IsConst: false } field when !types.IsReactive(field.Type) => field,
            IPropertySymbol { IsIndexer: false, IsAbstract: false } property when !types.IsBindable(property) => GetStorageOfProperty(property, cancellationToken),
            _ => null,
        };

        ISymbol? GetStorageOfProperty(IPropertySymbol property, CancellationToken cancellationToken)
        {
            if (property.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken) is not PropertyDeclarationSyntax syntax)
            {
                return null;
            }

            var getter = syntax.AccessorList?.Accessors.FirstOrDefault(static accessor => accessor.Keyword.ValueText == "get");
            if (getter is { Body: null, ExpressionBody: null })
            {
                // An automatic property. With code in its setter, it is not known what the setter tells.
                return property.SetMethod is { IsInitOnly: false }
                    && !types.IsReactive(property.Type)
                    && syntax.AccessorList!.Accessors.All(static accessor => accessor is { Body: null, ExpressionBody: null })
                    ? property
                    : null;
            }

            // A property that only gives back a field is read as the field.
            var value = (syntax.ExpressionBody ?? getter?.ExpressionBody)?.Expression
                ?? (getter?.Body?.Statements is { Count: 1 } statements ? (statements[0] as ReturnStatementSyntax)?.Expression : null);
            return value is IdentifierNameSyntax name && property.ContainingType.GetMembers(name.Identifier.ValueText).FirstOrDefault() is IFieldSymbol { IsStatic: false } field
                ? GetStorage(field, cancellationToken)
                : null;
        }
    }

    private static bool IsWrittenOnly(IOperation operation)
    {
        while (operation.Parent is ITupleOperation tuple)
        {
            operation = tuple;
        }

        return operation.Parent switch
        {
            ISimpleAssignmentOperation assignment => assignment.Target == operation,
            IDeconstructionAssignmentOperation assignment => assignment.Target == operation,
            IArgumentOperation argument => argument.Parameter?.RefKind == RefKind.Out,
            _ => false,
        };
    }

    /// <summary>Gets whether the run does not depend on what an operation reads: a name, a failure, or a function that something else may call later.</summary>
    private static bool IsNotPartOfTheRun(IOperation operation)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is INameOfOperation or IThrowOperation or IAnonymousFunctionOperation)
            {
                return true;
            }
        }

        return false;
    }
}
