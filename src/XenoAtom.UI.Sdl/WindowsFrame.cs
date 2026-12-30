// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using SDL3;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The buttons of a title bar on Windows. Windows 11 shows its snap layouts when the window says that the pointer is over the button that makes it large. Then
/// Windows keeps the pointer to itself, so this class tells the application where it is, and does what the button does.
/// </summary>
/// <remarks>
/// Written by the documentation of Microsoft, <see href="https://learn.microsoft.com/windows/apps/desktop/modernize/ui/apply-snap-layout-menu"/>, and not tried on
/// a computer yet: the plan for windows has a step for it.
/// </remarks>
internal sealed partial class WindowsFrame : IDisposable
{
    private const int WindowProcedure = -4;
    private const uint NcHitTest = 0x0084, NcMouseMove = 0x00A0, NcLeftDown = 0x00A1, NcLeftUp = 0x00A2, NcMouseLeave = 0x02A2;
    private const nint MaximizeButton = 9;

    private readonly SdlWindow _window;
    private readonly nint _native;
    private readonly nint _next;

    // Windows keeps only a pointer to it.
    private readonly Procedure _procedure;
    private bool _isOver;
    private bool _isPressed;
    private bool _isDisposed;

    public WindowsFrame(SdlWindow window)
    {
        _window = window;
        _procedure = Handle;
        _native = SDL.GetPointerProperty(SDL.GetWindowProperties(window.NativeWindow), SDL.Props.WindowWin32HWNDPointer, 0);
        _next = SetWindowLongPtrW(_native, WindowProcedure, Marshal.GetFunctionPointerForDelegate(_procedure));
    }

    private delegate nint Procedure(nint window, uint message, nint wide, nint @long);

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            SetWindowLongPtrW(_native, WindowProcedure, _next);
        }
    }

    private nint Handle(nint window, uint message, nint wide, nint @long)
    {
        switch (message)
        {
            case NcHitTest when IsOverButton(@long):
                return MaximizeButton;
            case NcMouseMove when wide == MaximizeButton:
                _isOver = true;
                Tell(InputEventKind.PointerMoved, @long);
                break;
            case NcMouseMove or NcMouseLeave when _isOver:
                (_isOver, _isPressed) = (false, false);
                Tell(InputEventKind.PointerLeft, @long);
                break;
            case NcLeftDown when wide == MaximizeButton:
                // Without this, Windows draws an old button of its own.
                _isPressed = true;
                return 0;
            case NcLeftUp when wide == MaximizeButton:
                if (_isPressed)
                {
                    _isPressed = false;
                    var isMaximized = (SDL.GetWindowFlags(_window.NativeWindow) & SDL.WindowFlags.Maximized) != 0;
                    _window.SetState(isMaximized ? WindowState.None : WindowState.Maximized);
                }

                return 0;
        }

        return CallWindowProcW(_next, window, message, wide, @long);
    }

    private bool IsOverButton(nint place) => _window.FindPart(GetPosition(place)) == WindowPart.Maximize;

    private void Tell(InputEventKind kind, nint place)
        => _window.Sink.Input(new InputEvent { Kind = kind, Position = GetPosition(place), Time = _window.Now });

    /// <summary>Gets a place on the desktop, which has two numbers of 16 bits, in units of the window.</summary>
    private PointF64 GetPosition(nint place)
    {
        var point = new Point { X = (short)(place & 0xFFFF), Y = (short)((place >> 16) & 0xFFFF) };
        ScreenToClient(_native, ref point);
        var units = _window.UnitsPerPoint;
        return new PointF64(point.X * units, point.Y * units);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [LibraryImport("user32.dll")]
    private static partial nint SetWindowLongPtrW(nint window, int index, nint value);

    [LibraryImport("user32.dll")]
    private static partial nint CallWindowProcW(nint procedure, nint window, uint message, nint wide, nint @long);

    [LibraryImport("user32.dll")]
    private static partial int ScreenToClient(nint window, ref Point point);
}
