// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace XenoAtom.UI.Generators.Analyzers;

/// <summary>XUI002: a property follows a function in which nothing can change, where the value is enough.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FixedFunctionAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The id of the diagnostic.</summary>
    public const string Id = "XUI002";

    private static readonly DiagnosticDescriptor s_rule = new(
        Id,
        "A function where a value is enough",
        "Nothing in this function can change. Give '{0}' the value, without '() =>'.",
        UITypes.Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/analyzers.md#xui002");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [s_rule];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static context =>
        {
            var source = context.Compilation.GetTypeByMetadataName("XenoAtom.Reactive.Source`1");
            var textSource = context.Compilation.GetTypeByMetadataName("XenoAtom.UI.TextSource");
            var themeColor = context.Compilation.GetTypeByMetadataName("XenoAtom.UI.ThemeColor");
            if (source is null || textSource is null)
            {
                return;
            }

            context.RegisterOperationAction(
                context =>
                {
                    var (method, arguments) = context.Operation switch
                    {
                        IInvocationOperation call => (call.TargetMethod, call.Arguments),
                        IObjectCreationOperation { Constructor: { } constructor } creation => (constructor, creation.Arguments),
                        _ => default,
                    };
                    if (method is null)
                    {
                        return;
                    }

                    foreach (var argument in arguments)
                    {
                        if (argument is { Parameter: { } parameter, Value: IDelegateCreationOperation { Target: IAnonymousFunctionOperation function } }
                            && function.Body.Operations is { Length: 1 } operations
                            && operations[0] is IReturnOperation { ReturnedValue: { } value }
                            && TakesValueToo(method, parameter)
                            && new Values(function, themeColor).IsFixed(value))
                        {
                            var name = method.MethodKind == MethodKind.Constructor ? method.ContainingType.Name : method.Name;
                            context.ReportDiagnostic(Diagnostic.Create(s_rule, function.Syntax.GetLocation(), name));
                        }
                    }
                },
                OperationKind.Invocation,
                OperationKind.ObjectCreation);

            // The generated methods have an overload with Source<T>, and a text has one with a string.
            bool TakesValueToo(IMethodSymbol method, IParameterSymbol parameter)
            {
                var isText = Same(parameter.Type, textSource);
                if (!isText && parameter.Type is not INamedTypeSymbol { Name: "Func", TypeArguments: { Length: 1 } results })
                {
                    return false;
                }

                // There is no conversion from an interface to Source<T>.
                if (!isText && ((INamedTypeSymbol)parameter.Type).TypeArguments[0].TypeKind == TypeKind.Interface)
                {
                    return false;
                }

                return method.ContainingType.GetMembers(method.Name).OfType<IMethodSymbol>().Any(other
                    => other.Parameters.Length == method.Parameters.Length
                    && other.DeclaredAccessibility == method.DeclaredAccessibility
                    && other.Parameters[parameter.Ordinal].Type is var type
                    && (isText ? type.SpecialType == SpecialType.System_String : Same(type, source)));
            }
        });
    }

    private static bool Same(ITypeSymbol? type, INamedTypeSymbol? other) => type is not null && SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, other);

    /// <summary>Says which values are the same each time a function runs. What it does not know can change.</summary>
    private readonly struct Values(IAnonymousFunctionOperation function, INamedTypeSymbol? themeColor)
    {
        // With null and default, the call without the function would mean a function that is null.
        public bool IsFixed(IOperation value)
            => !value.Syntax.IsKind(SyntaxKind.DefaultLiteralExpression) && (value.ConstantValue.HasValue ? value.ConstantValue.Value is not null : IsFixedPart(value));

        private bool IsFixedPart(IOperation value) => value switch
        {
            { ConstantValue.HasValue: true } => true,
            IParenthesizedOperation parenthesized => IsFixed(parenthesized.Operand),
            IConversionOperation conversion => (conversion.OperatorMethod is null || conversion.Type is { IsValueType: true }) && IsFixed(conversion.Operand),
            ILocalReferenceOperation { Local.RefKind: RefKind.None } reference => !IsWritten(reference.Local),
            IParameterReferenceOperation { Parameter: { RefKind: RefKind.None, ContainingSymbol: IMethodSymbol method } parameter } => !IsOfClass(method) && !IsWritten(parameter),
            IFieldReferenceOperation { Field: { IsReadOnly: true } field } reference
                => (reference.Instance is null or IInstanceReferenceOperation || IsFixed(reference.Instance)) && !IsInConstructor(field.ContainingType),
            IPropertyReferenceOperation { Instance: null } reference => Same(reference.Property.ContainingType, themeColor) && Same(reference.Type, themeColor),
            IUnaryOperation { OperatorMethod: null } unary => IsFixed(unary.Operand),
            IBinaryOperation { OperatorMethod: null } binary => IsFixedPart(binary.LeftOperand) && IsFixedPart(binary.RightOperand),
            IConditionalOperation { WhenFalse: { } whenFalse } conditional => IsFixed(conditional.Condition) && IsFixed(conditional.WhenTrue) && IsFixed(whenFalse),
            IObjectCreationOperation { Type.IsValueType: true, Initializer: null, Arguments: { Length: > 0 } arguments } => AreFixed(arguments),
            IInterpolatedStringHandlerCreationOperation { Content: IInterpolatedStringOperation text } => IsFixedPart(text),
            IInterpolatedStringOperation text => text.Parts.All(IsFixedText),
            _ => false,
        };

        private bool AreFixed(ImmutableArray<IArgumentOperation> arguments)
        {
            foreach (var argument in arguments)
            {
                if (!IsFixedPart(argument.Value))
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsFixedText(IInterpolatedStringContentOperation part) => part switch
        {
            IInterpolatedStringTextOperation => true,
            IInterpolationOperation hole => IsFixedInText(hole.Expression),
            IInterpolatedStringAppendOperation { AppendCall: IInvocationOperation call } => call.Arguments.All(IsFixedArgument),
            _ => false,
        };

        private bool IsFixedArgument(IArgumentOperation argument) => IsFixedInText(argument.Value);

        /// <summary>The same object can have another text later, but a number or a string cannot.</summary>
        private bool IsFixedInText(IOperation value)
            => value.ConstantValue.HasValue
            || (IsFixedPart(value) && (value is IConversionOperation conversion ? conversion.Operand : value).Type is { } type && (type.SpecialType is >= SpecialType.System_Boolean and <= SpecialType.System_String || type.TypeKind == TypeKind.Enum));

        /// <summary>Gets whether a parameter belongs to a class. All its methods can write it.</summary>
        private static bool IsOfClass(IMethodSymbol method)
            => method.MethodKind == MethodKind.Constructor && method.DeclaringSyntaxReferences.Any(static reference => reference.GetSyntax() is TypeDeclarationSyntax);

        /// <summary>Gets whether a constructor can still write a readonly field after it has made the function.</summary>
        private bool IsInConstructor(INamedTypeSymbol type)
        {
            for (ISymbol? symbol = function.Symbol; symbol is not null; symbol = symbol.ContainingSymbol)
            {
                if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor })
                {
                    return SymbolEqualityComparer.Default.Equals(symbol.ContainingType.OriginalDefinition, type.OriginalDefinition);
                }
            }

            return false;
        }

        /// <summary>Gets whether something other than its declaration writes a local or a parameter.</summary>
        private bool IsWritten(ISymbol variable)
        {
            IOperation root = function;
            while (root.Parent is { } parent)
            {
                root = parent;
            }

            return root.Descendants().Any(operation => operation switch
            {
                IAssignmentOperation assignment => Contains(assignment.Target),
                IIncrementOrDecrementOperation change => Contains(change.Target),
                IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } argument => Contains(argument.Value),
                IVariableDeclaratorOperation { Symbol.RefKind: not RefKind.None } alias => alias.GetVariableInitializer() is { } initializer && Contains(initializer),
                IAddressOfOperation => true,
                _ => false,
            });

            bool Contains(IOperation target) => target.DescendantsAndSelf().Any(operation => operation switch
            {
                ILocalReferenceOperation reference => SymbolEqualityComparer.Default.Equals(reference.Local, variable),
                IParameterReferenceOperation reference => SymbolEqualityComparer.Default.Equals(reference.Parameter, variable),
                _ => false,
            });
        }
    }
}
