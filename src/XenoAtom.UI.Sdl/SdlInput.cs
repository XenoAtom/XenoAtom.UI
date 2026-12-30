// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>The pointer, the keys and the text of a window of SDL.</summary>
/// <remarks>
/// SDL also makes events of the mouse from fingers and pens, and the other way around. Only the first ones count, so nothing comes twice.
/// </remarks>
internal sealed class SdlInput(SdlPlatform platform, SdlWindow window, SDL_Window handle)
{
    private readonly SdlText _text = new(handle, window.Sink);
    private PointerButtons _mouseButtons;
    private Keep _keep;
    private (uint Pen, float Pressure) _penPressure;
    private CursorShape _cursor;

    /// <summary>Gets the window of an event of the pointer, the keyboard or text, or 0 for another event.</summary>
    public static uint GetWindowId(in SDL_Event e) => (SDL_EventType)e.type switch
    {
        SDL_EventType.SDL_EVENT_MOUSE_MOTION => e.motion.windowID,
        SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN or SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP => e.button.windowID,
        SDL_EventType.SDL_EVENT_MOUSE_WHEEL => e.wheel.windowID,
        SDL_EventType.SDL_EVENT_KEY_DOWN or SDL_EventType.SDL_EVENT_KEY_UP => e.key.windowID,
        SDL_EventType.SDL_EVENT_TEXT_INPUT => e.text.windowID,
        SDL_EventType.SDL_EVENT_TEXT_EDITING => e.edit.windowID,
        SDL_EventType.SDL_EVENT_FINGER_DOWN or SDL_EventType.SDL_EVENT_FINGER_UP or SDL_EventType.SDL_EVENT_FINGER_MOTION or SDL_EventType.SDL_EVENT_FINGER_CANCELED => e.tfinger.windowID,
        SDL_EventType.SDL_EVENT_PEN_PROXIMITY_OUT => e.pproximity.windowID,
        SDL_EventType.SDL_EVENT_PEN_DOWN or SDL_EventType.SDL_EVENT_PEN_UP => e.ptouch.windowID,
        SDL_EventType.SDL_EVENT_PEN_BUTTON_DOWN or SDL_EventType.SDL_EVENT_PEN_BUTTON_UP => e.pbutton.windowID,
        SDL_EventType.SDL_EVENT_PEN_MOTION => e.pmotion.windowID,
        SDL_EventType.SDL_EVENT_PEN_AXIS => e.paxis.windowID,
        _ => 0,
    };

    /// <summary>Gets whether an event is a key or a text.</summary>
    public static bool IsKeyboard(in SDL_Event e) => (SDL_EventType)e.type is SDL_EventType.SDL_EVENT_KEY_DOWN or SDL_EventType.SDL_EVENT_KEY_UP or SDL_EventType.SDL_EVENT_TEXT_INPUT or SDL_EventType.SDL_EVENT_TEXT_EDITING;

    public void Handle(in SDL_Event e)
    {
        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_MOUSE_MOTION:
                Handle(e.motion);
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN or SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP:
                Handle(e.button);
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_WHEEL:
                Handle(e.wheel);
                break;
            case SDL_EventType.SDL_EVENT_KEY_DOWN or SDL_EventType.SDL_EVENT_KEY_UP:
                Handle(e.key);
                break;
            case SDL_EventType.SDL_EVENT_TEXT_INPUT:
                _text.Handle(e.text, GetTime(e.text.timestamp));
                break;
            case SDL_EventType.SDL_EVENT_TEXT_EDITING:
                _text.Handle(e.edit, GetTime(e.edit.timestamp));
                break;
            case SDL_EventType.SDL_EVENT_FINGER_DOWN or SDL_EventType.SDL_EVENT_FINGER_UP or SDL_EventType.SDL_EVENT_FINGER_MOTION or SDL_EventType.SDL_EVENT_FINGER_CANCELED:
                Handle(e.tfinger);
                break;
            case SDL_EventType.SDL_EVENT_PEN_PROXIMITY_OUT:
                Send(CreatePen(InputEventKind.PointerLeft, e.pproximity.which, e.pproximity.pen_state, e.pproximity.timestamp));
                break;
            case SDL_EventType.SDL_EVENT_PEN_DOWN or SDL_EventType.SDL_EVENT_PEN_UP:
                HandlePenButton(e.ptouch.which, e.ptouch.pen_state, e.ptouch.timestamp, e.ptouch.x, e.ptouch.y, PointerButton.Left, e.ptouch.down);
                break;
            case SDL_EventType.SDL_EVENT_PEN_BUTTON_DOWN or SDL_EventType.SDL_EVENT_PEN_BUTTON_UP:
                HandlePenButton(e.pbutton.which, e.pbutton.pen_state, e.pbutton.timestamp, e.pbutton.x, e.pbutton.y, GetPenButton(e.pbutton.button), e.pbutton.down);
                break;
            case SDL_EventType.SDL_EVENT_PEN_MOTION:
                Send(CreatePen(InputEventKind.PointerMoved, e.pmotion.which, e.pmotion.pen_state, e.pmotion.timestamp) with { Position = GetPosition(e.pmotion.x, e.pmotion.y) });
                break;
            case SDL_EventType.SDL_EVENT_PEN_AXIS when e.paxis.axis == SDL_PenAxis.SDL_PEN_AXIS_PRESSURE:
                // It comes beside a move, which tells it.
                _penPressure = (e.paxis.which, e.paxis.value);
                break;
        }
    }

    /// <summary>Handles what an event of the window means for the input. It comes before the window tells its new state.</summary>
    public void Handle(in SDL_WindowEvent e)
    {
        switch (e.type)
        {
            case SDL_EventType.SDL_EVENT_WINDOW_MOUSE_ENTER:
                platform.Cursors.Apply(_cursor);
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_MOUSE_LEAVE:
                Send(new InputEvent { Kind = InputEventKind.PointerLeft, Time = GetTime(e.timestamp) });
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST:
                Cancel(GetTime(e.timestamp));
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_RESIZED or SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED or SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED or SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_CHANGED:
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
        if (SDL_GetMouseFocus() == handle)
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
    /// chosen. <see cref="SDL_MouseWheelDirection.SDL_MOUSEWHEEL_FLIPPED"/> only says that this is not the direction in which the wheel was turned, for a program that
    /// wants to know that. So nothing is turned around because of it. SDL 3.4 does not tell the source and the phase.
    /// </remarks>
    internal static ScrollDelta GetScroll(in SDL_MouseWheelEvent e) => new(e.x, 0 - (double)e.y);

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

    private void Handle(in SDL_MouseMotionEvent e)
    {
        if (e.which.Value is SDL_TOUCH_MOUSEID or SDL_PEN_MOUSEID)
        {
            return;
        }

        // Both count the bits in the same order: left, middle, right, back, forward.
        _mouseButtons = (PointerButtons)((uint)e.state & 31);
        KeepPointer(isPress: false);
        Send(CreateMouse(InputEventKind.PointerMoved, e.timestamp, e.x, e.y));
    }

    private void Handle(in SDL_MouseButtonEvent e)
    {
        var button = GetButton(e.button);
        if (button == PointerButton.None || e.which.Value is SDL_TOUCH_MOUSEID or SDL_PEN_MOUSEID)
        {
            return;
        }

        if (button == PointerButton.Right && window.TakesMenuOfTitle(e.down, e.x, e.y))
        {
            return;
        }

        _mouseButtons = e.down ? _mouseButtons | GetFlag(button) : _mouseButtons & ~GetFlag(button);
        KeepPointer(isPress: e.down);
        Send(CreateMouse(e.down ? InputEventKind.PointerPressed : InputEventKind.PointerReleased, e.timestamp, e.x, e.y) with { Button = button });
    }

    /// <summary>
    /// A press that activates a window of an X server does not keep the pointer for it, see <see cref="X11Pointer"/>. The events do not say which one this is, because the focus can come before the
    /// press or after it. So each press asks for the pointer, at the first move.
    /// </summary>
    /// <param name="isPress">Whether a button goes down now.</param>
    private void KeepPointer(bool isPress)
    {
        if (!platform.IsX11)
        {
            return;
        }

        if (_mouseButtons == PointerButtons.None)
        {
            if (_keep == Keep.Kept)
            {
                X11Pointer.Release(handle);
            }

            _keep = Keep.No;
        }
        else if (isPress && _keep == Keep.No)
        {
            _keep = Keep.Wanted;
        }
        else if (!isPress && _keep == Keep.Wanted && X11Pointer.TryKeep(handle))
        {
            _keep = Keep.Kept;
        }
    }

    private void Handle(in SDL_MouseWheelEvent e)
    {
        if (e.which.Value is not (SDL_TOUCH_MOUSEID or SDL_PEN_MOUSEID))
        {
            Send(CreateMouse(InputEventKind.PointerScrolled, e.timestamp, e.mouse_x, e.mouse_y) with { Scroll = GetScroll(e) });
        }
    }

    private void Handle(in SDL_KeyboardEvent e)
    {
        if (SdlKeys.IsAltLetGoBySdl(e, OperatingSystem.IsMacOS()))
        {
            return;
        }

        var input = new InputEvent
        {
            Kind = e.down ? InputEventKind.KeyDown : InputEventKind.KeyUp,
            Time = GetTime(e.timestamp),
            Key = SdlKeys.GetKey(e.key, hasDigits: OperatingSystem.IsMacOS() || (e.mod & SDL_Keymod.SDL_KMOD_NUM) != 0),
            PhysicalKey = SdlKeys.GetPhysicalKey(e.scancode),
            Modifiers = SdlKeys.GetModifiers(SdlKeys.FindAltGr(e)),
            Locks = SdlKeys.GetLocks(e.mod),
            IsRepeat = e.repeat,
            MissedCharacter = e.down && Rune.TryCreate(e.reserved, out var character) ? character : default,
        };
        if (platform.IsX11 && e.down && input.Modifiers == KeyModifiers.None && input.Key != Key.None)
        {
            // An input method with a text in work takes each such key. SDL 3.4 does not hear when IBus 1.5.29 gives a text up with Escape: its callback for
            // the end of XIM does nothing. The field would keep the text, and wait for the input method with each key.
            _text.Cancel(input.Time);
        }

        Send(input);
    }

    private void Handle(in SDL_TouchFingerEvent e)
    {
        // The place on a touch pad is not a place in the window. Its fingers move the mouse, or scroll.
        if (e.touchID.Value is SDL_MOUSE_TOUCHID or SDL_PEN_TOUCHID
            || SDL_GetTouchDeviceType(e.touchID) is SDL_TouchDeviceType.SDL_TOUCH_DEVICE_INDIRECT_ABSOLUTE or SDL_TouchDeviceType.SDL_TOUCH_DEVICE_INDIRECT_RELATIVE)
        {
            return;
        }

        var kind = e.type switch
        {
            SDL_EventType.SDL_EVENT_FINGER_DOWN => InputEventKind.PointerPressed,
            SDL_EventType.SDL_EVENT_FINGER_UP => InputEventKind.PointerReleased,
            SDL_EventType.SDL_EVENT_FINGER_CANCELED => InputEventKind.PointerCanceled,
            _ => InputEventKind.PointerMoved,
        };
        var size = window.Size;
        var input = Create(kind, e.timestamp) with
        {
            Position = new PointF64(e.x * size.Width, e.y * size.Height),
            PointerId = (long)e.fingerID.Value,
            PointerKind = PointerKind.Touch,
            Pressure = e.pressure,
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

    private void HandlePenButton(uint pen, SDL_PenInputFlags state, ulong timestamp, float x, float y, PointerButton button, bool isDown)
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
            KeepPointer(isPress: false);
            Send(new InputEvent { Kind = InputEventKind.PointerCanceled, Time = time });
        }
    }

    private InputEvent Create(InputEventKind kind, ulong timestamp)
    {
        var modifiers = SDL_GetModState();
        return new InputEvent { Kind = kind, Time = GetTime(timestamp), Modifiers = SdlKeys.GetModifiers(modifiers), Locks = SdlKeys.GetLocks(modifiers) };
    }

    private InputEvent CreateMouse(InputEventKind kind, ulong timestamp, float x, float y)
        => Create(kind, timestamp) with { Position = GetPosition(x, y), HeldButtons = _mouseButtons };

    private InputEvent CreatePen(InputEventKind kind, uint pen, SDL_PenInputFlags state, ulong timestamp) => Create(kind, timestamp) with
    {
        PointerId = pen,
        PointerKind = PointerKind.Pen,
        Pressure = _penPressure.Pen == pen ? _penPressure.Pressure : 0,
        HeldButtons = ((state & SDL_PenInputFlags.SDL_PEN_INPUT_DOWN) != 0 ? PointerButtons.Left : 0)
            | ((state & SDL_PenInputFlags.SDL_PEN_INPUT_BUTTON_1) != 0 ? PointerButtons.Right : 0)
            | ((state & SDL_PenInputFlags.SDL_PEN_INPUT_BUTTON_2) != 0 ? PointerButtons.Middle : 0)
            | ((state & SDL_PenInputFlags.SDL_PEN_INPUT_BUTTON_3) != 0 ? PointerButtons.Back : 0)
            | ((state & SDL_PenInputFlags.SDL_PEN_INPUT_BUTTON_4) != 0 ? PointerButtons.Forward : 0),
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

    /// <summary>Whether a window of an X server has the pointer until all buttons are up.</summary>
    private enum Keep : byte
    {
        No,

        /// <summary>The window manager still has it.</summary>
        Wanted,
        Kept,
    }
}
