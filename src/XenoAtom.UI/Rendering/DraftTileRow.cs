// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>A tile of a list as a line around its content.</summary>
public class DraftTileRow : TimbreTileRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftTileRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(TileRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsSelected || control.IsHovered || control.IsMenuOpen)
        {
            context.Fill(context.Bounds, control.IsSelected ? ThemeColor.Choice : ThemeColor.Hover);
        }

        context.Outline(context.Bounds, 0, 1, ThemeColor.Line);
    }

    /// <inheritdoc/>
    protected override void DrawMark(TileRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(context.Bounds, 0, control.Padding == default ? 4 : 2, control.IsListFocused ? ThemeColor.Accent : ThemeColor.LineStrong);
    }

    /// <inheritdoc/>
    protected override void DrawCurrent(TileRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(control.IsSelected ? context.Bounds.Deflate(new InsetsF64(control.Padding == default ? 5 : 3)) : context.Bounds, 0, 1, control.IsSelected ? ThemeColor.Ink : ThemeColor.Accent);
    }
}
