// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ColorPanel"/> flat and with corners.</summary>
public class DraftColorPanel : TimbreColorPanel
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftColorPanel Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawSwatch(ColorPanel control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        ColorShape.DrawSwatch(context, place, 0, control.Value);
        context.Outline(place, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <inheritdoc/>
    protected override void DrawWell(ColorPanel control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(new RectF64(place.Left, place.Bottom - 1, place.Right, place.Bottom), control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }
}
