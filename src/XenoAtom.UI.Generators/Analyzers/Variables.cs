// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace XenoAtom.UI.Generators.Analyzers;

/// <summary>What the analyzers ask about local variables and parameters.</summary>
internal static class Variables
{
    /// <summary>Gets whether something other than its declaration writes a local or a parameter.</summary>
    /// <param name="operation">An operation of the member that has the variable.</param>
    /// <param name="variable">The local or the parameter.</param>
    public static bool IsWritten(IOperation operation, ISymbol variable)
    {
        while (operation.Parent is { } parent)
        {
            operation = parent;
        }

        return operation.Descendants().Any(operation => operation switch
        {
            IAssignmentOperation assignment => Contains(assignment.Target),
            IIncrementOrDecrementOperation change => Contains(change.Target),
            IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } argument => Contains(argument.Value),
            IVariableDeclaratorOperation { Symbol.RefKind: not RefKind.None } alias => alias.GetVariableInitializer() is { } initializer && Contains(initializer),
            IInvocationOperation { Instance: { Type: { IsValueType: true, IsReadOnly: false } } instance, TargetMethod.IsReadOnly: false } => Contains(instance),
            IAddressOfOperation => true,
            _ => false,
        });

        // A write to a member changes the variable only when the variable is a structure.
        bool Contains(IOperation target) => target switch
        {
            ILocalReferenceOperation reference => SymbolEqualityComparer.Default.Equals(reference.Local, variable),
            IParameterReferenceOperation reference => SymbolEqualityComparer.Default.Equals(reference.Parameter, variable),
            IMemberReferenceOperation { Instance: { } instance } => instance.Type is { IsValueType: true } && Contains(instance),
            IMemberReferenceOperation or IArrayElementReferenceOperation => false,
            _ => target.ChildOperations.Any(Contains),
        };
    }
}
