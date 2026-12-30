// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>A <see cref="ScrollBar"/> in the design system Timbre: a thin thumb without a track, which becomes thicker below the pointer.</summary>
public class TimbreScrollBar : ControlRenderer<ScrollBar>
{
    /// <summary>Gets the renderer that all scroll bars share.</summary>
    public static TimbreScrollBar Default { get; } = new();

    /// <inheritdoc/>
    /// <remarks>The scroll viewer gives a bar its size.</remarks>
    public override SizeHints Measure(ScrollBar control, MeasureContext context) => default;

    /// <inheritdoc/>
    public override void Render(ScrollBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Thumb is { Width: > 0, Height: > 0 })
        {
            using (context.Scrolling(control))
            {
                DrawCap(control, context);
            }
        }
    }

    /// <summary>Draws the thumb, which moves while the content scrolls.</summary>
    /// <param name="control">The scroll bar.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCap(ScrollBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var thumb = control.Thumb;
        var isUsed = control.IsHovered || control.IsPressed;
        var size = isUsed ? 8 : 4;
        var center = thumb.Center;
        var place = control.IsVertical
            ? RectF64.FromSize(center.X - (size / 2), thumb.Top, size, thumb.Height)
            : RectF64.FromSize(thumb.Left, center.Y - (size / 2), thumb.Width, size);
        context.Fill(place, size / 2, control.IsPressed ? ThemeColor.InkSoft : isUsed ? ThemeColor.InkFaint : ThemeColor.InkOff);
    }
}
