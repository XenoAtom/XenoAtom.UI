// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ColorSwatch"/> flat and with corners.</summary>
public class DraftColorSwatch : TimbreColorSwatch
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftColorSwatch Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(ColorSwatch control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        ColorShape.DrawSwatch(context, context.Bounds, 0, control.Color);
        var isChosen = control.IsChosen && !control.IsBefore;
        context.Outline(context.Bounds, 0, isChosen ? 2 : 1, isChosen || control.IsHovered ? ThemeColor.Ink : ThemeColor.LineStrong);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(ColorSwatch control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(context.Bounds.Inflate(3), 0, 1, ThemeColor.Accent);
    }
}
