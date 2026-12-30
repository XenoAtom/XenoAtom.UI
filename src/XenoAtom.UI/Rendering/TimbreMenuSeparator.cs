// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the line between two groups of a menu.</summary>
public class TimbreMenuSeparator : ControlRenderer<MenuSeparator>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreMenuSeparator Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(MenuSeparator control, MeasureContext context)
        => new(new SizeF64(0, context.Round(1) + (2 * context.Round(4))));

    /// <inheritdoc/>
    public override void Render(MenuSeparator control, DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds.Deflate(new InsetsF64(8, (bounds.Height - 1) / 2)), ThemeColor.Line);
    }
}
