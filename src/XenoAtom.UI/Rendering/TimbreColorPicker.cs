// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a closed <see cref="ColorPicker"/>: a key with the color and its text. While its panel is open, the key is down.</summary>
public class TimbreColorPicker : ControlRenderer<ColorPicker>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreColorPicker Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ColorPicker control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return ColorPickerShape.Measure(control, context);
    }

    /// <inheritdoc/>
    public override void Arrange(ColorPicker control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        ColorPickerShape.Arrange(control, context);
    }

    /// <inheritdoc/>
    public override void Render(ColorPicker control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        DrawSwatch(control, context, ColorPickerShape.GetSwatch(control, context));
        ColorPickerShape.DrawContent(control, context);
    }

    /// <summary>Draws the body of the key, without what is on it.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(ColorPicker control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, radius) = (context.Bounds, KeyShape.GetRadius(context));
        if (!control.IsEffectivelyEnabled)
        {
            context.Outline(bounds, radius, 1, ThemeColor.Line);
        }
        else if (control.IsPressed || control.IsOpen)
        {
            context.Surface(bounds, radius, ThemeColor.KeyDown, Relief.KeyDown);
        }
        else
        {
            var face = control.IsHovered ? ThemeColor.KeyHover : context.Style(static (ButtonStyle style) => style.Face) ?? ThemeColor.Key;
            context.Surface(bounds, radius, face, Relief.Key);
        }
    }

    /// <summary>Draws the color.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place.</param>
    protected virtual void DrawSwatch(ColorPicker control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.CapRadius;
        ColorShape.DrawSwatch(context, place, radius, control.Value);
        context.Outline(place, radius, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(ColorPicker control, DrawContext context) => context.FocusRing(context.Bounds, KeyShape.GetRadius(context));
}
