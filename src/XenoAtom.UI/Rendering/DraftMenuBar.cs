// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a bar with menus with a line below it.</summary>
public class DraftMenuBar : TimbreMenuBar
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftMenuBar Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(MenuBar control, DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, ThemeColor.PlateLow);
        context.Fill(new RectF64(bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom), ThemeColor.Line);
    }
}
