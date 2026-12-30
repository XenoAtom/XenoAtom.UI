// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a slider as a fader: a thin well, filled up to a cap with a line in the color of a value.</summary>
public class TimbreSlider : ControlRenderer<Slider>
{
    private const double Thickness = 4;

    /// <summary>Gets the renderer.</summary>
    public static TimbreSlider Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Slider control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return SliderShape.Measure(control, context);
    }

    /// <inheritdoc/>
    public override void Render(Slider control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var track = SliderShape.GetTrack(control, context.Bounds, Thickness);
        DrawFace(control, context, track);
        DrawFill(control, context, SliderShape.GetFill(control, track));
        SliderShape.DrawMarks(control, context, track, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
        DrawCap(control, context, control.Cap);
    }

    /// <summary>Draws the track.</summary>
    /// <param name="control">The slider.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the track.</param>
    protected virtual void DrawFace(Slider control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled)
        {
            context.Surface(place, Thickness / 2, ThemeColor.Well, Relief.Well);
        }
        else
        {
            context.Outline(place, Thickness / 2, 1, ThemeColor.Line);
        }
    }

    /// <summary>Draws the part of the track from the smallest value to the cap.</summary>
    /// <param name="control">The slider.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the part.</param>
    protected virtual void DrawFill(Slider control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(place, Thickness / 2, control.IsEffectivelyEnabled ? ThemeColor.Accent : ThemeColor.Line);
    }

    /// <summary>Draws the cap.</summary>
    /// <param name="control">The slider.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cap.</param>
    protected virtual void DrawCap(Slider control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.CapRadius;
        if (!control.IsEffectivelyEnabled)
        {
            context.Fill(place, radius, ThemeColor.Line);
            return;
        }

        context.Surface(place, radius, ThemeColor.Cap, Relief.Cap);
        var (center, length) = (place.Center, Math.Max(place.Width, place.Height) - 8);
        context.Fill(control.IsVertical ? RectF64.FromSize(center.X - (length / 2), center.Y - .75, length, 1.5) : RectF64.FromSize(center.X - .75, center.Y - (length / 2), 1.5, length), ThemeColor.CapValue);
    }

    /// <inheritdoc/>
    /// <remarks>The ring is around the cap.</remarks>
    protected override void DrawFocus(Slider control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.FocusRing(control.Cap, context.Theme.Sizes.CapRadius);
    }
}
