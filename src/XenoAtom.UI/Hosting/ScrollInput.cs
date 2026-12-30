// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Hosting;

/// <summary>What the wheel, fingers and the thumbs of scroll bars do on the window thread. It asks the application nothing, so a scroll goes on while that works.</summary>
internal sealed class ScrollInput(UILoop ui, WindowView view, MotionClock clock) : PointerFilter
{
    // More scroll viewers within each other do not scroll with one event.
    private const int MaxDepth = 8;

    // How far a finger goes before it scrolls and does not press.
    private const double PanDistance = 8;

    // How the speed of a finger that has left becomes less: after this time a third of it is left.
    private const double GlideTime = .325;

    // Slower than this, in units per second, a finger has stopped before it left.
    private const double MinSpeed = 50;

    // A wheel that rests for so long begins a new gesture, which can choose another scroll viewer.
    private static readonly TimeSpan s_pause = TimeSpan.FromMilliseconds(400);

    // The scroll viewer of the gesture of a wheel or a touch pad, or 0.
    private int _wheeled;
    private TimeSpan _lastWheel;

    // The scroll viewer whose thumb the user drags, or 0.
    private int _dragged;
    private (PointerKind Kind, long Id) _dragPointer;
    private bool _isVertical;
    private PointF64 _dragStart;
    private double _dragOffset;
    private double _dragRatio;

    // The finger that can scroll, and the scroll viewer when it does.
    private long _finger;

    // The directions in which it moves what it has pressed.
    private DragDirections _drags;
    private bool _isDown;
    private int _panned;
    private PointF64 _lastPlace;
    private TimeSpan _lastTime;
    private PointF64 _speed;

    /// <inheritdoc/>
    public override bool Handle(in InputEvent input, TimeSpan now) => input.Kind switch
    {
        InputEventKind.PointerScrolled => Wheel(input, now),
        InputEventKind.PointerPressed => Press(input, now),
        InputEventKind.PointerMoved => Move(input, now),
        InputEventKind.PointerReleased => Release(input, now),
        InputEventKind.PointerCanceled => Cancel(),
        _ => false,
    };

    /// <inheritdoc/>
    public override bool Cancel()
    {
        if (_panned != 0 && Find(_panned, out var scroll, out var index))
        {
            GoBack(ref clock.Scrolls[index], scroll, ApplicationInfo.GetTime(view.TimeProvider));
        }

        (_wheeled, _dragged, _panned, _isDown) = (0, 0, 0, false);
        return false;
    }

    private bool Wheel(in InputEvent input, TimeSpan now)
    {
        if ((input.Modifiers & ~KeyModifiers.Shift) != KeyModifiers.None)
        {
            // Such as Ctrl for the size of a text.
            return false;
        }

        var delta = input.Scroll;
        var (x, y) = input.Modifiers == KeyModifiers.Shift && delta.X == 0 ? (delta.Y, 0) : (delta.X, delta.Y);
        Span<int> found = stackalloc int[MaxDepth];
        found = found[..view.Scenes.Shown.FindScrolls(input.Position, found)];
        if (now - _lastWheel > s_pause || !found.Contains(_wheeled))
        {
            _wheeled = 0;
        }

        _lastWheel = now;
        if (delta.Phase == ScrollPhase.Ended)
        {
            var ended = _wheeled;
            _wheeled = 0;
            if (Find(ended, out var last, out var lastIndex))
            {
                GoBack(ref clock.Scrolls[lastIndex], last, now);
                return true;
            }

            return false;
        }

        var isTouching = delta is { Source: ScrollSource.Fingers, Phase: ScrollPhase.Touching };
        if (_wheeled == 0 && !Choose(found, x, y, isTouching, out _wheeled))
        {
            return false;
        }

        if (!Find(_wheeled, out var scroll, out var index))
        {
            return false;
        }

        // Fingers on a touch pad give many small parts of a step, and the content follows them at once. A wheel jumps, so the content needs a way.
        var hasSteps = delta.Source == ScrollSource.Wheel || (delta.Source == ScrollSource.Unknown && Math.Floor(x) == x && Math.Floor(y) == y);
        var way = new PointF64((scroll.IsRightToLeft ? -x : x) * scroll.Step, y * scroll.Step);
        ref var place = ref clock.Scrolls[index];
        if (hasSteps && scroll.StepDuration > TimeSpan.Zero)
        {
            Tell(scroll, place, ScrollPlaces.Go(ref place, scroll, new PointF64(place.RawX + way.X, place.RawY + way.Y), scroll.StepDuration, clock.Time, GetEarliest(now)));
        }
        else
        {
            Tell(scroll, place, ScrollPlaces.Move(ref place, scroll, way, isTouching));
        }

        return true;
    }

    /// <summary>Chooses the innermost one that can still go in the main direction of a gesture.</summary>
    /// <param name="found">Those at the place, the inner one first.</param>
    /// <param name="x">The way to the right.</param>
    /// <param name="y">The way down.</param>
    /// <param name="isTouching">Whether one at its end gives a little when no other one can go.</param>
    /// <param name="number">Gets the number.</param>
    private bool Choose(ReadOnlySpan<int> found, double x, double y, bool isTouching, out int number)
    {
        var isVertical = Math.Abs(y) >= Math.Abs(x);
        var way = isVertical ? y : x;
        var elastic = 0;
        foreach (var candidate in found)
        {
            if (way == 0 || !Find(candidate, out var scroll, out var index))
            {
                continue;
            }

            var target = clock.Scrolls[index].Target;
            var (at, max) = isVertical ? (target.Y, scroll.Max.Y) : (target.X, scroll.Max.X);
            var isForward = !isVertical && scroll.IsRightToLeft ? way < 0 : way > 0;
            if (isForward ? at < max : at > 0)
            {
                number = candidate;
                return true;
            }

            elastic = elastic == 0 && isTouching && max > 0 ? candidate : elastic;
        }

        number = elastic;
        return elastic != 0;
    }

    private bool Press(in InputEvent input, TimeSpan now)
    {
        if (input.Button != PointerButton.Left || _dragged != 0)
        {
            return false;
        }

        var visual = view.Scenes.Shown.HitTest(input.Position, isFinger: false, out var hit);
        foreach (ref readonly var scroll in view.Scenes.Front.Scrolls)
        {
            if (visual != 0 && (visual == scroll.Vertical.Number || visual == scroll.Horizontal.Number))
            {
                PressBar(input, scroll, visual == scroll.Vertical.Number, hit, now);

                // The bar shows that it is pressed.
                return false;
            }
        }

        if (input.PointerKind == PointerKind.Touch && !_isDown)
        {
            (_isDown, _finger, _panned, _lastPlace, _lastTime, _speed) = (true, input.PointerId, 0, input.Position, now, default);
            _drags = view.Scenes.Shown.HitTest(input.Position, isFinger: true, out hit) != 0 ? hit.Drags : DragDirections.None;
            Span<int> found = stackalloc int[MaxDepth];
            foreach (var number in found[..view.Scenes.Shown.FindScrolls(input.Position, found)])
            {
                // A finger stops what still glides.
                if (Find(number, out var scroll, out var index) && clock.Scrolls[index] is var place && (place.X.End > clock.Time || place.Y.End > clock.Time))
                {
                    ref var stopped = ref clock.Scrolls[index];
                    var seen = clock.Scrolls.GetOffset(scroll, clock.Time, out _);
                    Tell(scroll, stopped, ScrollPlaces.Go(ref stopped, scroll, seen, TimeSpan.Zero, clock.Time, now));
                }
            }
        }

        return false;
    }

    private void PressBar(in InputEvent input, in SceneScroll scroll, bool isVertical, in SceneHit hit, TimeSpan now)
    {
        var index = clock.Scrolls.IndexOf(scroll.Number);
        if (index < 0)
        {
            return;
        }

        ref var place = ref clock.Scrolls[index];
        var bar = isVertical ? scroll.Vertical : scroll.Horizontal;
        var max = isVertical ? scroll.Max.Y : scroll.Max.X;
        var seen = clock.Scrolls.GetOffset(scroll, clock.Time, out _);
        var offset = isVertical ? seen.Y : seen.X;
        var isMirrored = !isVertical && scroll.IsRightToLeft;
        var ratio = bar.GetRatio(max);

        // From right to left the thumb begins at the right side of its bar.
        var along = isVertical ? hit.Position.Y : isMirrored ? bar.Track + (2 * bar.Start) - hit.Position.X : hit.Position.X;
        var thumb = bar.Start + (Math.Clamp(offset, 0, max) * ratio);
        if (along < thumb || along >= thumb + bar.Thumb)
        {
            var viewport = isVertical ? scroll.Viewport.Height : scroll.Viewport.Width;
            var page = Math.Max(viewport / 2, viewport - scroll.Step);
            var target = place.Target;
            var to = (isVertical ? target.Y : target.X) + (along < thumb ? -page : page);
            Tell(scroll, place, ScrollPlaces.Go(ref place, scroll, isVertical ? new PointF64(target.X, to) : new PointF64(to, target.Y), scroll.StepDuration, clock.Time, GetEarliest(now)));
            return;
        }

        if (ratio > 0)
        {
            (_dragged, _isVertical, _dragStart, _dragOffset) = (scroll.Number, isVertical, input.Position, offset);
            _dragPointer = (input.PointerKind, input.PointerId);
            _dragRatio = ratio * hit.Scale * (isMirrored ? -1 : 1);
        }
    }

    private bool Move(in InputEvent input, TimeSpan now)
    {
        if (_dragged != 0 && (input.PointerKind, input.PointerId) == _dragPointer)
        {
            Drag(input);
            return true;
        }

        if (!_isDown || input.PointerKind != PointerKind.Touch || input.PointerId != _finger)
        {
            return false;
        }

        var (x, y) = (_lastPlace.X - input.Position.X, _lastPlace.Y - input.Position.Y);
        if (_panned == 0)
        {
            if (Math.Max(Math.Abs(x), Math.Abs(y)) < PanDistance)
            {
                return false;
            }

            Span<int> found = stackalloc int[MaxDepth];
            found = found[..view.Scenes.Shown.FindScrolls(_lastPlace, found)];
            var direction = Math.Abs(y) >= Math.Abs(x) ? DragDirections.Vertical : DragDirections.Horizontal;
            if ((_drags & direction) != 0 || !Choose(found, x, y, isTouching: true, out _panned))
            {
                // This finger does something else.
                _isDown = false;
                return false;
            }

            // What it has pressed hears that this is no click.
            ui.Post(new UIMessage(view, UIMessageKind.Input) { Input = input with { Kind = InputEventKind.PointerCanceled } });
            (_lastPlace, _lastTime) = (input.Position, now);
            return true;
        }

        if (Find(_panned, out var scroll, out var index))
        {
            var seconds = (now - _lastTime).TotalSeconds;
            if (seconds > 0)
            {
                // The speed of the last moments counts more than that of one event.
                var part = 1 - Math.Exp(-seconds / .03);
                _speed = new PointF64(_speed.X + (((x / seconds) - _speed.X) * part), _speed.Y + (((y / seconds) - _speed.Y) * part));
                _lastTime = now;
            }

            _lastPlace = input.Position;
            ref var place = ref clock.Scrolls[index];
            Tell(scroll, place, ScrollPlaces.Move(ref place, scroll, new PointF64(scroll.IsRightToLeft ? -x : x, y), isElastic: true));
        }

        return true;
    }

    private bool Release(in InputEvent input, TimeSpan now)
    {
        if (_dragged != 0 && input.Button == PointerButton.Left && (input.PointerKind, input.PointerId) == _dragPointer)
        {
            Drag(input);
            _dragged = 0;
            return false;
        }

        if (!_isDown || input.PointerKind != PointerKind.Touch || input.PointerId != _finger)
        {
            return false;
        }

        _isDown = false;
        if (_panned == 0)
        {
            return false;
        }

        var number = _panned;
        _panned = 0;
        if (Find(number, out var scroll, out var index))
        {
            // A finger that has rested before it left throws nothing.
            var speed = now - _lastTime > TimeSpan.FromMilliseconds(60) || scroll.StepDuration == TimeSpan.Zero ? default : _speed;
            ref var place = ref clock.Scrolls[index];
            var isAcross = scroll.IsRightToLeft;
            Tell(scroll, place, ScrollPlaces.Throw(ref place, scroll, new PointF64(GetSpeed(isAcross ? -speed.X : speed.X), GetSpeed(speed.Y)), GlideTime, clock.Time, GetEarliest(now)));
        }

        return true;

        static double GetSpeed(double speed) => Math.Abs(speed) < MinSpeed ? 0 : speed;
    }

    private void Drag(in InputEvent input)
    {
        if (!Find(_dragged, out var scroll, out var index))
        {
            _dragged = 0;
            return;
        }

        ref var place = ref clock.Scrolls[index];
        var way = (_isVertical ? input.Position.Y - _dragStart.Y : input.Position.X - _dragStart.X) / _dragRatio;
        var target = _isVertical ? new PointF64(place.Target.X, _dragOffset + way) : new PointF64(_dragOffset + way, place.Target.Y);
        Tell(scroll, place, ScrollPlaces.Go(ref place, scroll, target, TimeSpan.Zero, clock.Time, clock.Time));
    }

    /// <summary>What the fingers have pulled beyond the end goes back.</summary>
    private void GoBack(ref ScrollPlace place, in SceneScroll scroll, TimeSpan now)
    {
        if (place.IsElastic)
        {
            Tell(scroll, place, ScrollPlaces.Throw(ref place, scroll, default, GlideTime, clock.Time, GetEarliest(now)));
        }
    }

    private bool Find(int number, out SceneScroll scroll, out int index)
    {
        var scene = view.Scenes.Front;
        var found = number == 0 ? 0 : scene.FindScroll(number);
        scroll = found == 0 ? default : scene.Scrolls[found - 1];
        index = found == 0 ? -1 : clock.Scrolls.IndexOf(number);
        return index >= 0;
    }

    /// <summary>The first frame of a way shows its first step already.</summary>
    private TimeSpan GetEarliest(TimeSpan now) => now - view.FrameInterval;

    private void Tell(in SceneScroll scroll, in ScrollPlace place, bool isOther)
    {
        view.OnScrolled();
        if (isOther)
        {
            var target = place.Target;
            view.Motions.Tell(ui, view, scroll.Number, place.Version, new PointF64(Math.Clamp(target.X, 0, scroll.Max.X), Math.Clamp(target.Y, 0, scroll.Max.Y)));
        }
    }
}
