// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the moment that somebody looks at in a <see cref="LineChart"/> with a frame around the values.</summary>
public class DraftLineCursor : TimbreLineCursor
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftLineCursor Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(LineCursor control, DrawContext context, RectF64 place)
    {
        context.Fill(place, ThemeColor.Plate);
        context.Outline(place, 0, 1, ThemeColor.LineStrong);
    }
}
