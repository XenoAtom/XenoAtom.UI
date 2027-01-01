// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The cells of a grid in the look <see cref="DraftSkin"/>: flat, with straight corners.</summary>
public class DraftCells : TimbreCells
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftCells Default { get; } = new();

    /// <inheritdoc/>
    protected internal override void DrawFill(CellStrip control, DrawContext context, RectF64 place, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFill(context, place, color, control.IsSelected ? ThemeColor.Choice : control.IsPointed ? ThemeColor.Hover : null);
    }

    /// <inheritdoc/>
    protected internal override void DrawCheck(CellStrip control, DrawContext context, RectF64 place, bool isOn, bool canChange)
    {
        ArgumentNullException.ThrowIfNull(control);
        var color = !control.IsEffectivelyEnabled ? ThemeColor.InkOff : canChange ? ThemeColor.Ink : ThemeColor.InkFaint;
        context.Outline(place, 0, 1, color);
        if (isOn)
        {
            context.Fill(place.Deflate(4), color);
        }
    }

    /// <inheritdoc/>
    protected internal override void DrawCurrent(CellStrip control, DrawContext context, RectF64 place) => context.Outline(place, 0, 2, ThemeColor.Accent);
}
