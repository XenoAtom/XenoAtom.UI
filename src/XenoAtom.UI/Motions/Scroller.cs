// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>
/// The side of a <see cref="ScrollViewer"/> on the UI thread. It tells the window thread how far the content can go, and where the app wants it. The window
/// thread tells where the user has scrolled it. An offset from before a write of the app is ignored.
/// </summary>
internal sealed class Scroller(Window window, ScrollViewer viewer) : Run
{
    private SceneScroll _scroll;

    // The last offset that both threads know. Another one was written by the app.
    private PointF64 _known;

    public override int Order => Phase.Record.GetOrder(viewer.Depth);

    /// <summary>Gets what scrolls.</summary>
    public Visual? Content => viewer.UntrackedContent;

    /// <summary>Gets the place in the scroll viewer in which the content is seen.</summary>
    public RectF64 Viewport => viewer.Viewport;

    /// <summary>Gets the scroll viewer for a scene.</summary>
    public ref readonly SceneScroll Scroll => ref _scroll;

    public override string ToString() => $"Scroll {viewer}";

    /// <summary>Gets how far the content is moved when it is at an offset.</summary>
    public SizeF64 GetShift(PointF64 offset) => new(viewer.Bind.IsRightToLeft.Peek() ? offset.X : -offset.X, -offset.Y);

    /// <summary>Gets how far the content is moved in the layout. A run that calls this runs again when it changes.</summary>
    public SizeF64 GetShift() => GetShift(viewer.Offset);

    /// <summary>Gets the same without a dependency of the current run.</summary>
    public SizeF64 PeekShift() => GetShift(viewer.Bind.Offset.Peek());

    /// <summary>Gets how far the content is moved in the last frame that the user has seen.</summary>
    public SizeF64 GetSeenShift(MotionClock clock) => GetShift(clock.Scrolls.IndexOf(viewer.Number) < 0 ? viewer.Bind.Offset.Peek() : clock.Scrolls.GetOffset(_scroll, clock.Time, out _));

    /// <summary>Hears from the window thread where the user has scrolled the content.</summary>
    /// <param name="version">The last write of the app that it knew.</param>
    /// <param name="offset">Where the content goes.</param>
    public void OnScrolled(long version, PointF64 offset)
    {
        var binding = viewer.Bind.Offset;
        if (version != viewer.ScrollVersion || binding.Peek() != _known)
        {
            // The app has written something newer.
            return;
        }

        _known = offset;
        if (!viewer.CanWriteOffset)
        {
            // The app calculates it, so the content goes back to there.
            Invalidate();
            return;
        }

        viewer.Offset = offset;
        window.OnScrolled();
    }

    /// <summary>Scrolls as little as necessary to show a part of the content.</summary>
    /// <param name="part">The part, in the scroll viewer when nothing is scrolled.</param>
    /// <param name="room">The room around it.</param>
    /// <param name="motion">How long it takes.</param>
    /// <returns>How far the content is moved then.</returns>
    public SizeF64 ScrollTo(RectF64 part, double room, Motion motion)
    {
        using var untracked = Untracked();
        var (viewport, max, offset) = (viewer.Viewport, viewer.MaxOffset, viewer.Offset);
        var x = viewer.IsRightToLeft
            ? Find(viewport.Right - part.Right, viewport.Right - part.Left, offset.X, viewport.Width, max.X)
            : Find(part.Left - viewport.Left, part.Right - viewport.Left, offset.X, viewport.Width, max.X);
        var wanted = new PointF64(x, Find(part.Top - viewport.Top, part.Bottom - viewport.Top, offset.Y, viewport.Height, max.Y));
        if (wanted != offset && viewer.CanWriteOffset)
        {
            viewer.ScrollTo(wanted, motion);
            offset = wanted;
        }

        return GetShift(offset);

        double Find(double start, double end, double now, double length, double last)
        {
            // The start of something that is longer than the viewport counts more than its end.
            var first = Math.Max(end + room - length, now);
            return Math.Clamp(Math.Min(first, start - Math.Min(room, Math.Max(0, (length - (end - start)) / 2))), 0, last);
        }
    }

    protected override void Execute()
    {
        // What nobody sees does not have to be up to date.
        if (!viewer.IsEffectivelyVisible)
        {
            return;
        }

        var (extent, viewport, scale) = (viewer.Extent, viewer.Viewport.Size, window.Scale);
        var max = viewer.MaxOffset;
        var offset = viewer.Offset;
        var wanted = new PointF64(GetOffset(offset.X, _known.X, max.X, scale), GetOffset(offset.Y, _known.Y, max.Y, scale));
        var theme = viewer.Scope!.Theme;
        var isReduced = window.Application!.SystemSettings.HasReducedMotion == true;
        var duration = _scroll.Duration;
        if (offset != _known || _scroll.Number == 0)
        {
            viewer.ScrollVersion++;
            window.OnScrolled();
            duration = isReduced ? TimeSpan.Zero : viewer.TakeMotion().GetDuration(theme.Tempo);
        }

        _known = wanted;
        if (offset != wanted && viewer.CanWriteOffset)
        {
            viewer.Offset = wanted;
        }

        var scroll = new SceneScroll
        {
            Number = window.GetNumber(viewer),
            Version = viewer.ScrollVersion,
            Target = wanted,
            Duration = duration,
            Viewport = viewport,
            Max = max,
            IsRightToLeft = viewer.IsRightToLeft,
            Step = viewer.Step,
            StepDuration = isReduced ? TimeSpan.Zero : Motion.Eighth.GetDuration(theme.Tempo),
            Scale = scale,
            Horizontal = viewer.HorizontalBar?.GetSceneBar(viewport.Width, extent.Width) ?? default,
            Vertical = viewer.VerticalBar?.GetSceneBar(viewport.Height, extent.Height) ?? default,
        };

        // The window thread knows the target when it was the one that has told it.
        if (scroll with { Target = default } != _scroll with { Target = default })
        {
            window.InvalidateScene();
        }

        _scroll = scroll;
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => window.Queue.Enqueue(this, invalidation);

    /// <summary>Gets an offset between the ends and at a whole pixel.</summary>
    private static double GetOffset(double value, double known, double max, double scale)
        => double.IsNaN(value) ? Math.Min(known, max) : Math.Min(Visual.Round(Math.Clamp(value, 0, max), scale), max);
}
