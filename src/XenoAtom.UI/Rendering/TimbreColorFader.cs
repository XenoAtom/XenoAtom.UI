// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ColorFader"/>: its track has the colors to which it leads, with lines over those that the screen cannot show.</summary>
public class TimbreColorFader : TimbreSlider
{
    internal const double Thickness = 12;

    /// <summary>Gets the renderer.</summary>
    public static new TimbreColorFader Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(Slider control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (track, radius) = (SliderShape.GetTrack(control, context.Bounds, Thickness), context.Theme.Sizes.CapRadius);
        if (control is ColorFader fader && control.IsEffectivelyEnabled)
        {
            ColorShape.DrawTrack(fader, context, track, radius);
            context.Surface(track, radius, ColorShape.None, Relief.KeyDown);
        }
        else
        {
            context.Outline(track, radius, 1, ThemeColor.Line);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The colors are what counts.</remarks>
    protected override void DrawFill(Slider control, DrawContext context, RectF64 place)
    {
    }

    /// <inheritdoc/>
    /// <remarks>The line of the cap is gray. An accent beside a color would look like a part of it.</remarks>
    protected override void DrawCap(Slider control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!control.IsEffectivelyEnabled)
        {
            base.DrawCap(control, context, place);
            return;
        }

        context.Surface(place, context.Theme.Sizes.CapRadius, ThemeColor.Cap, Relief.Cap);
        var (center, length) = (place.Center, Math.Max(place.Width, place.Height) - 8);
        context.Fill(control.IsVertical ? RectF64.FromSize(center.X - (length / 2), center.Y - .75, length, 1.5) : RectF64.FromSize(center.X - .75, center.Y - (length / 2), 1.5, length), ThemeColor.CapLine);
    }
}
