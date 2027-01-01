// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace XenoAtom.UI.Helpers;

/// <summary>Clears fields of large objects, such as controls.</summary>
internal static class FieldHelper
{
    /// <summary>Sets a field to its default value, where <c>_field = null</c> or <c>_field = default</c> can damage the memory of the process.</summary>
    /// <remarks>
    /// <para>
    /// The JIT of .NET 11 for ARM64, also in NativeAOT, has a fault: https://github.com/dotnet/runtime/issues/134067. To clear a struct of 16 bytes or more that
    /// is far from the start of its object, it computes the address first, and the garbage collector does not know this address. When it moves the object just
    /// then, the zeros go to the old place, where another object can be now. Here the address is an argument, which the collector knows, and the struct begins
    /// at it. So this must stay a call.
    /// </para>
    /// <para>
    /// <c>MachineCodeTests</c> in <c>XenoAtom.UI.Docs.Tests</c> names each field that needs this. An assignment is right again when we support no runtime with
    /// the fault: .NET 12 has the repair, and https://github.com/dotnet/runtime/pull/139630 is for .NET 11.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The type of the field.</typeparam>
    /// <param name="field">The field.</param>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Clear<T>(ref T field) => field = default!;
}
