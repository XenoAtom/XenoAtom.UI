// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row of a <see cref="PropertyGrid"/> with its name in the color of a text.</summary>
public class DraftPropertyRow : TimbrePropertyRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftPropertyRow Default { get; } = new();

    /// <inheritdoc/>
    protected override ThemeColor GetInk(PropertyRow control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff;
    }
}
