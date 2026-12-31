// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>Where the arc of a <see cref="Controls.Gauge"/> or a <see cref="Controls.Dial"/> is. Angles are in radians, clockwise from the right.</summary>
/// <param name="Center">The center of the circle.</param>
/// <param name="Radius">The outer radius.</param>
/// <param name="Thickness">How thick the arc is, from the outer radius inwards.</param>
/// <param name="Start">The angle at which it begins.</param>
/// <param name="Sweep">The angle that it covers.</param>
public readonly record struct ArcPlace(PointF64 Center, double Radius, double Thickness, double Start, double Sweep)
{
    /// <summary>Gets the room for the numbers of the scale: outside of the arc of a needle, and inside of another one. It is 0 where there are none.</summary>
    internal double LabelRoom { get; init; }

    /// <summary>Gets whether a gauge has room for more than its arc.</summary>
    internal bool HasDetails { get; init; }

    /// <summary>Gets the inner radius.</summary>
    public double InnerRadius => Math.Max(0, Radius - Thickness);

    /// <summary>Gets whether it is a whole ring.</summary>
    public bool IsRing => Sweep >= Math.Tau;

    /// <summary>Gets the angle of a place in the range.</summary>
    /// <param name="fraction">The place: 0 at the start of the arc, and 1 at its end.</param>
    /// <returns>The angle.</returns>
    public double GetAngle(double fraction) => Start + (fraction * Sweep);

    /// <summary>Gets a point.</summary>
    /// <param name="angle">Its angle.</param>
    /// <param name="radius">How far it is from the center.</param>
    /// <returns>The point.</returns>
    public PointF64 GetPoint(double angle, double radius)
    {
        var (sin, cos) = Math.SinCos(angle);
        return new PointF64(Center.X + (radius * cos), Center.Y + (radius * sin));
    }

    /// <summary>Draws a part of a circle around the center.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="path">Memory for the shape. Its content is lost.</param>
    /// <param name="radius">The outer radius of the line.</param>
    /// <param name="width">The width of the line, inwards.</param>
    /// <param name="start">The angle at which it begins.</param>
    /// <param name="sweep">The angle that it covers.</param>
    /// <param name="paint">Its color or its colors.</param>
    internal void Stroke(DrawContext context, PathBuilder path, double radius, double width, double start, double sweep, Paint paint)
    {
        if (sweep > 0 && radius > width / 2)
        {
            path.Clear().ArcAround(Center, radius - (width / 2), start, Math.Min(sweep, Math.Tau));
            context.Recorder.Stroke(path, new Stroke(width), paint, context.Transform);
        }
    }

    /// <summary>Draws a round end of the arc.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="angle">Where it is.</param>
    /// <param name="size">How much wider than the arc it is.</param>
    /// <param name="color">The color.</param>
    internal void DrawDot(DrawContext context, double angle, double size, ThemeColor color)
    {
        var (center, radius) = (GetPoint(angle, Radius - (Thickness / 2)), Math.Max(0, (Thickness / 2) + size));
        context.Fill(RectF64.FromSize(center.X - radius, center.Y - radius, 2 * radius, 2 * radius), radius, color);
    }

    /// <summary>Draws a line that points away from the center.</summary>
    internal void DrawSpoke(DrawContext context, double angle, double inner, double outer, double width, ThemeColor color, LineCap cap = LineCap.Butt)
    {
        if (outer > inner)
        {
            context.Recorder.StrokeLine(GetPoint(angle, inner), GetPoint(angle, outer), new Stroke(width) { Cap = cap }, context.GetColor(color), context.Transform);
        }
    }
}
