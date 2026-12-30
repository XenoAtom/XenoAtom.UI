// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Testing;

/// <summary>A window system without windows. A test says what the user does, and frames stay in memory.</summary>
internal sealed class TestPlatform(TestOptions options, TestClock clock) : IWindowPlatform
{
    // The rate of the display.
    private const int FramesPerSecond = 60;

    internal const PlatformFeatures AllFeatures = PlatformFeatures.SeveralWindows | PlatformFeatures.Popups | PlatformFeatures.Transparency
        | PlatformFeatures.TextInput | PlatformFeatures.TextAroundCaret | PlatformFeatures.FrameShown | PlatformFeatures.Covered;

    private readonly Queue<(PlatformWindow Window, InputEvent Input, TextInputEvent? Text)> _events = new();
    private readonly List<PlatformWindow> _windows = [];
    private readonly List<PlatformWindow> _popups = [];
    private readonly object _lock = new();

    // The window or the popup with the pointer. While a button is down there, all events go to it.
    private PlatformWindow? _pointerWindow;
    private bool _isHeld;
    private bool _isWoken;

    public PlatformFeatures Features => options.Features;

    public IPlatformClipboard? Clipboard { get; set; }

    public int FrameCount { get; private set; }

    /// <summary>Gets the windows in the order in which they were created.</summary>
    public IReadOnlyList<PlatformWindow> Windows => _windows;

    /// <summary>Gets how many popups have a window of their own.</summary>
    public int PopupCount => _popups.Count;

    /// <summary>Gets whether the next turn has something to do. A frame that comes later is not work for now.</summary>
    public bool HasWork
    {
        get
        {
            lock (_lock)
            {
                if (_isWoken)
                {
                    return true;
                }
            }

            foreach (var window in _windows)
            {
                if (window.HasNews)
                {
                    return true;
                }
            }

            foreach (var popup in _popups)
            {
                if (popup.HasNews)
                {
                    return true;
                }
            }

            return _events.Count > 0;
        }
    }

    /// <summary>Gets when a window gets its next frame, or <see langword="null"/> when none has asked for one.</summary>
    public TimeSpan? NextFrame
    {
        get
        {
            TimeSpan? next = null;
            foreach (var window in _windows)
            {
                if (window.FrameDue is { } due && !(due >= next))
                {
                    next = due;
                }
            }

            foreach (var popup in _popups)
            {
                if (popup.FrameDue is { } due && !(due >= next))
                {
                    next = due;
                }
            }

            return next;
        }
    }

    /// <summary>Gets the picture of the pointer in the window that has it.</summary>
    public CursorShape Cursor => _pointerWindow?.Cursor ?? CursorShape.Default;

    /// <summary>Gets the application, from its start on.</summary>
    public IPlatformSink Sink { get; private set; } = null!;

    public SystemSettings Settings { get; private set; } = options.SystemSettings;

    public void Start(IPlatformSink sink)
    {
        Sink = sink;
        sink.SettingsChanged(Settings);
    }

    public void ChangeSettings(in SystemSettings settings)
    {
        Settings = settings;
        Sink.SettingsChanged(settings);
    }

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        var window = new PlatformWindow(this, request, sink);
        (request.Kind == WindowKind.Popup ? _popups : _windows).Add(window);
        return window;
    }

    public void Send(PlatformWindow window, in InputEvent input)
    {
        if (input.Kind is >= InputEventKind.PointerMoved and <= InputEventKind.PointerCanceled)
        {
            // A popup lies over its window, and beside it. The place in the event is the one in the window.
            var target = _isHeld && _pointerWindow?.Root == window ? _pointerWindow : FindPopup(window, input.Position) ?? window;

            // There is one pointer. It leaves a window when it comes to another one.
            if (_pointerWindow is { } old && old != target)
            {
                _events.Enqueue((old, new InputEvent { Kind = InputEventKind.PointerLeft, Time = input.Time }, null));
            }

            _pointerWindow = target;
            _isHeld = input.Kind == InputEventKind.PointerPressed || (_isHeld && input.Kind is InputEventKind.PointerMoved or InputEventKind.PointerScrolled);
            var place = target.Place;
            _events.Enqueue((target, input with { Position = new PointF64(input.Position.X - place.Left, input.Position.Y - place.Top) }, null));
            return;
        }

        _events.Enqueue((window, input, null));
    }

    public void Send(PlatformWindow window, in TextInputEvent text) => _events.Enqueue((window, default, text));

    private PlatformWindow? FindPopup(PlatformWindow window, PointF64 position)
    {
        for (var i = _popups.Count - 1; i >= 0; i--)
        {
            if (_popups[i].Root == window && _popups[i].Place.Contains(position))
            {
                return _popups[i];
            }
        }

        return null;
    }

    public void Wait(bool mayBlock)
    {
        if (mayBlock && !HasWork)
        {
            WaitForWake(Timeout.InfiniteTimeSpan);
        }

        lock (_lock)
        {
            _isWoken = false;
        }

        while (_events.TryDequeue(out var item))
        {
            if (item.Text is { } text)
            {
                item.Window.Sink.TextInput(text);
            }
            else
            {
                item.Window.Sink.Input(item.Input);
            }
        }

        foreach (var window in _windows)
        {
            window.TellFrames();
        }

        foreach (var popup in _popups)
        {
            popup.TellFrames();
        }
    }

    public void Wake()
    {
        lock (_lock)
        {
            _isWoken = true;
            Monitor.PulseAll(_lock);
        }
    }

    /// <summary>Waits until something is posted, also when that was before this call.</summary>
    public void WaitForWake(TimeSpan timeout)
    {
        lock (_lock)
        {
            if (!_isWoken)
            {
                // The longest time that it takes.
                Monitor.Wait(_lock, (int)Math.Min(Math.Ceiling(timeout.TotalMilliseconds), int.MaxValue));
            }
        }
    }

    public void Dispose()
    {
    }

    internal sealed class PlatformWindow(TestPlatform platform, in WindowRequest request, IWindowSink sink) : IPlatformWindow
    {
        private readonly PictureRecorder _frame = new();
        private Color _background;
        private WindowMetrics? _frameMetrics;
        private readonly PlatformWindow? _owner = request.Owner as PlatformWindow;
        private readonly bool _isPopup = request.Kind == WindowKind.Popup;
        private WindowRequest _request = request;
        private WindowMetrics _metrics = platform.CreateMetrics(request);
        private long _shownFrame;

        public IWindowSink Sink => sink;

        public WindowMetrics? Metrics => _metrics;

        public double Scale => _metrics.Scale;

        public WindowState State { get; private set; }

        /// <summary>Gets the window to which a popup belongs, also over other popups.</summary>
        public PlatformWindow Root => _isPopup && _owner is not null ? _owner.Root : this;

        /// <summary>Gets the place in the coordinates of the <see cref="Root"/>.</summary>
        public RectF64 Place
        {
            get
            {
                var origin = _isPopup && _owner is not null ? _owner.Place : default;
                return RectF64.FromSize(origin.Left + _metrics.PlaceInOwner.X, origin.Top + _metrics.PlaceInOwner.Y, _metrics.Size.Width, _metrics.Size.Height);
            }
        }

        /// <summary>Gets when the frame comes that the window has asked for.</summary>
        public TimeSpan? FrameDue { get; private set; }

        public int FrameCount { get; private set; }

        public bool HasNews => _shownFrame != 0 || FrameDue <= platform.Clock.Now;

        public void Update(in WindowRequest newRequest)
        {
            _request = newRequest;
            if (_isPopup && platform.CreateMetrics(newRequest) is var metrics && metrics != _metrics)
            {
                _metrics = metrics;
                sink.Resized(_metrics);
            }
            else if (newRequest.SizeToContent && newRequest.Size != _metrics.Size)
            {
                ChangeMetrics(newRequest.Size, _metrics.Scale);
            }
        }

        public void SetState(WindowState state) => ChangeState(state | (State & (WindowState.Active | WindowState.Covered)));

        public void ChangeState(WindowState state)
        {
            State = state;
            if ((state & WindowState.Active) != 0)
            {
                // Only one window has the keyboard.
                foreach (var window in platform._windows)
                {
                    if (window != this && (window.State & WindowState.Active) != 0)
                    {
                        window.ChangeState(window.State & ~WindowState.Active);
                    }
                }
            }

            if ((state & WindowState.Hidden) != 0)
            {
                FrameDue = null;
            }

            sink.StateChanged(state);
        }

        /// <summary>Gives the window the keyboard, and takes it from the others.</summary>
        public void Activate() => ChangeState((State | WindowState.Active) & ~(WindowState.Hidden | WindowState.Covered));

        public void RequestFrame()
        {
            // The first refresh of the display after now.
            var number = (Int128)platform.Clock.Now.Ticks * FramesPerSecond / TimeSpan.TicksPerSecond + 1;
            var due = (number * TimeSpan.TicksPerSecond + FramesPerSecond - 1) / FramesPerSecond;
            FrameDue ??= new TimeSpan((long)Int128.Min(due, long.MaxValue));
        }

        public CursorShape Cursor { get; private set; }

        public void SetCursor(CursorShape cursor) => Cursor = cursor;

        /// <summary>Gets where the text goes that the user writes, or <see langword="null"/>.</summary>
        public TextInputRequest? TextInput { get; private set; }

        public void SetTextInput(in TextInputRequest? textRequest) => TextInput = textRequest;

        /// <summary>Tells what became of the last frame, and that it is time for the next one.</summary>
        public void TellFrames()
        {
            var timing = new FrameTiming(platform.Clock.Now, TimeSpan.FromSeconds(1) / FramesPerSecond);
            if (_shownFrame is not 0 and var shown)
            {
                _shownFrame = 0;
                sink.FrameShown(shown, timing);
            }

            if (FrameDue <= platform.Clock.Now)
            {
                FrameDue = null;
                sink.FrameDue(timing);
            }
        }

        public PresentResult Present(in WindowFrame frame)
        {
            _shownFrame = frame.WantsShown && (platform.Features & PlatformFeatures.FrameShown) != 0 ? frame.FrameId : 0;
            platform.Options.Presenting?.Invoke();
            platform.FrameCount++;
            FrameCount++;
            _frame.Clear();
            _frame.Draw(frame.Picture);
            _background = frame.Background;
            _frameMetrics = frame.Metrics;
            return PresentResult.Shown;
        }

        public void Resize(SizeF64 size) => ChangeMetrics(size, _metrics.Scale);

        public void SetScale(double scale)
        {
            ChangeMetrics(_metrics.Size, scale);
            foreach (var popup in platform._popups)
            {
                if (popup.Root == this)
                {
                    popup.Update(popup._request);
                }
            }
        }

        /// <summary>Draws the last frame, which can have another size than the window: a hidden one gets no new frame.</summary>
        public Bitmap Capture()
        {
            var metrics = _frameMetrics ?? throw new TestFailedException("There is no picture: the window has shown no frame yet.");
            var renderOptions = new RenderOptions { Background = _background, Transform = Matrix3x2F64.CreateScale(metrics.Scale) };
            return _frame.ToBitmap(metrics.Pixels, renderOptions);
        }

        public void Dispose()
        {
            platform._windows.Remove(this);
            platform._popups.Remove(this);
            if (platform._pointerWindow == this)
            {
                (platform._pointerWindow, platform._isHeld) = (null, false);
            }
        }

        public static WindowMetrics CreateMetrics(SizeF64 size, double scale)
            => new(size, new Size32(Math.Max(1, (int)Math.Round(size.Width * scale)), Math.Max(1, (int)Math.Round(size.Height * scale))), scale);

        private void ChangeMetrics(SizeF64 size, double scale)
        {
            _metrics = CreateMetrics(size, scale);
            sink.Resized(_metrics);
        }
    }

    /// <summary>Finds the size of a window, and the place of a popup.</summary>
    private WindowMetrics CreateMetrics(in WindowRequest request)
    {
        if (request.Kind != WindowKind.Popup || request.Owner is not PlatformWindow owner)
        {
            return PlatformWindow.CreateMetrics(request.Size, options.Scale);
        }

        // The window is somewhere on a display of 1920 by 1080 units, and has 200 of them at its left and above it.
        var place = owner.Place;
        var isTransparent = (options.Features & PlatformFeatures.Transparency) != 0;
        var size = new SizeF64(request.Size.Width - request.Insets.Size.Width, request.Size.Height - request.Insets.Size.Height);
        var found = request.Placement.Find(size, RectF64.FromSize(-200 - place.Left, -200 - place.Top, 1920, 1080)).Inflate(isTransparent ? request.Insets : default);

        // As each system, it knows no part of a pixel. With one too few, a text would wrap.
        var (left, top) = (Math.Round(found.Left * owner.Scale) / owner.Scale, Math.Round(found.Top * owner.Scale) / owner.Scale);
        var pixels = new SizeF64(Math.Ceiling((found.Width * owner.Scale) - .001) / owner.Scale, Math.Ceiling((found.Height * owner.Scale) - .001) / owner.Scale);
        return PlatformWindow.CreateMetrics(pixels, owner.Scale) with { PlaceInOwner = new PointF64(left, top), IsTransparent = isTransparent };
    }

    private TestOptions Options => options;

    private TestClock Clock => clock;
}
