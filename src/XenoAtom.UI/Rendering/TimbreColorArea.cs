// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ColorArea"/>: its colors, with lines over those that the screen cannot show, and a ring with the color of now.</summary>
public class TimbreColorArea : ControlRenderer<ColorArea>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreColorArea Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ColorArea control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return new SizeHints { Natural = new SizeF64(200, 136), Min = new SizeF64(60, 60), GrowX = 1, GrowY = 1, ShrinkX = 1, ShrinkY = 1 };
    }

    /// <inheritdoc/>
    public override void Render(ColorArea control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        if (control.IsEffectivelyEnabled)
        {
            DrawHandle(control, context, control.Handle);
        }
    }

    /// <summary>Draws the colors.</summary>
    /// <param name="control">The area.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(ColorArea control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.ControlRadius;
        if (control.IsEffectivelyEnabled)
        {
            ColorShape.DrawArea(control, context, radius);
            context.Surface(context.Bounds, radius, ColorShape.None, Relief.KeyDown);
        }
        else
        {
            context.Outline(context.Bounds, radius, 1, ThemeColor.Line);
        }
    }

    /// <summary>Draws the handle.</summary>
    /// <param name="control">The area.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the handle.</param>
    protected virtual void DrawHandle(ColorArea control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        ColorShape.DrawHandle(context, place, place.Width / 2, control.Color);
    }

    /// <inheritdoc/>
    /// <remarks>The ring is around the handle.</remarks>
    protected override void DrawFocus(ColorArea control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.FocusRing(control.Handle, control.Handle.Width / 2);
    }
}
