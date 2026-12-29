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

    public SdlWindow(SdlPlatform platform, in WindowRequest request, IWindowSink sink)
    {
        _platform = platform;
        Sink = sink;
        var flags = SDL.WindowFlags.Resizable | SDL.WindowFlags.HighPixelDensity | SDL.WindowFlags.Hidden | platform.Surfaces.WindowFlags;
        var scale = SDL.GetDisplayContentScale(SDL.GetPrimaryDisplay());
        var (width, height) = GetSize(request.Size, scale > 0 ? scale : 1);
        _handle = SdlException.Check(SDL.CreateWindow(request.Title, width, height, flags));
        try
        {
            Id = SDL.GetWindowID(_handle);

            // The system can have opened it on another display.
            if (GetSize(request.Size, 1 / UnitsPerPoint) is var size && size != (width, height))
            {
                SDL.SetWindowSize(_handle, size.Width, size.Height);
            }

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

    public WindowMetrics Metrics => _metrics;

    /// <summary>
    /// Gets the units of the layout in one step of the coordinates of SDL. Those are pixels on Windows and with X11, and points on macOS and with Wayland.
    /// </summary>
    private double UnitsPerPoint => SDL.GetWindowPixelDensity(_handle) / Scale;

    private double Scale => SDL.GetWindowDisplayScale(_handle) is var scale and > 0 ? scale : 1;

    public void SetTitle(string title) => SdlException.Check(SDL.SetWindowTitle(_handle, title));

    public PresentResult Present(PictureRecorder frame, Color background)
    {
        if (!_isShown)
        {
            return PresentFirst(frame, background);
        }

        // With Wayland, a window that is covered can still need one frame after it has got another size.
        var flags = SDL.GetWindowFlags(_handle);
        var isCovered = (flags & SDL.WindowFlags.Occluded) != 0 && !_isExposed;
        _isExposed = false;
        return isCovered || (flags & (SDL.WindowFlags.Minimized | SDL.WindowFlags.Hidden)) != 0
            ? PresentResult.Hidden
            : _surface.Present(frame, background, GetMetrics());
    }

    public void DrawInDrag()
    {
        UpdateMetrics();
        Sink.DrawNow();
    }

    public void Handle(in SDL.WindowEvent e)
    {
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
                Sink.CloseRequested();
                break;
            case SDL.EventType.WindowMouseLeave:
                Send(new InputEvent { Kind = InputEventKind.PointerLeft });
                break;
            case SDL.EventType.WindowFocusGained:
                Send(new InputEvent { Kind = InputEventKind.Activated });
                break;
            case SDL.EventType.WindowFocusLost:
                Send(new InputEvent { Kind = InputEventKind.Deactivated });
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
    private PresentResult PresentFirst(PictureRecorder frame, Color background)
    {
        // With Wayland, a window has no place for a frame until it is shown.
        if (SDL.GetCurrentVideoDriver() == "wayland")
        {
            Show();
        }

        var result = _surface.Present(frame, background, GetMetrics());
        if (!_isShown && result != PresentResult.Again)
        {
            Show();
        }

        return result;

        void Show()
        {
            _isShown = true;
            SdlException.Check(SDL.ShowWindow(_handle));
        }
    }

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
