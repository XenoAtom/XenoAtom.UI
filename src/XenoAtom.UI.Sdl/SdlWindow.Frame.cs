// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The part for a title bar that the application draws. SDL asks at each place whether the system should move or resize the window there, and the window
/// thread answers with the parts of the last frame. So this works also while the application is busy.
/// </summary>
internal sealed partial class SdlWindow
{
    // How far from an edge the user can pull it, in units.
    private const double EdgeWidth = 5;
    private const double CornerWidth = 12;

    // What Data1 of an event has. SDL has 0 for a press. Asked has the parts from 1 on, and says whether the button was still down then. On macOS it is the count of the clicks.
    private const int ButtonUp = -1;
    private const int IsStillDown = 0x100;

    // What SDL gives back when it asks what is at a place. It exists only while the application draws the title.
    private GCHandle<SdlWindow> _self;
    private WindowPartArea[] _parts = [];
    private int _partCount;
    private bool _isResizable;
    private bool _hasEdges;
    private WindowsFrame? _windowsFrame;

    // Where SDL has asked last, and the presses on the title.
    private (WindowPart Part, SDL_Point Point) _asked;
    private TitleClicks _titleClicks;
    private bool _isMenuPressed;

    /// <summary>Gets the flags for a new window. On macOS the system keeps the frame, with its round corners and its three buttons.</summary>
    private static SDL_WindowFlags GetFrameFlags(WindowFrameKind frame) => frame switch
    {
        WindowFrameKind.None => SDL_WindowFlags.SDL_WINDOW_BORDERLESS,
        WindowFrameKind.Content when !OperatingSystem.IsMacOS() => SDL_WindowFlags.SDL_WINDOW_BORDERLESS,
        _ => 0,
    };

    /// <summary>Lets the content go up to the edges of the window.</summary>
    private void StartFrame(in WindowRequest request)
    {
        if (request.Frame == WindowFrameKind.None)
        {
            // Its content can move it.
            _self = new GCHandle<SdlWindow>(this);
            if (!SetHitTest())
            {
                _self.Dispose();
            }

            return;
        }

        if (request.Frame != WindowFrameKind.Content)
        {
            return;
        }

        _hasEdges = true;
        _isResizable = !IsFixed(request);
        _self = new GCHandle<SdlWindow>(this);
        if (!SetHitTest())
        {
            // Nobody could move the window. The system draws its frame then.
            _self.Dispose();
            SDL_SetWindowBordered(_handle, true);
            return;
        }

        switch (SDL_GetCurrentVideoDriver())
        {
            case "cocoa":
                ApplyMacFrame();
                break;
            case "windows" when OperatingSystem.IsWindows():
                _windowsFrame = new WindowsFrame(this);
                _windowsFrame.UpdateStyle();
                break;
        }
    }

    /// <summary>Gets whether the user cannot change the size.</summary>
    private static bool IsFixed(in WindowRequest request) => request.SizeToContent || request.HasFixedSize;

    private unsafe bool SetHitTest()
    {
        if (!SDL_SetWindowHitTest(_handle, new(&HitTest), (void*)GCHandle<SdlWindow>.ToIntPtr(_self)))
        {
            return false;
        }

        if (_platform.IsCocoa)
        {
            MacPresses.Add(FindPointer(_handle, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER), this);
        }

        return true;
    }

    /// <summary>Gets the smallest size of a window. As a system does with its own title, one with a title of the application leaves room for the buttons in it.</summary>
    internal static SizeF64 GetLeastSize(in WindowRequest request)
    {
        const double LeastWidth = 120;
        const double LeastHeight = 40;
        return request.Frame != WindowFrameKind.Content || request.SizeToContent
            ? request.MinSize
            : new SizeF64(Choose(request.MinSize.Width, LeastWidth, request.Size.Width, request.MaxSize.Width), Choose(request.MinSize.Height, LeastHeight, request.Size.Height, request.MaxSize.Height));

        // What the application has chosen is right, also a window that opens smaller.
        static double Choose(double min, double least, double size, double max) => min > 0 ? min : Math.Min(Math.Min(least, size), max > 0 ? max : least);
    }

    /// <summary>Gives the window its frame, which the system draws around the content.</summary>
    /// <param name="keepsOuterSize">
    /// Whether the window has its size, and the content another one. So it is after full screen: the system gives the window its old frame back, and SDL has taken the title out of the content.
    /// </param>
    private void ApplyMacFrame(bool keepsOuterSize = false)
    {
        SDL_GetWindowSize(_handle, out var width, out var height);
        var window = FindPointer(_handle, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER);
        if (keepsOuterSize)
        {
            (width, height) = MacFrame.GetSize(window);
        }

        MacFrame.Apply(window);

        // The title of the system was above the content, and is in it now.
        SDL_SetWindowSize(_handle, width, height);
    }

    /// <summary>Gets where the system draws its buttons over the content.</summary>
    private RectF64 GetSystemButtons() => !_hasEdges || !_self.IsAllocated || !_platform.IsCocoa
        ? default
        : MacFrame.GetButtons(FindPointer(_handle, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER));

    /// <summary>Keeps the parts of a frame, which lives only during its call.</summary>
    private void KeepParts(ReadOnlySpan<WindowPartArea> parts)
    {
        if (_parts.Length < parts.Length)
        {
            _parts = new WindowPartArea[Math.Max(parts.Length, 8)];
        }

        parts.CopyTo(_parts);
        _partCount = parts.Length;
    }

    /// <summary>Finds what is at a place of the last frame, in units.</summary>
    internal WindowPart FindPart(PointF64 position) => FindPartIndex(position) is var index and >= 0 ? _parts[index].Part : WindowPart.Content;

    private int FindPartIndex(PointF64 position)
    {
        var index = _partCount - 1;
        while (index >= 0 && !_parts[index].Bounds.Contains(position))
        {
            index--;
        }

        return index;
    }

    /// <summary>Gets whether a part is a title that the user sees as one, and not the content of a window that moves by it. Only the first has the menu of the system.</summary>
    private bool IsBar(in WindowPartArea part) => part.Part == WindowPart.Title && part.Bounds != new RectF64(default, _metrics.Size);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe SDL_HitTestResult HitTest(SDL_Window window, SDL_Point* point, void* data) => GCHandle<SdlWindow>.FromIntPtr((nint)data).Target.HitTest(*point);

    private SDL_HitTestResult HitTest(SDL_Point point)
    {
        var units = UnitsPerPoint;
        var position = new PointF64((point.x + .5) * units, (point.y + .5) * units);

        // On macOS the system resizes a window with its own frame.
        var part = !OperatingSystem.IsMacOS() && FindOwnEdge(position) is var edge and not WindowPart.Content ? edge : FindPart(position);
        if (part == WindowPart.Title && (_state & WindowState.FullScreen) != 0)
        {
            // Nobody moves a window that fills the display.
            part = WindowPart.Content;
        }

        if (!OperatingSystem.IsMacOS() && !OperatingSystem.IsWindows())
        {
            Asked(part, point);
        }

        return GetResult(part);
    }

    /// <summary>Keeps as an event that the left button goes down on a Mac, when this is on the title. SDL can still have moves before it that it has not told.</summary>
    /// <param name="x">The place in points.</param>
    /// <param name="bottom">The same from below, as AppKit counts.</param>
    /// <param name="clicks">Which press of several fast ones it is.</param>
    public void TellMacPress(double x, double bottom, int clicks)
    {
        SDL_GetWindowSize(_handle, out _, out var height);
        var point = new SDL_Point { x = (int)x, y = (int)(height - bottom) };
        if (!_self.IsAllocated || HitTest(point) != SDL_HitTestResult.SDL_HITTEST_DRAGGABLE)
        {
            return;
        }

        var e = default(SDL_Event);
        e.window = new SDL_WindowEvent { type = SDL_EventType.SDL_EVENT_WINDOW_HIT_TEST, windowID = Id, data1 = clicks, data2 = (point.x & 0xFFFF) | (point.y << 16) };
        SDL_PushEvent(ref e);
    }

    /// <summary>Keeps where SDL has asked last. After a press this comes as an event, because the one of the press can still wait in the queue.</summary>
    private void Asked(WindowPart part, SDL_Point point)
    {
        const SDL_EventType Press = SDL_EventType.SDL_EVENT_WINDOW_HIT_TEST;
        if (!_titleClicks.IsHeld && !SDL_HasEvents(Press, Press))
        {
            _asked = (part, point);
            return;
        }

        // The pointer can move before the window manager has taken it. Later the button can be down again.
        var isDown = (SDL_GetGlobalMouseState(out _, out _) & SDL_MouseButtonFlags.SDL_BUTTON_LMASK) != 0;
        var e = default(SDL_Event);
        e.window = new SDL_WindowEvent { type = SDL_EventType.SDL_EVENT_WINDOW_HIT_TEST, windowID = Id, data1 = (1 + (int)part) | (isDown ? IsStillDown : 0), data2 = (point.x & 0xFFFF) | (point.y << 16) };
        SDL_PushEvent(ref e);
    }

    /// <summary>Keeps as an event that the left button goes down or up, as SDL does it with X11. SDL can still have moves before it that it has not told.</summary>
    /// <param name="surface">The surface of Wayland below the pointer.</param>
    /// <param name="time">When, on the clock of SDL.</param>
    /// <param name="seat">Which pointer it is.</param>
    /// <param name="isDown">Whether it goes down.</param>
    /// <returns>Whether the surface belongs to this window.</returns>
    public bool TellPress(nint surface, ulong time, int seat, bool isDown)
    {
        if (!_self.IsAllocated || FindPointer(_handle, SDL_PROP_WINDOW_WAYLAND_SURFACE_POINTER) != surface)
        {
            return false;
        }

        var e = default(SDL_Event);
        e.window = new SDL_WindowEvent { type = SDL_EventType.SDL_EVENT_WINDOW_HIT_TEST, timestamp = time, windowID = Id, data1 = isDown ? 0 : ButtonUp, data2 = seat };
        SDL_PushEvent(ref e);
        return true;
    }

    /// <summary>
    /// The user has pressed where the system moves or resizes the window. The application hears of a press on the title. The second click of two there makes the window
    /// large, or not any more. SDL does not tell the count of the clicks.
    /// </summary>
    /// <param name="e">The event of SDL, or the one of <see cref="Asked"/>, <see cref="TellPress"/> or <see cref="TellMacPress"/>.</param>
    private void OnFramePressed(in SDL_WindowEvent e)
    {
        if (OperatingSystem.IsMacOS())
        {
            // SDL tells each move over the title too, and has no count.
            var clicks = e.data1;
            if (clicks > 0)
            {
                PressTitle(_platform.GetTime(e.timestamp), (short)e.data2, (short)(e.data2 >> 16));
            }

            // It acts at the press. SDL does not tell when the button goes up.
            if (clicks == 2 && _hasEdges)
            {
                // A tool and a window that has its own size stay as they are, or the system would beep. One without a frame has no title for this.
                MacFrame.UseDoubleClick(FindPointer(_handle, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER), _isResizable && !_request.IsTool, CanBeSmall);
            }

            return;
        }

        if (OperatingSystem.IsWindows())
        {
            // There SDL also tells each move of the pointer over the title. WindowsFrame finds the presses, and Windows makes the window large itself.
            return;
        }

        var time = _platform.GetTime(e.timestamp);
        if (e.data1 == 0)
        {
            if (_asked.Part == WindowPart.Content)
            {
                // Only with Wayland, where this comes for each press. The application gets this one.
                _titleClicks.Forget();
                return;
            }

            var isOnTitle = _asked.Part == WindowPart.Title;
            if (_titleClicks.Press(time, _asked.Point, isOnTitle, _platform.IsWayland ? e.data2 : 0) && isOnTitle)
            {
                PressTitle(time, _asked.Point.x, _asked.Point.y);
            }

            return;
        }

        if (e.data1 != ButtonUp)
        {
            _asked = ((WindowPart)((e.data1 & ~IsStillDown) - 1), new SDL_Point { x = (short)e.data2, y = (short)(e.data2 >> 16) });
        }

        if ((e.data1 == ButtonUp || (e.data1 & IsStillDown) == 0) && _titleClicks.Release(time, _asked.Point) && CanBeLarge)
        {
            SetState((_state & WindowState.Maximized) != 0 ? WindowState.None : WindowState.Maximized);
        }
    }

    /// <summary>Tells the application that the user has pressed the title.</summary>
    internal void PressTitle(TimeSpan time, int x, int y) => Input.PressTitle(time, x, y);

    /// <summary>
    /// Shows the menu of the system for the window when the user releases the right button on the title, and with Wayland when the button goes down, because there the system
    /// wants to know the press. On macOS there is none.
    /// </summary>
    /// <param name="isDown">Whether the button goes down.</param>
    /// <param name="x">The place in the coordinates of SDL.</param>
    /// <param name="y">The same from above.</param>
    /// <returns>Whether the button was for the menu, so that the application does not hear of it.</returns>
    public bool TakesMenuOfTitle(bool isDown, float x, float y)
    {
        // A window without a frame has only its own menus.
        if (!_hasEdges || !_self.IsAllocated || OperatingSystem.IsMacOS())
        {
            return false;
        }

        // On Windows the pointer has come over the title, and SDL knows only where it was before.
        (x, y) = _windowsFrame?.RightPlace ?? (x, y);
        var units = UnitsPerPoint;
        var position = new PointF64(x * units, y * units);
        var isOnTitle = (_state & WindowState.FullScreen) == 0 && FindOwnEdge(position) == WindowPart.Content && FindPartIndex(position) is var index and >= 0 && IsBar(_parts[index]);
        var wasPressed = _isMenuPressed;
        _isMenuPressed = isDown && isOnTitle;
        if (_platform.IsWayland ? _isMenuPressed : !isDown && wasPressed && isOnTitle)
        {
            SDL_ShowWindowSystemMenu(_handle, (int)x, (int)y);
        }

        return isDown ? isOnTitle : wasPressed;
    }

    /// <summary>Shows the menu of the system below the start of the title.</summary>
    internal void ShowMenuBelowTitle()
    {
        var bottom = 0.0;
        for (var i = 0; i < _partCount; i++)
        {
            bottom = IsBar(_parts[i]) ? Math.Max(bottom, _parts[i].Bounds.Bottom) : bottom;
        }

        SDL_ShowWindowSystemMenu(_handle, 0, (int)(bottom / UnitsPerPoint));
    }

    /// <summary>Gets whether the user can make the window as large as the display: not a tool, and not one with a size of its own or with a limit.</summary>
    internal bool CanBeLarge => _isResizable && !_request.IsTool && _request.MaxSize is { Width: <= 0, Height: <= 0 };

    /// <summary>Gets whether the window can become small by itself: not a tool, and not one that belongs to another one.</summary>
    internal bool CanBeSmall => _request is { Owner: null, IsTool: false };

    /// <summary>Gets whether a place is on the button that makes the window large, and the window can become large.</summary>
    internal bool IsOnMaximizeButton(PointF64 position)
        => (CanBeLarge || (_state & WindowState.Maximized) != 0) && (_state & WindowState.FullScreen) == 0 && FindOwnEdge(position) == WindowPart.Content && FindPart(position) == WindowPart.Maximize;

    /// <summary>Finds the edge at which the user can resize the window now. Nobody resizes one that fills the display.</summary>
    private WindowPart FindOwnEdge(PointF64 position)
        => _isResizable && (_state & (WindowState.Maximized | WindowState.FullScreen)) == 0 ? FindEdge(position, _metrics.Size) : WindowPart.Content;

    /// <summary>Finds the edge or the corner at a place.</summary>
    internal static WindowPart FindEdge(PointF64 position, SizeF64 size)
    {
        var (left, top, right, bottom) = (position.X, position.Y, size.Width - position.X, size.Height - position.Y);
        if (Math.Min(Math.Min(left, right), Math.Min(top, bottom)) >= EdgeWidth)
        {
            return WindowPart.Content;
        }

        // A corner is longer than the edge is wide, or nobody would hit it.
        var (isLeft, isRight, isTop, isBottom) = (left < CornerWidth, right < CornerWidth, top < CornerWidth, bottom < CornerWidth);
        return (isTop, isBottom, isLeft, isRight) switch
        {
            (true, _, true, _) => WindowPart.TopLeft,
            (true, _, _, true) => WindowPart.TopRight,
            (_, true, true, _) => WindowPart.BottomLeft,
            (_, true, _, true) => WindowPart.BottomRight,
            (true, _, _, _) => WindowPart.Top,
            (_, true, _, _) => WindowPart.Bottom,
            (_, _, true, _) => WindowPart.Left,
            _ => WindowPart.Right,
        };
    }

    private static SDL_HitTestResult GetResult(WindowPart part) => part switch
    {
        WindowPart.Title => SDL_HitTestResult.SDL_HITTEST_DRAGGABLE,
        WindowPart.Top => SDL_HitTestResult.SDL_HITTEST_RESIZE_TOP,
        WindowPart.TopRight => SDL_HitTestResult.SDL_HITTEST_RESIZE_TOPRIGHT,
        WindowPart.Right => SDL_HitTestResult.SDL_HITTEST_RESIZE_RIGHT,
        WindowPart.BottomRight => SDL_HitTestResult.SDL_HITTEST_RESIZE_BOTTOMRIGHT,
        WindowPart.Bottom => SDL_HitTestResult.SDL_HITTEST_RESIZE_BOTTOM,
        WindowPart.BottomLeft => SDL_HitTestResult.SDL_HITTEST_RESIZE_BOTTOMLEFT,
        WindowPart.Left => SDL_HitTestResult.SDL_HITTEST_RESIZE_LEFT,
        WindowPart.TopLeft => SDL_HitTestResult.SDL_HITTEST_RESIZE_TOPLEFT,
        _ => SDL_HitTestResult.SDL_HITTEST_NORMAL,
    };
}
