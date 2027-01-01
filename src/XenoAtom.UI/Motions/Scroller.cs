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

    // The last place, and the value of the property then. A calculated one can be beyond the end or between two pixels.
    private PointF64 _known;
    private PointF64 _read;

    // Where the window thread sends the content, as far as this thread knows.
    private PointF64 _told;

    // Where the offsets count from, see SceneScroll.Origin.
    private SizeF64 _origin;

    // The window thread has scrolled, and the app wants it back.
    private bool _isRefused;

    public Scroller(Window window, ScrollViewer viewer)
    {
        (_window, _viewer) = (window, viewer);

        // Only an application that has a scroll viewer contains the code for the wheel and the fingers.
        window.CreateScrollInput ??= static (ui, view, clock) => new ScrollInput(ui, view, clock);
    }

    public override int Order => Phase.Record.GetOrder(_viewer.Depth);

    public ScrollViewer Viewer => _viewer;

    /// <summary>Gets how often the user has scrolled the content. It only tells that somebody did, so it can begin again after the largest number.</summary>
    public int UserScrolls { get; private set; }

    /// <summary>Gets what scrolls.</summary>
    public Visual? Content => _viewer.UntrackedContent;

    /// <summary>Gets the place in the scroll viewer in which the content is seen.</summary>
    public RectF64 Viewport => _viewer.Viewport;

    /// <summary>Gets in which directions the content goes. One of a grid lets only its cells go to the side, or in both directions.</summary>
    public SizeF64 ContentFactor => _viewer.FixedExtent is not null ? default : new(_viewer.GetWidthAcross is null ? 1 : 0, 1);

    /// <summary>Gets the scroll viewer for a scene.</summary>
    public ref readonly SceneScroll Scroll => ref _scroll;

    /// <summary>Gets whether no way is seen, however long somebody wants it to take.</summary>
    private bool IsAtOnce => _window.Application is { } application && (application.IsStill || application.HasReducedMotion);

    public override string ToString() => $"Scroll {_viewer}";

    /// <summary>Gets how far the content is moved when it is at an offset.</summary>
    public SizeF64 GetShift(PointF64 offset) => new(_viewer.Bind.IsRightToLeft.Peek() ? offset.X : -offset.X, -offset.Y);

    /// <summary>Gets how far the content is moved in the layout, also when the offset of the app is beyond the end. A run that calls this runs again when it changes.</summary>
    public SizeF64 GetShift() => GetShift(GetOffset(_viewer.Offset, _viewer.MaxOffset, _window.Scale));

    /// <summary>Gets the same without a dependency of the current run.</summary>
    public SizeF64 PeekShift()
    {
        using var untracked = Untracked();
        return GetShift();
    }

    /// <summary>Gets how far the content is moved in the last scene when it has arrived. The app can have written another offset since then.</summary>
    public SizeF64 ShiftInScene => _scroll.Number == 0 ? PeekShift() : GetShift(Move(_scroll.Target, _scroll.Origin));

    /// <summary>Gets how far the content is moved in the last frame that the user has seen.</summary>
    /// <param name="clock">The time of that frame.</param>
    /// <param name="isElastic">Whether it can be beyond its end. What stands at something in the content does not go there.</param>
    public SizeF64 GetSeenShift(MotionClock clock, bool isElastic)
        => clock.Scrolls.IndexOf(_viewer.Number) is >= 0 and var index ? GetShift(Move(clock.Scrolls.GetSeenOffsetOfMade(index, clock.Time, isElastic), clock.Scrolls[index].Origin)) : ShiftInScene;

    /// <summary>
    /// Gets the offset of the content now, when it is on its way to where it goes. Otherwise it is where it goes, also when no frame has shown this yet. A list makes its rows there. The current run
    /// does not hear of a change.
    /// </summary>
    public PointF64 GetOffsetOnWay()
    {
        using var untracked = Untracked();
        var (offset, max) = (_viewer.Offset, _viewer.MaxOffset);
        var target = GetOffset(offset, max, _window.Scale);
        if (_scroll.Number == 0)
        {
            return target;
        }

        var isNew = target != GetOffset(_known, max, _window.Scale);
        if (isNew && (IsAtOnce || _viewer.PeekMotion(offset) == Motion.None))
        {
            return target;
        }

        _window.Motions.LookAt(_viewer);
        var clock = _window.Motions.Clock;
        if (clock.Scrolls.IndexOf(_viewer.Number) is not (>= 0 and var index) || (!isNew && clock.Scrolls[index].Version != _scroll.Version && _scroll.Duration == TimeSpan.Zero))
        {
            return target;
        }

        return ScrollPlaces.Clamp(Move(clock.Scrolls.GetSeenOffset(index, clock.Time, isElastic: false), clock.Scrolls[index].Origin), max);
    }

    /// <summary>The content is another one, and begins at its start. The window thread forgets it, and gets it anew.</summary>
    public void Renew()
    {
        _scroll = default;
        if (!_viewer.Bind.Offset.IsBound)
        {
            _viewer.Offset = default;
        }

        Invalidate();
    }

    /// <summary>Lets all offsets count from another place, see <see cref="ScrollViewer.MoveOrigin"/>.</summary>
    public void MoveOrigin(SizeF64 by, PointF64 old, PointF64 next)
    {
        _origin += by;

        // An offset of the app that is newer than what is known here stays newer.
        _read = old == _read ? next : _read;
        _known = new PointF64(_known.X == old.X ? next.X : _known.X + by.Width, _known.Y == old.Y ? next.Y : _known.Y + by.Height);
        Invalidate();
    }

    /// <summary>Gets an offset that has counted from another place. When it is the same place, it is exactly the same offset.</summary>
    private PointF64 Move(PointF64 offset, SizeF64 origin) => offset + (_origin - origin);

    /// <summary>Gets the offset between the ends of the content, without a dependency of the current run.</summary>
    public PointF64 PeekOffset()
    {
        using var untracked = Untracked();
        return GetOffset(_viewer.Offset, _viewer.MaxOffset, _window.Scale);
    }

    /// <summary>Hears from the window thread where the user has scrolled the content.</summary>
    public void OnScrolled(in ToldScroll scroll)
    {
        var binding = _viewer.Bind.Offset;
        if (scroll.Version != _viewer.ScrollVersion)
        {
            // The window thread hears of something newer.
            return;
        }

        _scroll = _scroll with { Heard = scroll.Serial };
        if (binding.Peek() != _read || !_viewer.CanWriteOffset)
        {
            // The app has written something newer, or calculates it. So the content goes to there.
            _isRefused = true;
            Invalidate();
            return;
        }

        // The content can have become smaller meanwhile.
        _told = scroll.Offset;

        // Who scrolls to the start wants to see what is there now.
        var moved = Move(scroll.Offset, scroll.Origin);
        var offset = new PointF64(scroll.Offset.X > 0 ? moved.X : scroll.Offset.X, scroll.Offset.Y > 0 ? moved.Y : scroll.Offset.Y);
        _known = _read = ScrollPlaces.Clamp(offset, _viewer.PeekMaxOffset());
        _viewer.Offset = _known;
        UserScrolls = unchecked(UserScrolls + 1);
        _viewer.MarkUsed();
        _window.OnScrolled(_viewer);
    }

    /// <summary>Scrolls as little as necessary to show a part of the content.</summary>
    /// <param name="part">The part, in the scroll viewer when nothing is scrolled.</param>
    /// <param name="room">The room around it.</param>
    /// <param name="covered">How much of the viewport is covered at the top, see <see cref="Visual.GetCovered"/>. The part comes below it.</param>
    /// <param name="motion">How long it takes.</param>
    /// <param name="viewport">Where the part has to be then.</param>
    /// <param name="factor">0 for a direction in which it cannot be scrolled, otherwise 1.</param>
    /// <returns>How far the content is moved then.</returns>
    public SizeF64 ScrollTo(RectF64 part, double room, double covered, Motion motion, RectF64 viewport, SizeF64 factor)
    {
        using var untracked = Untracked();
        var (max, offset) = (_viewer.MaxOffset, _viewer.Offset);
        var x = factor.Width == 0 ? offset.X : _viewer.IsRightToLeft
            ? Find(viewport.Right - part.Right, viewport.Right - part.Left, offset.X, viewport.Width, max.X)
            : Find(part.Left - viewport.Left, part.Right - viewport.Left, offset.X, viewport.Width, max.X);
        var wanted = new PointF64(x, factor.Height == 0 ? offset.Y : Find(part.Top - viewport.Top - covered, part.Bottom - viewport.Top, offset.Y, viewport.Height, max.Y));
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
            // The window thread forgets it, and gets it anew. What it still tells of the old one is ignored then.
            _scroll = default;
            return;
        }

        var (extent, viewport, scale) = (_viewer.Extent, _viewer.Viewport.Size, _window.Scale);
        var max = _viewer.MaxOffset;
        var offset = _viewer.Offset;
        var wanted = GetOffset(offset, max, scale);
        var application = _window.Application!;
        var (speed, isAtOnce) = (application.MotionSpeed, IsAtOnce);
        var duration = _scroll.Duration;

        // It is for this write only, also when that changes nothing.
        var motion = _viewer.TakeMotion(offset);
        if (_isRefused || _scroll.Number == 0 || wanted != GetOffset(_known, max, scale))
        {
            _viewer.ScrollVersion++;
            _window.OnScrolled(_viewer);

            // Nobody can see the way in a window that is hidden.
            duration = _window.IsHidden || _window.Motions.IsUnseen ? TimeSpan.Zero : motion.GetDuration(speed);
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
            Heard = _scroll.Heard,
            Target = wanted,
            Origin = _origin,
            Rows = _viewer.MadeRows,
            Columns = _viewer.MadeColumns,
            Duration = isAtOnce ? TimeSpan.Zero : duration,
            Viewport = viewport,
            Max = max,
            IsRightToLeft = _viewer.IsRightToLeft,
            Step = _viewer.Step,
            StepDuration = application.ControlMotions.Scroll.GetDuration(speed),
            ReturnDuration = application.HasReducedMotion ? TimeSpan.Zero : Motion.Eighth.GetDuration(speed),
            Scale = scale,
            Horizontal = _viewer.HorizontalBar?.GetSceneBar(viewport.Width, extent.Width) ?? default,
            Vertical = _viewer.VerticalBar?.GetSceneBar(viewport.Height, extent.Height) ?? default,
        };

        // The window thread knows the target when it was the one that has told it.
        if (wanted != _told || scroll with { Target = default } != _scroll with { Target = default })
        {
            _window.InvalidateScene();
        }

        (_scroll, _told) = (scroll, wanted);
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => _window.Queue.Enqueue(this, invalidation);

    /// <summary>Gets an offset of the app between the ends and at a whole pixel. What is no number stays where it was.</summary>
    private PointF64 GetOffset(PointF64 value, PointF64 max, double scale) => new(GetOffset(value.X, _known.X, max.X, scale), GetOffset(value.Y, _known.Y, max.Y, scale));

    private static double GetOffset(double value, double known, double max, double scale)
        => double.IsNaN(value) ? Math.Min(known, max) : Math.Min(Visual.Round(Math.Clamp(value, 0, max), scale), max);
}
