// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;
using XenoAtom.UI.Hosting;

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

    public void AddUse() => _uses++;

    /// <summary>Gets a rectangle outside of which the picture draws nothing.</summary>
    public RectF64 GetBounds()
    {
        // Text can be drawn a little outside of its bounds.
        const double room = 4;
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
            Recorder.Clear();
            Areas.Clear();
            pool.Return(this);
        }
    }
}

/// <summary>A place that takes the pointer.</summary>
/// <param name="Bounds">The place in the picture.</param>
/// <param name="Visual">The number of the visual.</param>
/// <param name="Part">What it is for the window system, or <see langword="null"/> for something that only lies over the window.</param>
/// <param name="TakesScroll">Whether the visual, or one around it, wants the wheel itself.</param>
internal readonly record struct PointerArea(RectF64 Bounds, int Visual, WindowPart? Part = WindowPart.Content, bool TakesScroll = false);
