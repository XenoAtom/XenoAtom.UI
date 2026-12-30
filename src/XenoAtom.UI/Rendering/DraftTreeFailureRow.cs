// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the row with the reason of a failure with square corners and a line below it.</summary>
public class DraftTreeFailureRow : TimbreTreeFailureRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftTreeFailureRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(TreeFailureRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        RowShape.DrawFlatFace(context, control);
    }

    /// <inheritdoc/>
    protected override void DrawCurrent(TreeFailureRow control, DrawContext context) => context.Outline(context.Bounds, 0, 1, ThemeColor.Accent);
}
