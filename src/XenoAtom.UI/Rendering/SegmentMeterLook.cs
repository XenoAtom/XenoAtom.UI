// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a meter as a row of segments, such as blocks, dots or leaning marks. Only whole ones are lit, so the light goes in steps.</summary>
public class SegmentMeterLook : MeterLook
{
    /// <summary>Initializes a new instance of the <see cref="SegmentMeterLook"/> class.</summary>
    public SegmentMeterLook() => (Breadth, Radius) = (12, 3);

    /// <summary>Gets how long a segment is. By default 12. The space between them changes a little, so that they fill the bar from end to end.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1, or not finite.</exception>
    public double Length
    {
        get;
        init => field = value >= 1 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A segment is at least 1 long.");
    } = 12;

    /// <summary>Gets the space between two segments. By default 3.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1, or not finite.</exception>
    public double Space
    {
        get;
        init => field = value >= 1 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The space is at least 1.");
    } = 3;

    /// <summary>Gets whether the segments lean, as the logo of Timbre does. A vertical meter has straight ones.</summary>
    public bool Leans { get; init; }

    // The segments have the round corners, and nothing is cut.
    private protected override double GetWindowRadius(RectF64 track) => 0;

    /// <inheritdoc/>
    protected override RectF64 GetTrack(Meter control, RectF64 bounds)
    {
        ArgumentNullException.ThrowIfNull(control);
        var track = base.GetTrack(control, bounds);
        if (!Leans || control.IsVertical)
        {
            return track;
        }

        // The upper end of the last one is further than its lower end.
        var width = Math.Max(0, track.Width - LeaningMarks.GetLean(track.Height));
        return RectF64.FromSize(control.IsRightToLeft ? track.Right - width : track.Left, track.Top, width, track.Height);
    }

    /// <inheritdoc/>
    protected override void DrawRest(Meter control, DrawContext context, RectF64 track) => DrawSegments(control, context, track, 0, int.MaxValue, isLit: false);

    /// <inheritdoc/>
    protected override void DrawLight(Meter control, DrawContext context, RectF64 track) => DrawSegments(control, context, track, 0, int.MaxValue, isLit: true);

    private protected override void DrawValue(Meter control, DrawContext context, RectF64 track)
    {
        if (!double.IsFinite(control.ShownValue))
        {
            return;
        }

        var count = GetSegments(control, track).Count;
        var fraction = control.Fraction;
        if (!LevelShape.TryGetStart(control, out var start))
        {
            DrawSegments(control, context, track, 0, MeterShape.GetLit(fraction, count), isLit: true);
            return;
        }

        // From the start at least one to the side of the value, also when the start is at an end.
        var middle = (int)Math.Round(start * count);
        middle = fraction < start ? Math.Max(1, middle) : Math.Min(count - 1, middle);
        var end = MeterShape.GetLit(fraction, count);
        if (fraction != start)
        {
            DrawSegments(control, context, track, fraction < start ? Math.Min(end, middle - 1) : middle, fraction < start ? middle : Math.Max(end, middle + 1), isLit: true);
        }
    }

    // One of the segments stays.
    private protected override void DrawPeakLine(Meter control, DrawContext context, RectF64 track)
    {
        var (length, _, count) = GetSegments(control, track);
        if (MeterShape.TryHoldPeak(control, context, track, length, out var scope, count))
        {
            using (scope)
            {
                DrawPeak(control, context, MeterShape.GetPeak(control, track, length, over: 0));
            }
        }
    }

    /// <inheritdoc/>
    protected override void DrawPeak(Meter control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawSegment(control, context, place, control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
    }

    /// <summary>Draws one segment.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">Its place. One that leans has its lower end there.</param>
    /// <param name="color">Its color.</param>
    protected virtual void DrawSegment(Meter control, DrawContext context, RectF64 place, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (Leans && !control.IsVertical)
        {
            LeaningMarks.Fill(context, control.IsRightToLeft ? new RectF64(context.Bounds.Right - place.Right, place.Top, context.Bounds.Right - place.Left, place.Bottom) : place, control.IsRightToLeft, color);
        }
        else
        {
            context.Fill(place, GetRadius(place), color);
        }
    }

    private (double Length, double Pitch, int Count) GetSegments(Meter control, RectF64 track) => BlockRow.Get(MeterShape.GetLength(control, track), Length, Space);

    private void DrawSegments(Meter control, DrawContext context, RectF64 track, int from, int to, bool isLit)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (length, pitch, count) = GetSegments(control, track);
        for (var i = Math.Max(0, from); i < Math.Min(to, count); i++)
        {
            // A segment has one color, the one of its middle.
            var start = i * pitch;
            var color = isLit ? GetColor(control, context, (start + (length / 2)) / MeterShape.GetLength(control, track)) : RestColor;
            DrawSegment(control, context, MeterShape.GetPart(control, track, start, start + length), color);
        }
    }
}
