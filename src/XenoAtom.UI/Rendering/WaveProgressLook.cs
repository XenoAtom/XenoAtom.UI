// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws progress as a line with waves that travel, and what is left as a straight one. When the work waits, has failed or is done, the water is calm.</summary>
public class WaveProgressLook : ProgressBarLook
{
    /// <summary>Initializes a new instance of the <see cref="WaveProgressLook"/> class.</summary>
    public WaveProgressLook() => (Height, Gap) = (12, 5);

    /// <summary>Gets the width of the line. By default 4.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not greater than 0, or not finite.</exception>
    public double Line
    {
        get;
        init => field = value > 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The line is wider than 0.");
    } = 4;

    /// <summary>Gets the length of a wave. By default 26.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 4, or not finite.</exception>
    public double WaveLength
    {
        get;
        init => field = value >= 4 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A wave is at least 4 long.");
    } = 26;

    /// <inheritdoc/>
    protected override void DrawRest(ProgressBar control, DrawContext context, RectF64 track)
    {
        context.Fill(GetLine(track), Math.Min(Line, track.Height) / 2, RestColor);
    }

    /// <inheritdoc/>
    protected override void DrawFill(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        var line = Math.Min(Line, track.Height);
        if (IsCalm(control))
        {
            context.Fill(GetLine(track), line / 2, color);
            return;
        }

        // A quarter of a sine is a curve with these two points, as parts of a radian and of the height.
        const double X1 = .5123;
        const double X2 = 1.0023;
        var path = Keep(control, static () => new Water()).Path.Clear();
        var (height, middle, radian) = ((track.Height - line) / 2, track.Center.Y, WaveLength / Math.Tau);
        var quarter = WaveLength / 4;
        var x = track.Left - WaveLength;
        path.MoveTo(new PointF64(x, middle));
        for (var sign = 1; x < track.Right + WaveLength; sign = -sign, x += 2 * quarter)
        {
            var top = middle - (sign * height);
            var end = x + (2 * quarter);
            path.CubicTo(new PointF64(x + (X1 * radian), middle - (sign * height * X1)), new PointF64(x + (X2 * radian), top), new PointF64(x + quarter, top));
            path.CubicTo(new PointF64(end - (X2 * radian), top), new PointF64(end - (X1 * radian), middle - (sign * height * X1)), new PointF64(end, middle));
        }

        using (Travel(control, context, WaveLength, Period))
        {
            context.Recorder.Stroke(path, new Stroke(line) { Join = LineJoin.Round }, context.GetColor(color), context.Transform);
        }
    }

    /// <inheritdoc/>
    private protected override double Inset => Line / 2;

    // Then its ends always have the same place on the waves.
    private protected override bool RunsWithPiece => true;

    /// <inheritdoc/>
    private protected override void DrawRoundEnd(ProgressBar control, DrawContext context, RectF64 track, double x, double? shift, ThemeColor color)
    {
        var line = Math.Min(Line, track.Height);
        var (height, wave) = ((track.Height - line) / 2, (x + (shift ?? 0) - track.Left) / WaveLength);
        if (!IsCalm(control) && IsAtWork(control) && !control.SystemWindow!.Application!.TracksReducedMotion)
        {
            // A dot that goes up and down as the line does at this place.
            var period = Period / ProgressShape.GetSpeed(control) / context.MotionSpeed;
            var sign = control.IsRightToLeft ? -1 : 1;
            var start = sign * (((x - track.Left) / WaveLength) - .25) * period;
            context.Loop(Keep(control, static () => new Water()).GetEnd(line, height, Period), RectF64.FromSize(x - (line / 2), track.Top, line, track.Height), color, ProgressShape.GetSpeed(control), start, rest: double.NaN, shift is null ? 0 : sign / WaveLength);
            return;
        }

        // The waves stand still: in the middle of their way when the user wants less motion, and otherwise at its start.
        var turn = IsCalm(control) ? 0 : height * Math.Sin(Math.Tau * (wave - (IsAtWork(control) ? .5 : 0)));
        context.Fill(RectF64.FromSize(x - (line / 2), track.Center.Y - turn - (line / 2), line, line), line / 2, color);
    }

    private TimeSpan Period => TimeSpan.FromMilliseconds(WaveLength * 40);

    private static bool IsCalm(ProgressBar control) => control.IsPaused || control.IsFailed || control.Done == 1;

    /// <inheritdoc/>
    protected override void DrawSecond(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color) => context.Fill(GetLine(track), Math.Min(Line, track.Height) / 2, color);

    private RectF64 GetLine(RectF64 track)
    {
        var line = Math.Min(Line, track.Height);
        return RectF64.FromSize(track.Left, track.Center.Y - (line / 2), track.Width, line);
    }

    /// <summary>What is kept for a bar: the memory for the line, and the dot at its ends.</summary>
    private sealed class Water
    {
        private (double Line, double Height, TimeSpan Period) _key;
        private LoopPicture? _end;

        public PathBuilder Path { get; } = new();

        public LoopPicture GetEnd(double line, double height, TimeSpan period)
        {
            if (_end is null || _key != (line, height, period))
            {
                _key = (line, height, period);
                _end = new LoopPicture(period, LoopMark.Dot(line).Y(LoopValue.Wave(-height, height))) { Width = line, Height = line + (2 * height) };
            }

            return _end;
        }
    }
}
