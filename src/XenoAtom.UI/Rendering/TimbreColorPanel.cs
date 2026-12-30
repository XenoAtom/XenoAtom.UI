// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ColorPanel"/>: a swatch, and a well for the number of each fader.</summary>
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
        DrawSwatch(control, context, ColorPanelShape.GetSwatch(control, context));
        for (var i = 0; i < control.Faders.Length; i++)
        {
            DrawWell(control, context, ColorPanelShape.GetWell(control, context, i));
            context.Draw(control.Labels[i]);
            context.Draw(control.Values[i], control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        }

        var (black, white) = (control.BlackTextContrast, control.WhiteTextContrast);
        context.Draw(control.BlackText, ColorPanelShape.GetInk(control, black));
        if (!control.IsTranslucent)
        {
            ColorPanelShape.DrawSign(control, context, control.BlackText, black);
            ColorPanelShape.DrawSign(control, context, control.WhiteText, white);
            context.Draw(control.WhiteText, ColorPanelShape.GetInk(control, white));
        }

        context.Draw(control.Field);
        foreach (var fader in control.Faders)
        {
            context.Draw(fader);
        }
    }

    /// <summary>Draws the color.</summary>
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

    /// <summary>Draws what is behind the number of a fader.</summary>
    /// <param name="control">The panel.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place.</param>
    protected virtual void DrawWell(ColorPanel control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled)
        {
            context.Surface(place, context.Theme.Sizes.ControlRadius, ThemeColor.Well, Relief.Well);
        }
        else
        {
            context.Outline(place, context.Theme.Sizes.ControlRadius, 1, ThemeColor.Line);
        }
    }
}
