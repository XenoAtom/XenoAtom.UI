// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a line between two groups with a short mark at each end.</summary>
public class DraftRule : TimbreRule
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftRule Default { get; } = new();

    /// <inheritdoc/>
    public override void Render(Rule control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        const double Mark = 5;
        var bounds = context.Bounds;
        context.Fill(bounds, ThemeColor.Line);
        if (control.IsVertical)
        {
            context.Fill(new RectF64(0, 0, bounds.Right, Math.Min(Mark, bounds.Bottom)), ThemeColor.LineStrong);
            context.Fill(new RectF64(0, Math.Max(0, bounds.Bottom - Mark), bounds.Right, bounds.Bottom), ThemeColor.LineStrong);
        }
        else
        {
            context.Fill(new RectF64(0, 0, Math.Min(Mark, bounds.Right), bounds.Bottom), ThemeColor.LineStrong);
            context.Fill(new RectF64(Math.Max(0, bounds.Right - Mark), 0, bounds.Right, bounds.Bottom), ThemeColor.LineStrong);
        }
    }
}
