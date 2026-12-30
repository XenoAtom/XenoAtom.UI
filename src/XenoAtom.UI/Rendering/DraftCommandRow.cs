// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a command of a palette as a row with square corners.</summary>
public class DraftCommandRow : TimbreCommandRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftCommandRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(CommandRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled && (control.IsCurrent || control.IsHovered))
        {
            context.Fill(context.Bounds, control.IsCurrent ? ThemeColor.Accent : ThemeColor.Hover);
        }
    }
}
