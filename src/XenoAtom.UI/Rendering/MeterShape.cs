// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The places of a meter and how it moves, the same in each skin.</summary>
internal static class MeterShape
{
    private const double Height = 12;

    // The moving parts: the edge up to which the marks are lit, and the marks, which stay where they are.
    private const int Edge = 1;
    private const int Marks = 2;

    public static SizeHints Measure(MeasureContext context)
        => new(context.RoundUp(new SizeF64(120, Height))) { Min = new SizeF64(24, Height), ShrinkX = 1 };

    /// <summary>Gets the place of the bar. The line of the highest value goes over its upper and its lower edge.</summary>
    public static RectF64 GetTrack(Meter control, DrawContext context)
        => RectF64.FromSize(0, Visual.Round((context.Bounds.Height - Height) / 2, control.SystemWindow!.Scale) + 1, context.Bounds.Width, Height - 2);

    /// <summary>Gets the role of a color for a place in the range.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="fraction">The place, from 0 to 1.</param>
    public static ThemeColor GetColor(Meter control, double fraction)
        => !control.IsEffectivelyEnabled ? ThemeColor.InkOff
            : fraction >= GetPlace(control, control.FaultFrom) ? ThemeColor.Fault
            : fraction >= GetPlace(control, control.CautionFrom) ? ThemeColor.Caution
            : ThemeColor.Signal;

    /// <summary>Gets where a limit begins, from 0 to 1, or <see cref="double.PositiveInfinity"/> when there is none.</summary>
    public static double GetPlace(Meter control, double limit) => double.IsNaN(limit) || limit > control.Maximum ? double.PositiveInfinity : control.GetFraction(limit);

    /// <summary>Turns a place from the start of the line of text into one from the left.</summary>
    public static RectF64 Mirror(Meter control, DrawContext context, RectF64 place)
        => control.IsRightToLeft ? new RectF64(context.Bounds.Right - place.Right, place.Top, context.Bounds.Right - place.Left, place.Bottom) : place;

    /// <summary>Lets only the part up to the value be seen of what is drawn in it. The edge glides, and what is drawn stands still.</summary>
    public static LitScope Light(Meter control, DrawContext context, RectF64 track)
    {
        var way = track.Width * (control.IsRightToLeft ? 1 - control.Fraction : control.Fraction - 1);
        var edge = context.Following(Edge, new PointF64(way, 0), Motion.Eighth);
        var clip = context.Clipping(track);
        return new LitScope(edge, clip, context.Following(Marks, new PointF64(-way, 0), Motion.Eighth));
    }

    /// <summary>Lets a line that is drawn at the left edge stay at the highest value.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place of the bar.</param>
    /// <param name="line">The width of the line.</param>
    /// <param name="scope">The scope in which the line is drawn.</param>
    /// <returns>Whether there is a highest value. Otherwise there is no scope.</returns>
    public static bool TryHoldPeak(Meter control, DrawContext context, RectF64 track, double line, out PartScope scope)
    {
        var peaks = control.GetPeaks();
        if (peaks.IsEmpty)
        {
            scope = default;
            return false;
        }

        // It stays at each one until it is time, and is at the next one with a step. At the last one it stays.
        Span<WayPoint> way = stackalloc WayPoint[(2 * peaks.Length) - 1];
        for (var i = 0; i < peaks.Length; i++)
        {
            var place = GetOffset(control, peaks[i].Value);
            way[2 * i] = new WayPoint(i == 0 ? TimeSpan.Zero : peaks[i - 1].Until, place);
            if (i < peaks.Length - 1)
            {
                way[(2 * i) + 1] = new WayPoint(peaks[i].Until, place);
            }
        }

        scope = context.Passing(way);
        return true;

        PointF64 GetOffset(Meter meter, double value)
        {
            var offset = meter.GetFraction(value) * (track.Width - line);
            return new PointF64(meter.IsRightToLeft ? track.Width - line - offset : offset, 0);
        }
    }
}

/// <summary>The part of a meter that is lit.</summary>
internal readonly ref struct LitScope(PartScope edge, PartScope clip, PartScope marks)
{
    private readonly PartScope _edge = edge;
    private readonly PartScope _clip = clip;
    private readonly PartScope _marks = marks;

    public void Dispose()
    {
        _marks.Dispose();
        _clip.Dispose();
        _edge.Dispose();
    }
}
