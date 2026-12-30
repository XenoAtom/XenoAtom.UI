// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a choice in the list of a <see cref="ComboBox"/> as a row with square corners.</summary>
public class DraftComboRow : TimbreComboRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftComboRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(ComboRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsCurrent || control.IsHovered)
        {
            context.Fill(context.Bounds, control.IsCurrent ? ThemeColor.Accent : ThemeColor.Hover);
        }
    }
}
