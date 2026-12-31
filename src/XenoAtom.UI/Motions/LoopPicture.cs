// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// A drawing that repeats: some marks, what each of them does while the loop goes round, and how long that takes. A <see cref="Rendering.SpinnerLook"/> is made of one, and
/// <see cref="Rendering.DrawContext.Loop(LoopPicture, RectF64, ThemeColor)"/> draws it in any control.
/// </summary>
/// <remarks>
/// <code>
/// // Twelve petals. The light goes round, and each petal fades until it comes again.
/// var petals = new LoopPicture(
///     TimeSpan.FromSeconds(1.2),
///     LoopMark.Bar(2, 6).Opacity(LoopValue.Flash(.15, 1)).Ring(12, radius: 8));
/// </code>
/// <para>
/// All numbers are units of a grid of 24 x 24 with 0, 0 in its middle, which is made as large as the place. So a line of 2 units is 1.3 wide in a place of 16, and 5.3 in one of 64.
/// </para>
/// <para>The window draws it without the application, so it goes on while a handler works.</para>
/// </remarks>
public sealed class LoopPicture
{
    // Nobody sees a shorter loop move.
    private static readonly TimeSpan s_shortest = TimeSpan.FromMilliseconds(10);

    private readonly LoopMark[] _marks;
    private readonly bool _isStill;

    /// <summary>Initializes a new instance of the <see cref="LoopPicture"/> class.</summary>
    /// <param name="period">How long the loop takes at normal speed.</param>
    /// <param name="marks">The marks, the lowest one first.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="period"/> takes no time.</exception>
    /// <exception cref="ArgumentNullException">A mark is <see langword="null"/>.</exception>
    public LoopPicture(TimeSpan period, params ReadOnlySpan<LoopMark> marks)
    {
        Period = period;
        foreach (var mark in marks)
        {
            ArgumentNullException.ThrowIfNull(mark, nameof(marks));
        }

        _marks = marks.ToArray();
        HasTail = Array.Exists(_marks, static mark => mark.Shape == LoopShape.Tail);
        _isStill = Array.TrueForAll(_marks, static mark => mark.IsStill);
        foreach (var mark in _marks)
        {
            if (mark.GetExtent() is { } extent)
            {
                Extent = Extent is { } others ? RectF64.Union(others, extent) : extent;
            }
        }
    }

    /// <summary>Gets how long the loop takes at normal speed.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is no time above 0.</exception>
    public TimeSpan Period
    {
        get;
        init => field = value > TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A loop takes some time.");
    }

    /// <summary>Gets the marks, the lowest one first.</summary>
    public ReadOnlySpan<LoopMark> Marks => _marks;

    /// <summary>Gets the width of the grid. By default 24. A row of marks can be wider than it is high.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a number above 0.</exception>
    public double Width { get; init => field = VerifySize(value); } = 24;

    /// <summary>Gets the height of the grid. By default 24, which is as high as a line of text.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a number above 0.</exception>
    public double Height { get; init => field = VerifySize(value); } = 24;

    /// <summary>Gets the part of the loop, from 0 to 1, that is seen when the user wants less motion, or when it never runs. With less motion it stands still there, and only fades slowly. By default .25, because at the start of a loop there is often little to see.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not from 0 to 1.</exception>
    public double RestTime
    {
        get;
        init => field = value is >= 0 and <= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A part of a loop is from 0 to 1.");
    } = .25;

    /// <summary>Gets whether it goes in the direction of reading, such as a wave in a row. It is mirrored where the text goes from right to left. What turns goes clockwise everywhere.</summary>
    public bool IsDirectional { get; init; }

    /// <summary>Gets a rectangle around everything that it draws in the whole loop, in units of the grid, or <see langword="null"/> when there is nothing to see. A mark can leave the grid.</summary>
    internal RectF64? Extent { get; }

    /// <summary>Gets whether a mark needs more than a color.</summary>
    internal bool HasTail { get; }

    /// <summary>What the last colors have made of the marks that need more than a color. It is replaced as a whole, because several threads can have an application.</summary>
    internal Rendering.LoopTails? Tails { get; set; }

    /// <summary>Gets how long the loop takes at a speed, or no time when it stands still.</summary>
    internal TimeSpan GetPeriod(double speed)
    {
        var ticks = Period.Ticks / speed;
        return !_isStill && speed > 0 && ticks >= s_shortest.Ticks ? new TimeSpan((long)Math.Min(ticks, long.MaxValue / 4)) : TimeSpan.Zero;
    }

    private static double VerifySize(double value) => value > 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A grid has a size above 0.");
}
