// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row of a tree with square corners and a line below it. A selected one has a bar at its start.</summary>
public class DraftTreeRow : TimbreTreeRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftTreeRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(TreeRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        RowShape.DrawFlatFace(context, control);
    }

    /// <inheritdoc/>
    protected override void DrawCurrent(TreeRow control, DrawContext context) => context.Outline(context.Bounds, 0, 1, ThemeColor.Accent);
}
