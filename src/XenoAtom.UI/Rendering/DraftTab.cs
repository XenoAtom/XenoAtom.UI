// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a tab with square corners. The open one has a frame without a lower edge.</summary>
public class DraftTab : TimbreTab
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftTab Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(Tab control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        if (control.IsSelected)
        {
            context.Fill(bounds, control.Tint is null ? ThemeColor.Chassis : GetGround(control, context));
            using (context.Clipping(bounds))
            {
                context.Outline(new RectF64(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom + 2), 0, 1, ThemeColor.Line);
            }
        }
        else if (control is { IsHovered: true, IsEffectivelyEnabled: true })
        {
            context.Outline(new RectF64(bounds.Left, bounds.Top + 2, bounds.Right, bounds.Bottom - 3), 0, 1, ThemeColor.Line);
        }
    }

    /// <inheritdoc/>
    protected override void DrawDot(Tab control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(place, control.IsEffectivelyEnabled ? ThemeColor.Accent : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(Tab control, DrawContext context) => context.Outline(context.Bounds.Deflate(3), 0, 2, ThemeColor.Accent);
}
