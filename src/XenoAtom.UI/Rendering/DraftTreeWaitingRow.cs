// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row of a tree without an item with square corners and a line below it.</summary>
public class DraftTreeWaitingRow : TimbreTreeWaitingRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftTreeWaitingRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(TreeWaitingRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        RowShape.DrawFlatFace(context, control);
    }

    /// <inheritdoc/>
    protected override void DrawCurrent(TreeWaitingRow control, DrawContext context) => context.Outline(context.Bounds, 0, 1, ThemeColor.Accent);

    /// <inheritdoc/>
    protected override void DrawBar(TreeWaitingRow control, DrawContext context, RectF64 bounds) => context.Outline(bounds, 0, 1, ThemeColor.LineStrong);
}
