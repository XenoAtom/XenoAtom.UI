// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Scenes;

/// <summary>
/// Pictures in a scene that move, fade and are cut off together. The places in it are measured from its own corner, so nothing in it changes when it
/// moves. Something that does not move is in no group and costs nothing for this.
/// </summary>
internal struct SceneGroup
{
    /// <summary>The number of the visual, the same in each scene.</summary>
    public int Number;

    /// <summary>0 for the visual itself, otherwise a part of it.</summary>
    public int Part;

    /// <summary>The group around it, or -1. It comes before this one.</summary>
    public int Parent;

    /// <summary>The first picture in it.</summary>
    public int Start;

    /// <summary>The picture after the last one.</summary>
    public int End;

    /// <summary>The first group that is not in it.</summary>
    public int NextGroup;

    /// <summary>What is seen of it, in the space of the group around it, or <see langword="null"/> for everything.</summary>
    public RectF64? Clip;

    /// <summary>Whether it has a window of its own, beside or over the one of the scene: only <see cref="Clip"/> cuts it off. This is for a picture of both.</summary>
    public bool IsWindow;

    /// <summary>Where it goes, in the group around it.</summary>
    public PointF64 Offset;

    /// <summary>How visible it is without its motion. Below 1 it is drawn as one picture, so that its parts do not show through each other.</summary>
    public double Opacity;

    /// <summary>The place in the group that stays where it is when the scale changes.</summary>
    public PointF64 Origin;

    /// <summary>Whether it is only there until its motion ends. It takes no pointer.</summary>
    public bool IsLeaving;

    /// <summary>The number of the scroll viewer in the scene with which it moves, from 1 on, or 0.</summary>
    public int Scroll;

    /// <summary>How far it goes when the content is scrolled by one unit.</summary>
    public SizeF64 ScrollFactor;

    /// <summary>Whether it is the content of the scroll viewer. It can go beyond the end, and a thumb cannot.</summary>
    public bool IsScrolled;

    /// <summary>Whether it is the thumb of a scroll bar. It is where the hand has it, also when a list has no rows there yet.</summary>
    public bool IsThumb;

    /// <summary>
    /// With a <see cref="StuckLength"/> it goes down with the scrolled content from this offset on, for this length. So it stays where it is seen, until something pushes it away.
    /// </summary>
    public double StuckFrom;

    /// <summary>How far it goes down from <see cref="StuckFrom"/> on, or 0.</summary>
    public double StuckLength;

    /// <summary>The number of its pulse in the scene, from 1 on, or 0. It is a factor for <see cref="Opacity"/>.</summary>
    public int Pulse;

    /// <summary>The number of its loop in the scene, from 1 on, or 0. It takes the place of <see cref="Offset"/>, which is the middle of its way.</summary>
    public int Loop;

    /// <summary>The first place of its way in the scene. The way takes the place of <see cref="Offset"/>.</summary>
    public int FirstPoint;

    /// <summary>The number of places on its way, or 0.</summary>
    public int PointCount;

    /// <summary>The number of the opening in the scene through which it is seen, from 1 on, or 0. The opening leans, so <see cref="Clip"/> is a little larger.</summary>
    public int Opening;

    /// <summary>
    /// The number of the sector in the scene through which it is seen, or with which it turns, from 1 on, or 0. Then it stays where it is, and what would be its place are the two sides
    /// of the sector: see <see cref="SceneSector"/>.
    /// </summary>
    public int Sector;

    /// <summary>The number of its frame in the scene, from 1 on, or 0. A group with one always has the curves for its right and its lower edge.</summary>
    public int Frame;

    /// <summary>Whether the frame cuts off the content also at rest, because the group is seen smaller than it is.</summary>
    public bool IsCut;

    /// <summary>Which of its numbers move.</summary>
    public MovingParts Moving;

    /// <summary>The first curve in the scene. There is one for each of <see cref="Moving"/>, in the order of the enum.</summary>
    public int FirstCurve;
}

/// <summary>What of a group moves.</summary>
[Flags]
internal enum MovingParts : byte
{
    None = 0,

    /// <summary>The curve goes to the left side of <see cref="SceneGroup.Offset"/>.</summary>
    X = 1,

    /// <summary>The curve goes to the upper side of it.</summary>
    Y = 2,

    /// <summary>The curve is a factor for <see cref="SceneGroup.Opacity"/>.</summary>
    Opacity = 4,

    /// <summary>The curve is the size, and without one it is 1.</summary>
    Scale = 8,

    /// <summary>The curve is the right edge of what is seen, in the group. Without one there is none.</summary>
    Right = 16,

    /// <summary>The curve is the lower edge.</summary>
    Bottom = 32,
}

/// <summary>A formula in a scene.</summary>
/// <param name="Curve">The formula, with the start that the UI thread wanted.</param>
/// <param name="Batch">The number of all motions that start together, see <see cref="MotionClock"/>.</param>
internal readonly record struct SceneCurve(MotionCurve Curve, long Batch);

/// <summary>A way that a group goes again and again, always with the same speed.</summary>
/// <param name="From">Where it begins, in the group around it.</param>
/// <param name="Way">How far it goes.</param>
/// <param name="Period">How long it takes.</param>
internal readonly record struct SceneLoop(PointF64 From, PointF64 Way, TimeSpan Period)
{
    /// <summary>Gets the place at a moment, on the clock of the application. All loops with the same period are in step.</summary>
    public PointF64 GetOffset(TimeSpan time)
    {
        // With a very high speed a period can be nothing. Also a time before 0 has a place in one.
        var period = Math.Max(1, Period.Ticks);
        var place = time.Ticks % period;
        return GetOffset((place < 0 ? place + period : place) / (double)period);
    }

    /// <summary>Gets the place after a part of the way, from 0 to 1.</summary>
    public PointF64 GetOffset(double part) => new(From.X + (part * Way.X), From.Y + (part * Way.Y));

    /// <summary>Gets how far it goes from its place at a moment, to each side.</summary>
    public RectF64 GetReach(TimeSpan time)
    {
        var now = GetOffset(time);
        var (left, top) = (From.X - now.X, From.Y - now.Y);
        var (right, bottom) = (left + Way.X, top + Way.Y);
        return new RectF64(Math.Min(left, right), Math.Min(top, bottom), Math.Max(left, right), Math.Max(top, bottom));
    }
}

/// <summary>A rectangle with sides that lean or with round corners, through which something is seen.</summary>
/// <param name="Rect">The rectangle around its lower edge, in the group around it.</param>
/// <param name="Lean">How far the upper edge is to the right of the lower one.</param>
/// <param name="Radius">The radius of its corners.</param>
internal readonly record struct SceneOpening(RectF64 Rect, double Lean, double Radius = 0)
{
    /// <summary>Gets the matrix that lets <see cref="Rect"/> lean.</summary>
    public Matrix3x2F64 GetMatrix()
    {
        var slope = Lean == 0 ? 0 : Lean / Rect.Height;
        return new Matrix3x2F64(1, 0, -slope, 1, slope * Rect.Bottom, 0);
    }

    /// <summary>Gets the rectangle around it.</summary>
    public RectF64 GetBounds() => new(Rect.Left + Math.Min(0, Lean), Rect.Top, Rect.Right + Math.Max(0, Lean), Rect.Bottom);
}

/// <summary>The part of a disk between two radii, through which something is seen.</summary>
/// <remarks>
/// Its sides are at two angles, clockwise from the right. They are given as lengths on the edge of the disk, so that what moves by less than a pixel is the same for them as for a place.
/// </remarks>
/// <param name="Center">The center, in the group around it.</param>
/// <param name="Radius">The radius of the disk.</param>
/// <param name="Turns">Whether the group is seen as a whole, and turns around the center by the angle of the first side. It has only pictures then, and no other groups.</param>
internal readonly record struct SceneSector(PointF64 Center, double Radius, bool Turns)
{
    /// <summary>Gets what an angle is on the edge.</summary>
    public static double GetLength(double angle, double radius) => angle * radius;

    /// <summary>Gets the matrix that turns the group.</summary>
    /// <param name="sides">The lengths of both sides.</param>
    public Matrix3x2F64 GetTurn(PointF64 sides) => Matrix3x2F64.CreateRotation(sides.X / Radius, Center);

    /// <summary>Writes the shape between two sides, unless nothing or all is seen.</summary>
    /// <param name="sides">The lengths of both sides.</param>
    /// <param name="path">Gets the shape.</param>
    /// <returns>Whether something is seen, and the shape when it cuts something off.</returns>
    public (bool IsSeen, PathBuilder? Shape) GetShape(PointF64 sides, PathBuilder path)
    {
        var (start, sweep) = (sides.X / Radius, (sides.Y - sides.X) / Radius);
        if (!(sweep > 0) || sweep >= Math.Tau)
        {
            return (sweep > 0, null);
        }

        path.Clear().MoveTo(Center).LineTo(new PointF64(Center.X + (Radius * Math.Cos(start)), Center.Y + (Radius * Math.Sin(start))));
        path.ArcAround(Center, Radius, start, sweep).Close();
        return (true, path);
    }
}

/// <summary>Where a group is in one frame.</summary>
internal struct ScenePlace
{
    /// <summary>A place in the group times this and plus the offset is the place in the window.</summary>
    public double Scale;

    public PointF64 Offset;

    public double Opacity;

    /// <summary>What is seen in the window at most.</summary>
    public RectF64 Clip;

    /// <summary>Whether <see cref="Clip"/> cuts something off. Otherwise it is only the window.</summary>
    public bool IsClipped;

    /// <summary>The place of the group in the window, when it has a <see cref="SceneGroup.Frame"/>.</summary>
    public RectF64 Frame;

    /// <summary>Whether the frame cuts off the content now.</summary>
    public bool IsCut;

    public bool IsVisible;

    public bool TakesPointer;

    /// <summary>The two sides of the sector, for a group that has one.</summary>
    public PointF64 Sides;

    public readonly PointF64 Transform(PointF64 position) => new((position.X * Scale) + Offset.X, (position.Y * Scale) + Offset.Y);

    public readonly RectF64 Transform(RectF64 rect)
        => new((rect.Left * Scale) + Offset.X, (rect.Top * Scale) + Offset.Y, (rect.Right * Scale) + Offset.X, (rect.Bottom * Scale) + Offset.Y);
}
