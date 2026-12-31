// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The places of a meter and how it moves, the same in each skin.</summary>
internal static class MeterShape
{
    private const double Breadth = 12;

    // The moving parts: the edge up to which the marks are lit, and the marks, which stay where they are. Then the same for values below the start of the light.
    private const int Edge = 1;
    private const int Marks = 2;
    private const int LowEdge = 3;
    private const int LowMarks = 4;

    /// <summary>The first number that is free for a moving part of a look.</summary>
    public const int FirstOwnPart = 5;

    public static SizeHints Measure(Meter control, MeasureContext context, double breadth = Breadth)
        => control.IsVertical
            ? new(context.RoundUp(new SizeF64(breadth, 120))) { Min = new SizeF64(breadth, 24), ShrinkY = 1, GrowY = 1 }
            : new(context.RoundUp(new SizeF64(120, breadth))) { Min = new SizeF64(24, breadth), ShrinkX = 1 };

    /// <summary>Gets the place of the bar. The line of the highest value goes over both of its long edges.</summary>
    public static RectF64 GetTrack(Meter control, DrawContext context)
    {
        var (width, height) = (context.Bounds.Width, context.Bounds.Height);
        return control.IsVertical
            ? RectF64.FromSize(Visual.Round((width - Breadth) / 2, control.SystemWindow!.Scale) + 1, 0, Breadth - 2, height)
            : RectF64.FromSize(0, Visual.Round((height - Breadth) / 2, control.SystemWindow!.Scale) + 1, width, Breadth - 2);
    }

    /// <summary>Gets how long the bar is.</summary>
    public static double GetLength(Meter control, RectF64 track) => control.IsVertical ? track.Height : track.Width;

    /// <summary>Gets a part of the bar.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="track">The place of the bar.</param>
    /// <param name="start">Where the part begins, from the smallest value on.</param>
    /// <param name="end">Where it ends.</param>
    /// <param name="over">How far it goes over both long edges, or less than 0 to stay within them.</param>
    public static RectF64 GetPart(Meter control, RectF64 track, double start, double end, double over = 0)
        => control.IsVertical ? new RectF64(track.Left - over, track.Bottom - end, track.Right + over, track.Bottom - start)
            : control.IsRightToLeft ? new RectF64(track.Right - end, track.Top - over, track.Right - start, track.Bottom + over)
            : new RectF64(track.Left + start, track.Top - over, track.Left + end, track.Bottom + over);

    /// <summary>Lets only the part up to the value be seen of what is drawn in it. The edge glides, and what is drawn stands still.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place of the bar.</param>
    /// <param name="isLow">Whether it is the part from the value up to the start of the light, for a value below it.</param>
    /// <param name="radius">The radius of the corners, also at the value.</param>
    /// <param name="isFromMinimum">Whether the light always begins at the smallest value, as in a battery.</param>
    /// <param name="isAtOnce">Whether the edge is at its place at once, and does not glide.</param>
    public static LitScope Light(Meter control, DrawContext context, RectF64 track, bool isLow = false, double radius = 0, bool isFromMinimum = false, bool isAtOnce = false)
    {
        var length = GetLength(control, track);
        var fraction = control.Fraction;
        var scope = LevelShape.TryGetStart(control, out var start) && !isFromMinimum
            ? context.Clipping(isLow ? GetPart(control, track, 0, start * length) : GetPart(control, track, start * length, length))
            : radius > 0 ? context.ClippingRound(track, radius) : default;
        var way = (isLow ? fraction : fraction - 1) * length;
        var motion = isAtOnce ? Motion.None : Motion.Eighth;
        var edge = context.Following(isLow ? LowEdge : Edge, GetWay(control, way), motion);
        var clip = context.ClippingRound(track, radius);
        return new LitScope(scope, edge, clip, context.Following(isLow ? LowMarks : Marks, GetWay(control, -way), motion));
    }

    /// <summary>Lets a line that is drawn at the left or at the upper edge stay at the highest value.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place of the bar.</param>
    /// <param name="line">The width of the line.</param>
    /// <param name="scope">The scope in which the line is drawn.</param>
    /// <param name="count">The number of segments when the line is one of them, or 0.</param>
    /// <returns>Whether there is a highest value. Otherwise there is no scope.</returns>
    public static bool TryHoldPeak(Meter control, DrawContext context, RectF64 track, double line, out PartScope scope, int count = 0)
    {
        var peaks = control.GetPeaks();
        if (peaks.IsEmpty)
        {
            scope = default;
            return false;
        }

        var room = GetLength(control, track) - line;
        Span<WayPoint> way = stackalloc WayPoint[(2 * peaks.Length) - 1];
        for (var i = 0; i < peaks.Length; i++)
        {
            var fraction = control.GetFraction(peaks[i].Value);
            var place = (count > 1 ? Math.Max(0, GetLit(fraction, count) - 1) / (count - 1d) : fraction) * room;
            var offset = control.IsVertical ? new PointF64(0, room - place) : new PointF64(control.IsRightToLeft ? room - place : place, 0);
            LevelShape.AddPeak(way, peaks, i, offset);
        }

        scope = context.Passing(way);
        return true;
    }

    /// <summary>Gets the place of the line that <see cref="TryHoldPeak"/> moves.</summary>
    public static RectF64 GetPeak(Meter control, RectF64 track, double line, double over)
        => control.IsVertical ? RectF64.FromSize(track.Left - over, track.Top, track.Width + (2 * over), line) : RectF64.FromSize(track.Left, track.Top - over, line, track.Height + (2 * over));

    /// <summary>Gets how many of several segments are lit. The first one is as soon as there is something, and the last one only when all is.</summary>
    public static int GetLit(double fraction, int count) => fraction switch
    {
        0 => 0,
        1 => count,
        _ => (int)Math.Clamp(Math.Round(fraction * count), 1, Math.Max(1, count - 1)),
    };

    /// <summary>Lets something that is drawn at the smallest value go to the value.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="part">The number of the moving part, from <see cref="FirstOwnPart"/> on.</param>
    /// <param name="room">How long the way to the largest value is.</param>
    public static PartScope Follow(Meter control, DrawContext context, int part, double room)
        => context.Following(part, GetWay(control, control.Fraction * room), Motion.Eighth);

    /// <summary>Gets a way along the bar.</summary>
    private static PointF64 GetWay(Meter control, double way) => control.IsVertical ? new PointF64(0, -way) : new PointF64(control.IsRightToLeft ? -way : way, 0);
}

/// <summary>The part of a meter that is lit.</summary>
internal readonly ref struct LitScope(PartScope part, PartScope edge, PartScope clip, PartScope marks)
{
    private readonly PartScope _part = part;
    private readonly PartScope _edge = edge;
    private readonly PartScope _clip = clip;
    private readonly PartScope _marks = marks;

    public void Dispose()
    {
        _marks.Dispose();
        _clip.Dispose();
        _edge.Dispose();
        _part.Dispose();
    }
}
