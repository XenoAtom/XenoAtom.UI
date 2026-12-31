// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// One mark of a <see cref="LoopPicture"/>: its shape, its place, and what it does while the loop goes round. <see cref="Ring(int, LoopValue)"/>, <see cref="Row"/> and <see cref="Grid"/> make many of one, each a little later.
/// </summary>
/// <remarks>
/// <code>LoopMark.Bar(2, 6).Opacity(LoopValue.Flash(.15, 1)).Ring(12, radius: 8)</code>
/// Each number that is a <see cref="LoopValue"/> can change in the loop. Lengths are units of the grid of the picture, and angles are turns: .25 is a quarter turn clockwise.
/// </remarks>
public sealed class LoopMark
{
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
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is less than 1.</exception>
    public LoopMark[] Ring(int count, LoopValue radius) => Ring(count, radius, 1);

    /// <summary>Puts it on a ring many times. The first one is at the top, and each one points away from the middle.</summary>
    /// <param name="count">How many there are.</param>
    /// <param name="radius">How far from the middle they are.</param>
    /// <param name="spread">The part of the loop from the first one to the one after the last. With 2 two lights go round, with -1 one goes the other way, and with 0 all do the same.</param>
    /// <returns>The marks.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is less than 1, or a number is not finite.</exception>
    public LoopMark[] Ring(int count, LoopValue radius, double spread)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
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
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is less than 1, or a number is not finite.</exception>
    public LoopMark[] Row(int count, double distance, double delay) => Grid(count, 1, distance, (column, _) => column * delay);

    /// <summary>Puts it in rows and columns, around the middle.</summary>
    /// <param name="columns">The number of columns.</param>
    /// <param name="rows">The number of rows.</param>
    /// <param name="distance">How far it is from one to the next.</param>
    /// <param name="getDelay">Gets how much later than the first one it is, from its column and its row.</param>
    /// <returns>The marks, row by row.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="getDelay"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="columns"/> or <paramref name="rows"/> is less than 1, or a number is not finite.</exception>
    public LoopMark[] Grid(int columns, int rows, double distance, Func<int, int, double> getDelay)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        ArgumentNullException.ThrowIfNull(getDelay);
        if (!double.IsFinite(distance))
        {
            throw new ArgumentOutOfRangeException(nameof(distance), distance, "A distance is a finite number.");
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
