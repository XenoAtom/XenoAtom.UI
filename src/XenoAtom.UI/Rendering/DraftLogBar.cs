// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the bar of a log with square corners, and the key as a frame.</summary>
public class DraftLogBar : TimbreLogBar
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftLogBar Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawLight(LogBar control, DrawContext context, RectF64 place)
    {
        context.Outline(place, 0, 1, ThemeColor.Signal);
        context.Fill(place.Deflate(2), ThemeColor.Signal);
    }

    /// <inheritdoc/>
    protected override void DrawKey(LogBar control, DrawContext context, RectF64 place) => context.Outline(place, 0, 1, ThemeColor.LineStrong);
}
