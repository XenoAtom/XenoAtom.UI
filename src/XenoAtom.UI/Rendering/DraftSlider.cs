// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a slider as a line, which is thick up to the cap. The cap is a frame.</summary>
public class DraftSlider : ControlRenderer<Slider>
{
    private const double Thickness = 1;

    /// <summary>Gets the renderer.</summary>
    public static DraftSlider Default { get; } = new();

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
        context.Fill(place, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <summary>Draws the part of the track from the smallest value to the cap.</summary>
    /// <param name="control">The slider.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the part.</param>
    protected virtual void DrawFill(Slider control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(control.IsVertical ? new RectF64(place.Left - 1, place.Top, place.Right + 1, place.Bottom) : new RectF64(place.Left, place.Top - 1, place.Right, place.Bottom + 1), control.IsEffectivelyEnabled ? ThemeColor.Accent : ThemeColor.Line);
    }

    /// <summary>Draws the cap.</summary>
    /// <param name="control">The slider.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cap.</param>
    protected virtual void DrawCap(Slider control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(place, ThemeColor.Plate);
        if (control.IsEffectivelyEnabled && (control.IsHovered || control.IsPressed))
        {
            context.Fill(place, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        context.Outline(place, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(Slider control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(control.Cap.Inflate(3), 0, 1, ThemeColor.Accent);
    }
}
