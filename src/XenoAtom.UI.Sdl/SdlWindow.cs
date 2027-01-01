// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.Versioning;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>A window of SDL.</summary>
internal sealed partial class SdlWindow : IPlatformWindow
{
    // A busy computer can need long, and a size that never comes must not keep the window closed.
    private static readonly TimeSpan s_sizePatience = TimeSpan.FromMilliseconds(500);

    private readonly SdlPlatform _platform;
    private readonly SDL_Window _handle;
    private readonly WindowSurface _surface;
    private WindowRequest _request;
    private WindowMetrics _metrics;

    // The units in one step of the coordinates of SDL, for which the size and its limits were set.
    private double _units;

    // The size in units while the window does not fill its display, and whether it has to get this size again: the scale was another one meanwhile.
    private SizeF64 _normalSize;
    private bool _restoresSize;

    // Whether the window was maximized or full screen when it was hidden, or was asked to become it since then. With Wayland SDL cannot take this back before somebody sees it.
    private WindowState _hiddenSizeState;

    // The window was asked to hide, and a window manager of X11 has not done it yet. Without it, a window that is wanted back at once would stay away.
    private bool _isHiding;

    // The limits have to be set as soon as somebody sees the window again.
    private bool _awaitsLimits;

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
    private readonly (long Frame, long Id, TimeSpan Time, int Refreshes)[] _presented = new (long, long, TimeSpan, int)[8];

    // An image is free after there was none. The thread that waits for it sets this.
    private volatile bool _isImageReady;

    // A window that has given no frame for so long is at rest. A caret that blinks is none.
    private static readonly TimeSpan s_restAfter = TimeSpan.FromSeconds(2);

    // When the surface gives back what only the next frame needs, if it has something.
    private TimeSpan? _restAt;

    // Only for a window that is not transparent.
    private WindowBackground? _background;
    private Color? _backgroundColor;

    // The size for which the last picture was made.
    private Size32 _pictureSize;

    // When somebody has asked for a frame that has not come yet.
    private TimeSpan? _frameRequest;

    // With Wayland, a window that has not been asked for its next frame for so long is one that nobody sees. A compositor that is busy needs less.
    private static readonly TimeSpan s_unseenAfter = TimeSpan.FromMilliseconds(500);

    // What tells when the compositor of Wayland wants the next frame, the size of the last one in pixels, and until when it can still be on its way to the display.
    private WantedFrames? _wanted;
    private Size32 _givenSize;
    private TimeSpan _givenEnd;

    // The compositor has asked for no frame until then.
    private bool _isUnseen;

    public SdlWindow(SdlPlatform platform, in WindowRequest wanted, IWindowSink sink)
    {
        if (wanted.Parent is not null)
        {
            throw new NotSupportedException("Desktop windows cannot be embedded in a native parent.");
        }

        var request = Remember(platform, wanted, out var placement);
        _platform = platform;
        Sink = sink;
        if (request.Kind == WindowKind.Popup)
        {
            _handle = CreatePopup(request);
            try
            {
                Id = SDL_GetWindowID(_handle);
                Input = new SdlInput(platform, this, _handle);
                _pace.Interval = GetInterval();
                _metrics = GetMetrics();
                _surface = platform.Surfaces.Create(_handle, _isTransparent);
                _surface.ImageReady = OnImageReady;
                _background = _isTransparent ? null : WindowBackground.Create(_handle);
                _wanted = CreateWanted();
                OfferDrops();
            }
            catch
            {
                _wanted?.Dispose();
                _surface?.Dispose();
                DestroyNativeWindow();
                throw;
            }

            return;
        }

        var flags = (IsFixed(request) ? 0 : SDL_WindowFlags.SDL_WINDOW_RESIZABLE) | SDL_WindowFlags.SDL_WINDOW_HIGH_PIXEL_DENSITY | SDL_WindowFlags.SDL_WINDOW_HIDDEN | platform.Surfaces.WindowFlags
            | ((request.State & WindowState.Maximized) != 0 ? SDL_WindowFlags.SDL_WINDOW_MAXIMIZED : 0)
            | ((request.State & WindowState.FullScreen) != 0 ? SDL_WindowFlags.SDL_WINDOW_FULLSCREEN : 0)
            | (request.IsTool ? SDL_WindowFlags.SDL_WINDOW_UTILITY : 0)
            | (request.IsAlwaysOnTop ? SDL_WindowFlags.SDL_WINDOW_ALWAYS_ON_TOP : 0)
            | GetFrameFlags(request.Frame);
        var scale = SDL_GetDisplayContentScale(SDL_GetPrimaryDisplay());
        var (width, height) = GetSize(request.Size, scale > 0 ? scale : 1);
        _handle = request.IsTransparent ? CreateTransparent(request.Title, width, height, flags, request.Owner) : SdlException.Check(SDL_CreateWindow(request.Title, width, height, flags));
        try
        {
            Id = SDL_GetWindowID(_handle);
            Input = new SdlInput(platform, this, _handle);

            // The system can have opened it on another display.
            if (GetSize(request.Size, 1 / UnitsPerPoint) is var size && size != (width, height) && (request.State & (WindowState.Maximized | WindowState.FullScreen)) == 0)
            {
                SDL_SetWindowSize(_handle, size.Width, size.Height);
            }

            _request = request;
            OfferDrops();
            _background = _isTransparent ? null : WindowBackground.Create(_handle);
            StartFrame(request);
            SetLimits(request);
            SetIcon(request.Icon);
            if (request.Owner is SdlWindow { _isDisposed: false } owner)
            {
                // Some systems cannot do it. Then the window stays where the user puts it.
                SDL_SetWindowParent(_handle, owner._handle);

                // Not on macOS. It would block all windows of the application there, and not only the owner, which the framework blocks itself. And SDL can sleep for ever: it runs
                // the modal session of AppKit after its last look at its queue, and this session takes the event that should wake it.
                if (request.IsModal && !platform.IsCocoa)
                {
                    SDL_SetWindowModal(_handle, true);
                }
            }

            _firstState = request.State;
            _state = GetSizeState();
            _pace.Interval = GetInterval();
            _units = UnitsPerPoint;
            _metrics = GetMetrics();
            (_normalSize, _restoresSize) = (request.Size, _state != 0);
            StartPlacement(request, placement);
            _surface = platform.Surfaces.Create(_handle, _isTransparent);
            _surface.ImageReady = OnImageReady;
            _wanted = CreateWanted();

            // The last one, because it has to end before the window.
            _screenReader = sink.Semantics is { } semantics ? platform.ScreenReaders?.Connect(GetNativeWindow(), semantics) : null;
        }
        catch
        {
            _windowsFrame?.Dispose();
            _background?.Dispose();
            _wanted?.Dispose();
            _surface?.Dispose();
            DestroyNativeWindow();
            throw;
        }

        static (int Width, int Height) GetSize(SizeF64 size, double scale) => ((int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale));
    }

    public uint Id { get; }

    /// <summary>Gets the window of SDL.</summary>
    public SDL_Window NativeWindow => _handle;

    public IWindowSink Sink { get; }

    /// <summary>Gets whether the window has gone.</summary>
    public bool IsDisposed => _isDisposed;

    /// <summary>Gets or sets what closes the dialog of the system over this window, and says whether it has ended. A window that never had one has none.</summary>
    public Func<bool>? SystemDialog { get; set; }

    /// <summary>Gets whether something in the window, or in the one below a popup, takes what the user drops from another application.</summary>
    public bool TakesDrops => Root._request.TakesDrops;

    /// <summary>Gets the pointer, the keys and the text of this window.</summary>
    public SdlInput Input { get; }

    public WindowMetrics? Metrics => _metrics;

    public IFrameMeter Meter => _surface.Meter;

    /// <summary>Gets the time on the clock of the application.</summary>
    public TimeSpan Now => _platform.Now;

    /// <summary>Gets the size in units.</summary>
    public SizeF64 Size => _metrics.Size;

    /// <summary>Gets when it is time for the next frame, or <see langword="null"/> when nobody wants one.</summary>
    public TimeSpan? FrameDueAt => _frameRequest is not { } requested ? null : IsGiven(_metrics.Pixels) ? _givenEnd : _pace.GetNext(requested);

    /// <summary>Gets when this window has something to do: its next frame, or to give back what it does not need at rest.</summary>
    public TimeSpan? WakeAt => FrameDueAt is { } frame && !(_restAt < frame) ? frame : _restAt;

    /// <summary>
    /// Gets the units of the layout in one step of the coordinates of SDL. Those are pixels on Windows and with X11, and points on macOS and with Wayland.
    /// </summary>
    public double UnitsPerPoint => (SDL_GetWindowPixelDensity(_handle) is var density and > 0 ? density : 1) / Scale;

    private double Scale => SDL_GetWindowDisplayScale(_handle) is var scale and > 0 ? scale : 1;

    public void Update(in WindowRequest request)
    {
        if (IsPopup)
        {
            Place(request);
            return;
        }

        var old = _request;

        // It can come before the window is shown, and only the first request knows this.
        _request = request with { PlacedIn = old.PlacedIn };
        if (request.TakesDrops != old.TakesDrops)
        {
            OfferDrops();
        }

        if (IsFixed(request) != IsFixed(old))
        {
            // Windows asks for the style of the window during the call.
            _isResizable = _hasEdges && !IsFixed(request);
            SDL_SetWindowResizable(_handle, !IsFixed(request));
        }

        if (request.IsAlwaysOnTop != old.IsAlwaysOnTop)
        {
            // With Wayland it does nothing.
            SDL_SetWindowAlwaysOnTop(_handle, request.IsAlwaysOnTop);
        }

        SdlException.Check(SDL_SetWindowTitle(_handle, request.Title));
        _isChanging = true;
        SetLimits(request);
        _isChanging = false;
        SetIcon(request.Icon);
        if (request.SizeToContent)
        {
            ChangeSize(request.Size);
        }

        UpdateGrip();
    }

    /// <summary>Offers the window for what the user drags from another application, or not. Only on macOS each window can say it for itself.</summary>
    private void OfferDrops()
    {
        _platform.OfferDrops(_request);
        if (_platform.IsCocoa)
        {
            MacFrame.SetDrops(GetPointer(_handle, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER), TakesDrops);
        }
    }

    public IPlatformWindow? FindWindow(PointF64 position, out PointF64 place) => _platform.FindWindow(this, position, out place);

    public bool DragOut(DropContent content)
        => _platform.IsCocoa ? DragOutOfMacOS(content) : OperatingSystem.IsWindows() && DragOutOfWindows(content);

    private bool DragOutOfMacOS(DropContent content)
    {
        if (!MacDragOut.Start(GetPointer(_handle, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER), content, OnEnded))
        {
            return false;
        }

        _platform.Drops?.ReadModifiers = static () => MacDragOut.GetModifiers();
        return true;

        // AppKit can tell the end before SDL has told what was dropped on a window of the application, and that is the same drag.
        void OnEnded(DropEffect effect) => _platform.AfterDrops(() =>
        {
            _platform.Drops?.EndOwn();
            Sink.DragOutEnded(effect);
        });
    }

    [SupportedOSPlatform("windows")]
    private bool DragOutOfWindows(DropContent content)
    {
        if (WindowsDragOut.Prepare(GetPointer(_handle, SDL_PROP_WINDOW_WIN32_HWND_POINTER), content, Sink) is not { } drag)
        {
            return false;
        }

        _platform.DragLater(drag);
        return true;
    }

    public void SetSize(SizeF64 size)
    {
        if (!IsPopup && !_request.SizeToContent && HasOwnSize)
        {
            ChangeSize(size);
        }
    }

    private void ChangeSize(SizeF64 wanted)
    {
        _isChanging = true;
        var units = UnitsPerPoint;
        SDL_GetWindowMinimumSize(_handle, out var minWidth, out var minHeight);
        SDL_GetWindowMaximumSize(_handle, out var maxWidth, out var maxHeight);
        var size = (Width: Convert(wanted.Width, minWidth, maxWidth), Height: Convert(wanted.Height, minHeight, maxHeight));
        SDL_SetWindowSize(_handle, size.Width, size.Height);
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
            if (SDL_GetWindowSize(_handle, out var width, out var height) && (width, height) != size)
            {
                // Rarely SDL never hears of the first change, on a busy computer. Then a second one is needed.
                SDL_SetWindowSize(_handle, size.Width, size.Height);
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
                Hide();
            }

            return;
        }

        // A system can refuse each of them. The events tell what has happened.
        if (IsHidden || _isHiding)
        {
            _hiddenSizeState |= state & (WindowState.Maximized | WindowState.FullScreen);
            _isHiding = false;
            SDL_RestoreWindow(_handle);
        }

        SDL_SetWindowFullscreen(_handle, (state & WindowState.FullScreen) != 0);
        if ((state & WindowState.Maximized) != 0)
        {
            SDL_MaximizeWindow(_handle);
        }
        else if ((SDL_GetWindowFlags(_handle) & SDL_WindowFlags.SDL_WINDOW_MAXIMIZED) != 0)
        {
            SDL_RestoreWindow(_handle);
        }
    }

    private void Hide()
    {
        if (!IsHidden && _platform.IsWayland)
        {
            // The compositor can still have a question, such as whether the window can be maximized. SDL forgets the answer when it comes to a hidden window.
            SDL_SyncWindow(_handle);
        }

        _hiddenSizeState |= GetSizeState();
        _isHiding = true;
        SDL_MinimizeWindow(_handle);
    }

    public void Activate()
    {
        if (_isShown)
        {
            AcceptKeyboard();
            SDL_RaiseWindow(_handle);
        }
    }

    public void SetResponding(bool isResponding) => _platform.IsResponding = isResponding;

    public void RequestFrame() => _frameRequest ??= Now;

    /// <summary>Tells that it is time for a frame, when it is.</summary>
    public void TellFrameDue()
    {
        _pace.EndTurn();
        UpdateUnseen();
        if (_restAt <= Now)
        {
            Rest();
        }

        if (_isImageReady)
        {
            _isImageReady = false;
            _pace.OnImageReady(Now);
        }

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

        FieldHelper.Clear(ref _frameRequest);
        var start = _pace.Begin(due, now);

        // SDL does not tell when the display takes an image. What is drawn now is there at the next refresh.
        Sink.FrameDue(new FrameTiming(start + _pace.Interval, _pace.Interval) { IsEstimated = true });
    }

    private void Rest()
    {
        using var pool = new MacPool();
        FieldHelper.Clear(ref _restAt);
        _surface.Rest();
    }

    private void OnImageReady()
    {
        _isImageReady = true;
        _platform.Wake();
    }

    public void SetCursor(CursorShape cursor) => Input.SetCursor(cursor);

    public void SetTextInput(in TextInputRequest? request) => Input.SetTextInput(request);

    public void SetMenu(ImmutableArray<SystemMenuItem> menus)
    {
        // The driver for tests has no menu bar, also on a Mac.
        if (OperatingSystem.IsMacOS() && SDL_GetCurrentVideoDriver() == "cocoa")
        {
            if (_platform.Menus is not MacMenu menu)
            {
                _platform.Menus = menu = new MacMenu(_platform);
            }

            menu.Set(Sink, menus, (_state & WindowState.Active) != 0);
        }
    }

    /// <remarks>SDL shows it on Windows, and with Linux on a desktop that knows the interface of Unity. On macOS it does nothing.</remarks>
    public void SetProgress(WindowProgress progress)
    {
        var state = progress.Kind switch
        {
            WindowProgressKind.Unknown => SDL_ProgressState.SDL_PROGRESS_STATE_INDETERMINATE,
            WindowProgressKind.Known => SDL_ProgressState.SDL_PROGRESS_STATE_NORMAL,
            WindowProgressKind.Failed => SDL_ProgressState.SDL_PROGRESS_STATE_ERROR,
            _ => SDL_ProgressState.SDL_PROGRESS_STATE_NONE,
        };

        // Each call goes to the system. An error changes nothing: the window shows the progress too.
        SDL_SetWindowProgressValue(_handle, (float)progress.Value);
        if (SDL_GetWindowProgressState(_handle) != state)
        {
            SDL_SetWindowProgressState(_handle, state);
        }
    }

    /// <summary>Gets or sets the time between two refreshes of the display. A test has other displays.</summary>
    internal TimeSpan Interval
    {
        get => _pace.Interval;
        set => _pace.Interval = value;
    }

    public bool CanPresent => _isUnseen || (!IsGiven(_metrics.Pixels) && _pace.CanPresent(Now));

    /// <summary>Gets or sets the background that the system shows beside the picture. A test has one of its own.</summary>
    internal WindowBackground? Background
    {
        get => _background;
        set => _background = value;
    }

    /// <summary>Gets or sets what tells when the window system wants the next frame. A test plays it.</summary>
    internal WantedFrames? Wanted
    {
        get => _wanted;
        set => _wanted = value;
    }

    /// <summary>Gets how many frames the window system has got.</summary>
    internal long FrameCount => _surface.FrameCount;

    /// <summary>Called for each move of the pointer over this window.</summary>
    public void OnPointerMoved() => _pace.OnPointerMoved();

    public PresentResult Present(in WindowFrame frame)
    {
        using var pool = new MacPool();
        var pixels = _wanted is null ? default : GetMetrics().Pixels;
        if (IsGiven(pixels))
        {
            return _isUnseen ? PresentResult.Hidden : PresentResult.Later;
        }

        var (presented, given, waiting) = (_surface.FrameCount, Now, _surface.WaitingFrames);
        _wanted?.Begin();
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
            if (_surface.FrameCount == presented)
            {
                // Nobody answers a frame that was not given.
                _wanted?.Forget();
            }
        }

        if (_surface.FrameCount != presented)
        {
            (_givenSize, _givenEnd) = (pixels, Now + s_unseenAfter);

            // The first frame of a popup tells whether it needs one.
            SetBackground(frame.Background);
            _background?.OnPresented();
            _pictureSize = frame.Metrics.Pixels;
            var now = Now;
            _pace.OnPresented(given, now, _surface.LastWait, waiting);
            _restAt = _surface.CanRest ? now + s_restAfter : null;
            _presented[_surface.FrameCount % _presented.Length] = (_surface.FrameCount, frame.FrameId, now, _pace.Refreshes);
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
            _pace.OnLate(given, Now);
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
                _pace.OnShown(number, (int)(_surface.FrameCount - number), frame.Refreshes, frame.Time, now - age, now);
                Sink.FrameShown(frame.Id, new FrameTiming(now - age, _pace.Interval));
            }
        }
    }

    private PresentResult PresentNext(in WindowFrame frame)
    {
        // With Wayland, a window that is covered can still need one frame after it has got another size.
        var flags = SDL_GetWindowFlags(_handle);
        var isCovered = (flags & SDL_WindowFlags.SDL_WINDOW_OCCLUDED) != 0 && !_isExposed;
        var result = isCovered || (flags & (SDL_WindowFlags.SDL_WINDOW_MINIMIZED | SDL_WindowFlags.SDL_WINDOW_HIDDEN)) != 0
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

    public void Handle(in SDL_WindowEvent e)
    {
        Input.Handle(e);
        UpdateState(e);
        switch (e.type)
        {
            case SDL_EventType.SDL_EVENT_WINDOW_RESIZED or SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED or SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED or SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_CHANGED:
                _awaitsSize &= e.type != SDL_EventType.SDL_EVENT_WINDOW_RESIZED;
                UpdateMetrics();
                if (e.type == SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_CHANGED)
                {
                    UpdateInterval();
                }

                break;
            case SDL_EventType.SDL_EVENT_WINDOW_EXPOSED or SDL_EventType.SDL_EVENT_WINDOW_SHOWN or SDL_EventType.SDL_EVENT_WINDOW_RESTORED:
                _isExposed |= e.type == SDL_EventType.SDL_EVENT_WINDOW_EXPOSED;
                _surface.Invalidate();
                Sink.Exposed();
                if (_restoresSize)
                {
                    UpdateMetrics();
                }

                break;
            case SDL_EventType.SDL_EVENT_WINDOW_ENTER_FULLSCREEN or SDL_EventType.SDL_EVENT_WINDOW_LEAVE_FULLSCREEN:
                if (_hasEdges && _self.IsAllocated && _platform.IsCocoa && e.type == SDL_EventType.SDL_EVENT_WINDOW_LEAVE_FULLSCREEN)
                {
                    // SDL gives the window its own style again.
                    ApplyMacFrame(keepsOuterSize: true);
                }

                // SDL has asked for the corners of its own, and does not know the shadow.
                _windowsFrame?.AskForEdges(isFullScreen: e.type == SDL_EventType.SDL_EVENT_WINDOW_ENTER_FULLSCREEN);
                UpdateMetrics();
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_HIT_TEST:
                OnFramePressed(in e);
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_MOVED:
                if (IsPopup)
                {
                    OnPopupMoved();
                }
                else if (_titleClicks.IsHeld)
                {
                    _titleClicks.Forget();
                }

                break;
            case SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED:
                Sink.CloseRequested(IsPopup ? CloseReason.Dismissed : CloseReason.User);
                break;
        }

        UpdatePlacement();
        if (_screenReader is not null && e.type is (SDL_EventType.SDL_EVENT_WINDOW_MOVED or SDL_EventType.SDL_EVENT_WINDOW_RESIZED or SDL_EventType.SDL_EVENT_WINDOW_SHOWN))
        {
            TellPlace(_screenReader);
        }
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            using var pool = new MacPool();
            var hasDialog = SystemDialog?.Invoke() == false;
            _isDisposed = true;
            _platform.Remove(this);
            _platform.Menus?.OnOwnerChanged(Sink, false);
            KeepPlacement();
            _screenReader?.Dispose();
            _windowsFrame?.Dispose();
            _background?.Dispose();
            _wanted?.Dispose();
            _surface.Dispose();
            if (hasDialog)
            {
                // SDL writes into the window when the dialog ends. The window that nobody sees is lost, and this is better than a crash.
                SDL_HideWindow(_handle);
            }
            else if (_platform.DestroyAfterDrag(DestroyNativeWindow))
            {
                SDL_HideWindow(_handle);
            }
            else
            {
                DestroyNativeWindow();
            }
        }
    }

    private void DestroyNativeWindow()
    {
        SDL_DestroyWindow(_handle);

        // SDL can still call the functions of this object until here.
        MacPresses.Remove(this);
        _self.Dispose();
        if (_platform.IsCocoa)
        {
            MacFrame.PassKeyboard();
        }
    }

    /// <summary>Shows the window with its first frame, and not empty before it.</summary>
    private PresentResult PresentFirst(in WindowFrame frame)
    {
        if (AwaitsFirstSize(frame))
        {
            return PresentResult.Later;
        }

        // With Wayland, a window has no place for a frame until it is shown.
        if (SDL_GetCurrentVideoDriver() == "wayland")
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
            PlaceAtOwner();
            ShowNative();
            PlaceShown();
            if ((_firstState & WindowState.Hidden) != 0)
            {
                Hide();
            }
        }
    }

    private void UpdateState(in SDL_WindowEvent e)
    {
        // While a window manager of X11 minimizes a window, SDL can take it for restored, because the list of its states does not say yet that it is hidden. SDL 3.4.22 still does this, and tells
        // nothing more when the window comes back. The server knows whether the window is there, and wants its content then.
        var comesBack = _platform.IsX11 && (_state & WindowState.Hidden) != 0
            && e.type is (SDL_EventType.SDL_EVENT_WINDOW_RESTORED or SDL_EventType.SDL_EVENT_WINDOW_MAXIMIZED or SDL_EventType.SDL_EVENT_WINDOW_EXPOSED);
        if (comesBack && !X11Window.IsMapped(_handle))
        {
            return;
        }

        var state = e.type switch
        {
            SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED => _state | WindowState.Active,
            SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST => _state & ~WindowState.Active,
            SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED or SDL_EventType.SDL_EVENT_WINDOW_HIDDEN => _state | WindowState.Hidden,
            SDL_EventType.SDL_EVENT_WINDOW_SHOWN when (SDL_GetWindowFlags(_handle) & SDL_WindowFlags.SDL_WINDOW_MINIMIZED) == 0 => _state & ~WindowState.Hidden,
            SDL_EventType.SDL_EVENT_WINDOW_EXPOSED when comesBack => (_state & ~(WindowState.Hidden | WindowState.Covered | WindowState.Maximized)) | (GetSizeState() & WindowState.Maximized),
            SDL_EventType.SDL_EVENT_WINDOW_RESTORED => (_state & ~(WindowState.Hidden | WindowState.Maximized)) | (GetSizeState() & WindowState.Maximized),
            SDL_EventType.SDL_EVENT_WINDOW_MAXIMIZED => (_state & ~WindowState.Hidden) | WindowState.Maximized,
            SDL_EventType.SDL_EVENT_WINDOW_ENTER_FULLSCREEN => _state | WindowState.FullScreen,
            SDL_EventType.SDL_EVENT_WINDOW_LEAVE_FULLSCREEN => _state & ~WindowState.FullScreen,
            SDL_EventType.SDL_EVENT_WINDOW_OCCLUDED => _state | WindowState.Covered,

            // SDL sends it when a part of the window can be seen again.
            SDL_EventType.SDL_EVENT_WINDOW_EXPOSED => _state & ~WindowState.Covered,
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
        _isHiding &= (state & WindowState.Hidden) == 0;
        if (e.type == SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED)
        {
            _platform.Menus?.OnOwnerChanged(Sink, true);
        }

        if ((state & (WindowState.Hidden | WindowState.Covered)) != 0)
        {
            Rest();
        }

        if ((state & WindowState.Hidden) != 0)
        {
            FieldHelper.Clear(ref _frameRequest);
            _pace.EndLate();
        }
        else if (!IsHidden)
        {
            _hiddenSizeState = WindowState.None;
            if (_awaitsLimits)
            {
                _isChanging = true;
                SetLimits(_request);
                _isChanging = false;
            }
        }

        TellState();
    }

    /// <summary>Tells what SDL and the compositor say together.</summary>
    private void TellState() => Sink.StateChanged(_isUnseen ? _state | WindowState.Covered : _state);

    /// <summary>
    /// Gets whether the compositor has the last frame and has not asked for the next one. Images of another size are new ones, for which no driver waits, and the compositor needs a frame
    /// with them also when nobody sees the window.
    /// </summary>
    /// <param name="pixels">The size of the next frame.</param>
    private bool IsGiven(Size32 pixels) => _wanted is { IsWaiting: true } && pixels == _givenSize;

    /// <summary>Finds out whether somebody can see the window, from what the compositor wants. Nothing asks while the window has no new frame.</summary>
    private void UpdateUnseen()
    {
        if (_wanted is not { } wanted)
        {
            return;
        }

        var isUnseen = wanted.IsWaiting && (_isUnseen || (_frameRequest is not null && Now >= _givenEnd));
        if (isUnseen != _isUnseen)
        {
            _isUnseen = isUnseen;
            TellState();
        }
    }

    private WaylandFrames? CreateWanted() => OperatingSystem.IsLinux() && _platform.IsWayland ? new WaylandFrames(GetPointer(_handle, SDL_PROP_WINDOW_WAYLAND_SURFACE_POINTER), OnWanted) : null;

    /// <summary>Called when the compositor wants the next frame. The window can wait for it, or was not seen until now.</summary>
    internal void OnWanted()
    {
        _pace.OnWanted(Now);
        if (_frameRequest is not null || _isUnseen)
        {
            _platform.Wake();
        }
    }

    /// <summary>Gets an object of the window system that belongs to a window.</summary>
    /// <exception cref="SdlException">The window has none.</exception>
    public static nint GetPointer(SDL_Window window, ReadOnlyMemoryUtf8 name) => SdlException.Check(FindPointer(window, name));

    /// <summary>Gets an object of the window system that belongs to a window, or 0 when it has none.</summary>
    public static unsafe nint FindPointer(SDL_Window window, ReadOnlyMemoryUtf8 name) => (nint)SDL_GetPointerProperty(SDL_GetWindowProperties(window), name, null);

    private NativeWindow GetNativeWindow()
    {
        return SDL_GetCurrentVideoDriver() switch
        {
            "windows" => new NativeWindow(NativeWindowKind.Windows, FindPointer(_handle, SDL_PROP_WINDOW_WIN32_HWND_POINTER)),
            "cocoa" => new NativeWindow(NativeWindowKind.MacOS, FindPointer(_handle, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER)),
            "x11" => new NativeWindow(NativeWindowKind.X11, (nint)SDL_GetNumberProperty(SDL_GetWindowProperties(_handle), SDL_PROP_WINDOW_X11_WINDOW_NUMBER, 0)),
            "wayland" => new NativeWindow(NativeWindowKind.Wayland, FindPointer(_handle, SDL_PROP_WINDOW_WAYLAND_SURFACE_POINTER)),
            _ => default,
        };
    }

    /// <summary>With X11, a screen reader does not get the place of a window from the system. With Wayland, nobody knows it.</summary>
    private void TellPlace(IScreenReaderWindow screenReader)
    {
        if (_platform.IsX11 && SDL_GetWindowPosition(_handle, out var x, out var y) && SDL_GetWindowSize(_handle, out var width, out var height))
        {
            SDL_GetWindowBordersSize(_handle, out var top, out var left, out var bottom, out var right);
            screenReader.SetPlace(new RectF64(x - left, y - top, x + width + right, y + height + bottom), RectF64.FromSize(x, y, width, height));
        }
    }

    /// <summary>
    /// Gets whether the window has a size of its own, and not the one of its state. While a window is hidden, SDL forgets that it is maximized, and does
    /// not tell when it becomes it. A Wayland compositor knows it, and ends the application when the window then gets another size.
    /// </summary>
    private bool HasOwnSize => (GetSizeState() | _hiddenSizeState | (_state & (WindowState.Maximized | WindowState.FullScreen))) == 0;

    /// <summary>Gets whether nobody sees the window. The flag of SDL comes before the event.</summary>
    internal bool IsHidden => (_state & WindowState.Hidden) != 0 || (SDL_GetWindowFlags(_handle) & SDL_WindowFlags.SDL_WINDOW_MINIMIZED) != 0;

    private WindowState GetSizeState()
    {
        var flags = SDL_GetWindowFlags(_handle);
        return ((flags & SDL_WindowFlags.SDL_WINDOW_MAXIMIZED) != 0 ? WindowState.Maximized : 0) | ((flags & SDL_WindowFlags.SDL_WINDOW_FULLSCREEN) != 0 ? WindowState.FullScreen : 0);
    }

    private void SetLimits(in WindowRequest request)
    {
        // With the limits SDL sets the size again. It leaves out a maximized window, but does not know it while the window is hidden: see HasOwnSize.
        _awaitsLimits = IsHidden && !HasOwnSize;
        if (_awaitsLimits)
        {
            return;
        }

        var scale = 1 / UnitsPerPoint;
        // SDL refuses a minimum above the last maximum.
        SDL_SetWindowMaximumSize(_handle, 0, 0);
        var least = GetLeastSize(request);
        SDL_SetWindowMinimumSize(_handle, Convert(least.Width), Convert(least.Height));
        var (width, height) = (Convert(request.MaxSize.Width), Convert(request.MaxSize.Height));
        if (width > 0 || height > 0)
        {
            // On Windows SDL forgets the limit of one side when the other one has none, and X11 takes 0 for a limit.
            const int NoLimit = ushort.MaxValue;
            SDL_SetWindowMaximumSize(_handle, width > 0 ? width : NoLimit, height > 0 ? height : NoLimit);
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
            var surface = SDL_CreateSurfaceFrom(pixels.Width, pixels.Height, SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888, data, pixels.Stride);
            SdlException.Check(surface is not null);

            // Not each system has icons on windows.
            SDL_SetWindowIcon(_handle, surface);
            SDL_DestroySurface(surface);
        }
    }

    /// <summary>Gets the time between two frames of the display.</summary>
    private unsafe TimeSpan GetInterval()
    {
        var mode = SDL_GetCurrentDisplayMode(SDL_GetDisplayForWindow(_handle));
        return mode is not null && mode->refresh_rate > 1 ? TimeSpan.FromSeconds(1 / (double)mode->refresh_rate) : TimeSpan.FromSeconds(1) / 60;
    }

    private void UpdateMetrics()
    {
        var isNormal = !IsPopup && HasOwnSize;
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
            if (FindSizeToKeep(isOfContent ? _request.Size : _normalSize, units, SDL_GetWindowSize(_handle, out var pointsX, out var pointsY) ? (pointsX, pointsY) : default, isOfContent) is var (width, height))
            {
                SDL_SetWindowSize(_handle, width, height);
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
        SdlException.Check(SDL_GetWindowSizeInPixels(_handle, out var width, out var height));
        var scale = Scale;
        return new WindowMetrics(new SizeF64(width / scale, height / scale), new Size32(width, height), scale) { PlaceInOwner = _placeInOwner, IsTransparent = _isTransparent, SystemButtons = GetSystemButtons() };
    }
}
