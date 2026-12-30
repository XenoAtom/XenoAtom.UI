// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>A row of a grid in the look <see cref="DraftSkin"/>: a line below it, and a bar at the start of a selected one.</summary>
public class DraftDataGridRow : TimbreDataGridRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftDataGridRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(DataGridRow control, DrawContext context) => RowShape.DrawFlatFace(context, control);

    /// <inheritdoc/>
    protected override void DrawCurrent(DataGridRow control, DrawContext context) => context.Outline(context.Bounds, 0, 1, ThemeColor.Accent);
}
