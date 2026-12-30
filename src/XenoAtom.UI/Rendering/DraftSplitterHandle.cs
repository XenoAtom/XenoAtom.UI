// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the seam of a <see cref="Splitter"/> with three dashes, and as a line below the pointer.</summary>
public class DraftSplitterHandle : TimbreSplitterHandle
{
    private const double Dash = 4;

    /// <summary>Gets the renderer.</summary>
    public static new DraftSplitterHandle Default { get; } = new();

    /// <inheritdoc/>
    public override void Render(SplitterHandle control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsHovered || control.IsPressed)
        {
            DrawMark(control, context);
            return;
        }

        // Three dashes in the middle say that it can be taken.
        var center = control.Seam.Center;
        for (var i = -1; i <= 1; i++)
        {
            var place = i * 2 * Dash;
            context.Fill(
                control.IsVertical ? RectF64.FromSize(center.X + place - (Dash / 2), center.Y - .5, Dash, 1) : RectF64.FromSize(center.X - .5, center.Y + place - (Dash / 2), 1, Dash),
                control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        }
    }
}
