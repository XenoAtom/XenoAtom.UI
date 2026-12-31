// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ColorFader"/>: its track has the colors to which it leads, with lines over those that the screen cannot show.</summary>
public class TimbreColorFader : ControlRenderer<ColorFader>
{
    internal const double Thickness = 12;

    /// <summary>Gets the renderer.</summary>
    public static TimbreColorFader Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ColorFader control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return SliderShape.Measure(control, context);
    }

    /// <inheritdoc/>
    public override void Render(ColorFader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawTrack(control, context, SliderShape.GetTrack(control, context.Bounds, Thickness));
        DrawCap(control, context, control.Cap);
    }

    /// <summary>Draws the track with its colors.</summary>
    /// <param name="control">The fader.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the track.</param>
    protected virtual void DrawTrack(ColorFader control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.CapRadius;
        if (control.IsEffectivelyEnabled)
        {
            ColorShape.DrawTrack(control, context, place, radius);
            context.Surface(place, radius, ColorShape.None, Relief.KeyDown);
        }
        else
        {
            context.Outline(place, radius, 1, ThemeColor.Line);
        }
    }

    /// <summary>Draws the cap.</summary>
    /// <param name="control">The fader.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cap.</param>
    /// <remarks>The line of the cap is gray. An accent beside a color would look like a part of it.</remarks>
    protected virtual void DrawCap(ColorFader control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        SliderShape.DrawCap(control, context, place, ThemeColor.CapLine);
    }

    /// <inheritdoc/>
    /// <remarks>The ring is around the cap.</remarks>
    protected override void DrawFocus(ColorFader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.FocusRing(control.Cap, context.Theme.Sizes.CapRadius);
    }
}
