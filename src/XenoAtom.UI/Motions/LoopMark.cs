// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// One mark of a <see cref="LoopPicture"/>: its shape, its place, and what it does while the loop goes round. <see cref="Ring(int, LoopValue)"/>, <see cref="Row"/> and <see cref="Grid"/> make many of one, each a little later.
/// </summary>
/// <remarks>
/// <code>LoopMark.Bar(2, 6).Opacity(LoopValue.Flash(.15, 1)).Ring(12, radius: 8)</code>
/// Each number that is a <see cref="LoopValue"/> can change in the loop. Lengths are units of the grid of the picture, and angles are turns: .25 is a quarter turn clockwise. A size below 0 is 0.
/// </remarks>
public sealed class LoopMark
{
    // A picture has all its marks in each frame.
    private const int MaxCount = 1024;

    private LoopMark(LoopShape shape) => Shape = shape;

    internal LoopShape Shape { get; }

    // What the methods with nearly the same names have set.
    internal LoopValue Left { get; private set; }

    internal LoopValue Top { get; private set; }

    internal LoopValue Turned { get; private set; }

    internal PointF64 Pivot { get; private set; }

    internal LoopValue Orbited { get; private set; }

    internal LoopValue Scaled { get; private set; } = 1;

    internal LoopValue Strength { get; private set; } = 1;

    internal double Later { get; private set; }

    /// <summary>Gets its place in rows and columns.</summary>
    internal PointF64 Place { get; private set; }

    /// <summary>Gets where it is on a ring, in turns.</summary>
    internal double Seat { get; private set; }

    /// <summary>Gets the radius of its ring.</summary>
    internal LoopValue Away { get; private set; }

    /// <summary>Gets the width of a bar, the diameter of a dot, the radius of an arc, or the length of a wave.</summary>
    internal LoopValue Width { get; private set; }

    /// <summary>Gets the height of a bar or a wave, or the length of an arc in turns.</summary>
    internal LoopValue Height { get; private set; }

    /// <summary>Gets the width of the line of an arc or a wave, or the radius of the corners of a bar.</summary>
    internal LoopValue Line { get; private set; }

    /// <summary>Gets how many waves there are.</summary>
    internal double Count { get; private set; }

    internal IconData? Drawing { get; private set; }

    /// <summary>Gets whether it looks the same in the whole loop.</summary>
    internal bool IsStill
        => Shape != LoopShape.Wave && Left.IsConstant && Top.IsConstant && Turned.IsConstant && Orbited.IsConstant && Scaled.IsConstant && Strength.IsConstant && Away.IsConstant && Width.IsConstant
            && Height.IsConstant && Line.IsConstant;

    /// <summary>Creates a round dot.</summary>
    /// <param name="diameter">Its diameter.</param>
    /// <returns>The mark.</returns>
    public static LoopMark Dot(LoopValue diameter) => new(LoopShape.Dot) { Width = diameter };

    /// <summary>Creates a bar with round ends. It grows and shrinks from its middle.</summary>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    /// <returns>The mark.</returns>
    public static LoopMark Bar(LoopValue width, LoopValue height) => Bar(width, height, double.MaxValue);

    /// <summary>Creates a bar with corners.</summary>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="radius">The radius of the corners, or 0.</param>
    /// <returns>The mark.</returns>
    public static LoopMark Bar(LoopValue width, LoopValue height, LoopValue radius) => new(LoopShape.Bar) { Width = width, Height = height, Line = radius };

    /// <summary>Creates a part of a ring. It begins at the top, and goes clockwise.</summary>
    /// <param name="radius">The radius of the middle of the line.</param>
    /// <param name="line">The width of the line.</param>
    /// <param name="length">How long it is, in turns. With 1 it is a whole ring.</param>
    /// <returns>The mark.</returns>
    public static LoopMark Arc(LoopValue radius, LoopValue line, LoopValue length) => new(LoopShape.Arc) { Width = radius, Line = line, Height = length };

    /// <summary>Creates a part of a ring that fades out towards its start, as the tail of a comet.</summary>
    /// <param name="radius">The radius of the middle of the line.</param>
    /// <param name="line">The width of the line.</param>
    /// <param name="length">How long it is, in turns.</param>
    /// <returns>The mark. Its round head is at its end.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is not above 0 and at most 1.</exception>
    public static LoopMark Tail(LoopValue radius, LoopValue line, double length) => length is > 0 and <= 1
        ? new(LoopShape.Tail) { Width = radius, Line = line, Height = length }
        : throw new ArgumentOutOfRangeException(nameof(length), length, "A tail is longer than 0, and at most a whole turn.");

    /// <summary>Creates a curve that travels to the right, one wave in each loop. It is flat at both ends.</summary>
    /// <param name="length">How long it is.</param>
    /// <param name="height">How high it is in its middle.</param>
    /// <param name="count">How many waves there are.</param>
    /// <param name="line">The width of the line.</param>
    /// <returns>The mark.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is not above 0 and at most 16.</exception>
    public static LoopMark Wave(LoopValue length, LoopValue height, double count, LoopValue line) => count is > 0 and <= 16
        ? new(LoopShape.Wave) { Width = length, Height = height, Count = count, Line = line }
        : throw new ArgumentOutOfRangeException(nameof(count), count, "There are more than 0 waves, and at most 16.");

    /// <summary>Creates a mark with a drawing of its own.</summary>
    /// <param name="icon">The drawing. The middle of its grid is the place of the mark.</param>
    /// <param name="size">The width and the height of its grid.</param>
    /// <returns>The mark.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="icon"/> is <see langword="null"/>.</exception>
    public static LoopMark Icon(IconData icon, LoopValue size)
    {
        ArgumentNullException.ThrowIfNull(icon);
        return new(LoopShape.Icon) { Width = size, Drawing = icon };
    }

    /// <summary>Puts it on a ring many times. The first one is at the top, each one points away from the middle, and all together they fill one loop, clockwise.</summary>
    /// <param name="count">How many there are.</param>
    /// <param name="radius">How far from the middle they are.</param>
    /// <returns>The marks.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is less than 1 or more than 1024.</exception>
    public LoopMark[] Ring(int count, LoopValue radius) => Ring(count, radius, 1);

    /// <summary>Puts it on a ring many times. The first one is at the top, and each one points away from the middle.</summary>
    /// <param name="count">How many there are.</param>
    /// <param name="radius">How far from the middle they are.</param>
    /// <param name="spread">The part of the loop from the first one to the one after the last. With 2 two lights go round, with -1 one goes the other way, and with 0 all do the same.</param>
    /// <returns>The marks.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is less than 1 or more than 1024, or a number is not finite.</exception>
    public LoopMark[] Ring(int count, LoopValue radius, double spread)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaxCount);
        var marks = new LoopMark[count];
        for (var i = 0; i < count; i++)
        {
            var part = (double)i / count;
            marks[i] = Delay(Later + (part * spread));
            (marks[i].Seat, marks[i].Away) = (part, radius);
        }

        return marks;
    }

    /// <summary>Puts it in a row many times, around the middle.</summary>
    /// <param name="count">How many there are.</param>
    /// <param name="distance">How far it is from one to the next.</param>
    /// <param name="delay">How much later each one is than the one before, as a part of the loop.</param>
    /// <returns>The marks, from left to right.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is less than 1 or more than 1024, or a number is not finite.</exception>
    public LoopMark[] Row(int count, double distance, double delay) => Grid(count, 1, distance, (column, _) => column * delay);

    /// <summary>Puts it in rows and columns, around the middle.</summary>
    /// <param name="columns">The number of columns.</param>
    /// <param name="rows">The number of rows.</param>
    /// <param name="distance">How far it is from one to the next.</param>
    /// <param name="getDelay">Gets how much later than the first one it is, from its column and its row.</param>
    /// <returns>The marks, row by row.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="getDelay"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="columns"/> or <paramref name="rows"/> is less than 1, there are more than 1024 marks, or a number is not finite.</exception>
    public LoopMark[] Grid(int columns, int rows, double distance, Func<int, int, double> getDelay)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        ArgumentNullException.ThrowIfNull(getDelay);
        if (!double.IsFinite(distance))
        {
            throw new ArgumentOutOfRangeException(nameof(distance), distance, "A distance is a finite number.");
        }

        if ((long)columns * rows > MaxCount)
        {
            throw new ArgumentOutOfRangeException(nameof(columns), $"{columns} x {rows}", $"There are at most {MaxCount} marks.");
        }

        var marks = new LoopMark[columns * rows];
        for (var i = 0; i < marks.Length; i++)
        {
            var (row, column) = Math.DivRem(i, columns);
            marks[i] = Delay(Later + getDelay(column, row));
            marks[i].Place = new PointF64((column - ((columns - 1) / 2d)) * distance, (row - ((rows - 1) / 2d)) * distance);
        }

        return marks;
    }

    /// <summary>Moves it to the right of its place.</summary>
    /// <param name="value">How far.</param>
    /// <returns>Another mark. This one stays as it is, as with all of these methods.</returns>
    public LoopMark X(LoopValue value) => Change(static (mark, value) => mark.Left = value, value);

    /// <summary>Moves it below its place.</summary>
    /// <param name="value">How far.</param>
    /// <returns>Another mark.</returns>
    public LoopMark Y(LoopValue value) => Change(static (mark, value) => mark.Top = value, value);

    /// <summary>Turns it around its own middle.</summary>
    /// <param name="value">How far, in turns.</param>
    /// <returns>Another mark.</returns>
    public LoopMark Turn(LoopValue value) => Turn(value, default);

    /// <summary>Turns it around a point of its own, such as the lower end of an arm.</summary>
    /// <param name="value">How far, in turns.</param>
    /// <param name="pivot">The point, from the middle of the mark.</param>
    /// <returns>Another mark.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pivot"/> is not finite.</exception>
    public LoopMark Turn(LoopValue value, PointF64 pivot) => pivot.IsFinite
        ? Change(static (mark, turn) => (mark.Turned, mark.Pivot) = turn, (value, pivot))
        : throw new ArgumentOutOfRangeException(nameof(pivot), pivot, "The point is not finite.");

    /// <summary>Turns it around the middle of the picture, after <see cref="X"/> and <see cref="Y"/> have moved it away from there.</summary>
    /// <param name="value">How far, in turns.</param>
    /// <returns>Another mark.</returns>
    public LoopMark Orbit(LoopValue value) => Change(static (mark, value) => mark.Orbited = value, value);

    /// <summary>Makes it larger or smaller. The width of a line stays.</summary>
    /// <param name="value">The factor.</param>
    /// <returns>Another mark.</returns>
    public LoopMark Scale(LoopValue value) => Change(static (mark, value) => mark.Scaled = value, value);

    /// <summary>Makes it weaker.</summary>
    /// <param name="value">How strong it is, from 0 for nothing to 1 for the whole color. It is a part of the contrast, so a weak mark is seen as well on a light ground as on a dark one.</param>
    /// <returns>Another mark.</returns>
    public LoopMark Opacity(LoopValue value) => Change(static (mark, value) => mark.Strength = value, value);

    /// <summary>Lets it begin its own loop later than the picture.</summary>
    /// <param name="part">How much later, as a part of the loop.</param>
    /// <returns>Another mark.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="part"/> is not finite.</exception>
    public LoopMark Delay(double part) => double.IsFinite(part)
        ? Change(static (mark, part) => mark.Later = part, part)
        : throw new ArgumentOutOfRangeException(nameof(part), part, "A delay is a finite number.");

    /// <summary>Gets a rectangle around everything that it draws in the whole loop, in units of the grid, or <see langword="null"/> when nobody can see it.</summary>
    internal RectF64? GetExtent()
    {
        // The values change together, so a short piece of the loop says much better than the whole loop where the mark is.
        var pieces = IsStill ? 1 : 32;
        RectF64? all = null;
        for (var i = 0; i < pieces; i++)
        {
            if (GetExtent(((double)i / pieces) - Later, ((i + 1d) / pieces) - Later) is { } extent)
            {
                all = all is { } others ? RectF64.Union(others, extent) : extent;
            }
        }

        return all;
    }

    private RectF64? GetExtent(double from, double to)
    {
        var scale = Scaled.GetRange(from, to).High;
        var width = scale * Width.GetRange(from, to).High;
        if (!(width > 0) || Strength.GetRange(from, to).High <= 0)
        {
            return null;
        }

        var line = Math.Max(0, Line.GetRange(from, to).High);
        var (low, high) = Height.GetRange(from, to);
        var height = scale * (Shape == LoopShape.Wave ? Math.Max(Math.Abs(low), Math.Abs(high)) : Math.Max(0, high));
        var (x, y, away) = (Left.GetRange(from, to), Top.GetRange(from, to), Away.GetRange(from, to));
        var (turn, orbit) = (Turned.GetRange(from, to), Orbited.GetRange(from, to));
        switch (Shape)
        {
            case LoopShape.Dot:
                return Around(default, width / 2);
            case LoopShape.Arc or LoopShape.Tail:
                // Around the middle of its ring it stays in the ring, and elsewhere in the rectangle around the arc.
                var arc = Sweep(new RectF64(0, -width, 0, -width), default, (0, Math.Clamp(high, 0, 1)));
                return RectF64.Intersect(Around(default, width + (line / 2)), Around(arc, line / 2));
            case LoopShape.Icon:
                var (body, room) = GetIconExtent(Drawing!, width);
                return Around(body, room);
            default:
                return Around(new RectF64(-width / 2, -height / 2, width / 2, height / 2), Shape == LoopShape.Wave ? line / 2 : 0);
        }

        // Each corner goes its own way, because a rectangle around a turned one is too large to turn again. The room is the same on all sides, however the mark turns.
        RectF64 Around(RectF64 body, double room)
        {
            var (a, b, c, d) = (Move(body.TopLeft), Move(new PointF64(body.Right, body.Top)), Move(new PointF64(body.Left, body.Bottom)), Move(body.BottomRight));

            // Not RectF64.Union, which leaves out what has no area, such as a corner that stands still.
            return new RectF64(
                PointF64.Min(PointF64.Min(a.TopLeft, b.TopLeft), PointF64.Min(c.TopLeft, d.TopLeft)),
                PointF64.Max(PointF64.Max(a.BottomRight, b.BottomRight), PointF64.Max(c.BottomRight, d.BottomRight))).Inflate(room);
        }

        RectF64 Move(PointF64 corner)
        {
            var place = Sweep(new RectF64(corner, corner), Pivot, turn);
            place = new RectF64(place.Left + Place.X + x.Low, place.Top + Place.Y + y.Low - away.High, place.Right + Place.X + x.High, place.Bottom + Place.Y + y.High - away.Low);
            return Sweep(place, default, (Seat + orbit.Low, Seat + orbit.High));
        }
    }

    // The path of an icon can leave its grid. It can also be mirrored.
    private static (RectF64 Body, double Room) GetIconExtent(IconData icon, double width)
    {
        var (scale, middle, bounds) = (width / icon.Grid, icon.Grid / 2, icon.Shape.Bounds);
        var x = Math.Max(Math.Abs(bounds.Left - middle), Math.Abs(bounds.Right - middle)) * scale;
        var y = Math.Max(Math.Abs(bounds.Top - middle), Math.Abs(bounds.Bottom - middle)) * scale;
        return (new RectF64(-x, -y, x, y), icon.IsFilled ? 0 : icon.LineWidth * scale / 2);
    }

    /// <summary>Gets a rectangle around another one while it turns. The corners go the farthest.</summary>
    private static RectF64 Sweep(RectF64 rect, PointF64 pivot, (double From, double To) turn)
    {
        if (turn is (0, 0))
        {
            return rect;
        }

        var (low, high) = (new PointF64(double.PositiveInfinity, double.PositiveInfinity), new PointF64(double.NegativeInfinity, double.NegativeInfinity));
        ReadOnlySpan<PointF64> corners = [rect.TopLeft, new(rect.Right, rect.Top), new(rect.Left, rect.Bottom), new(rect.Right, rect.Bottom)];
        foreach (var corner in corners)
        {
            var (x, y) = (corner.X - pivot.X, corner.Y - pivot.Y);
            var (radius, angle) = (Math.Sqrt((x * x) + (y * y)), Math.Atan2(y, x) / Math.Tau);
            var (from, to) = (angle + turn.From, angle + turn.To);
            Add(radius, from);
            Add(radius, to);

            // Between both ends it is farthest where it passes an axis. After four of them it has passed all.
            var axis = Math.Ceiling(from * 4);
            for (var i = 0; i < 4 && axis + i <= to * 4; i++)
            {
                Add(radius, (axis + i) / 4);
            }
        }

        return new RectF64(low, high);

        void Add(double radius, double angle)
        {
            var (sin, cos) = Math.SinCos(Math.Tau * angle);
            var point = new PointF64(pivot.X + (radius * cos), pivot.Y + (radius * sin));
            (low, high) = (PointF64.Min(low, point), PointF64.Max(high, point));
        }
    }

    private LoopMark Change<T>(Action<LoopMark, T> change, T value)
    {
        var mark = (LoopMark)MemberwiseClone();
        change(mark, value);
        return mark;
    }
}

/// <summary>What a <see cref="LoopMark"/> is.</summary>
internal enum LoopShape : byte
{
    Dot,
    Bar,
    Arc,
    Tail,
    Wave,
    Icon,
}
