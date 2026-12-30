// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the lowest line of a window with a line above it.</summary>
public class DraftStatusBar : TimbreStatusBar
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftStatusBar Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(StatusBar control, DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, ThemeColor.PlateLow);
        context.Fill(new RectF64(bounds.Left, bounds.Top, bounds.Right, bounds.Top + 1), ThemeColor.Line);
    }
}
