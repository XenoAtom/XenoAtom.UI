// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>
/// How a visual goes with a <see cref="Controls.ScrollViewer"/>. Its content goes with it in both directions. In a grid the content only goes up and down, and strips of cells, which can be
/// anywhere, only to the side.
/// </summary>
/// <param name="scroller">What scrolls.</param>
/// <param name="factor">1 for a direction in which the visual goes with it, otherwise 0.</param>
/// <param name="viewport">Where the visual is seen, in the one around it, or <see langword="null"/> for the content.</param>
internal readonly struct ScrollLink(Scroller scroller, SizeF64 factor, RectF64? viewport)
{
    public Scroller Scroller => scroller;

    /// <summary>Gets 1 for a direction in which the visual goes with it, otherwise 0.</summary>
    public SizeF64 Factor => factor;

    /// <summary>Gets whether the visual is the content of the scroll viewer.</summary>
    public bool IsContent => viewport is null;

    /// <summary>Gets the place in the visual around in which this one is seen.</summary>
    public RectF64 Viewport => viewport ?? scroller.Viewport;

    /// <inheritdoc cref="Scroller.GetShift()"/>
    public SizeF64 GetShift() => Limit(scroller.GetShift());

    /// <inheritdoc cref="Scroller.GetShift(PointF64)"/>
    public SizeF64 GetShift(PointF64 offset) => Limit(scroller.GetShift(offset));

    /// <inheritdoc cref="Scroller.PeekShift"/>
    public SizeF64 PeekShift() => Limit(scroller.PeekShift());

    /// <summary>Gets how far the visual is moved in the last frame that the user has seen.</summary>
    public SizeF64 GetSeenShift(MotionClock clock) => Limit(scroller.GetSeenShift(clock, isElastic: IsContent));

    /// <summary>Scrolls as little as necessary to show a part of the visual, in the directions in which it goes.</summary>
    /// <param name="part">The part, in the visual around when nothing is scrolled.</param>
    /// <param name="room">The room around it.</param>
    /// <param name="covered">How much is covered at the top, see <see cref="Visual.GetCovered"/>.</param>
    /// <param name="motion">How long it takes.</param>
    /// <returns>How far the visual is moved then.</returns>
    public SizeF64 ScrollTo(RectF64 part, double room, double covered, Motion motion) => Limit(scroller.ScrollTo(part, room, covered, motion, Viewport, factor));

    private SizeF64 Limit(SizeF64 shift) => new(shift.Width * factor.Width, shift.Height * factor.Height);
}
