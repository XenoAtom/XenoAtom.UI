// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the values of a <see cref="Chart"/> as rows with thin lines, and a bar at the start of the current one.</summary>
public class DraftChartTable : TimbreChartTable
{
    private const double Mark = 3;

    /// <summary>Gets the renderer.</summary>
    public static new DraftChartTable Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawRow(ChartTable control, DrawContext context, RectF64 place, bool isCurrent)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (isCurrent)
        {
            context.Fill(place, ThemeColor.Choice);
            context.Fill(RectF64.FromSize(control.IsRightToLeft ? place.Right - Mark : 0, place.Top, Mark, place.Height), control.Chart.IsFocused ? ThemeColor.Accent : ThemeColor.LineStrong);
        }

        context.Fill(new RectF64(place.Left, place.Bottom - 1, place.Right, place.Bottom), ThemeColor.Line);
    }
}
