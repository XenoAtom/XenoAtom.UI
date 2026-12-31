// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the item that somebody looks at in a <see cref="BarChart"/> with a frame around it and around its values.</summary>
public class DraftBarCursor : TimbreBarCursor
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftBarCursor Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawVeil(BarCursor control, DrawContext context, RectF64 place) => context.Outline(place, 0, 1, ThemeColor.LineStrong);

    /// <inheritdoc/>
    protected override void DrawFace(BarCursor control, DrawContext context, RectF64 place)
    {
        context.Fill(place, ThemeColor.Plate);
        context.Outline(place, 0, 1, ThemeColor.LineStrong);
    }
}
