// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ColorPanel"/>: the color of now and the contrasts. What is in it draws itself.</summary>
public class TimbreColorPanel : ControlRenderer<ColorPanel>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreColorPanel Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ColorPanel control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return ColorPanelShape.Measure(control, context);
    }

    /// <inheritdoc/>
    public override void Arrange(ColorPanel control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        ColorPanelShape.Arrange(control, context);
    }

    /// <inheritdoc/>
    public override void Render(ColorPanel control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawSwatch(control, context, ColorPanelShape.GetSwatch(control));
        var (black, white) = (control.BlackTextContrast, control.WhiteTextContrast);
        context.Draw(control.BlackText, ColorPanelShape.GetInk(control, black));
        if (!control.IsTranslucent)
        {
            ColorPanelShape.DrawSign(control, context, control.BlackText, black);
            ColorPanelShape.DrawSign(control, context, control.WhiteText, white);
            context.Draw(control.WhiteText, ColorPanelShape.GetInk(control, white));
        }

        foreach (var child in control.Children)
        {
            if (!ReferenceEquals(child, control.BlackText) && !ReferenceEquals(child, control.WhiteText))
            {
                context.Draw(child);
            }
        }
    }

    /// <summary>Draws the color of now.</summary>
    /// <param name="control">The panel.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place.</param>
    protected virtual void DrawSwatch(ColorPanel control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.ControlRadius;
        ColorShape.DrawSwatch(context, place, radius, control.Value);
        context.Surface(place, radius, ColorShape.None, Relief.KeyDown);
    }
}
