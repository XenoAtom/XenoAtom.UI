// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row of a <see cref="SelectionList{T, TKey}"/> with a square of lines, and a cross while the item is checked.</summary>
public class DraftCheckRow : TimbreCheckRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftCheckRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(CheckRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        RowShape.DrawFlatFace(context, control);
    }

    /// <inheritdoc/>
    protected override void DrawBox(CheckRow control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(place, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <inheritdoc/>
    protected override void DrawMark(CheckRow control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(Icons.Close, place, control.IsEffectivelyEnabled ? ThemeColor.AccentInk : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    protected override void DrawCurrent(CheckRow control, DrawContext context)
    {
        context.Outline(context.Bounds, 0, 1, ThemeColor.Accent);
    }
}
