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

    private readonly Queue<(PlatformWindow Window, InputEvent Input)> _events = new();
    private readonly List<PlatformWindow> _windows = [];
    private readonly object _lock = new();
    private PlatformWindow? _pointerWindow;
    private bool _isWoken;

    public PlatformFeatures Features => options.Features;

    public int FrameCount { get; private set; }

    /// <summary>Gets the windows in the order in which they were created.</summary>
    public IReadOnlyList<PlatformWindow> Windows => _windows;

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

            return next;
        }
    }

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
        _windows.Add(window);
        return window;
    }

    public void Send(PlatformWindow window, in InputEvent input)
    {
        if (input.Kind is >= InputEventKind.PointerMoved and <= InputEventKind.PointerCanceled)
        {
            // There is one pointer. It leaves a window when it comes to another one.
            if (_pointerWindow is { } old && old != window)
            {
                _events.Enqueue((old, new InputEvent { Kind = InputEventKind.PointerLeft, Time = input.Time }));
            }

            _pointerWindow = window;
        }

        _events.Enqueue((window, input));
    }

    public void Wait(bool mayBlock)
    {
        lock (_lock)
        {
            _isWoken = false;
        }

        while (_events.TryDequeue(out var item))
        {
            item.Window.Sink.Input(item.Input);
        }

        foreach (var window in _windows)
        {
            window.TellFrames();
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
        private WindowMetrics _metrics = CreateMetrics(request.Size, platform.Options.Scale);
        private long _shownFrame;

        public IWindowSink Sink => sink;

        public WindowMetrics? Metrics => _metrics;

        public WindowState State { get; private set; }

        /// <summary>Gets when the frame comes that the window has asked for.</summary>
        public TimeSpan? FrameDue { get; private set; }

        public int FrameCount { get; private set; }

        public bool HasNews => _shownFrame != 0 || FrameDue <= platform.Clock.Now;

        public void Update(in WindowRequest newRequest)
        {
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

        public void SetCursor(CursorShape cursor)
        {
        }

        public void SetTextInput(in TextInputRequest? textRequest)
        {
        }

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
            _shownFrame = frame.WantsShown ? frame.FrameId : 0;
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

        public void SetScale(double scale) => ChangeMetrics(_metrics.Size, scale);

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
            if (platform._pointerWindow == this)
            {
                platform._pointerWindow = null;
            }
        }

        private static WindowMetrics CreateMetrics(SizeF64 size, double scale)
            => new(size, new Size32(Math.Max(1, (int)Math.Round(size.Width * scale)), Math.Max(1, (int)Math.Round(size.Height * scale))), scale);

        private void ChangeMetrics(SizeF64 size, double scale)
        {
            _metrics = CreateMetrics(size, scale);
            sink.Resized(_metrics);
        }
    }

    private TestOptions Options => options;

    private TestClock Clock => clock;
}
