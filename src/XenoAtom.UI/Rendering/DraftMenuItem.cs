// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws an item of a menu as a row with square corners. The one whose menu is open has a frame.</summary>
public class DraftMenuItem : TimbreMenuItem
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftMenuItem Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(MenuItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!control.IsEffectivelyEnabled)
        {
            return;
        }

        if (control.IsFocused)
        {
            context.Fill(context.Bounds, ThemeColor.Accent);
        }
        else if (control.IsSubmenuOpen)
        {
            context.Outline(context.Bounds, 0, 1, ThemeColor.LineStrong);
        }
    }
}
