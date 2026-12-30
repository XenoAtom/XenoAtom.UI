// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>The pointer, the keys and the text of a window of SDL.</summary>
/// <remarks>
/// SDL also makes events of the mouse from fingers and pens, and the other way around. Only the first ones count, so nothing comes twice.
/// </remarks>
internal sealed class SdlInput(SdlPlatform platform, SdlWindow window, nint handle)
{
    // The ids of the events that SDL makes itself. They are not constants in the binding.
    private const uint TouchMouseId = uint.MaxValue;
    private const uint PenMouseId = uint.MaxValue - 1;
    private const ulong MouseTouchId = ulong.MaxValue;
    private const ulong PenTouchId = ulong.MaxValue - 1;

    private readonly SdlText _text = new(handle, window.Sink);
    private PointerButtons _mouseButtons;
    private (uint Pen, float Pressure) _penPressure;
    private CursorShape _cursor;

    /// <summary>Gets the window of an event of the pointer, the keyboard or text, or 0 for another event.</summary>
    public static uint GetWindowId(in SDL.Event e) => (SDL.EventType)e.Type switch
    {
        SDL.EventType.MouseMotion => e.Motion.WindowID,
        SDL.EventType.MouseButtonDown or SDL.EventType.MouseButtonUp => e.Button.WindowID,
        SDL.EventType.MouseWheel => e.Wheel.WindowID,
        SDL.EventType.KeyDown or SDL.EventType.KeyUp => e.Key.WindowID,
        SDL.EventType.TextInput => e.Text.WindowID,
        SDL.EventType.TextEditing => e.Edit.WindowID,
        SDL.EventType.FingerDown or SDL.EventType.FingerUp or SDL.EventType.FingerMotion or SDL.EventType.FingerCanceled => e.TFinger.WindowID,
        SDL.EventType.PenProximityOut => e.PProximity.WindowID,
        SDL.EventType.PenDown or SDL.EventType.PenUp => e.PTouch.WindowID,
        SDL.EventType.PenButtonDown or SDL.EventType.PenButtonUp => e.PButton.WindowID,
        SDL.EventType.PenMotion => e.PMotion.WindowID,
        SDL.EventType.PenAxis => e.PAxis.WindowID,
        _ => 0,
    };

    /// <summary>Gets whether an event is a key or a text.</summary>
    public static bool IsKeyboard(in SDL.Event e) => (SDL.EventType)e.Type is SDL.EventType.KeyDown or SDL.EventType.KeyUp or SDL.EventType.TextInput or SDL.EventType.TextEditing;

    public void Handle(in SDL.Event e)
    {
        switch ((SDL.EventType)e.Type)
        {
            case SDL.EventType.MouseMotion:
                Handle(e.Motion);
                break;
            case SDL.EventType.MouseButtonDown or SDL.EventType.MouseButtonUp:
                Handle(e.Button);
                break;
            case SDL.EventType.MouseWheel:
                Handle(e.Wheel);
                break;
            case SDL.EventType.KeyDown or SDL.EventType.KeyUp:
                Handle(e.Key);
                break;
            case SDL.EventType.TextInput:
                _text.Handle(e.Text, GetTime(e.Text.Timestamp));
                break;
            case SDL.EventType.TextEditing:
                _text.Handle(e.Edit, GetTime(e.Edit.Timestamp));
                break;
            case SDL.EventType.FingerDown or SDL.EventType.FingerUp or SDL.EventType.FingerMotion or SDL.EventType.FingerCanceled:
                Handle(e.TFinger);
                break;
            case SDL.EventType.PenProximityOut:
                Send(CreatePen(InputEventKind.PointerLeft, e.PProximity.Which, e.PProximity.PenState, e.PProximity.Timestamp));
                break;
            case SDL.EventType.PenDown or SDL.EventType.PenUp:
                HandlePenButton(e.PTouch.Which, e.PTouch.PenState, e.PTouch.Timestamp, e.PTouch.X, e.PTouch.Y, PointerButton.Left, e.PTouch.Down);
                break;
            case SDL.EventType.PenButtonDown or SDL.EventType.PenButtonUp:
                HandlePenButton(e.PButton.Which, e.PButton.PenState, e.PButton.Timestamp, e.PButton.X, e.PButton.Y, GetPenButton(e.PButton.Button), e.PButton.Down);
                break;
            case SDL.EventType.PenMotion:
                Send(CreatePen(InputEventKind.PointerMoved, e.PMotion.Which, e.PMotion.PenState, e.PMotion.Timestamp) with { Position = GetPosition(e.PMotion.X, e.PMotion.Y) });
                break;
            case SDL.EventType.PenAxis when e.PAxis.Axis == SDL.PenAxis.Pressure:
                // It comes beside a move, which tells it.
                _penPressure = (e.PAxis.Which, e.PAxis.Value);
                break;
        }
    }

    /// <summary>Handles what an event of the window means for the input. It comes before the window tells its new state.</summary>
    public void Handle(in SDL.WindowEvent e)
    {
        switch (e.Type)
        {
            case SDL.EventType.WindowMouseEnter:
                platform.Cursors.Apply(_cursor);
                break;
            case SDL.EventType.WindowMouseLeave:
                Send(new InputEvent { Kind = InputEventKind.PointerLeft, Time = GetTime(e.Timestamp) });
                break;
            case SDL.EventType.WindowFocusLost:
                Cancel(GetTime(e.Timestamp));
                break;
            case SDL.EventType.WindowResized or SDL.EventType.WindowPixelSizeChanged or SDL.EventType.WindowDisplayScaleChanged or SDL.EventType.WindowDisplayChanged:
                _text.UpdateArea(window.UnitsPerPoint);
                break;
        }
    }

    /// <summary>The user has pressed the title. The system keeps the pointer then, so the press ends at once. The application closes its menus with it.</summary>
    /// <param name="time">When it was.</param>
    /// <param name="x">The place in the coordinates of SDL.</param>
    /// <param name="y">The same from above.</param>
    public void PressTitle(TimeSpan time, float x, float y)
    {
        Send(new InputEvent { Kind = InputEventKind.PointerPressed, Time = time, Position = GetPosition(x, y), Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        Send(new InputEvent { Kind = InputEventKind.PointerCanceled, Time = time });
    }

    public void SetCursor(CursorShape cursor)
    {
        _cursor = cursor;
        if (SDL.GetMouseFocus() == handle)
        {
            platform.Cursors.Apply(cursor);
        }
    }

    public void SetTextInput(in TextInputRequest? request) => _text.Set(request, window.UnitsPerPoint);

    internal static PointerButton GetButton(byte button) => button switch
    {
        1 => PointerButton.Left,
        2 => PointerButton.Middle,
        3 => PointerButton.Right,
        4 => PointerButton.Back,
        5 => PointerButton.Forward,
        _ => PointerButton.None,
    };

    /// <summary>Gets how far to scroll.</summary>
    /// <remarks>
    /// SDL counts away from the user, so to the upper end of the content. The values are those of the system, with the direction that the user has
    /// chosen. <see cref="SDL.MouseWheelDirection.Flipped"/> only says that this is not the direction in which the wheel was turned, for a program that
    /// wants to know that. So nothing is turned around because of it. SDL 3.4 does not tell the source and the phase.
    /// </remarks>
    internal static ScrollDelta GetScroll(in SDL.MouseWheelEvent e) => new(e.X, 0 - (double)e.Y);

    private static PointerButtons GetFlag(PointerButton button) => button == PointerButton.None ? 0 : (PointerButtons)(1 << ((int)button - 1));

    // The same as SDL does for its events of the mouse.
    private static PointerButton GetPenButton(byte button) => button switch
    {
        1 => PointerButton.Right,
        2 => PointerButton.Middle,
        3 => PointerButton.Back,
        4 => PointerButton.Forward,
        _ => PointerButton.None,
    };

    private void Handle(in SDL.MouseMotionEvent e)
    {
        if (e.Which is TouchMouseId or PenMouseId)
        {
            return;
        }

        // Both count the bits in the same order: left, middle, right, back, forward.
        _mouseButtons = (PointerButtons)((uint)e.State & 31);
        Send(CreateMouse(InputEventKind.PointerMoved, e.Timestamp, e.X, e.Y));
    }

    private void Handle(in SDL.MouseButtonEvent e)
    {
        var button = GetButton(e.Button);
        if (button == PointerButton.None || e.Which is TouchMouseId or PenMouseId)
        {
            return;
        }

        if (button == PointerButton.Right && window.TakesMenuOfTitle(e.Down, e.X, e.Y))
        {
            return;
        }

        _mouseButtons = e.Down ? _mouseButtons | GetFlag(button) : _mouseButtons & ~GetFlag(button);
        Send(CreateMouse(e.Down ? InputEventKind.PointerPressed : InputEventKind.PointerReleased, e.Timestamp, e.X, e.Y) with { Button = button });
    }

    private void Handle(in SDL.MouseWheelEvent e)
    {
        if (e.Which is not (TouchMouseId or PenMouseId))
        {
            Send(CreateMouse(InputEventKind.PointerScrolled, e.Timestamp, e.MouseX, e.MouseY) with { Scroll = GetScroll(e) });
        }
    }

    private void Handle(in SDL.KeyboardEvent e)
    {
        if (SdlKeys.IsAltLetGoBySdl(e, OperatingSystem.IsMacOS()))
        {
            return;
        }

        var input = new InputEvent
        {
            Kind = e.Down ? InputEventKind.KeyDown : InputEventKind.KeyUp,
            Time = GetTime(e.Timestamp),
            Key = SdlKeys.GetKey(e.Key, hasDigits: OperatingSystem.IsMacOS() || (e.Mod & SDL.Keymod.Num) != 0),
            PhysicalKey = SdlKeys.GetPhysicalKey(e.Scancode),
            Modifiers = SdlKeys.GetModifiers(e.Mod),
            Locks = SdlKeys.GetLocks(e.Mod),
            IsRepeat = e.Repeat,
        };
        if (platform.IsX11 && e.Down && input.Modifiers == KeyModifiers.None && input.Key != Key.None)
        {
            // An input method with a text in work takes each such key. SDL 3.4 does not hear when IBus 1.5.29 gives a text up with Escape: its callback for
            // the end of XIM does nothing. The field would keep the text, and wait for the input method with each key.
            _text.Cancel(input.Time);
        }

        Send(input);
    }

    private void Handle(in SDL.TouchFingerEvent e)
    {
        // The place on a touch pad is not a place in the window. Its fingers move the mouse, or scroll.
        if (e.TouchID is MouseTouchId or PenTouchId
            || SDL.GetTouchDeviceType(e.TouchID) is SDL.TouchDeviceType.IndirectAbsolute or SDL.TouchDeviceType.IndirectRelative)
        {
            return;
        }

        var kind = e.Type switch
        {
            SDL.EventType.FingerDown => InputEventKind.PointerPressed,
            SDL.EventType.FingerUp => InputEventKind.PointerReleased,
            SDL.EventType.FingerCanceled => InputEventKind.PointerCanceled,
            _ => InputEventKind.PointerMoved,
        };
        var size = window.Size;
        var input = Create(kind, e.Timestamp) with
        {
            Position = new PointF64(e.X * size.Width, e.Y * size.Height),
            PointerId = (long)e.FingerID,
            PointerKind = PointerKind.Touch,
            Pressure = e.Pressure,
            Button = kind is InputEventKind.PointerPressed or InputEventKind.PointerReleased ? PointerButton.Left : PointerButton.None,
            HeldButtons = kind is InputEventKind.PointerPressed or InputEventKind.PointerMoved ? PointerButtons.Left : PointerButtons.None,
        };
        Send(input);
        if (kind == InputEventKind.PointerReleased)
        {
            // A finger that is up is nowhere.
            Send(input with { Kind = InputEventKind.PointerLeft, Button = PointerButton.None });
        }
    }

    private void HandlePenButton(uint pen, SDL.PenInputFlags state, ulong timestamp, float x, float y, PointerButton button, bool isDown)
    {
        if (button == PointerButton.Left && !isDown)
        {
            _penPressure = default;
        }

        if (button != PointerButton.None)
        {
            var input = CreatePen(isDown ? InputEventKind.PointerPressed : InputEventKind.PointerReleased, pen, state, timestamp);

            // Whether the state has this change already is not the same for each event.
            var held = isDown ? input.HeldButtons | GetFlag(button) : input.HeldButtons & ~GetFlag(button);
            Send(input with { Position = GetPosition(x, y), Button = button, HeldButtons = held });
        }
    }

    /// <summary>The keyboard goes to another window, and what has begun here ends without a result.</summary>
    private void Cancel(TimeSpan time)
    {
        _text.Cancel(time);
        if (_mouseButtons != PointerButtons.None)
        {
            _mouseButtons = PointerButtons.None;
            Send(new InputEvent { Kind = InputEventKind.PointerCanceled, Time = time });
        }
    }

    private InputEvent Create(InputEventKind kind, ulong timestamp)
    {
        var modifiers = SDL.GetModState();
        return new InputEvent { Kind = kind, Time = GetTime(timestamp), Modifiers = SdlKeys.GetModifiers(modifiers), Locks = SdlKeys.GetLocks(modifiers) };
    }

    private InputEvent CreateMouse(InputEventKind kind, ulong timestamp, float x, float y)
        => Create(kind, timestamp) with { Position = GetPosition(x, y), HeldButtons = _mouseButtons };

    private InputEvent CreatePen(InputEventKind kind, uint pen, SDL.PenInputFlags state, ulong timestamp) => Create(kind, timestamp) with
    {
        PointerId = pen,
        PointerKind = PointerKind.Pen,
        Pressure = _penPressure.Pen == pen ? _penPressure.Pressure : 0,
        HeldButtons = ((state & SDL.PenInputFlags.Down) != 0 ? PointerButtons.Left : 0)
            | ((state & SDL.PenInputFlags.Button1) != 0 ? PointerButtons.Right : 0)
            | ((state & SDL.PenInputFlags.Button2) != 0 ? PointerButtons.Middle : 0)
            | ((state & SDL.PenInputFlags.Button3) != 0 ? PointerButtons.Back : 0)
            | ((state & SDL.PenInputFlags.Button4) != 0 ? PointerButtons.Forward : 0),
    };

    private TimeSpan GetTime(ulong timestamp) => platform.GetTime(timestamp);

    private PointF64 GetPosition(float x, float y)
    {
        var scale = window.UnitsPerPoint;
        return new PointF64(x * scale, y * scale);
    }

    private void Send(in InputEvent input)
    {
        if (input.Kind == InputEventKind.PointerMoved)
        {
            window.OnPointerMoved();
        }

        window.Sink.Input(input);
    }
}
