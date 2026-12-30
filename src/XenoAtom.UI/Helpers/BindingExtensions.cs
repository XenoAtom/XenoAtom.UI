// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive.Inspection;

namespace XenoAtom.UI;

/// <summary>What a control asks about its properties.</summary>
internal static class BindingExtensions
{
    /// <summary>Gets whether a person can change a property. They cannot while it follows a function or another value that can only be read, and a write would throw.</summary>
    /// <param name="property">The property.</param>
    public static bool CanBeWritten(this Binding property)
    {
        using var untracked = Run.Untracked();
        return ReactiveInspector.GetOrigin(property).Kind is ValueOriginKind.Own or ValueOriginKind.Writable or ValueOriginKind.Override;
    }
}
