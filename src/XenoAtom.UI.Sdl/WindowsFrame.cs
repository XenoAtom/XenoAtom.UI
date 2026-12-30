// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The buttons of a title bar on Windows. Windows 11 shows its snap layouts when the window says that the pointer is over the button that makes it large. Then
/// Windows keeps the pointer to itself, so this class gives it to the application, as SDL does it for each other button. What a click does, and whether it
/// does something now, only the application decides. SDL has taken the frame of the system away, so this class also asks for the shadow and the round corners, leaves
/// room for a task bar that hides itself, and opens the menu of the window with Alt and the space bar.
/// </summary>
/// <remarks>
/// Written by the documentation of Microsoft, <see href="https://learn.microsoft.com/windows/apps/desktop/modernize/ui/apply-snap-layout-menu"/>, and by the
/// source of SDL 3.4. It was never run on a computer with Windows: the plan for windows has a step for it. The tests only know <see cref="Handle(State, uint, nint)"/>
/// and <see cref="Push"/>.
/// </remarks>
internal sealed partial class WindowsFrame : IDisposable
{
    internal const uint NcHitTest = 0x0084, NcMouseMove = 0x00A0, NcLeftDown = 0x00A1, NcLeftUp = 0x00A2, NcLeftDoubleClick = 0x00A3, NcMouseLeave = 0x02A2, MouseMove = 0x0200, MouseLeave = 0x02A3;
    internal const nint Caption = 2, MaximizeButton = 9;
    private const uint NcCalcSize = 0x0083, SysCommand = 0x0112, RightDown = 0x0204, RightUp = 0x0205, StyleChanging = 0x007C;
    private const int Style = -16;
    private const nint KeyMenu = 0xF100;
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
        _native = SdlWindow.FindPointer(window.NativeWindow, SDL_PROP_WINDOW_WIN32_HWND_POINTER);
        _next = SetProcedure(_native, Marshal.GetFunctionPointerForDelegate(_procedure));
        AskForEdges(isFullScreen: false);
    }

    internal delegate nint Procedure(nint window, uint message, nint wide, nint @long);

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

        /// <summary>The user presses the title. Windows moves the window then, in a loop of its own that ends with the press.</summary>
        PressTitle = 256,
    }

    /// <summary>What the application knows of the pointer.</summary>
    internal readonly record struct State(bool IsOver, bool IsPressed);

    /// <summary>
    /// Asks for the shadow, the thin border and the round corners. Windows draws them only around a frame, so one row of it goes below the picture, where nobody sees it.
    /// </summary>
    /// <param name="isFullScreen">Whether the window fills the display. Then it has none of them.</param>
    public void AskForEdges(bool isFullScreen)
    {
        const uint CornerPreference = 33;
        const int Plain = 1, Round = 2;

        // Windows 10 has no round corners, and says no. Then the window is as all others there.
        var (margins, corners) = (new Margins { Top = isFullScreen ? 0 : 1 }, isFullScreen ? Plain : Round);
        DwmExtendFrameIntoClientArea(_native, in margins);
        DwmSetWindowAttribute(_native, CornerPreference, in corners, sizeof(int));
    }

    /// <summary>Gets where the right button went down or up last, in the content.</summary>
    public (float X, float Y) RightPlace { get; private set; }

    /// <summary>Takes from Windows the ways to make the window large or small that the application does not want: two clicks, Windows + Up, the menu of the window.</summary>
    public void UpdateStyle()
    {
        var style = (uint)GetWindowLongW(_native, Style);
        if (GetStyle(style, _window.CanBeLarge, _window.CanBeSmall) is var wanted && wanted != style)
        {
            SetWindowLongW(_native, Style, (int)wanted);
        }
    }

    /// <summary>Finds the style that a window can have. SDL makes one from the state of the window, and does not know what the application wants.</summary>
    /// <param name="style">The style that somebody wants.</param>
    /// <param name="canBeLarge">Whether the window can fill the display.</param>
    /// <param name="canBeSmall">Whether it can be minimized.</param>
    internal static uint GetStyle(uint style, bool canBeLarge, bool canBeSmall)
    {
        const uint MaximizeBox = 0x00010000, MinimizeBox = 0x00020000, ThickFrame = 0x00040000, Maximized = 0x01000000;
        if (canBeLarge && (style & ThickFrame) != 0)
        {
            style |= MaximizeBox;
        }
        else if (!canBeLarge && (style & Maximized) == 0)
        {
            // A window that is large needs it to come back.
            style &= ~MaximizeBox;
        }

        return canBeSmall ? style : style & ~MinimizeBox;
    }

    /// <summary>Lets all messages go to SDL. The procedure stays: another program can have put one of its own before it, and the window ends right after this.</summary>
    public void Dispose() => _isDisposed = true;

    /// <summary>Finds what a message means for the button.</summary>
    /// <param name="state">What the application knows until now.</param>
    /// <param name="message">The message.</param>
    /// <param name="part">Where the pointer is: <see cref="MaximizeButton"/>, or another part of the title.</param>
    internal static (State State, Steps Steps) Handle(State state, uint message, nint part) => (message, part == MaximizeButton) switch
    {
        (NcMouseMove, true) => (state with { IsOver = true }, Steps.Move | (state.IsOver ? 0 : Steps.Track)),
        (NcMouseMove or NcMouseLeave, _) or (NcLeftUp, false) when state != default => (default, (state.IsPressed ? Steps.ReleaseOutside : 0) | Steps.Leave),

        (MouseLeave, _) when state.IsOver => (state, Steps.MoveAgain),

        // It is in the content now, and SDL tells where. That it has left the title comes later, and must not take it away again.
        (MouseMove, _) when state != default => (default, state.IsPressed ? Steps.ReleaseOutside : 0),

        // The second press of two fast ones has a message of its own. The first message can also be a press, such as with a finger.
        (NcLeftDown or NcLeftDoubleClick, true) => (new State(IsOver: true, IsPressed: true), Steps.Press | Steps.Take | (state.IsOver ? 0 : Steps.Track)),
        (NcLeftUp, true) => (state with { IsPressed = false }, (state.IsPressed ? Steps.Release : 0) | Steps.Take),
        (NcLeftDown or NcLeftDoubleClick, _) when part == Caption => (state, Steps.PressTitle),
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
        var e = default(SDL_Event);
        if ((steps & Steps.Move) != 0)
        {
            e.motion = new SDL_MouseMotionEvent { type = SDL_EventType.SDL_EVENT_MOUSE_MOTION, windowID = window, x = x, y = y, state = isPressed ? SDL_MouseButtonFlags.SDL_BUTTON_LMASK : 0 };
            SDL_PushEvent(ref e);
        }

        if ((steps & (Steps.Press | Steps.Release | Steps.ReleaseOutside)) != 0)
        {
            var isDown = (steps & Steps.Press) != 0;
            (x, y) = (steps & Steps.ReleaseOutside) != 0 ? (-1, -1) : (x, y);
            e = default;
            e.button = new SDL_MouseButtonEvent { type = isDown ? SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN : SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, windowID = window, x = x, y = y, button = 1, down = isDown };
            SDL_PushEvent(ref e);
        }

        if ((steps & Steps.Leave) != 0)
        {
            e = default;
            e.window = new SDL_WindowEvent { type = SDL_EventType.SDL_EVENT_WINDOW_MOUSE_LEAVE, windowID = window };
            SDL_PushEvent(ref e);
        }
    }

    private nint Handle(nint window, uint message, nint wide, nint @long)
    {
        if (_isDisposed)
        {
            return CallWindowProcW(_next, window, message, wide, @long);
        }

        if (message == NcHitTest)
        {
            var (x, y) = GetPlace(@long);
            var units = _window.UnitsPerPoint;
            if (_window.IsOnMaximizeButton(new PointF64((x + .5) * units, (y + .5) * units)))
            {
                return MaximizeButton;
            }
        }
        else if (message == NcCalcSize && wide != 0 && IsZoomed(window) != 0 && IsIconic(window) == 0 && (SDL_GetWindowFlags(_window.NativeWindow) & SDL_WindowFlags.SDL_WINDOW_FULLSCREEN) == 0)
        {
            // The window is still on its last display when it goes to another one, and the message has the new place.
            var display = FindDisplay(@long);
            var result = CallWindowProcW(_next, window, message, wide, @long);
            FillDisplay(display, @long);
            return result;
        }
        else if (message == StyleChanging && (int)wide == Style)
        {
            ChangeStyle(@long);
        }
        else if (message is RightDown or RightUp)
        {
            RightPlace = ((short)(@long & 0xFFFF), (short)((@long >> 16) & 0xFFFF));
        }
        else if (message == SysCommand && (wide & 0xFFF0) == KeyMenu && @long == ' ')
        {
            // SDL throws the key away.
            _window.ShowMenuBelowTitle();
            return 0;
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

            if (steps == Steps.None)
            {
                return CallWindowProcW(_next, window, message, wide, @long);
            }

            // The message that the pointer has left has no place, and needs none.
            var (x, y) = GetPlace(@long);
            Push(_window.Id, steps, _state.IsPressed, x, y);
            if ((steps & Steps.PressTitle) != 0)
            {
                // Not as an event of SDL: nobody would take it before the loop of Windows ends.
                _window.PressTitle(_window.Now, x, y);
            }

            if ((steps & Steps.Take) != 0)
            {
                return 0;
            }
        }

        return CallWindowProcW(_next, window, message, wide, @long);
    }

    private static unsafe nint FindDisplay(nint sizes)
    {
        const uint Nearest = 2;
        return MonitorFromRect(in *(Rect*)sizes, Nearest);
    }

    // The message has two styles of 32 bits, the old one and the new one.
    private unsafe void ChangeStyle(nint styles) => ((uint*)styles)[1] = GetStyle(((uint*)styles)[1], _window.CanBeLarge, _window.CanBeSmall);

    /// <summary>
    /// A large window has the free part of the display. SDL sets it too, but asks Windows for the state in a way that can fail by the documentation.
    /// A task bar that hides itself comes when the pointer is at the edge of the display, and not when a window covers this edge. So the content of a large window ends
    /// two pixels before it, as in other programs. The place that a normal task bar needs is not in the size already.
    /// </summary>
    /// <param name="monitor">The display.</param>
    /// <param name="sizes">The new size.</param>
    private static unsafe void FillDisplay(nint monitor, nint sizes)
    {
        const uint GetState = 4, GetHiddenBar = 11;
        const nuint HidesItself = 1;
        const int Room = 2;
        var display = new DisplayInfo { Size = (uint)sizeof(DisplayInfo) };
        if (GetMonitorInfoW(monitor, ref display) == 0)
        {
            return;
        }

        ref var size = ref *(Rect*)sizes;
        size = display.Work;
        var bar = new BarRequest { Size = (uint)sizeof(BarRequest) };
        if ((SHAppBarMessage(GetState, ref bar) & HidesItself) == 0)
        {
            return;
        }

        for (var edge = 0u; edge < 4; edge++)
        {
            bar = new BarRequest { Size = (uint)sizeof(BarRequest), Edge = edge, Bounds = display.Bounds };
            if (SHAppBarMessage(GetHiddenBar, ref bar) == 0)
            {
                continue;
            }

            switch (edge)
            {
                case 0:
                    size.Left = Math.Max(size.Left, display.Bounds.Left + Room);
                    break;
                case 1:
                    size.Top = Math.Max(size.Top, display.Bounds.Top + Room);
                    break;
                case 2:
                    size.Right = Math.Min(size.Right, display.Bounds.Right - Room);
                    break;
                default:
                    size.Bottom = Math.Min(size.Bottom, display.Bounds.Bottom - Room);
                    break;
            }
        }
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
    internal static nint SetProcedure(nint window, nint procedure)
        => Environment.Is64BitProcess ? SetWindowLongPtrW(window, WindowProcedure, procedure) : SetWindowLongW(window, WindowProcedure, (int)procedure);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct TrackRequest
    {
        public uint Size;
        public uint Flags;
        public nint Window;
        public uint HoverTime;
    }

    // The names of Microsoft: MARGINS, RECT, MONITORINFO and APPBARDATA.
    [StructLayout(LayoutKind.Sequential)]
    internal struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct DisplayInfo
    {
        public uint Size;
        public Rect Bounds;
        public Rect Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct BarRequest
    {
        public uint Size;
        public nint Window;
        public uint Message;
        public uint Edge;
        public Rect Bounds;
        public nint Value;
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmExtendFrameIntoClientArea(nint window, in Margins margins);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint window, uint attribute, in int value, uint size);

    [LibraryImport("shell32.dll")]
    private static partial nuint SHAppBarMessage(uint message, ref BarRequest request);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromRect(in Rect place, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int GetMonitorInfoW(nint display, ref DisplayInfo info);

    [LibraryImport("user32.dll")]
    private static partial int IsZoomed(nint window);

    [LibraryImport("user32.dll")]
    private static partial int IsIconic(nint window);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowLongW(nint window, int index);

    [LibraryImport("user32.dll")]
    private static partial nint SetWindowLongPtrW(nint window, int index, nint value);

    [LibraryImport("user32.dll")]
    private static partial int SetWindowLongW(nint window, int index, int value);

    [LibraryImport("user32.dll")]
    internal static partial nint CallWindowProcW(nint procedure, nint window, uint message, nint wide, nint @long);

    [LibraryImport("user32.dll")]
    private static partial int ScreenToClient(nint window, ref Point point);

    [LibraryImport("user32.dll")]
    private static partial int TrackMouseEvent(ref TrackRequest request);
}
