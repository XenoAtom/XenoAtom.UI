// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a meter as a row of marks, as on a mixing desk. The light ends exactly at the value, also within a mark. A thin line stays at the highest value.</summary>
public class TimbreMeter : ControlRenderer<Meter>
{
    private const double Mark = 4;
    private const double Pitch = 6;
    private const double Line = 2;

    /// <summary>Gets the renderer.</summary>
    public static TimbreMeter Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Meter control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return MeterShape.Measure(control, context);
    }

    /// <inheritdoc/>
    public override void Render(Meter control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var track = MeterShape.GetTrack(control, context);
        if (!(MeterShape.GetLength(control, track) > Mark))
        {
            return;
        }

        DrawMarks(control, context, track, isLit: false);
        using (MeterShape.Light(control, context, track))
        {
            DrawMarks(control, context, track, isLit: true);
        }

        if (double.IsFinite(control.ShownValue) && LevelShape.TryGetStart(control, out _))
        {
            using (MeterShape.Light(control, context, track, isLow: true))
            {
                DrawMarks(control, context, track, isLit: true);
            }
        }

        if (LevelShape.TryGetTarget(control, out var target))
        {
            var place = target * (MeterShape.GetLength(control, track) - Line);
            DrawTarget(control, context, MeterShape.GetPart(control, track, place, place + Line, over: 1));
        }

        if (MeterShape.TryHoldPeak(control, context, track, Line, out var scope))
        {
            using (scope)
            {
                DrawPeak(control, context, MeterShape.GetPeak(control, track, Line, over: 1));
            }
        }
    }

    /// <summary>Draws the marks of the whole bar. They fill it from end to end.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place of the bar.</param>
    /// <param name="isLit">Whether they are lit. Only those up to the value are seen of these.</param>
    protected virtual void DrawMarks(Meter control, DrawContext context, RectF64 track, bool isLit)
    {
        ArgumentNullException.ThrowIfNull(control);
        var length = MeterShape.GetLength(control, track);
        var gaps = Math.Max(1, Math.Round((length - Mark) / Pitch));
        var pitch = (length - Mark) / gaps;
        for (var i = 0; i <= gaps; i++)
        {
            // A mark has one color, the one of its middle.
            var start = i * pitch;
            var color = isLit ? LevelShape.GetColor(control, context.Theme, (start + (Mark / 2)) / length) : ThemeColor.Rest;
            context.Fill(MeterShape.GetPart(control, track, start, start + Mark), color);
        }
    }

    /// <summary>Draws the mark of the value to reach, with a space around it.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the mark.</param>
    protected virtual void DrawTarget(Meter control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(control.IsVertical ? new RectF64(place.Left, place.Top - 2, place.Right, place.Bottom + 2) : new RectF64(place.Left - 2, place.Top, place.Right + 2, place.Bottom), ThemeColor.Plate);
        context.Fill(place, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }

    /// <summary>Draws the line of the highest value.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the line at the left or at the upper end of the bar. It is moved to the value.</param>
    protected virtual void DrawPeak(Meter control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(place, control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
    }
}
