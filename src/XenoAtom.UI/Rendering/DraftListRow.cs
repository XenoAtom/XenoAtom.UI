// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row of a list with square corners and a line below it. A selected one has a bar at the side where the text begins.</summary>
public class DraftListRow : TimbreListRow
{
    private const double Bar = 3;

    /// <summary>Gets the renderer.</summary>
    public static new DraftListRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(ListRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        if (control.IsSelected)
        {
            context.Fill(bounds, ThemeColor.Choice);
            var left = control.IsRightToLeft ? bounds.Right - Bar : 0;
            context.Fill(RectF64.FromSize(left, 0, Bar, bounds.Height), control.IsListFocused ? ThemeColor.Accent : ThemeColor.LineStrong);
        }
        else if (control.IsHovered)
        {
            context.Fill(bounds, ThemeColor.Hover);
        }

        context.Fill(new RectF64(0, bounds.Height - 1, bounds.Width, bounds.Height), ThemeColor.Line);
    }

    /// <inheritdoc/>
    protected override void DrawCurrent(ListRow control, DrawContext context)
    {
        context.Outline(context.Bounds, 0, 1, ThemeColor.Accent);
    }
}
