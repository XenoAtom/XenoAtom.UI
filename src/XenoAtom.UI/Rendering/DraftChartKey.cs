// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the name of a series in a chart, with a line below it while the pointer is over it.</summary>
public class DraftChartKey : TimbreChartKey
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftChartKey Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(ChartKey control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled && (control.IsHovered || control.IsPressed))
        {
            context.Fill(new RectF64(0, context.Bounds.Bottom - 1, context.Bounds.Right, context.Bounds.Bottom), control.IsPressed ? ThemeColor.Accent : ThemeColor.LineStrong);
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(ChartKey control, DrawContext context) => context.Outline(context.Bounds, 0, 1, ThemeColor.Accent);
}
