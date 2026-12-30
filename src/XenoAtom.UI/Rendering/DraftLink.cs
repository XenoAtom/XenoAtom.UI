// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a link with a dotted line below, which is whole under the pointer.</summary>
public class DraftLink : TimbreLink
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftLink Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawMark(Link control, DrawContext context, RectF64 line)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!control.IsEffectivelyEnabled || control.IsHovered)
        {
            base.DrawMark(control, context, new RectF64(line.Left, line.Top, line.Right, line.Bottom));
            return;
        }

        DrawDots(context, line, GetInk(control));
    }

    /// <summary>Draws a line of dots.</summary>
    internal static void DrawDots(DrawContext context, RectF64 line, ThemeColor ink)
    {
        const double Dot = 2;
        for (var left = line.Left; left < line.Right; left += 2 * Dot)
        {
            context.Fill(new RectF64(left, line.Top, Math.Min(left + Dot, line.Right), line.Bottom), ink);
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(Link control, DrawContext context) => context.Outline(context.Bounds.Inflate(3), 0, 2, ThemeColor.Accent);
}
