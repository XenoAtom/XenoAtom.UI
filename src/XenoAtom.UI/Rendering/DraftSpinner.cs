// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the marks of a spinner as squares.</summary>
public class DraftSpinner : TimbreSpinner
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftSpinner Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawMark(Spinner control, DrawContext context, int mark, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        var side = Math.Round(4 * GetScale(context.Theme.Sizes));
        var bounds = context.Bounds;

        // Three squares and two halves are four of them.
        var left = mark * Math.Max(0, Math.Min(side * 1.5, (bounds.Width - side) / 2));
        context.Fill(RectF64.FromSize(control.IsRightToLeft ? bounds.Right - left - side : left, (bounds.Height - side) / 2, side, side), color);
    }
}
