// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.Collections;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Scenes;

/// <summary>
/// A recorded picture and the places in it that take the pointer. After it is recorded nobody changes it, so the window thread can read it. Its
/// memory is used again when no group and no scene has it any more. Only the UI thread counts them.
/// </summary>
internal sealed class Segment(SegmentPool pool)
{
    private int _uses;

    public PictureRecorder Recorder { get; } = new();

    /// <summary>The places in the order in which they are drawn: the last one is on top.</summary>
    public UnsafeList<PointerArea> Areas = new();

    private SceneFigure _figure;

    /// <summary>Gets what the window thread draws for each frame. A segment with a figure has nothing else.</summary>
    public ref readonly SceneFigure Figure => ref _figure;

    /// <summary>Gets or sets the most bytes that it has held. Its memory has room for them. Only the pool sets it.</summary>
    public long Room { get; set; }

    /// <summary>Gets the bytes of the picture and its places.</summary>
    public long RecordedBytes => Recorder.RecordedBytes + ((long)Unsafe.SizeOf<PointerArea>() * Areas.Count);

    public void AddUse() => _uses++;

    /// <summary>Gives this empty segment a figure.</summary>
    public void SetFigure(in SceneFigure figure)
    {
        (figure.Look as CountedLook)?.AddUse();
        _figure = figure;
    }

    /// <summary>Gets whether another segment has the same picture and the same places.</summary>
    public bool HasSameContent(Segment other) => Areas.AsSpan().SequenceEqual(other.Areas.AsSpan()) && Figure.Equals(other.Figure) && Recorder.HasSameContent(other.Recorder);

    /// <summary>Copies the content of another segment into this empty one.</summary>
    public void CopyFrom(Segment other)
    {
        SetFigure(other.Figure);
        Recorder.Draw(other.Recorder, Matrix3x2F64.Identity);
        foreach (ref readonly var area in other.Areas.AsSpan())
        {
            Areas.Add(area);
        }
    }

    /// <summary>Gets a rectangle outside of which the picture draws nothing.</summary>
    public RectF64 GetBounds()
    {
        // Text can be drawn a little outside of its bounds.
        const double room = 4;
        if (Figure.Painter is { } painter)
        {
            return painter.GetBounds(Figure);
        }

        if (Recorder.IsEmpty)
        {
            return default;
        }

        // An erase has no bounds.
        return Recorder.Bounds is { IsEmpty: false } bounds
            ? bounds.Inflate(room)
            : new RectF64(double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity);
    }

    public void Release()
    {
        if (--_uses == 0)
        {
            var used = RecordedBytes;
            Recorder.Clear();
            Areas.Clear();
            (_figure.Look as CountedLook)?.Release();
            _figure = default;
            pool.Return(this, used);
        }
    }
}

/// <summary>A place that takes the pointer.</summary>
/// <param name="Bounds">The place in the picture.</param>
/// <param name="Visual">The number of the visual.</param>
/// <param name="Part">What it is for the window system, or <see langword="null"/> for something that only lies over the window.</param>
/// <param name="TakesScroll">Whether the visual, or one around it, wants the wheel itself.</param>
internal readonly record struct PointerArea(RectF64 Bounds, int Visual, WindowPart? Part = WindowPart.Content, bool TakesScroll = false)
{
    // A finger does not hit something smaller.
    private const double FingerSize = 44;

    /// <summary>Gets the radius of the corners, in which the pointer finds what is behind.</summary>
    public double Radius { get; init; }

    /// <summary>Gets the directions in which a finger moves the visual, or one around it, and does not scroll.</summary>
    public DragDirections Drags { get; init; }

    /// <summary>Gets whether it is the shade of a dialog. The buttons of the window are used through it.</summary>
    public bool IsShade { get; init; }

    /// <summary>Gets whether it can have the keyboard. A finger finds it also beside its bounds when it is small.</summary>
    public bool IsControl { get; init; }

    public bool Contains(PointF64 position)
    {
        if (!Bounds.Contains(position))
        {
            return false;
        }

        var radius = Math.Min(Radius, Math.Min(Bounds.Width, Bounds.Height) / 2);
        var x = Math.Max(0, Math.Max(Bounds.Left + radius - position.X, position.X - (Bounds.Right - radius)));
        var y = Math.Max(0, Math.Max(Bounds.Top + radius - position.Y, position.Y - (Bounds.Bottom - radius)));
        return x == 0 || y == 0 || x * x + y * y <= radius * radius;
    }

    /// <summary>Gets whether a finger beside it means it.</summary>
    /// <param name="position">The place of the finger.</param>
    /// <param name="distance">How far it is from the bounds.</param>
    public bool IsNear(PointF64 position, out double distance)
    {
        var x = Math.Max(0, Math.Max(Bounds.Left - position.X, position.X - Bounds.Right));
        var y = Math.Max(0, Math.Max(Bounds.Top - position.Y, position.Y - Bounds.Bottom));
        distance = Math.Sqrt(x * x + y * y);
        return IsControl && x <= Math.Max(0, (FingerSize - Bounds.Width) / 2) && y <= Math.Max(0, (FingerSize - Bounds.Height) / 2);
    }
}
