// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ColorArea"/> flat and with corners.</summary>
public class DraftColorArea : TimbreColorArea
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftColorArea Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(ColorArea control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled)
        {
            ColorShape.DrawArea(control, context, 0);
        }

        context.Outline(context.Bounds, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <inheritdoc/>
    protected override void DrawHandle(ColorArea control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        ColorShape.DrawHandle(context, place, 0, control.Color);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(ColorArea control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(control.Handle.Inflate(3), 0, 1, ThemeColor.Accent);
    }
}
