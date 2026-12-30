// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>A window of SDL.</summary>
internal sealed partial class SdlWindow : IPlatformWindow
{
    // A busy computer can need long, and a size that never comes must not keep the window closed.
    private static readonly TimeSpan s_sizePatience = TimeSpan.FromMilliseconds(500);

    private readonly SdlPlatform _platform;
    private readonly nint _handle;
    private readonly WindowSurface _surface;
    private WindowRequest _request;
    private WindowMetrics _metrics;

    // The units in one step of the coordinates of SDL, for which the size and its limits were set.
    private double _units;

    // The size in units while the window does not fill its display, and whether it has to get this size again: the scale was another one meanwhile.
    private SizeF64 _normalSize;
    private bool _restoresSize;

    // A frame, a new size or another limit of the application is on its way to the window system, which can send events meanwhile.
    private bool _isChanging;

    // SDL was asked for another size, and has not told yet what the window has got.
    private bool _awaitsSize;

    // The size that the first frame waits for, in the coordinates of SDL, and how long.
    private (int Width, int Height)? _firstSize;
    private TimeSpan _firstSizeEnd;
    private bool _isShown;
    private bool _isExposed;
    private bool _isDisposed;

    // What SDL has told until now.
    private WindowState _state;
    private WindowState _firstState;
    private Bitmap? _icon;

    // The connection with the screen readers, when the application wants one.
    private readonly IScreenReaderWindow? _screenReader;

    private readonly FramePace _pace = new();

    // The last frames, by their number in the surface: what the display shows comes later.
    private readonly (long Frame, long Id, TimeSpan Time)[] _presented = new (long, long, TimeSpan)[8];

    // Only for a window that is not transparent.
    private WindowBackground? _background;
    private Color? _backgroundColor;

    // The size for which the last picture was made.
    private Size32 _pictureSize;

    // When somebody has asked for a frame that has not come yet.
    private TimeSpan? _frameRequest;

    public SdlWindow(SdlPlatform platform, in WindowRequest wanted, IWindowSink sink)
    {
        var request = Remember(platform, wanted, out var placement);
        _platform = platform;
        Sink = sink;
        if (request.Kind == WindowKind.Popup)
        {
            _handle = CreatePopup(request);
            try
            {
                Id = SDL.GetWindowID(_handle);
                Input = new SdlInput(platform, this, _handle);
                _pace.Interval = GetInterval();
                _metrics = GetMetrics();
                _surface = platform.Surfaces.Create(_handle, _isTransparent);
                _background = _isTransparent ? null : WindowBackground.Create(_handle);
            }
            catch
            {
                _surface?.Dispose();
                DestroyNativeWindow();
                throw;
            }

            return;
        }

        var flags = (request.SizeToContent ? 0 : SDL.WindowFlags.Resizable) | SDL.WindowFlags.HighPixelDensity | SDL.WindowFlags.Hidden | platform.Surfaces.WindowFlags
            | ((request.State & WindowState.Maximized) != 0 ? SDL.WindowFlags.Maximized : 0)
            | ((request.State & WindowState.FullScreen) != 0 ? SDL.WindowFlags.Fullscreen : 0)
            | GetFrameFlags(request.Frame);
        var scale = SDL.GetDisplayContentScale(SDL.GetPrimaryDisplay());
        var (width, height) = GetSize(request.Size, scale > 0 ? scale : 1);
        _handle = SdlException.Check(SDL.CreateWindow(request.Title, width, height, flags));
        try
        {
            Id = SDL.GetWindowID(_handle);
            Input = new SdlInput(platform, this, _handle);

            // The system can have opened it on another display.
            if (GetSize(request.Size, 1 / UnitsPerPoint) is var size && size != (width, height) && (request.State & (WindowState.Maximized | WindowState.FullScreen)) == 0)
            {
                SDL.SetWindowSize(_handle, size.Width, size.Height);
            }

            _request = request;
            _background = WindowBackground.Create(_handle);
            StartFrame(request);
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
            _state = GetSizeState();
            _pace.Interval = GetInterval();
            _units = UnitsPerPoint;
            _metrics = GetMetrics();
            (_normalSize, _restoresSize) = (request.Size, _state != 0);
            StartPlacement(request, placement);
            _surface = platform.Surfaces.Create(_handle, isTransparent: false);

            // The last one, because it has to end before the window.
            _screenReader = sink.Semantics is { } semantics ? platform.ScreenReaders?.Connect(GetNativeWindow(), semantics) : null;
        }
        catch
        {
            _windowsFrame?.Dispose();
            _background?.Dispose();
            _surface?.Dispose();
            DestroyNativeWindow();
            throw;
        }

        static (int Width, int Height) GetSize(SizeF64 size, double scale) => ((int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale));
    }

    public uint Id { get; }

    /// <summary>Gets the window of SDL.</summary>
    public nint NativeWindow => _handle;

    public IWindowSink Sink { get; }

    /// <summary>Gets the pointer, the keys and the text of this window.</summary>
    public SdlInput Input { get; }

    public WindowMetrics? Metrics => _metrics;

    public IFrameMeter Meter => _surface.Meter;

    /// <summary>Gets the time on the clock of the application.</summary>
    public TimeSpan Now => _platform.Now;

    /// <summary>Gets the size in units.</summary>
    public SizeF64 Size => _metrics.Size;

    /// <summary>Gets when it is time for the next frame, or <see langword="null"/> when nobody wants one.</summary>
    public TimeSpan? FrameDueAt => _frameRequest is { } requested ? _pace.GetNext(requested) : null;

    /// <summary>
    /// Gets the units of the layout in one step of the coordinates of SDL. Those are pixels on Windows and with X11, and points on macOS and with Wayland.
    /// </summary>
    public double UnitsPerPoint => (SDL.GetWindowPixelDensity(_handle) is var density and > 0 ? density : 1) / Scale;

    private double Scale => SDL.GetWindowDisplayScale(_handle) is var scale and > 0 ? scale : 1;

    public void Update(in WindowRequest request)
    {
        if (IsPopup)
        {
            Place(request);
            return;
        }

        _request = request;
        SdlException.Check(SDL.SetWindowTitle(_handle, request.Title));
        _isChanging = true;
        SetLimits(request);
        _isChanging = false;
        SetIcon(request.Icon);
        if (request.SizeToContent)
        {
            ChangeSize(request.Size);
        }
    }

    public void SetSize(SizeF64 size)
    {
        if (!IsPopup && !_request.SizeToContent && GetSizeState() == 0)
        {
            ChangeSize(size);
        }
    }

    private void ChangeSize(SizeF64 wanted)
    {
        _isChanging = true;
        var units = UnitsPerPoint;
        SDL.GetWindowMinimumSize(_handle, out var minWidth, out var minHeight);
        SDL.GetWindowMaximumSize(_handle, out var maxWidth, out var maxHeight);
        var size = (Width: Convert(wanted.Width, minWidth, maxWidth), Height: Convert(wanted.Height, minHeight, maxHeight));
        SDL.SetWindowSize(_handle, size.Width, size.Height);
        _normalSize = wanted;
        if (!_isShown && _firstSize != size)
        {
            (_firstSize, _firstSizeEnd) = (size, Now + s_sizePatience);
        }

        UpdateMetrics();
        _isChanging = false;

        // SDL would limit it, and its answer would never be what was asked for.
        int Convert(double length, int min, int max) => Math.Max(Math.Max(1, min), Math.Min((int)Math.Ceiling((length / units) - .001), max > 0 ? max : int.MaxValue));
    }

    /// <summary>
    /// With X11 a size comes later, and the first frame must have it. No window manager has to agree while the window is hidden. The other windows go on
    /// meanwhile.
    /// </summary>
    /// <returns>Whether the frame is too early.</returns>
    private bool AwaitsFirstSize(in WindowFrame frame)
    {
        if (_firstSize is not { } size)
        {
            return false;
        }

        if (Now < _firstSizeEnd)
        {
            if (SDL.GetWindowSize(_handle, out var width, out var height) && (width, height) != size)
            {
                // Rarely SDL never hears of the first change, on a busy computer. Then a second one is needed.
                SDL.SetWindowSize(_handle, size.Width, size.Height);
                return true;
            }

            UpdateMetrics();
            if (frame.Metrics.Size != _metrics.Size)
            {
                // The scene for this size is on its way.
                return true;
            }
        }

        _firstSize = null;
        return false;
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

    public void SetResponding(bool isResponding) => _platform.IsResponding = isResponding;

    public void RequestFrame() => _frameRequest ??= Now;

    /// <summary>Tells that it is time for a frame, when it is.</summary>
    public void TellFrameDue()
    {
        if (FrameDueAt is not { } due || due > Now)
        {
            return;
        }

        // It can say that a frame still waits.
        ReadShown();
        var now = Now;
        due = FrameDueAt.Value;
        if (due > now)
        {
            return;
        }

        _frameRequest = null;
        var start = _pace.Begin(due, now);

        // SDL does not tell when the display takes an image. What is drawn now is there at the next refresh.
        Sink.FrameDue(new FrameTiming(start + _pace.Interval, _pace.Interval) { IsEstimated = true });
    }

    public void SetCursor(CursorShape cursor) => Input.SetCursor(cursor);

    public void SetTextInput(in TextInputRequest? request) => Input.SetTextInput(request);

    /// <summary>Gets or sets the time between two refreshes of the display. A test has other displays.</summary>
    internal TimeSpan Interval
    {
        get => _pace.Interval;
        set => _pace.Interval = value;
    }

    public bool CanPresent => _pace.CanPresent(Now);

    /// <summary>Gets or sets the background that the system shows beside the picture. A test has one of its own.</summary>
    internal WindowBackground? Background
    {
        get => _background;
        set => _background = value;
    }

    /// <summary>Gets how many frames the window system has got.</summary>
    internal long FrameCount => _surface.FrameCount;

    /// <summary>Called for each move of the pointer over this window.</summary>
    public void OnPointerMoved() => _pace.OnPointerMoved();

    public PresentResult Present(in WindowFrame frame)
    {
        var presented = _surface.FrameCount;
        SetBackground(frame.Background);
        var wasChanging = _isChanging;
        _isChanging = true;
        PresentResult result;
        try
        {
            result = _isShown ? PresentNext(frame) : PresentFirst(frame);
        }
        finally
        {
            _isChanging = wasChanging;
        }

        if (_surface.FrameCount != presented)
        {
            // The first frame of a popup tells whether it needs one.
            SetBackground(frame.Background);
            _background?.OnPresented();
            _pictureSize = frame.Metrics.Pixels;
            var now = Now;
            _pace.OnPresented(now, _surface.LastWait);
            _presented[_surface.FrameCount % _presented.Length] = (_surface.FrameCount, frame.FrameId, now);
        }
        else if (result != PresentResult.Later)
        {
            _pace.EndLate();
        }

        if (result == PresentResult.Shown)
        {
            KeepParts(frame.Parts);
        }
        else if (result == PresentResult.Later)
        {
            _pace.OnLate(Now);
        }

        return result;
    }

    private void SetBackground(Color color)
    {
        if (_background is not null && _backgroundColor != color)
        {
            _backgroundColor = color;
            _background.SetColor((ColorRgba8)color);
        }
    }

    /// <summary>Reads which frames the display has shown, where the driver tells it.</summary>
    private void ReadShown()
    {
        while (_surface.TryReadShown(out var number, out var age))
        {
            if (number > 0 && _presented[number % _presented.Length] is var frame && frame.Frame == number)
            {
                var now = Now;
                _pace.OnShown(frame.Time, now - age, now);
                Sink.FrameShown(frame.Id, new FrameTiming(now - age, _pace.Interval));
            }
        }
    }

    private PresentResult PresentNext(in WindowFrame frame)
    {
        // With Wayland, a window that is covered can still need one frame after it has got another size.
        var flags = SDL.GetWindowFlags(_handle);
        var isCovered = (flags & SDL.WindowFlags.Occluded) != 0 && !_isExposed;
        var result = isCovered || (flags & (SDL.WindowFlags.Minimized | SDL.WindowFlags.Hidden)) != 0
            ? PresentResult.Hidden
            : CheckTransparency(_surface.Present(frame, GetMetrics()));

        // Until the frame is there, it is still needed.
        _isExposed &= result is PresentResult.Again or PresentResult.Later;
        return result;
    }

    /// <summary>Asks for the rate of the display. SDL allocates for the answer, so this happens only when the display can be another one.</summary>
    public void UpdateInterval() => _pace.Interval = GetInterval();

    /// <summary>Draws before the system goes on: the user drags an edge or the title, or the window becomes as large as its display.</summary>
    /// <param name="isNewSize">Whether the window has another size now. Otherwise only something that moves can have another picture.</param>
    public void DrawInEvent(bool isNewSize)
    {
        // A change by the application itself holds up nobody. Its frame comes as each other one.
        if (_isChanging || (isNewSize && (!_isShown || IsPopup)))
        {
            return;
        }

        var presented = _surface.FrameCount;

        // The window can need another size for its new scale. The event of that one comes in this one, and its picture is drawn here.
        _isChanging = true;
        try
        {
            UpdateMetrics();
            if (!isNewSize)
            {
                Sink.Exposed();
            }

            // Nothing else comes until the drag ends, so this frame can wait for an image.
            _surface.IsUrgent = true;
            Sink.DrawNow();
        }
        finally
        {
            _surface.IsUrgent = false;
            _isChanging = false;
        }

        // Not for an application that is slower than the edge, whose picture has the size before.
        if (isNewSize && _surface.FrameCount != presented && _pictureSize == _metrics.Pixels)
        {
            _background?.WaitForScreen();
        }
    }

    public void Handle(in SDL.WindowEvent e)
    {
        Input.Handle(e);
        UpdateState(e);
        switch (e.Type)
        {
            case SDL.EventType.WindowResized or SDL.EventType.WindowPixelSizeChanged or SDL.EventType.WindowDisplayScaleChanged or SDL.EventType.WindowDisplayChanged:
                _awaitsSize &= e.Type != SDL.EventType.WindowResized;
                UpdateMetrics();
                if (e.Type == SDL.EventType.WindowDisplayChanged)
                {
                    UpdateInterval();
                }

                break;
            case SDL.EventType.WindowExposed or SDL.EventType.WindowShown or SDL.EventType.WindowRestored:
                _isExposed |= e.Type == SDL.EventType.WindowExposed;
                _surface.Invalidate();
                Sink.Exposed();
                if (_restoresSize)
                {
                    UpdateMetrics();
                }

                break;
            case SDL.EventType.WindowEnterFullscreen or SDL.EventType.WindowLeaveFullscreen:
                if (_hitTest is not null && _platform.IsCocoa && e.Type == SDL.EventType.WindowLeaveFullscreen)
                {
                    // SDL gives the window its own style again.
                    ApplyMacFrame();
                }

                // SDL has asked for the corners of its own, and does not know the shadow.
                _windowsFrame?.AskForEdges(isFullScreen: e.Type == SDL.EventType.WindowEnterFullscreen);
                UpdateMetrics();
                break;
            case SDL.EventType.WindowHitTest:
                OnFramePressed(in e);
                break;
            case SDL.EventType.WindowMoved:
                if (IsPopup)
                {
                    OnPopupMoved();
                }

                break;
            case SDL.EventType.WindowCloseRequested:
                Sink.CloseRequested(IsPopup ? CloseReason.Dismissed : CloseReason.User);
                break;
        }

        UpdatePlacement();
        if (_screenReader is not null && e.Type is (SDL.EventType.WindowMoved or SDL.EventType.WindowResized or SDL.EventType.WindowShown))
        {
            TellPlace(_screenReader);
        }
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            _platform.Remove(this);
            KeepPlacement();
            _screenReader?.Dispose();
            _windowsFrame?.Dispose();
            _background?.Dispose();
            _surface.Dispose();
            DestroyNativeWindow();
        }
    }

    private void DestroyNativeWindow()
    {
        SDL.DestroyWindow(_handle);

        // SDL can still call the functions of this object until here.
        GC.KeepAlive(this);
    }

    /// <summary>Shows the window with its first frame, and not empty before it.</summary>
    private PresentResult PresentFirst(in WindowFrame frame)
    {
        if (AwaitsFirstSize(frame))
        {
            return PresentResult.Later;
        }

        // With Wayland, a window has no place for a frame until it is shown.
        if (SDL.GetCurrentVideoDriver() == "wayland")
        {
            Show();
        }

        var result = CheckTransparency(_surface.Present(frame, GetMetrics()));
        if (!_isShown && result is not (PresentResult.Again or PresentResult.Later))
        {
            Show();
        }

        return result;

        void Show()
        {
            _isShown = true;
            SdlException.Check(SDL.ShowWindow(_handle));
            PlaceShown();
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
            SDL.EventType.WindowShown when (SDL.GetWindowFlags(_handle) & SDL.WindowFlags.Minimized) == 0 => _state & ~WindowState.Hidden,
            SDL.EventType.WindowRestored => (_state & ~(WindowState.Hidden | WindowState.Maximized)) | (GetSizeState() & WindowState.Maximized),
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

        if (((state ^ _state) & WindowState.Active) != 0)
        {
            _screenReader?.SetActive((state & WindowState.Active) != 0);
        }

        _state = state;
        if ((state & WindowState.Hidden) != 0)
        {
            _frameRequest = null;
            _pace.EndLate();
        }

        Sink.StateChanged(state);
    }

    /// <summary>Gets an object of the window system that belongs to a window.</summary>
    /// <exception cref="SdlException">The window has none.</exception>
    public static nint GetPointer(nint window, string name) => SdlException.Check(SDL.GetPointerProperty(SDL.GetWindowProperties(window), name, 0));

    private NativeWindow GetNativeWindow()
    {
        var properties = SDL.GetWindowProperties(_handle);
        return SDL.GetCurrentVideoDriver() switch
        {
            "windows" => new NativeWindow(NativeWindowKind.Windows, SDL.GetPointerProperty(properties, SDL.Props.WindowWin32HWNDPointer, 0)),
            "cocoa" => new NativeWindow(NativeWindowKind.MacOS, SDL.GetPointerProperty(properties, SDL.Props.WindowCocoaWindowPointer, 0)),
            "x11" => new NativeWindow(NativeWindowKind.X11, (nint)SDL.GetNumberProperty(properties, SDL.Props.WindowX11WindowNumber, 0)),
            "wayland" => new NativeWindow(NativeWindowKind.Wayland, SDL.GetPointerProperty(properties, SDL.Props.WindowWaylandSurfacePointer, 0)),
            _ => default,
        };
    }

    /// <summary>With X11, a screen reader does not get the place of a window from the system. With Wayland, nobody knows it.</summary>
    private void TellPlace(IScreenReaderWindow screenReader)
    {
        if (_platform.IsX11 && SDL.GetWindowPosition(_handle, out var x, out var y) && SDL.GetWindowSize(_handle, out var width, out var height))
        {
            SDL.GetWindowBordersSize(_handle, out var top, out var left, out var bottom, out var right);
            screenReader.SetPlace(new RectF64(x - left, y - top, x + width + right, y + height + bottom), RectF64.FromSize(x, y, width, height));
        }
    }

    private WindowState GetSizeState()
    {
        var flags = SDL.GetWindowFlags(_handle);
        return ((flags & SDL.WindowFlags.Maximized) != 0 ? WindowState.Maximized : 0) | ((flags & SDL.WindowFlags.Fullscreen) != 0 ? WindowState.FullScreen : 0);
    }

    private void SetLimits(in WindowRequest request)
    {
        var scale = 1 / UnitsPerPoint;
        // SDL refuses a minimum above the last maximum.
        SDL.SetWindowMaximumSize(_handle, 0, 0);
        var least = GetLeastSize(request);
        SDL.SetWindowMinimumSize(_handle, Convert(least.Width), Convert(least.Height));
        var (width, height) = (Convert(request.MaxSize.Width), Convert(request.MaxSize.Height));
        if (width > 0 || height > 0)
        {
            // On Windows SDL forgets the limit of one side when the other one has none, and X11 takes 0 for a limit.
            const int NoLimit = ushort.MaxValue;
            SDL.SetWindowMaximumSize(_handle, width > 0 ? width : NoLimit, height > 0 ? height : NoLimit);
        }

        _windowsFrame?.UpdateStyle();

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

    private void UpdateMetrics()
    {
        var isNormal = !IsPopup && (GetSizeState() | (_state & (WindowState.Maximized | WindowState.FullScreen))) == 0;
        var units = UnitsPerPoint;
        if (units != _units && !IsPopup)
        {
            // Another display, or another setting of the user. SDL keeps a size only where its coordinates are points, and on Windows by itself.
            (_units, _restoresSize) = (units, true);
            SetLimits(_request);
            _platform.PlacePopups(this);
        }

        if (_restoresSize && isNormal)
        {
            _restoresSize = false;
            var isOfContent = _request.SizeToContent && Math.Abs(_normalSize.Width - _request.Size.Width) < 1 && Math.Abs(_normalSize.Height - _request.Size.Height) < 1;
            if (FindSizeToKeep(isOfContent ? _request.Size : _normalSize, units, SDL.GetWindowSize(_handle, out var pointsX, out var pointsY) ? (pointsX, pointsY) : default, isOfContent) is var (width, height))
            {
                SDL.SetWindowSize(_handle, width, height);
                _awaitsSize = true;
            }
        }

        var metrics = GetMetrics();
        if (isNormal && !_awaitsSize)
        {
            _normalSize = metrics.Size;
        }

        if (metrics != _metrics && metrics.Pixels is { Width: > 0, Height: > 0 })
        {
            _metrics = metrics;
            Sink.Resized(metrics);
        }
    }

    /// <summary>Finds the size in the coordinates of SDL with which a window keeps its size in units, or <see langword="null"/> when it has it.</summary>
    /// <param name="size">The size in units.</param>
    /// <param name="units">The units in one step of the coordinates.</param>
    /// <param name="points">The size that it has.</param>
    /// <param name="isOfContent">Whether it is the size of the content, which needs all of it.</param>
    internal static (int Width, int Height)? FindSizeToKeep(SizeF64 size, double units, (int Width, int Height) points, bool isOfContent)
    {
        if (isOfContent)
        {
            // A text that has less than its width gets another line.
            var needed = (Width: (int)Math.Ceiling((size.Width / units) - .001), Height: (int)Math.Ceiling((size.Height / units) - .001));
            return needed.Width > points.Width || needed.Height > points.Height || points.Width > needed.Width + 1 || points.Height > needed.Height + 1 ? needed : null;
        }

        var wanted = (Width: (int)Math.Round(size.Width / units), Height: (int)Math.Round(size.Height / units));

        // The system rounds in its own way.
        return Math.Abs(wanted.Width - points.Width) > 1 || Math.Abs(wanted.Height - points.Height) > 1 ? wanted : null;
    }

    /// <summary>Reads the size and what belongs to it. Each frame does it, so it allocates nothing.</summary>
    internal WindowMetrics GetMetrics()
    {
        SdlException.Check(SDL.GetWindowSizeInPixels(_handle, out var width, out var height));
        var scale = Scale;
        return new WindowMetrics(new SizeF64(width / scale, height / scale), new Size32(width, height), scale) { PlaceInOwner = _placeInOwner, IsTransparent = _isTransparent, SystemButtons = GetSystemButtons() };
    }
}
