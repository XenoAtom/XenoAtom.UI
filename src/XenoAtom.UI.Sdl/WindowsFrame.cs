// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using SDL3;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The buttons of a title bar on Windows. Windows 11 shows its snap layouts when the window says that the pointer is over the button that makes it large. Then
/// Windows keeps the pointer to itself, so this class gives it to the application, as SDL does it for each other button. What a click does, and whether it
/// does something now, only the application decides.
/// </summary>
/// <remarks>
/// Written by the documentation of Microsoft, <see href="https://learn.microsoft.com/windows/apps/desktop/modernize/ui/apply-snap-layout-menu"/>, and by the
/// source of SDL 3.4. It was never run on a computer with Windows: the plan for windows has a step for it. The tests only know <see cref="Handle(State, uint, nint)"/>
/// and <see cref="Push"/>.
/// </remarks>
internal sealed partial class WindowsFrame : IDisposable
{
    internal const uint NcHitTest = 0x0084, NcMouseMove = 0x00A0, NcLeftDown = 0x00A1, NcLeftUp = 0x00A2, NcLeftDoubleClick = 0x00A3, NcMouseLeave = 0x02A2, MouseMove = 0x0200, MouseLeave = 0x02A3;
    internal const nint MaximizeButton = 9;
    private const int WindowProcedure = -4;
    private const uint TrackLeave = 0x0002, TrackNonClient = 0x0010;

    private readonly SdlWindow _window;
    private readonly nint _native;
    private readonly nint _next;

    // Windows keeps only a pointer to it.
    private readonly Procedure _procedure;
    private State _state;
    private (int X, int Y) _place;
    private bool _isDisposed;

    public WindowsFrame(SdlWindow window)
    {
        _window = window;
        _procedure = Handle;
        _native = SDL.GetPointerProperty(SDL.GetWindowProperties(window.NativeWindow), SDL.Props.WindowWin32HWNDPointer, 0);
        _next = SetProcedure(_native, Marshal.GetFunctionPointerForDelegate(_procedure));
    }

    private delegate nint Procedure(nint window, uint message, nint wide, nint @long);

    /// <summary>What a message means for the button.</summary>
    [Flags]
    internal enum Steps
    {
        None = 0,

        /// <summary>Windows has to tell when the pointer leaves the title. It does so once for each time that it is asked.</summary>
        Track = 1,
        Move = 2,
        Press = 4,
        Release = 8,

        /// <summary>The pointer goes away while the button is held, and nobody tells where it is released.</summary>
        ReleaseOutside = 16,
        Leave = 32,

        /// <summary>Windows must not get the message. It would draw an old button of its own over the content.</summary>
        Take = 64,

        /// <summary>SDL hears that the pointer has left the content, and tells the application that it has left the window. It is still on the button.</summary>
        MoveAgain = 128,
    }

    /// <summary>What the application knows of the pointer.</summary>
    internal readonly record struct State(bool IsOver, bool IsPressed);

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            SetProcedure(_native, _next);
        }
    }

    /// <summary>Finds what a message means for the button.</summary>
    /// <param name="state">What the application knows until now.</param>
    /// <param name="message">The message.</param>
    /// <param name="part">Where the pointer is: <see cref="MaximizeButton"/>, or another part of the title.</param>
    internal static (State State, Steps Steps) Handle(State state, uint message, nint part) => (message, part == MaximizeButton) switch
    {
        (NcMouseMove, true) => (state with { IsOver = true }, Steps.Move | (state.IsOver ? 0 : Steps.Track)),
        (NcMouseMove or NcMouseLeave, _) when state != default => (default, (state.IsPressed ? Steps.ReleaseOutside : 0) | Steps.Leave),

        (MouseLeave, _) when state.IsOver => (state, Steps.MoveAgain),

        // It is in the content now, and SDL tells where. That it has left the title comes later, and must not take it away again.
        (MouseMove, _) when state != default => (default, state.IsPressed ? Steps.ReleaseOutside : 0),

        // The second press of two fast ones has a message of its own. The first message can also be a press, such as with a finger.
        (NcLeftDown or NcLeftDoubleClick, true) => (new State(IsOver: true, IsPressed: true), Steps.Press | Steps.Take | (state.IsOver ? 0 : Steps.Track)),
        (NcLeftUp, true) => (state with { IsPressed = false }, (state.IsPressed ? Steps.Release : 0) | Steps.Take),
        _ => (state, Steps.None),
    };

    /// <summary>Gives the pointer to the application, as events of SDL. So they keep their order with those that SDL makes in the content.</summary>
    /// <param name="window">The id of the window.</param>
    /// <param name="steps">What has happened.</param>
    /// <param name="isPressed">Whether the button is held now.</param>
    /// <param name="x">The place in the content, in pixels.</param>
    /// <param name="y">The same from above.</param>
    internal static void Push(uint window, Steps steps, bool isPressed, float x, float y)
    {
        var e = default(SDL.Event);
        if ((steps & Steps.Move) != 0)
        {
            e.Motion = new SDL.MouseMotionEvent { Type = SDL.EventType.MouseMotion, WindowID = window, X = x, Y = y, State = isPressed ? SDL.MouseButtonFlags.Left : 0 };
            SDL.PushEvent(ref e);
        }

        if ((steps & (Steps.Press | Steps.Release | Steps.ReleaseOutside)) != 0)
        {
            var isDown = (steps & Steps.Press) != 0;
            (x, y) = (steps & Steps.ReleaseOutside) != 0 ? (-1, -1) : (x, y);
            e = default;
            e.Button = new SDL.MouseButtonEvent { Type = isDown ? SDL.EventType.MouseButtonDown : SDL.EventType.MouseButtonUp, WindowID = window, X = x, Y = y, Button = 1, Down = isDown };
            SDL.PushEvent(ref e);
        }

        if ((steps & Steps.Leave) != 0)
        {
            e = default;
            e.Window = new SDL.WindowEvent { Type = SDL.EventType.WindowMouseLeave, WindowID = window };
            SDL.PushEvent(ref e);
        }
    }

    private nint Handle(nint window, uint message, nint wide, nint @long)
    {
        if (message == NcHitTest)
        {
            var (x, y) = GetPlace(@long);
            var units = _window.UnitsPerPoint;
            if (_window.IsOnMaximizeButton(new PointF64((x + .5) * units, (y + .5) * units)))
            {
                return MaximizeButton;
            }
        }
        else if (message is NcMouseMove or NcLeftDown or NcLeftUp or NcLeftDoubleClick or NcMouseLeave or MouseMove or MouseLeave)
        {
            (_state, var steps) = Handle(_state, message, wide);
            if ((steps & Steps.Track) != 0)
            {
                var track = new TrackRequest { Size = (uint)Marshal.SizeOf<TrackRequest>(), Flags = TrackLeave | TrackNonClient, Window = _native };
                TrackMouseEvent(ref track);
            }

            if ((steps & Steps.MoveAgain) != 0)
            {
                var result = CallWindowProcW(_next, window, message, wide, @long);
                Push(_window.Id, Steps.Move, _state.IsPressed, _place.X, _place.Y);
                return result;
            }

            if ((steps & (Steps.Move | Steps.Press)) != 0)
            {
                _place = GetPlace(@long);
            }

            // The message that the pointer has left has no place, and needs none.
            var (x, y) = GetPlace(@long);
            Push(_window.Id, steps, _state.IsPressed, x, y);
            if ((steps & Steps.Take) != 0)
            {
                return 0;
            }
        }

        return CallWindowProcW(_next, window, message, wide, @long);
    }

    /// <summary>Gets a place in the content. In a message it is on the desktop, as two numbers of 16 bits.</summary>
    private (int X, int Y) GetPlace(nint place)
    {
        var point = new Point { X = (short)(place & 0xFFFF), Y = (short)((place >> 16) & 0xFFFF) };
        ScreenToClient(_native, ref point);
        return (point.X, point.Y);
    }

    /// <summary>Changes the procedure of a window. The function for pointers is a macro in C, and Windows has it only in a process with 64 bits.</summary>
    /// <returns>The last one.</returns>
    private static nint SetProcedure(nint window, nint procedure)
        => Environment.Is64BitProcess ? SetWindowLongPtrW(window, WindowProcedure, procedure) : SetWindowLongW(window, WindowProcedure, (int)procedure);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackRequest
    {
        public uint Size;
        public uint Flags;
        public nint Window;
        public uint HoverTime;
    }

    [LibraryImport("user32.dll")]
    private static partial nint SetWindowLongPtrW(nint window, int index, nint value);

    [LibraryImport("user32.dll")]
    private static partial int SetWindowLongW(nint window, int index, int value);

    [LibraryImport("user32.dll")]
    private static partial nint CallWindowProcW(nint procedure, nint window, uint message, nint wide, nint @long);

    [LibraryImport("user32.dll")]
    private static partial int ScreenToClient(nint window, ref Point point);

    [LibraryImport("user32.dll")]
    private static partial int TrackMouseEvent(ref TrackRequest request);
}
