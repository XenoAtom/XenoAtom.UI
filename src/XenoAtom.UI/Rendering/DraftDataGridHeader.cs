// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The header of a grid in the look <see cref="DraftSkin"/>: a flat surface between two lines.</summary>
public class DraftDataGridHeader : TimbreDataGridHeader
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftDataGridHeader Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(DataGridHeader control, DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, ThemeColor.PlateLow);
        context.Fill(new RectF64(0, 0, bounds.Width, 1), ThemeColor.LineStrong);
        context.Fill(new RectF64(0, bounds.Height - 1, bounds.Width, bounds.Height), ThemeColor.LineStrong);
    }
}
