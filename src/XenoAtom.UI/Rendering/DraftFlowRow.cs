// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a part of a page with thin lines: code has a frame and no ground.</summary>
public class DraftFlowRow : TimbreFlowRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftFlowRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawCode(FlowRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(control.Ground, 0, 1, ThemeColor.LineStrong);
    }

    /// <inheritdoc/>
    protected override void DrawQuote(FlowRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = control.Ground;
        context.Fill(RectF64.FromSize(control.IsRightToLeft ? place.Right - 1 : place.Left, place.Top, 1, place.Height), ThemeColor.LineStrong);
    }
}
