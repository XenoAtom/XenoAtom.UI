// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a closed <see cref="ColorPicker"/> as a frame of one line.</summary>
public class DraftColorPicker : TimbreColorPicker
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftColorPicker Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(ColorPicker control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (isEnabled, isDown) = (control.IsEffectivelyEnabled, control.IsPressed || control.IsOpen);
        if (isEnabled && (isDown || control.IsHovered))
        {
            context.Fill(context.Bounds, isDown ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        context.Outline(context.Bounds, 0, 1, isEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <inheritdoc/>
    protected override void DrawSwatch(ColorPicker control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        ColorShape.DrawSwatch(context, place, 0, control.Value);
        context.Outline(place, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(ColorPicker control, DrawContext context) => context.Outline(context.Bounds.Inflate(3), 0, 1, ThemeColor.Accent);
}
