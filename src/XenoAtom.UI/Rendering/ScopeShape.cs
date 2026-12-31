// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// How a scope moves, the same in each skin. The curve is drawn once, at places that count from a fixed moment, and goes to the left with the time. Where it comes in, it is a
/// little behind the values, so that nothing that is seen changes any more.
/// </summary>
internal ref struct ScopeShape : IDisposable
{
    // What a glow reaches beyond the line. A tile has so much of its neighbors, but in a very narrow scope not a multiple of what is seen.
    private const double Reach = 12;

    // The time from a new value to the frame that has it.
    private static readonly TimeSpan s_grace = Motion.Grace.Duration;

    private readonly Scope _control;
    private readonly LiveHistory? _history;
    private readonly RectF64 _plot;
    private readonly TimeSpan _origin;
    private readonly TimeSpan _delay;
    private readonly TimeSpan _now;
    private readonly bool _isStill;
    private readonly bool _isReduced;

    // The time that is at the right side, with the delay.
    private readonly TimeSpan _shown;

    // The width of a second.
    private readonly double _speed;

    // The time that the glow reaches.
    private readonly double _reach;
    private PooledBuffer<CurveCorner> _corners;
    private readonly int _count;

    /// <summary>Reads the values of a scope.</summary>
    /// <param name="control">The scope.</param>
    /// <param name="plot">Where the curve is seen. It comes in at the right side. The time goes to this side in each language, as a curve does.</param>
    public ScopeShape(Scope control, RectF64 plot)
    {
        (_control, _plot, _history) = (control, plot, control.History);
        if (_history is not { } history || !(plot.Width > 0) || !(plot.Height > 0))
        {
            return;
        }

        using var points = new PooledBuffer<HistoryPoint>(history.Capacity);
        var values = points.Span[..control.GetPoints(points.Span, out _now)];
        if (values.IsEmpty)
        {
            return;
        }

        // Without motion, the last value is at the right side, and all goes one step further with the next one.
        _isReduced = control.SystemWindow!.Application!.TracksReducedMotion;
        _shown = _isReduced ? values[^1].Time : _now;
        _isStill = _isReduced || control.IsPaused;
        _delay = _isReduced ? TimeSpan.Zero : HistoryCurve.GetDelay(history) + s_grace;
        _speed = plot.Width / history.Span.TotalSeconds;
        _reach = Math.Min(Reach / _speed, history.Span.TotalSeconds / 2);

        // It stays the same for a long time, so a part of the curve is at the same place in each picture. Too far away, a place would not be exact any more.
        var block = 8 * history.Span.Ticks;
        _origin = new TimeSpan(_now.Ticks / block * block);
        _corners = new PooledBuffer<CurveCorner>(HistoryCurve.GetMaxCount(values.Length));
        _count = HistoryCurve.Create(history, values, _origin, holdsLast: !_isReduced, _corners.Span);

        // It can have left long ago, when nothing was drawn for a while. Then it has no place in the time from the origin on.
        if (_count > 0 && Gone <= _now)
        {
            _count = 0;
        }
    }

    /// <summary>Gets whether there is a curve.</summary>
    public readonly bool HasCurve => _count > 0;

    /// <summary>Gets where the last part of the curve is now that has come in, for a test.</summary>
    internal readonly double Edge => GetOffset(_shown).X + GetX(Corners[^1].Time);

    private readonly ReadOnlySpan<CurveCorner> Corners => _corners.Span[.._count];

    // When the last part of the curve has come in, and when it has gone out at the other side.
    private readonly TimeSpan End => _origin + TimeSpan.FromSeconds(Corners[^1].Time) + _delay + (_isReduced ? _history!.Patience : TimeSpan.Zero);

    private readonly TimeSpan Gone => End + _history!.Span + TimeSpan.FromSeconds(_reach);

    /// <summary>Lets the curve go with the time. What is drawn has the place of <see cref="GetX"/>.</summary>
    public readonly PartScope Move(DrawContext context)
    {
        var away = new PointF64(-1e6, 0);
        if (_control.IsPaused)
        {
            return context.Passing(new WayPoint(TimeSpan.Zero, GetOffset(_shown)));
        }

        return _isStill
            ? context.Passing(new(TimeSpan.Zero, GetOffset(_shown)), new(Gone, GetOffset(_shown)), new(Gone, away))
            : context.Passing(new(_origin, GetOffset(_origin)), new(Gone, GetOffset(Gone)));
    }

    /// <summary>Lets something that is drawn at the upper left corner of the visual be at the front of the curve. In a gap it is nowhere.</summary>
    public readonly PartScope Lead(DrawContext context)
    {
        var corners = Corners;
        var (x, away) = (_plot.Right, new PointF64(-1e6, 0));
        var edge = (_shown - _delay - _origin).TotalSeconds;
        if (_isStill)
        {
            var place = _now < End && TryGetValue(edge, out var value) ? new PointF64(x, GetY(value)) : away;
            return _control.IsPaused || _now >= End ? context.Passing(new WayPoint(TimeSpan.Zero, place)) : context.Passing(new(TimeSpan.Zero, place), new(End, place), new(End, away));
        }

        // From the last corner that has come in already to the end of the curve.
        var first = corners.Length - 1;
        while (first > 0 && corners[first].Time > edge)
        {
            first--;
        }

        using var way = new PooledBuffer<WayPoint>((3 * (corners.Length - first)) + 2);
        var (count, last) = (0, away);
        way.Span[count++] = new WayPoint(GetTime(corners[first].Time), away);
        for (var i = first; i < corners.Length; i++)
        {
            var (time, place) = (GetTime(corners[i].Time), new PointF64(x, GetY(corners[i].Value)));
            if (corners[i].IsStart || i == first)
            {
                if (i > first)
                {
                    way.Span[count++] = new WayPoint(GetTime(corners[i - 1].Time), away);
                }

                way.Span[count++] = new WayPoint(time, away);
            }

            way.Span[count++] = new WayPoint(time, place);
            last = place;
        }

        way.Span[count++] = new WayPoint(GetTime(corners[^1].Time), away);
        return context.Passing(way.Span[..count]);
    }

    /// <summary>Lets the words that there is no signal be seen when nothing is left of the curve.</summary>
    public readonly PartScope Tell(DrawContext context)
    {
        var away = new PointF64(-1e6, 0);
        return !HasCurve ? context.Passing(new WayPoint(TimeSpan.Zero, default))
            : _control.IsPaused ? context.Passing(new WayPoint(TimeSpan.Zero, away))
            : context.Passing(new(Gone, away), new(Gone, default));
    }

    /// <summary>Gets the pieces of the curve that can be seen now or later. Each one is a picture of its own, so only those with something new are drawn again.</summary>
    public readonly (int First, int Last) GetTiles()
    {
        var length = GetTileLength();

        // The glow of a line reaches a little beyond it.
        var left = (_shown - _delay - _origin).TotalSeconds - _history!.Span.TotalSeconds - _reach;

        // The piece in which a line begins has it up to its end, so the first one is where the line at the left side begins.
        var first = FindFrom(left);
        if (first > 0 && !Corners[first].IsStart)
        {
            first--;
        }

        // The round ends of the glow can be in the pieces beside the curve.
        var begin = Corners[first].Time;
        return ((int)Math.Floor((begin < left ? begin : begin - _reach) / length), (int)Math.Floor((Corners[^1].Time + _reach) / length));
    }

    /// <summary>Gets the place of a piece, from the lower edge of the plot on.</summary>
    public readonly RectF64 GetTile(int tile)
    {
        var length = GetTileLength() * _speed;
        return new RectF64(tile * length, _plot.Top - Reach, (tile + 1) * length, _plot.Bottom + Reach);
    }

    /// <summary>Makes the line of a piece. It ends at the corner with which the next one begins.</summary>
    public readonly bool TryCreateLine(int tile, PathBuilder path)
    {
        var length = GetTileLength();
        var (first, last) = (FindFrom(tile * length), FindFrom((tile + 1) * length));
        return first < last && TryCreate(first, last, double.NaN, path);
    }

    /// <summary>Makes the line of a piece and of so much of its neighbors that a wide line or the ground below it has no seam in a clip of <see cref="GetTile"/>.</summary>
    /// <param name="tile">The number of the piece.</param>
    /// <param name="isGround">Whether to make the ground below the line.</param>
    /// <param name="path">Gets the line.</param>
    public readonly bool TryCreateWide(int tile, bool isGround, PathBuilder path)
    {
        var length = GetTileLength();
        return TryCreate(Math.Max(0, FindFrom((tile * length) - _reach) - 1), FindFrom(((tile + 1) * length) + _reach), isGround ? _plot.Bottom : double.NaN, path);
    }

    public void Dispose() => _corners.Dispose();

    /// <summary>Draws the lines of the screen: parts of the range, and parts of the time.</summary>
    public static void DrawGrid(Scope control, DrawContext context, RectF64 plot, ThemeColor color)
    {
        const double Height = 28;
        const double Width = 64;
        if (!(plot.Height > 0) || !(plot.Width > 0))
        {
            return;
        }

        var (bounds, scale) = (context.Bounds, control.SystemWindow!.Scale);
        var (rows, columns) = (Math.Max(1, Math.Round(plot.Height / Height)), Math.Max(1, Math.Round(plot.Width / Width)));
        for (var i = 0; i <= rows; i++)
        {
            context.Fill(RectF64.FromSize(bounds.Left, Visual.Round(plot.Top + (i * plot.Height / rows) - .5, scale), bounds.Width, 1), color);
        }

        for (var i = 0; i < columns; i++)
        {
            context.Fill(RectF64.FromSize(Visual.Round(plot.Right - (i * plot.Width / columns) - .5, scale), bounds.Top, 1, bounds.Height), color);
        }
    }

    private readonly double GetTileLength() => Math.Max(8, _history!.ShownCount / 12) * _history.Interval.TotalSeconds;

    private readonly double GetX(double seconds) => seconds * _speed;

    private readonly double GetY(double value) => _plot.Bottom - (_control.GetFraction(value) * _plot.Height);

    private readonly TimeSpan GetTime(double seconds) => _origin + TimeSpan.FromSeconds(seconds) + _delay;

    private readonly PointF64 GetOffset(TimeSpan time) => new(_plot.Right - GetX((time - _delay - _origin).TotalSeconds), 0);

    /// <summary>Finds the first corner that is not before a time, or the last one.</summary>
    private readonly int FindFrom(double seconds)
    {
        var (low, high) = (0, _count - 1);
        while (low < high)
        {
            var middle = (low + high) / 2;
            (low, high) = Corners[middle].Time < seconds ? (middle + 1, high) : (low, middle);
        }

        return low;
    }

    private readonly bool TryGetValue(double seconds, out double value)
    {
        value = 0;
        var next = FindFrom(seconds);
        var to = Corners[next];
        if (to.Time <= seconds + 1e-9)
        {
            // Without motion, it is at the last corner.
            value = to.Value;
            return to.Time >= seconds - 1e-9;
        }

        if (next == 0 || to.IsStart)
        {
            return false;
        }

        var from = Corners[next - 1];
        value = from.Value + ((to.Value - from.Value) * (seconds - from.Time) / (to.Time - from.Time));
        return true;
    }

    private readonly bool TryCreate(int first, int last, double ground, PathBuilder path)
    {
        path.Clear();
        var writer = new CurveWriter(path, 1 / _control.SystemWindow!.Scale, ground);
        for (var i = first; i <= last; i++)
        {
            writer.Add(new PointF64(GetX(Corners[i].Time), GetY(Corners[i].Value)), Corners[i].IsStart || i == first);
        }

        writer.End();
        return !path.IsEmpty;
    }
}
