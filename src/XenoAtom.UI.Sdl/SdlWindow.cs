// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>A window of SDL.</summary>
internal sealed class SdlWindow : IPlatformWindow
{
    private readonly SdlPlatform _platform;
    private readonly nint _handle;
    private readonly WindowSurface _surface;
    private WindowMetrics _metrics;
    private bool _isShown;
    private bool _isExposed;
    private bool _isDisposed;

    // What SDL has told until now.
    private WindowState _state;
    private WindowState _firstState;
    private Bitmap? _icon;

    // When the last frame was due. The next ones follow it in the rhythm of the display.
    private TimeSpan? _lastDue;
    private TimeSpan _interval;

    public SdlWindow(SdlPlatform platform, in WindowRequest request, IWindowSink sink)
    {
        _platform = platform;
        Sink = sink;
        var flags = SDL.WindowFlags.Resizable | SDL.WindowFlags.HighPixelDensity | SDL.WindowFlags.Hidden | platform.Surfaces.WindowFlags
            | ((request.State & WindowState.Maximized) != 0 ? SDL.WindowFlags.Maximized : 0)
            | ((request.State & WindowState.FullScreen) != 0 ? SDL.WindowFlags.Fullscreen : 0)
            | (request.Frame == WindowFrameKind.None ? SDL.WindowFlags.Borderless : 0);
        var scale = SDL.GetDisplayContentScale(SDL.GetPrimaryDisplay());
        var (width, height) = GetSize(request.Size, scale > 0 ? scale : 1);
        _handle = SdlException.Check(SDL.CreateWindow(request.Title, width, height, flags));
        try
        {
            Id = SDL.GetWindowID(_handle);

            // The system can have opened it on another display.
            if (GetSize(request.Size, 1 / UnitsPerPoint) is var size && size != (width, height) && (request.State & (WindowState.Maximized | WindowState.FullScreen)) == 0)
            {
                SDL.SetWindowSize(_handle, size.Width, size.Height);
            }

            SetLimits(request);
            SetIcon(request.Icon);
            if (request.Owner is SdlWindow owner)
            {
                // Some systems cannot do it. Then the window stays where the user puts it.
                SDL.SetWindowParent(_handle, owner._handle);
                if (request.IsModal)
                {
                    SDL.SetWindowModal(_handle, true);
                }
            }

            _firstState = request.State;
            _metrics = GetMetrics();
            _surface = platform.Surfaces.Create(_handle);
        }
        catch
        {
            SDL.DestroyWindow(_handle);
            throw;
        }

        static (int Width, int Height) GetSize(SizeF64 size, double scale) => ((int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale));
    }

    public uint Id { get; }

    public IWindowSink Sink { get; }

    public WindowMetrics? Metrics => _metrics;

    /// <summary>Gets when it is time for the next frame, or <see langword="null"/> when nobody wants one.</summary>
    public TimeSpan? FrameDueAt { get; private set; }

    /// <summary>
    /// Gets the units of the layout in one step of the coordinates of SDL. Those are pixels on Windows and with X11, and points on macOS and with Wayland.
    /// </summary>
    private double UnitsPerPoint => SDL.GetWindowPixelDensity(_handle) / Scale;

    private double Scale => SDL.GetWindowDisplayScale(_handle) is var scale and > 0 ? scale : 1;

    public void Update(in WindowRequest request)
    {
        SdlException.Check(SDL.SetWindowTitle(_handle, request.Title));
        SetLimits(request);
        SetIcon(request.Icon);
    }

    public void SetState(WindowState state)
    {
        if (!_isShown)
        {
            _firstState = state;
        }

        if ((state & WindowState.Hidden) != 0)
        {
            if (_isShown)
            {
                SDL.MinimizeWindow(_handle);
            }

            return;
        }

        // A system can refuse each of them. The events tell what has happened.
        if ((_state & WindowState.Hidden) != 0)
        {
            SDL.RestoreWindow(_handle);
        }

        SDL.SetWindowFullscreen(_handle, (state & WindowState.FullScreen) != 0);
        if ((state & WindowState.Maximized) != 0)
        {
            SDL.MaximizeWindow(_handle);
        }
        else if ((SDL.GetWindowFlags(_handle) & SDL.WindowFlags.Maximized) != 0)
        {
            SDL.RestoreWindow(_handle);
        }
    }

    public void Activate()
    {
        if (_isShown)
        {
            SDL.RaiseWindow(_handle);
        }
    }

    public void RequestFrame()
    {
        if (FrameDueAt is null)
        {
            var now = _platform.Now;
            _interval = GetInterval();
            FrameDueAt = _lastDue + _interval is { } next && next > now ? next : now;
        }
    }

    /// <summary>Tells that it is time for a frame, when it is.</summary>
    public void TellFrameDue()
    {
        if (FrameDueAt is not { } due || _platform.Now is var now && due > now)
        {
            return;
        }

        FrameDueAt = null;

        // After a long pause the rhythm starts again.
        var start = now - due < _interval ? due : now;
        _lastDue = start;

        // SDL does not tell when the display takes an image. What is drawn now is there at the next refresh.
        Sink.FrameDue(new FrameTiming(start + _interval, _interval) { IsEstimated = true });
    }

    public void SetCursor(CursorShape cursor)
    {
    }

    public void SetTextInput(in TextInputRequest? request)
    {
    }

    public PresentResult Present(in WindowFrame frame)
    {
        if (!_isShown)
        {
            return PresentFirst(frame);
        }

        // With Wayland, a window that is covered can still need one frame after it has got another size.
        var flags = SDL.GetWindowFlags(_handle);
        var isCovered = (flags & SDL.WindowFlags.Occluded) != 0 && !_isExposed;
        _isExposed = false;
        return isCovered || (flags & (SDL.WindowFlags.Minimized | SDL.WindowFlags.Hidden)) != 0
            ? PresentResult.Hidden
            : _surface.Present(frame, GetMetrics());
    }

    public void DrawInDrag()
    {
        UpdateMetrics();
        Sink.DrawNow();
    }

    public void Handle(in SDL.WindowEvent e)
    {
        UpdateState(e);
        switch (e.Type)
        {
            case SDL.EventType.WindowResized or SDL.EventType.WindowPixelSizeChanged or SDL.EventType.WindowDisplayScaleChanged or SDL.EventType.WindowDisplayChanged:
                UpdateMetrics();
                break;
            case SDL.EventType.WindowExposed or SDL.EventType.WindowShown or SDL.EventType.WindowRestored:
                _isExposed |= e.Type == SDL.EventType.WindowExposed;
                _surface.Invalidate();
                Sink.Exposed();
                break;
            case SDL.EventType.WindowCloseRequested:
                Sink.CloseRequested(CloseReason.User);
                break;
            case SDL.EventType.WindowMouseLeave:
                Send(new InputEvent { Kind = InputEventKind.PointerLeft });
                break;
        }
    }

    public void Handle(in SDL.MouseMotionEvent e) => Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = GetPosition(e.X, e.Y), Modifiers = SdlKeys.GetModifiers(SDL.GetModState()) });

    public void Handle(in SDL.MouseButtonEvent e)
    {
        // 1 is the left one, 2 the one in the middle and 3 the right one. Others have no name here yet.
        var button = e.Button switch
        {
            1 => PointerButton.Left,
            2 => PointerButton.Middle,
            3 => PointerButton.Right,
            _ => PointerButton.None,
        };
        if (button != PointerButton.None)
        {
            Send(new InputEvent
            {
                Kind = e.Down ? InputEventKind.PointerPressed : InputEventKind.PointerReleased,
                Position = GetPosition(e.X, e.Y),
                Button = button,
                Modifiers = SdlKeys.GetModifiers(SDL.GetModState()),
            });
        }
    }

    public void Handle(in SDL.KeyboardEvent e) => Send(new InputEvent
    {
        Kind = e.Down ? InputEventKind.KeyDown : InputEventKind.KeyUp,
        Key = SdlKeys.GetKey(e.Key),
        Modifiers = SdlKeys.GetModifiers(e.Mod),
        IsRepeat = e.Repeat,
    });

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            _platform.Remove(this);
            _surface.Dispose();
            SDL.DestroyWindow(_handle);
        }
    }

    /// <summary>Shows the window with its first frame, and not empty before it.</summary>
    private PresentResult PresentFirst(in WindowFrame frame)
    {
        // With Wayland, a window has no place for a frame until it is shown.
        if (SDL.GetCurrentVideoDriver() == "wayland")
        {
            Show();
        }

        var result = _surface.Present(frame, GetMetrics());
        if (!_isShown && result is not (PresentResult.Again or PresentResult.Later))
        {
            Show();
        }

        return result;

        void Show()
        {
            _isShown = true;
            SdlException.Check(SDL.ShowWindow(_handle));
            if ((_firstState & WindowState.Hidden) != 0)
            {
                SDL.MinimizeWindow(_handle);
            }
        }
    }

    private void UpdateState(in SDL.WindowEvent e)
    {
        var state = e.Type switch
        {
            SDL.EventType.WindowFocusGained => _state | WindowState.Active,
            SDL.EventType.WindowFocusLost => _state & ~WindowState.Active,
            SDL.EventType.WindowMinimized or SDL.EventType.WindowHidden => _state | WindowState.Hidden,
            SDL.EventType.WindowShown => _state & ~WindowState.Hidden,
            SDL.EventType.WindowRestored => (_state & ~(WindowState.Hidden | WindowState.Maximized))
                | ((SDL.GetWindowFlags(_handle) & SDL.WindowFlags.Maximized) != 0 ? WindowState.Maximized : 0),
            SDL.EventType.WindowMaximized => (_state & ~WindowState.Hidden) | WindowState.Maximized,
            SDL.EventType.WindowEnterFullscreen => _state | WindowState.FullScreen,
            SDL.EventType.WindowLeaveFullscreen => _state & ~WindowState.FullScreen,
            SDL.EventType.WindowOccluded => _state | WindowState.Covered,

            // SDL sends it when a part of the window can be seen again.
            SDL.EventType.WindowExposed => _state & ~WindowState.Covered,
            _ => _state,
        };
        if (state == _state)
        {
            return;
        }

        _state = state;
        if ((state & WindowState.Hidden) != 0)
        {
            FrameDueAt = null;
        }

        Sink.StateChanged(state);
    }

    private void SetLimits(in WindowRequest request)
    {
        var scale = 1 / UnitsPerPoint;
        SDL.SetWindowMinimumSize(_handle, Convert(request.MinSize.Width), Convert(request.MinSize.Height));
        SDL.SetWindowMaximumSize(_handle, Convert(request.MaxSize.Width), Convert(request.MaxSize.Height));

        int Convert(double length) => length > 0 ? (int)Math.Min(Math.Round(length * scale), int.MaxValue) : 0;
    }

    /// <summary>Changes the icon. On a Mac it is the one of the whole application, in the Dock.</summary>
    private unsafe void SetIcon(Bitmap? icon)
    {
        if (icon is null || ReferenceEquals(icon, _icon))
        {
            // SDL has no way back to the icon of the program.
            return;
        }

        _icon = icon;
        var pixels = icon.ConvertTo(BitmapFormat.Rgba8Srgb, icon.Alpha == BitmapAlpha.Opaque ? BitmapAlpha.Opaque : BitmapAlpha.Straight);
        fixed (byte* data = pixels.Pixels)
        {
            // SDL copies the pixels into the window.
            var surface = SdlException.Check(SDL.CreateSurfaceFrom(pixels.Width, pixels.Height, SDL.PixelFormat.ABGR8888, (nint)data, pixels.Stride));

            // Not each system has icons on windows.
            SDL.SetWindowIcon(_handle, surface);
            SDL.DestroySurface(surface);
        }
    }

    /// <summary>Gets the time between two frames of the display.</summary>
    private TimeSpan GetInterval()
        => SDL.GetCurrentDisplayMode(SDL.GetDisplayForWindow(_handle)) is { RefreshRate: > 1 and var rate } ? TimeSpan.FromSeconds(1 / (double)rate) : TimeSpan.FromSeconds(1) / 60;

    private void Send(in InputEvent input) => Sink.Input(input);

    private PointF64 GetPosition(float x, float y) => new(x * UnitsPerPoint, y * UnitsPerPoint);

    private void UpdateMetrics()
    {
        var metrics = GetMetrics();
        if (metrics != _metrics && metrics.Pixels is { Width: > 0, Height: > 0 })
        {
            _metrics = metrics;
            Sink.Resized(metrics);
        }
    }

    private WindowMetrics GetMetrics()
    {
        SdlException.Check(SDL.GetWindowSizeInPixels(_handle, out var width, out var height));
        var scale = Scale;
        return new WindowMetrics(new SizeF64(width / scale, height / scale), new Size32(width, height), scale);
    }
}
