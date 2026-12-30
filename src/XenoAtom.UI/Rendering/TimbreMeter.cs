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
    public override SizeHints Measure(Meter control, MeasureContext context) => MeterShape.Measure(context);

    /// <inheritdoc/>
    public override void Render(Meter control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var track = MeterShape.GetTrack(control, context);
        if (!(track.Width > Mark))
        {
            return;
        }

        DrawMarks(control, context, track, isLit: false);
        using (MeterShape.Light(control, context, track))
        {
            DrawMarks(control, context, track, isLit: true);
        }

        if (MeterShape.TryHoldPeak(control, context, track, Line, out var scope))
        {
            using (scope)
            {
                DrawPeak(control, context, RectF64.FromSize(0, track.Top - 1, Line, track.Height + 2));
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
        var gaps = Math.Max(1, Math.Round((track.Width - Mark) / Pitch));
        var pitch = (track.Width - Mark) / gaps;
        for (var i = 0; i <= gaps; i++)
        {
            // A mark has one color, the one of its middle.
            var place = RectF64.FromSize(i * pitch, track.Top, Mark, track.Height);
            var color = isLit ? MeterShape.GetColor(control, (place.Left + (Mark / 2)) / track.Width) : ThemeColor.Rest;
            context.Fill(MeterShape.Mirror(control, context, place), color);
        }
    }

    /// <summary>Draws the line of the highest value.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the line at the left end of the bar. It is moved to the value.</param>
    protected virtual void DrawPeak(Meter control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(place, control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
    }
}
