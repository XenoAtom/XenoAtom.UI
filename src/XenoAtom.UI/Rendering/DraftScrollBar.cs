// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the thumb of a scroll bar as a frame, which is full below the pointer.</summary>
public class DraftScrollBar : TimbreScrollBar
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftScrollBar Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawCap(ScrollBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        const double Size = 8;
        var thumb = control.Thumb;
        var place = control.IsVertical
            ? RectF64.FromSize(thumb.Center.X - (Size / 2), thumb.Top, Size, thumb.Height)
            : RectF64.FromSize(thumb.Left, thumb.Center.Y - (Size / 2), thumb.Width, Size);
        if (control.IsHovered || control.IsPressed)
        {
            context.Fill(place, control.IsPressed ? ThemeColor.InkSoft : ThemeColor.InkFaint);
        }
        else
        {
            context.Outline(place, 0, 1, ThemeColor.InkFaint);
        }
    }
}
