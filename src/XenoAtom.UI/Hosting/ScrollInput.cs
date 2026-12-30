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

    // No finger is faster than this, in units per second.
    private const double MaxSpeed = 50_000;

    // The number of a scroll viewer that has left the hand: it is gone or cannot be used any more. The rest of the gesture scrolls nothing.
    private const int Gone = -1;

    // Slower than this, in units per second, a finger has stopped before it left.
    private const double MinSpeed = 50;

    // A wheel that rests for so long begins a new gesture, which can choose another scroll viewer.
    private static readonly TimeSpan s_pause = TimeSpan.FromMilliseconds(400);

    // The scroll viewer of the gesture of a wheel or a touch pad, or 0.
    private int _wheeled;

    // What the fingers on a touch pad did in the last event. They can rest there as long as they want.
    private ScrollPhase _phase;
    private TimeSpan _lastWheel;

    // The scroll viewer whose thumb the user drags, or 0.
    private int _dragged;
    private (PointerKind Kind, long Id) _dragPointer;
    private bool _isVertical;
    private PointF64 _dragStart;

    // Where the thumb was in its track, and how far it goes with the pointer.
    private double _dragThumb;
    private double _dragScale;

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
        InputEventKind.PointerCanceled => Cancel(input),
        _ => false,
    };

    /// <inheritdoc/>
    public override bool Cancel()
    {
        LetGo(ref _wheeled);
        LetGo(ref _panned);
        (_phase, _dragged, _isDown) = (ScrollPhase.Unknown, 0, false);
        return false;
    }

    /// <summary>The system has taken one pointer away. Another one goes on.</summary>
    private bool Cancel(in InputEvent input)
    {
        if ((input.PointerKind, input.PointerId) == _dragPointer)
        {
            _dragged = 0;
        }

        if (_isDown && IsFinger(input))
        {
            LetGo(ref _panned);
            _isDown = false;
        }

        return false;
    }

    private bool Wheel(in InputEvent input, TimeSpan now)
    {
        var delta = input.Scroll;
        if ((input.Modifiers & ~KeyModifiers.Shift) != KeyModifiers.None && !(_wheeled != 0 && delta.Phase is ScrollPhase.Gliding or ScrollPhase.Ended))
        {
            // Such as Ctrl for the size of a text. But what the fingers have scrolled before still ends.
            return false;
        }

        var (x, y) = input.Modifiers == KeyModifiers.Shift && delta.X == 0 ? (delta.Y, 0) : (delta.X, delta.Y);
        Span<int> found = stackalloc int[MaxDepth];
        found = found[..view.Scenes.Shown.FindScrolls(input.Position, found)];
        var isTouching = delta is { Source: ScrollSource.Fingers, Phase: ScrollPhase.Touching };
        var goesOn = delta.Phase switch
        {
            // The content glides on, wherever the pointer is now.
            ScrollPhase.Gliding or ScrollPhase.Ended => _phase is ScrollPhase.Touching or ScrollPhase.Gliding,

            // The end of the last touch can be missing.
            ScrollPhase.Touching => _phase == ScrollPhase.Touching && (now - _lastWheel <= s_pause || found.Contains(_wheeled)),
            _ => _phase == ScrollPhase.Unknown && now - _lastWheel <= s_pause && found.Contains(_wheeled),
        };
        if (!goesOn || !Find(_wheeled, out var scroll, out var index) || !scroll.IsEnabled)
        {
            LetGo(ref _wheeled);
        }

        (_lastWheel, _phase) = (now, delta.Phase);
        if (delta.Phase == ScrollPhase.Ended)
        {
            var hasScrolled = _wheeled != 0;
            LetGo(ref _wheeled);
            return hasScrolled;
        }

        if (_wheeled == 0 && !Choose(found, x, y, isTouching, out _wheeled))
        {
            return false;
        }

        if (!Find(_wheeled, out scroll, out index))
        {
            return false;
        }

        ref var place = ref clock.Scrolls[index];
        if (!isTouching && place.IsHeld && ScrollPlaces.Clamp(place.Target, scroll.Max) != place.Target)
        {
            GoBack(ref place, scroll);
            if (delta.Phase == ScrollPhase.Gliding)
            {
                // The speed of the fingers does not hold it there.
                return true;
            }
        }

        // Fingers on a touch pad give many small parts of a step, and the content always follows them at once. A wheel jumps, so an app can give the content a way.
        var hasSteps = delta.Source == ScrollSource.Wheel || (delta.Source == ScrollSource.Unknown && Math.Floor(x) == x && Math.Floor(y) == y);
        var way = new PointF64((scroll.IsRightToLeft ? -x : x) * scroll.Step, y * scroll.Step);
        if (hasSteps && scroll.StepDuration > TimeSpan.Zero)
        {
            Tell(scroll, ref place, ScrollPlaces.Go(ref place, scroll, new PointF64(place.X.Raw + way.X, place.Y.Raw + way.Y), scroll.StepDuration, clock.Time, GetEarliest(now)));
        }
        else
        {
            Tell(scroll, ref place, ScrollPlaces.Move(ref place, scroll, way, isTouching));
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
            if (way == 0 || !Find(candidate, out var scroll, out var index) || !scroll.IsEnabled)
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

        if (input.PointerKind == PointerKind.Touch && (!_isDown || IsFinger(input)))
        {
            // The end of its last touch can be missing.
            LetGo(ref _panned);
            (_isDown, _finger, _panned, _lastPlace, _lastTime, _speed) = (true, input.PointerId, 0, input.Position, now, default);
            _drags = view.Scenes.Shown.HitTest(input.Position, isFinger: true, out hit) != 0 ? hit.Drags : DragDirections.None;
            Span<int> found = stackalloc int[MaxDepth];
            foreach (var number in found[..view.Scenes.Shown.FindScrolls(input.Position, found)])
            {
                // A finger stops what still glides.
                if (Find(number, out var scroll, out var index) && scroll.IsEnabled && clock.Scrolls[index].IsMoving(clock.Time))
                {
                    ref var stopped = ref clock.Scrolls[index];
                    var seen = clock.Scrolls.GetOffset(scroll, clock.Time, out _);
                    Tell(scroll, ref stopped, ScrollPlaces.Go(ref stopped, scroll, seen, TimeSpan.Zero, clock.Time, now));
                }
            }
        }

        return false;
    }

    private void PressBar(in InputEvent input, in SceneScroll scroll, bool isVertical, in SceneHit hit, TimeSpan now)
    {
        var index = clock.Scrolls.IndexOf(scroll.Number);
        if (index < 0 || !scroll.IsEnabled)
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
            Tell(scroll, ref place, ScrollPlaces.Go(ref place, scroll, isVertical ? new PointF64(target.X, to) : new PointF64(to, target.Y), scroll.StepDuration, clock.Time, GetEarliest(now)));
            return;
        }

        if (ratio > 0)
        {
            (_dragged, _isVertical, _dragStart, _dragThumb) = (scroll.Number, isVertical, input.Position, Math.Clamp(offset, 0, max) * ratio);
            _dragPointer = (input.PointerKind, input.PointerId);
            _dragScale = hit.Scale * (isMirrored ? -1 : 1);
        }
    }

    private bool Move(in InputEvent input, TimeSpan now)
    {
        if (_dragged != 0 && (input.PointerKind, input.PointerId) == _dragPointer)
        {
            Drag(input);
            return true;
        }

        if (!_isDown || !IsFinger(input))
        {
            return false;
        }

        var (x, y) = (_lastPlace.X - input.Position.X, _lastPlace.Y - input.Position.Y);
        if (_panned == 0)
        {
            var distance = Math.Max(Math.Abs(x), Math.Abs(y));
            if (distance < PanDistance)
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
            clock.Scrolls[clock.Scrolls.IndexOf(_panned)].IsHeld = true;

            // The way until it was clear that it scrolls is not a part of it.
            var part = 1 - (PanDistance / distance);
            (x, y) = (x * part, y * part);
        }

        if (FindHeld(out var scroll, out var index))
        {
            var seconds = (now - _lastTime).TotalSeconds;
            if (seconds > 0)
            {
                // The speed of the last moments counts more than that of one event.
                var part = 1 - Math.Exp(-seconds / .03);
                _speed = new PointF64(_speed.X + ((GetSpeed(x) - _speed.X) * part), _speed.Y + ((GetSpeed(y) - _speed.Y) * part));
                _lastTime = now;
            }

            _lastPlace = input.Position;
            ref var place = ref clock.Scrolls[index];
            Tell(scroll, ref place, ScrollPlaces.Move(ref place, scroll, new PointF64(scroll.IsRightToLeft ? -x : x, y), isElastic: true));

            double GetSpeed(double way) => Math.Clamp(way / seconds, -MaxSpeed, MaxSpeed);
        }

        return true;
    }

    /// <summary>Finds what the finger scrolls. When it could not be used for a moment, the finger has lost it.</summary>
    private bool FindHeld(out SceneScroll scroll, out int index)
    {
        if (Find(_panned, out scroll, out index) && scroll.IsEnabled && clock.Scrolls[index].IsHeld)
        {
            return true;
        }

        LetGo(ref _panned);
        _panned = Gone;
        return false;
    }

    private bool IsFinger(in InputEvent input) => input.PointerKind == PointerKind.Touch && input.PointerId == _finger;

    private bool Release(in InputEvent input, TimeSpan now)
    {
        if (_dragged != 0 && input.Button == PointerButton.Left && (input.PointerKind, input.PointerId) == _dragPointer)
        {
            Drag(input);
            _dragged = 0;
            return false;
        }

        if (!_isDown || !IsFinger(input))
        {
            return false;
        }

        _isDown = false;
        if (_panned == 0)
        {
            return false;
        }

        if (FindHeld(out var scroll, out var index))
        {
            // A finger that has rested before it left throws nothing.
            var speed = now - _lastTime > TimeSpan.FromMilliseconds(60) || scroll.ReturnDuration == TimeSpan.Zero ? default : _speed;
            ref var place = ref clock.Scrolls[index];
            var isAcross = scroll.IsRightToLeft;
            Tell(scroll, ref place, ScrollPlaces.Throw(ref place, scroll, new PointF64(GetSpeed(isAcross ? -speed.X : speed.X), GetSpeed(speed.Y)), GlideTime, clock.Time, GetEarliest(now)));
        }

        _panned = 0;

        return true;

        static double GetSpeed(double speed) => Math.Abs(speed) < MinSpeed ? 0 : speed;
    }

    private void Drag(in InputEvent input)
    {
        if (!Find(_dragged, out var scroll, out var index) || !scroll.IsEnabled)
        {
            _dragged = 0;
            return;
        }

        // The content and its thumb can have another size than at the start.
        var ratio = _isVertical ? scroll.Vertical.GetRatio(scroll.Max.Y) : scroll.Horizontal.GetRatio(scroll.Max.X);
        if (ratio <= 0)
        {
            return;
        }

        ref var place = ref clock.Scrolls[index];
        var offset = (_dragThumb + ((_isVertical ? input.Position.Y - _dragStart.Y : input.Position.X - _dragStart.X) / _dragScale)) / ratio;
        var target = _isVertical ? new PointF64(place.Target.X, offset) : new PointF64(offset, place.Target.Y);
        Tell(scroll, ref place, ScrollPlaces.Go(ref place, scroll, target, TimeSpan.Zero, clock.Time, clock.Time));
    }

    /// <summary>The fingers do not hold a scroll viewer any more.</summary>
    private void LetGo(ref int number)
    {
        if (Find(number, out var scroll, out var index) && clock.Scrolls[index].IsHeld)
        {
            GoBack(ref clock.Scrolls[index], scroll);
        }

        number = 0;
    }

    /// <summary>What the fingers have pulled beyond the end goes back.</summary>
    private void GoBack(ref ScrollPlace place, in SceneScroll scroll)
        => Tell(scroll, ref place, ScrollPlaces.Throw(ref place, scroll, default, GlideTime, clock.Time, GetEarliest(ApplicationInfo.GetTime(view.TimeProvider))));

    private bool Find(int number, out SceneScroll scroll, out int index)
    {
        var scene = view.Scenes.Front;
        var found = number <= 0 ? 0 : scene.FindScroll(number);
        scroll = found == 0 ? default : scene.Scrolls[found - 1];
        index = found == 0 ? -1 : clock.Scrolls.IndexOf(number);
        return index >= 0;
    }

    /// <summary>The first frame of a way shows its first step already.</summary>
    private TimeSpan GetEarliest(TimeSpan now) => now - view.FrameInterval;

    private void Tell(in SceneScroll scroll, ref ScrollPlace place, bool isOther)
    {
        view.OnScrolled();
        if (isOther)
        {
            view.Motions.Tell(ui, view, new ToldScroll(scroll.Number, place.Version, ++place.Told, ScrollPlaces.Clamp(place.Target, scroll.Max)) { Origin = place.Origin });
        }
    }
}
