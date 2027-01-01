// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

public partial class Window
{
    private Visual? _hovered;
    private WindowView? _pointerView;

    /// <summary>Gets the innermost visual under the pointer, or <see langword="null"/>. While one has the pointer, no other one is under it.</summary>
    internal Visual? HoveredVisual => _hovered;

    // The button that is down, and who gets all events until it goes up. A window has one press at a time, also with several fingers.
    private PointerPress _press;
    private Visual? _captured;
    private PointerPress _lastPress;

    /// <summary>Gets whether the user works with a finger, and has perhaps no keyboard.</summary>
    internal bool IsTouched => !IsFocusVisible && _lastPress is { IsDown: true, Kind: PointerKind.Touch };

    // The event with which the press has begun, and what waits until it is a long one.
    private InputEvent _pressInput;

    // The last event of the pointer, for a drag that begins later than after the first way.
    private InputEvent _lastInput;
    private int _pressNumber;
    private UITimer? _holding;

    /// <summary>Gets the visual that gets all events until the button goes up, or <see langword="null"/>.</summary>
    internal Visual? CapturedVisual => _captured;

    /// <summary>Says that the press has become something else, such as a move of what is seen. Then letting go is no click.</summary>
    internal void EndClick()
    {
        _press.Source = null;
        _holding?.Stop();
    }

    /// <summary>Gets where the mouse is, or <see langword="null"/> when it is not over the window.</summary>
    internal PointF64? PointerPosition { get; private set; }

    /// <summary>Gets whether the mouse is still where it was at the event before. An event says so when something else has come below it.</summary>
    internal bool IsPointerResting { get; private set; }

    /// <summary>Gets whether the last press has given the keyboard to another visual, before anybody has heard of the press.</summary>
    internal bool HasPressMovedFocus { get; private set; }

    // What waits until the button is up. The press moves the keyboard before it is known as one.
    private List<Action>? _afterPress;
    private bool _isPressing;

    /// <summary>Does something when no press is going on: at once, or after the click. It is for what would move what is pressed away below the pointer.</summary>
    internal void AfterPress(Action action)
    {
        if (_isPressing || _press.IsDown)
        {
            (_afterPress ??= []).Add(action);
        }
        else
        {
            action();
        }
    }

    private void EndAfterPress()
    {
        if (_afterPress is { } actions && !_isPressing && !_press.IsDown)
        {
            _afterPress = null;
            foreach (var action in actions)
            {
                action();
            }
        }
    }

    /// <summary>Gives all events of the pointer to a visual until its button goes up. Who had them before gets no click.</summary>
    internal void Capture(Visual visual)
    {
        if (!_press.IsDown || ReferenceEquals(visual, _captured))
        {
            return;
        }

        var old = _captured;
        _captured = visual;
        if (old is not null || _press.HasBegun)
        {
            // It has become something else, such as scrolling.
            _press.Source = null;
            _holding?.Stop();
        }

        old?.OnPointerCanceled();
    }

    private void DispatchPointer(in InputEvent input)
    {
        _lastInput = input;

        // The scene that the user has seen can be old. What was hidden since, or is behind a new dialog, gets nothing.
        var found = _targets.GetValueOrDefault(input.Target);
        var target = CanHavePointer(found) ? found : null;

        // While a visual has the pointer, no other one shows that the pointer is over it.
        SetHovered(_captured is null || (target is not null && IsInPlace(_captured, target)) ? target : null);
        switch (input.Kind)
        {
            case InputEventKind.PointerPressed:
                _firstKey = null;
                Press(found, target, input);
                break;
            case InputEventKind.PointerReleased when _press.IsOf(input) && _press.Button == input.Button:
                Release(target, input);
                break;
            case InputEventKind.PointerReleased when !_press.IsOf(input) || (_press.Buttons & PointerPress.GetFlag(input.Button)) == 0:
                // Its press was canceled, or has closed a menu. So letting go does nothing either.
                if (input.PointerKind == PointerKind.Touch)
                {
                    SetHovered(null);
                }

                break;
            default:
                if (_press.IsOf(input))
                {
                    var wasDragging = _press.IsDragging;
                    _press.MoveTo(input.Position);
                    if (_press.IsDragging)
                    {
                        _holding?.Stop();
                        if (!wasDragging && _press is { Kind: not PointerKind.Touch, Button: PointerButton.Left, Source: { } pressed } && Application?.Drags?.TryStart(this, pressed, input) == true)
                        {
                            break;
                        }
                    }

                    if (input.Kind == InputEventKind.PointerReleased)
                    {
                        _press.Buttons &= ~PointerPress.GetFlag(input.Button);
                    }
                }

                var e = new PointerEvent(GetSource(target), input, IsInside(target), _press.IsOf(input) ? _press : default);
                Send(input.Kind, ref e);
                break;
        }
    }

    /// <param name="found">What is under the pointer, also when a dialog keeps it.</param>
    /// <param name="target">The same when it can be used, or <see langword="null"/>.</param>
    /// <param name="input">The event.</param>
    private void Press(Visual? found, Visual? target, in InputEvent input)
    {
        SetFocusVisible(false);
        if (_press.IsDown && !(_captured is not null && _press.IsOf(input) && _press.Button != input.Button))
        {
            // The button has gone up somewhere else, or it is another finger or another button while nobody wants the first one.
            CancelPress();
        }

        HasPressMovedFocus = false;
        var isFirst = !_press.IsDown;
        if (isFirst)
        {
            if (DismissLayers(ref target, input.Position))
            {
                return;
            }

            ClosePassed(target);
            var focused = _focused;
            _isPressing = true;
            var isDone = false;
            try
            {
                Inner?.OnPressed(found);
                FocusFrom(target);
                isDone = true;
            }
            finally
            {
                _isPressing = false;
                if (!isDone)
                {
                    // Code of the app has failed, so there is no press that ends.
                    EndAfterPress();
                }
            }

            HasPressMovedFocus = !ReferenceEquals(_focused, focused);

            if (Application is null)
            {
                // Who has lost the keyboard has closed the window.
                return;
            }

            // The focus can have changed what is there.
            target = CanHavePointer(target) ? target : null;
            _pressNumber++;
            _press = new PointerPress(GetSource(target), input, _lastPress, Application?.SystemSettings.DoubleClickTime);
            _lastPress = _press with { Source = null };
        }
        else
        {
            _press.Buttons |= PointerPress.GetFlag(input.Button);
        }

        target?.MarkUsed();
        var e = new PointerEvent(GetSource(target), input, IsInside(target), _press);
        try
        {
            var user = Send(input.Kind, ref e);
            if (isFirst && _captured is null && user is { SystemWindow: not null })
            {
                // Without a press nothing happens: the handler can have opened a dialog.
                Capture(user);
            }

            if (_press.IsDown)
            {
                _press.HasBegun = true;
                if (isFirst)
                {
                    StartHolding(input);
                }
            }
            else if (isFirst)
            {
                // Who has used it did not have the pointer yet, so nobody has told it.
                user?.OnPointerCanceled();
            }
        }
        catch
        {
            // Nobody knows what the press has done, so it does not become a click.
            CancelPress();
            throw;
        }
    }

    private void StartHolding(in InputEvent input)
    {
        // With the mouse, only when somebody wants to know: nothing should run for nobody.
        if (input.Button != PointerButton.Left || _press.Source is not { } source || Application is null || (input.PointerKind == PointerKind.Mouse && !HasListener(source)))
        {
            return;
        }

        _pressInput = input;
        _holding ??= new UITimer(PointerPress.LongTime, () =>
        {
            // A move can still wait for the next frame, and then the button is not down at the same place.
            var number = _pressNumber;
            View?.PostAfterMove(() => Hold(number));
        });
        _holding.Start();

        static bool HasListener(Visual source)
        {
            for (var visual = source; visual is not null; visual = visual.PlaceParent)
            {
                if (visual.Input?.Find(Visual.PointerHeldEvent) is not null)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gets whether a person holds a button of the mouse, which the window system follows also outside of all windows.</summary>
    internal bool IsPressOfMouse => _press is { IsDown: true, IsFromProgram: false } && _pressInput.PointerKind == PointerKind.Mouse;

    /// <summary>The button is down for a while at the same place.</summary>
    /// <param name="number">The press. There can be another one meanwhile.</param>
    private void Hold(int number)
    {
        if (number != _pressNumber || _isHidden || Application is not { } application || _press is not { IsDown: true, IsDragging: false, Source: { } source } || !CanHavePointer(source) || GetModalWindow() is not null)
        {
            return;
        }

        if (application.Loop.HasMessages)
        {
            // The app was busy, and the button can be up already.
            application.Dispatcher.Post(() => Hold(number));
            return;
        }

        var actedAt = PersonActedAt;
        var now = ApplicationInfo.GetTime(application.TimeProvider);
        PersonActedAt = _press.IsFromProgram ? null : now;
        try
        {
            var e = new PointerEvent(source, _pressInput with { Time = now }, isInside: true, _press);
            using var route = new EventRoute(source);
            Bubble(route, Visual.PointerHeldEvent, ref e);
            if (!e.IsHandled && _pressInput.PointerKind == PointerKind.Touch && Application?.Drags?.TryStart(this, source, _pressInput) == true)
            {
                return;
            }

            if (e.IsHandled || (_pressInput.PointerKind != PointerKind.Mouse && CanHavePointer(source) && source.RequestContext(_pressInput.Position)))
            {
                // It has done something, so it does not click too.
                CancelPress();
            }
        }
        catch
        {
            CancelPress();
            throw;
        }
        finally
        {
            PersonActedAt = actedAt;
        }
    }

    private void Release(Visual? target, in InputEvent input)
    {
        _holding?.Stop();
        _press.MoveTo(input.Position);
        var e = new PointerEvent(GetSource(target), input, IsInside(target), _press);
        var (press, captured) = (_press, _captured);

        // The handler can open something that takes the pointer again.
        (_press, _captured) = (default, null);
        try
        {
            Send(input.Kind, ref e, captured);
            if (press.Buttons != PointerPress.GetFlag(input.Button))
            {
                // Another button is still down, and nobody will hear that it goes up.
                captured?.OnPointerCanceled();
            }

            if (!e.IsHandled && FindClicked(press, target) is { } clicked)
            {
                Click(clicked, input, press);
            }
        }
        finally
        {
            // A finger that is up is nowhere.
            SetHovered(input.PointerKind != PointerKind.Touch && CanHavePointer(target) ? target : null);
            EndAfterPress();
        }
    }

    private void Click(Visual clicked, in InputEvent input, in PointerPress press)
    {
        if (input.Button == PointerButton.Right)
        {
            clicked.RequestContext(input.Position);
        }
        else if (input.Button == PointerButton.Left)
        {
            var e = new PointerEvent(clicked, input, isInside: true, press);
            using var route = new EventRoute(clicked);
            Bubble(route, Visual.PointerClickedEvent, ref e);
        }
    }

    /// <summary>Finds what was clicked: what was pressed, or what is around it when the pointer has moved a little out of it.</summary>
    private Visual? FindClicked(in PointerPress press, Visual? target)
    {
        var over = GetSource(target);
        var clicked = press.Source;
        if (!CanHavePointer(clicked) || (press.IsDragging && !ReferenceEquals(clicked, over)))
        {
            return null;
        }

        while (clicked is not null && !IsInPlace(clicked, over))
        {
            clicked = clicked.PlaceParent;
        }

        return clicked;
    }

    /// <summary>Gives an event to who holds the pointer, or to the visuals from the source of the event to the outside.</summary>
    /// <returns>The visual that has used it, or <see langword="null"/>.</returns>
    private Visual? Send(InputEventKind kind, ref PointerEvent e) => Send(kind, ref e, _captured);

    private Visual? Send(InputEventKind kind, ref PointerEvent e, Visual? captured)
    {
        using var route = new EventRoute(captured ?? e.Source);
        var preview = kind switch
        {
            InputEventKind.PointerPressed => Visual.PreviewPointerPressedEvent,
            InputEventKind.PointerMoved => Visual.PreviewPointerMovedEvent,
            _ => null,
        };
        var holder = _captured;
        for (var i = route.Count - 1; preview is not null && i >= 0; i--)
        {
            if (route[i] is { Input: { } input, IsEffectivelyEnabled: true } visual)
            {
                (input.Find(preview) as PointerEventHandler)?.Invoke(visual, ref e);
                if (e.IsHandled || !ReferenceEquals(holder, _captured) || IsCanceled())
                {
                    return visual;
                }
            }
        }

        if (captured is null)
        {
            return Bubble(route, GetEvent(kind), ref e, endsWithPress: kind == InputEventKind.PointerPressed);
        }

        if (route[0] is { } first)
        {
            Handle(first, GetEvent(kind), ref e);
        }

        return e.IsHandled ? captured : null;

        // A handler can have opened a dialog.
        bool IsCanceled() => kind == InputEventKind.PointerPressed && !_press.IsDown;

        static RoutedEvent<PointerEventHandler> GetEvent(InputEventKind kind) => kind switch
        {
            InputEventKind.PointerPressed => Visual.PointerPressedEvent,
            InputEventKind.PointerReleased => Visual.PointerReleasedEvent,
            InputEventKind.PointerScrolled => Visual.PointerScrolledEvent,
            _ => Visual.PointerMovedEvent,
        };
    }

    private Visual? Bubble(in EventRoute route, RoutedEvent<PointerEventHandler> routed, ref PointerEvent e, bool endsWithPress = false)
    {
        for (var i = 0; i < route.Count; i++)
        {
            if (route[i] is { IsEffectivelyEnabled: true } visual)
            {
                Handle(visual, routed, ref e);
                if (e.IsHandled || (endsWithPress && !_press.IsDown))
                {
                    return visual;
                }
            }
        }

        return null;
    }

    /// <summary>Gives an event to a visual, and to those who listen there when it does not use it.</summary>
    private static void Handle(Visual visual, RoutedEvent<PointerEventHandler> routed, ref PointerEvent e)
    {
        if (ReferenceEquals(routed, Visual.PointerMovedEvent))
        {
            visual.OnPointerMoved(ref e);
        }
        else if (ReferenceEquals(routed, Visual.PointerPressedEvent))
        {
            try
            {
                visual.OnPointerPressed(ref e);
            }
            catch
            {
                // It can have begun something, and does not get the pointer.
                visual.OnPointerCanceled();
                throw;
            }
        }
        else if (ReferenceEquals(routed, Visual.PointerReleasedEvent))
        {
            visual.OnPointerReleased(ref e);
        }
        else if (ReferenceEquals(routed, Visual.PointerScrolledEvent))
        {
            visual.OnPointerScrolled(ref e);
        }
        else if (ReferenceEquals(routed, Visual.PointerClickedEvent))
        {
            visual.OnPointerClicked(ref e);
        }

        if (!e.IsHandled)
        {
            (visual.Input?.Find(routed) as PointerEventHandler)?.Invoke(visual, ref e);
        }
    }

    /// <summary>Gets where an event happens: at what is under the pointer, else at who holds the pointer, else at the window or the dialog in it.</summary>
    private Visual GetSource(Visual? target) => target ?? _captured ?? (Visual?)FindModalLayer(inner: null) ?? this;

    private bool IsInside(Visual? target) => _captured is null || (target is not null && IsInPlace(_captured, target));

    private bool CanHavePointer(Visual? visual) => visual is { IsEffectivelyVisible: true } && ReferenceEquals(visual.SystemWindow, this) && !IsBehindModalLayer(visual);

    /// <summary>Starts a drag while a visual has the pointer.</summary>
    /// <param name="pressed">The visual with the pointer. It does not get the rest of the press.</param>
    /// <param name="data">What is dragged.</param>
    /// <returns>Whether it has started.</returns>
    internal bool StartDrag(Visual pressed, DragData data)
    {
        var application = Application!;
        application.Drags ??= new DragDrop.DragSession(application);
        return application.Drags is DragDrop.DragSession session && session.Start(this, pressed, data, _lastInput);
    }

    /// <summary>What was pressed is dragged now. So the press does nothing else.</summary>
    internal void BeginDrag()
    {
        HideTooltip();
        SetHovered(null);
        CancelPress();
    }

    /// <summary>The button that is down will not go up for anybody here.</summary>
    private void CancelPointer()
    {
        Application?.Drags?.Cancel(this, isClosing: false);
        SetHovered(null);
        CancelPress();
    }

    private void CancelPress()
    {
        var captured = _captured;
        (_press, _captured) = (default, null);
        _holding?.Stop();
        captured?.OnPointerCanceled();
        EndAfterPress();
    }

    /// <summary>Shows the picture of the pointer that belongs to what is under it.</summary>
    private void UpdateCursor()
    {
        var cursor = CursorShape.Default;
        var hovered = _captured ?? _hovered;
        for (var visual = hovered; visual is not null; visual = visual.PlaceParent)
        {
            if ((visual.Input?.Bind.Cursor.Peek() ?? (PointerPosition is { } position ? visual.FindCursor(hovered!, position) : null)) is { } own)
            {
                cursor = own;
                break;
            }
        }

        _pointerView?.SetCursor(cursor);
    }

    private void SetHovered(Visual? visual)
    {
        if (ReferenceEquals(visual, _hovered))
        {
            return;
        }

        var old = _hovered;
        _hovered = visual;
        for (; old is not null && !IsInPlace(old, visual); old = old.PlaceParent)
        {
            old.IsHovered = false;
            old.OnPointerLeft();
        }

        for (; visual is not null; visual = visual.PlaceParent)
        {
            if (!visual.Bind.IsHovered.Peek())
            {
                visual.IsHovered = true;
                visual.OnPointerEntered();
            }
        }
    }

    /// <summary>
    /// Gets whether a visual is another one or in it, as the pointer sees it. What is in the menu of a button is not in the button.
    /// </summary>
    internal static bool IsInPlace(Visual around, Visual? visual)
    {
        for (; visual is not null; visual = visual.PlaceParent)
        {
            if (ReferenceEquals(visual, around))
            {
                return true;
            }
        }

        return false;
    }
}
