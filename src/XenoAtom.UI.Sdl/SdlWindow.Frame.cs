// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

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

    // What Data1 of an event has. SDL has 0 for a press. Asked has the parts from 1 on, and says whether the button was still down then.
    private const int ButtonUp = -1;
    private const int IsStillDown = 0x100;

    // SDL keeps only a pointer to it.
    private SDL.HitTest? _hitTest;
    private WindowPartArea[] _parts = [];
    private int _partCount;
    private bool _isResizable;
    private WindowsFrame? _windowsFrame;

    // Where SDL has asked last, and the presses on the title.
    private (WindowPart Part, SDL.Point Point) _asked;
    private TitleClicks _titleClicks;
    private (int Clicks, SDL.Point Point) _macPress;
    private bool _isMenuPressed;

    /// <summary>Gets the flags for a new window. On macOS the system keeps the frame, with its round corners and its three buttons.</summary>
    private static SDL.WindowFlags GetFrameFlags(WindowFrameKind frame) => frame switch
    {
        WindowFrameKind.None => SDL.WindowFlags.Borderless,
        WindowFrameKind.Content when !OperatingSystem.IsMacOS() => SDL.WindowFlags.Borderless,
        _ => 0,
    };

    /// <summary>Lets the content go up to the edges of the window.</summary>
    private void StartFrame(in WindowRequest request)
    {
        if (request.Frame != WindowFrameKind.Content)
        {
            return;
        }

        _isResizable = !request.SizeToContent;
        _hitTest = HitTest;
        if (!SDL.SetWindowHitTest(_handle, _hitTest, 0))
        {
            // Nobody could move the window. The system draws its frame then.
            _hitTest = null;
            SDL.SetWindowBordered(_handle, true);
            return;
        }

        switch (SDL.GetCurrentVideoDriver())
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

    private void ApplyMacFrame()
    {
        SDL.GetWindowSize(_handle, out var width, out var height);
        MacFrame.Apply(SDL.GetPointerProperty(SDL.GetWindowProperties(_handle), SDL.Props.WindowCocoaWindowPointer, 0));

        // The title of the system was above the content, and is in it now.
        SDL.SetWindowSize(_handle, width, height);
    }

    /// <summary>Gets where the system draws its buttons over the content.</summary>
    private RectF64 GetSystemButtons() => _hitTest is null || !_platform.IsCocoa
        ? default
        : MacFrame.GetButtons(SDL.GetPointerProperty(SDL.GetWindowProperties(_handle), SDL.Props.WindowCocoaWindowPointer, 0));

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
    internal WindowPart FindPart(PointF64 position)
    {
        for (var i = _partCount - 1; i >= 0; i--)
        {
            if (_parts[i].Bounds.Contains(position))
            {
                return _parts[i].Part;
            }
        }

        return WindowPart.Content;
    }

    private SDL.HitTestResult HitTest(nint window, in SDL.Point point, nint data)
    {
        var units = UnitsPerPoint;
        var position = new PointF64((point.X + .5) * units, (point.Y + .5) * units);

        // On macOS the system resizes a window with its own frame.
        var part = !OperatingSystem.IsMacOS() && FindOwnEdge(position) is var edge and not WindowPart.Content ? edge : FindPart(position);
        if (part == WindowPart.Title && (_state & WindowState.FullScreen) != 0)
        {
            // Nobody moves a window that fills the display.
            part = WindowPart.Content;
        }

        if (OperatingSystem.IsMacOS())
        {
            // SDL asks inside of the event, and tells the press later.
            if (part == WindowPart.Title && MacFrame.GetClicks() is > 0 and var clicks)
            {
                _macPress = (clicks, point);
            }
        }
        else if (!OperatingSystem.IsWindows())
        {
            Asked(part, point);
        }

        return GetResult(part);
    }

    /// <summary>Keeps where SDL has asked last. After a press this comes as an event, because the one of the press can still wait in the queue.</summary>
    private void Asked(WindowPart part, SDL.Point point)
    {
        const uint Press = (uint)SDL.EventType.WindowHitTest;
        if (!_titleClicks.IsHeld && !SDL.HasEvents(Press, Press))
        {
            _asked = (part, point);
            return;
        }

        // The pointer can move before the window manager has taken it. Later the button can be down again.
        var isDown = (SDL.GetGlobalMouseState(out _, out _) & SDL.MouseButtonFlags.Left) != 0;
        var e = default(SDL.Event);
        e.Window = new SDL.WindowEvent { Type = SDL.EventType.WindowHitTest, WindowID = Id, Data1 = (1 + (int)part) | (isDown ? IsStillDown : 0), Data2 = (point.X & 0xFFFF) | (point.Y << 16) };
        SDL.PushEvent(ref e);
    }

    /// <summary>Keeps as an event that the left button goes down or up, as SDL does it with X11. SDL can still have moves before it that it has not told.</summary>
    /// <param name="surface">The surface of Wayland below the pointer.</param>
    /// <param name="time">When, on the clock of SDL.</param>
    /// <param name="seat">Which pointer it is.</param>
    /// <param name="isDown">Whether it goes down.</param>
    /// <returns>Whether the surface belongs to this window.</returns>
    public bool TellPress(nint surface, ulong time, int seat, bool isDown)
    {
        if (_hitTest is null || SDL.GetPointerProperty(SDL.GetWindowProperties(_handle), SDL.Props.WindowWaylandSurfacePointer, 0) != surface)
        {
            return false;
        }

        var e = default(SDL.Event);
        e.Window = new SDL.WindowEvent { Type = SDL.EventType.WindowHitTest, Timestamp = time, WindowID = Id, Data1 = isDown ? 0 : ButtonUp, Data2 = seat };
        SDL.PushEvent(ref e);
        return true;
    }

    /// <summary>
    /// The user has pressed where the system moves or resizes the window. The application hears of a press on the title. The second click of two there makes the window
    /// large, or not any more. SDL does not tell the count of the clicks.
    /// </summary>
    /// <param name="e">The event of SDL, or the one of <see cref="Asked"/> or <see cref="TellPress"/>.</param>
    private void OnFramePressed(in SDL.WindowEvent e)
    {
        if (OperatingSystem.IsMacOS())
        {
            // SDL tells each move over the title too.
            var (clicks, point) = _macPress;
            _macPress = default;
            if (clicks > 0)
            {
                PressTitle(_platform.GetTime(e.Timestamp), point.X, point.Y);
            }

            // It acts at the press. SDL does not tell when the button goes up.
            if (clicks == 2)
            {
                // A window that has its own size stays as it is, or the system would beep.
                MacFrame.UseDoubleClick(SDL.GetPointerProperty(SDL.GetWindowProperties(_handle), SDL.Props.WindowCocoaWindowPointer, 0), _isResizable);
            }

            return;
        }

        if (OperatingSystem.IsWindows())
        {
            // There SDL also tells each move of the pointer over the title. WindowsFrame finds the presses, and Windows makes the window large itself.
            return;
        }

        var time = _platform.GetTime(e.Timestamp);
        if (e.Data1 == 0)
        {
            if (_asked.Part == WindowPart.Content)
            {
                // Only with Wayland, where this comes for each press. The application gets this one.
                _titleClicks.Forget();
                return;
            }

            var isOnTitle = _asked.Part == WindowPart.Title;
            if (_titleClicks.Press(time, _asked.Point, isOnTitle, _platform.IsWayland ? e.Data2 : 0) && isOnTitle)
            {
                PressTitle(time, _asked.Point.X, _asked.Point.Y);
            }

            return;
        }

        if (e.Data1 != ButtonUp)
        {
            _asked = ((WindowPart)((e.Data1 & ~IsStillDown) - 1), new SDL.Point { X = (short)e.Data2, Y = (short)(e.Data2 >> 16) });
        }

        if ((e.Data1 == ButtonUp || (e.Data1 & IsStillDown) == 0) && _titleClicks.Release(time, _asked.Point) && CanBeLarge)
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
        if (_hitTest is null || OperatingSystem.IsMacOS())
        {
            return false;
        }

        // On Windows the pointer has come over the title, and SDL knows only where it was before.
        (x, y) = _windowsFrame?.RightPlace ?? (x, y);
        var units = UnitsPerPoint;
        var position = new PointF64(x * units, y * units);
        var isOnTitle = (_state & WindowState.FullScreen) == 0 && FindOwnEdge(position) == WindowPart.Content && FindPart(position) == WindowPart.Title;
        var wasPressed = _isMenuPressed;
        _isMenuPressed = isDown && isOnTitle;
        if (_platform.IsWayland ? _isMenuPressed : !isDown && wasPressed && isOnTitle)
        {
            SDL.ShowWindowSystemMenu(_handle, (int)x, (int)y);
        }

        return isDown ? isOnTitle : wasPressed;
    }

    /// <summary>Shows the menu of the system below the start of the title.</summary>
    internal void ShowMenuBelowTitle()
    {
        var bottom = 0.0;
        for (var i = 0; i < _partCount; i++)
        {
            bottom = _parts[i].Part == WindowPart.Title ? Math.Max(bottom, _parts[i].Bounds.Bottom) : bottom;
        }

        SDL.ShowWindowSystemMenu(_handle, 0, (int)(bottom / UnitsPerPoint));
    }

    /// <summary>Gets whether the user can make the window as large as the display: not one with a size of its own or with a limit.</summary>
    internal bool CanBeLarge => _isResizable && _request.MaxSize is { Width: <= 0, Height: <= 0 };

    /// <summary>Gets whether the window can become small by itself: not one that belongs to another one.</summary>
    internal bool CanBeSmall => _request.Owner is null;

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

    private static SDL.HitTestResult GetResult(WindowPart part) => part switch
    {
        WindowPart.Title => SDL.HitTestResult.Draggable,
        WindowPart.Top => SDL.HitTestResult.ResizeTop,
        WindowPart.TopRight => SDL.HitTestResult.ResizeTopRight,
        WindowPart.Right => SDL.HitTestResult.ResizeRight,
        WindowPart.BottomRight => SDL.HitTestResult.ResizeBottomRight,
        WindowPart.Bottom => SDL.HitTestResult.ResizeBottom,
        WindowPart.BottomLeft => SDL.HitTestResult.ResizeBottomLeft,
        WindowPart.Left => SDL.HitTestResult.ResizeLeft,
        WindowPart.TopLeft => SDL.HitTestResult.ResizeTopLeft,
        _ => SDL.HitTestResult.Normal,
    };
}
