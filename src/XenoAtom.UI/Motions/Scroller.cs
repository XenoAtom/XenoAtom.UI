// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>
/// The side of a <see cref="ScrollViewer"/> on the UI thread. It tells the window thread how far the content can go, and where the app wants it. The window
/// thread tells where the user has scrolled it. An offset from before a write of the app is ignored.
/// </summary>
internal sealed class Scroller : Run
{
    private readonly Window _window;
    private readonly ScrollViewer _viewer;
    private SceneScroll _scroll;

    // The last place that both threads know, and the value of the property then. A calculated one can be beyond the end or between two pixels.
    private PointF64 _known;
    private PointF64 _read;

    // The window thread has scrolled, and the app wants it back.
    private bool _isRefused;

    public Scroller(Window window, ScrollViewer viewer)
    {
        (_window, _viewer) = (window, viewer);

        // Only an application that has a scroll viewer contains the code for the wheel and the fingers.
        window.CreateScrollInput ??= static (ui, view, clock) => new ScrollInput(ui, view, clock);
    }

    public override int Order => Phase.Record.GetOrder(_viewer.Depth);

    /// <summary>Gets what scrolls.</summary>
    public Visual? Content => _viewer.UntrackedContent;

    /// <summary>Gets the place in the scroll viewer in which the content is seen.</summary>
    public RectF64 Viewport => _viewer.Viewport;

    /// <summary>Gets the scroll viewer for a scene.</summary>
    public ref readonly SceneScroll Scroll => ref _scroll;

    public override string ToString() => $"Scroll {_viewer}";

    /// <summary>Gets how far the content is moved when it is at an offset.</summary>
    public SizeF64 GetShift(PointF64 offset) => new(_viewer.Bind.IsRightToLeft.Peek() ? offset.X : -offset.X, -offset.Y);

    /// <summary>Gets how far the content is moved in the layout. A run that calls this runs again when it changes.</summary>
    public SizeF64 GetShift() => GetShift(_viewer.Offset);

    /// <summary>Gets the same without a dependency of the current run.</summary>
    public SizeF64 PeekShift() => GetShift(_viewer.Bind.Offset.Peek());

    /// <summary>Gets how far the content is moved in the last frame that the user has seen.</summary>
    /// <param name="clock">The time of that frame.</param>
    /// <param name="isElastic">Whether it can be beyond its end. What stands at something in the content does not go there.</param>
    public SizeF64 GetSeenShift(MotionClock clock, bool isElastic)
        => GetShift(clock.Scrolls.IndexOf(_viewer.Number) is >= 0 and var index ? clock.Scrolls.GetSeenOffset(index, clock.Time, isElastic) : _viewer.Bind.Offset.Peek());

    /// <summary>Hears from the window thread where the user has scrolled the content.</summary>
    /// <param name="version">The last write of the app that it knew.</param>
    /// <param name="offset">Where the content goes.</param>
    public void OnScrolled(long version, PointF64 offset)
    {
        var binding = _viewer.Bind.Offset;
        if (version != _viewer.ScrollVersion)
        {
            // The window thread hears of something newer.
            return;
        }

        if (binding.Peek() != _read || !_viewer.CanWriteOffset)
        {
            // The app has written something newer, or calculates it. So the content goes to there.
            _isRefused = true;
            Invalidate();
            return;
        }

        // The content can have become smaller meanwhile.
        _known = _read = ScrollPlaces.Clamp(offset, _viewer.PeekMaxOffset());
        _viewer.Offset = _known;
        _window.OnScrolled();
    }

    /// <summary>Scrolls as little as necessary to show a part of the content.</summary>
    /// <param name="part">The part, in the scroll viewer when nothing is scrolled.</param>
    /// <param name="room">The room around it.</param>
    /// <param name="motion">How long it takes.</param>
    /// <returns>How far the content is moved then.</returns>
    public SizeF64 ScrollTo(RectF64 part, double room, Motion motion)
    {
        using var untracked = Untracked();
        var (viewport, max, offset) = (_viewer.Viewport, _viewer.MaxOffset, _viewer.Offset);
        var x = _viewer.IsRightToLeft
            ? Find(viewport.Right - part.Right, viewport.Right - part.Left, offset.X, viewport.Width, max.X)
            : Find(part.Left - viewport.Left, part.Right - viewport.Left, offset.X, viewport.Width, max.X);
        var wanted = new PointF64(x, Find(part.Top - viewport.Top, part.Bottom - viewport.Top, offset.Y, viewport.Height, max.Y));
        if (wanted != offset && _viewer.CanWriteOffset)
        {
            _viewer.ScrollTo(wanted, motion);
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
        if (!_viewer.IsEffectivelyVisible)
        {
            return;
        }

        var (extent, viewport, scale) = (_viewer.Extent, _viewer.Viewport.Size, _window.Scale);
        var max = _viewer.MaxOffset;
        var offset = _viewer.Offset;
        var wanted = new PointF64(GetOffset(offset.X, _known.X, max.X, scale), GetOffset(offset.Y, _known.Y, max.Y, scale));
        var theme = _viewer.Scope!.Theme;
        var isReduced = _window.Application!.SystemSettings.HasReducedMotion == true;
        var duration = _scroll.Duration;
        if (_isRefused || _scroll.Number == 0 || wanted != new PointF64(GetOffset(_known.X, 0, max.X, scale), GetOffset(_known.Y, 0, max.Y, scale)))
        {
            _viewer.ScrollVersion++;
            _window.OnScrolled();
            var motion = _viewer.TakeMotion(offset);

            // Nobody can see the way in a window that is hidden.
            duration = isReduced || _window.IsHidden || _window.Motions.IsUnseen ? TimeSpan.Zero : motion.GetDuration(theme.Tempo);
        }

        (_known, _read, _isRefused) = (wanted, offset, false);
        if (offset != wanted && _viewer.CanWriteOffset)
        {
            _viewer.Offset = _read = wanted;
        }

        var scroll = new SceneScroll
        {
            Number = _window.GetNumber(_viewer),
            IsEnabled = _viewer.IsEffectivelyEnabled,
            Version = _viewer.ScrollVersion,
            Target = wanted,
            Duration = duration,
            Viewport = viewport,
            Max = max,
            IsRightToLeft = _viewer.IsRightToLeft,
            Step = _viewer.Step,
            StepDuration = isReduced ? TimeSpan.Zero : Motion.Eighth.GetDuration(theme.Tempo),
            Scale = scale,
            Horizontal = _viewer.HorizontalBar?.GetSceneBar(viewport.Width, extent.Width) ?? default,
            Vertical = _viewer.VerticalBar?.GetSceneBar(viewport.Height, extent.Height) ?? default,
        };

        // The window thread knows the target when it was the one that has told it.
        if (scroll with { Target = default } != _scroll with { Target = default })
        {
            _window.InvalidateScene();
        }

        _scroll = scroll;
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => _window.Queue.Enqueue(this, invalidation);

    /// <summary>Gets an offset between the ends and at a whole pixel.</summary>
    private static double GetOffset(double value, double known, double max, double scale)
        => double.IsNaN(value) ? Math.Min(known, max) : Math.Min(Visual.Round(Math.Clamp(value, 0, max), scale), max);
}
