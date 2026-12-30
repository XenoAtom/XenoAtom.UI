// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row of a list with square corners and a line below it. A selected one has a bar at the side where the text begins.</summary>
public class DraftListRow : TimbreListRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftListRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(ListRow control, DrawContext context) => RowShape.DrawFlatFace(context, control);

    /// <inheritdoc/>
    protected override void DrawCurrent(ListRow control, DrawContext context)
    {
        context.Outline(context.Bounds, 0, 1, ThemeColor.Accent);
    }
}
