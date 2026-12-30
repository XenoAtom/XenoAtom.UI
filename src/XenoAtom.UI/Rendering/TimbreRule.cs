// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a line between two groups.</summary>
public class TimbreRule : ControlRenderer<Rule>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreRule Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Rule control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);

        // At least one pixel, also where a unit has less than one.
        var width = context.RoundUp(new SizeF64(1, 1)).Width;
        return new SizeHints(control.IsVertical ? new SizeF64(width, 0) : new SizeF64(0, width));
    }

    /// <inheritdoc/>
    public override void Render(Rule control, DrawContext context) => context.Fill(context.Bounds, ThemeColor.Line);
}
