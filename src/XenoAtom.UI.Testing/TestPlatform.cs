// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Testing;

/// <summary>A window system without windows. A test says what the user does, and frames stay in memory.</summary>
internal sealed class TestPlatform(double scale) : IWindowPlatform
{
    private readonly Queue<InputEvent> _events = new();
    private readonly List<TestWindow> _windows = [];
    private TestWindow? _window;
    private bool _isWoken;
    private IPlatformSink? _sink;

    public PlatformFeatures Features => PlatformFeatures.SeveralWindows | PlatformFeatures.Popups | PlatformFeatures.Transparency | PlatformFeatures.TextInput | PlatformFeatures.TextAroundCaret | PlatformFeatures.FrameShown | PlatformFeatures.Covered;

    public int FrameCount { get; private set; }

    /// <summary>Gets whether the next turn has something to do.</summary>
    public bool HasWork => _isWoken || _events.Count > 0;

    public void Start(IPlatformSink sink) => _sink = sink;

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        var window = new TestWindow(this, request, sink);
        _windows.Add(window);
        _window ??= window;
        return window;
    }

    public void Send(in InputEvent input) => _events.Enqueue(input);

    public void Resize(SizeF64 size) => GetWindow().Resize(size);

    public void ChangeState(WindowState state) => GetWindow().ChangeState(state);

    public Bitmap Capture() => GetWindow().Capture();

    public void Wait(bool mayBlock)
    {
        _isWoken = false;
        while (_events.TryDequeue(out var input))
        {
            _window?.Sink.Input(input);
        }

        foreach (var window in _windows)
        {
            window.TellFrames();
        }
    }

    public void Wake() => _isWoken = true;

    public void Dispose()
    {
    }

    private TestWindow GetWindow() => _window ?? throw new InvalidOperationException("The window is closed.");

    private sealed class TestWindow(TestPlatform platform, WindowRequest request, IWindowSink sink) : IPlatformWindow
    {
        private readonly PictureRecorder _frame = new();
        private Color _background;
        private WindowMetrics _metrics = platform.GetMetrics(request.Size);
        private WindowState _state;
        private bool _isFrameRequested;
        private long _shownFrame;

        public IWindowSink Sink => sink;

        public WindowMetrics? Metrics => _metrics;

        public void Update(in WindowRequest newRequest)
        {
        }

        public void SetState(WindowState state) => ChangeState(state | (_state & (WindowState.Active | WindowState.Covered)));

        public void ChangeState(WindowState state) => sink.StateChanged(_state = state);

        public void Activate() => ChangeState((_state | WindowState.Active) & ~WindowState.Hidden);

        public void RequestFrame() => _isFrameRequested = true;

        public void SetCursor(CursorShape cursor)
        {
        }

        public void SetTextInput(in TextInputRequest? textRequest)
        {
        }

        /// <summary>Tells what became of the last frame, and that it is time for the next one.</summary>
        public void TellFrames()
        {
            if (_shownFrame is not 0 and var shown)
            {
                _shownFrame = 0;
                sink.FrameShown(shown, GetTiming());
            }

            if (_isFrameRequested)
            {
                _isFrameRequested = false;
                sink.FrameDue(GetTiming());
            }

            FrameTiming GetTiming() => new(ApplicationInfo.GetTime(platform._sink!.TimeProvider), TimeSpan.FromSeconds(1) / 60);
        }

        public PresentResult Present(in WindowFrame frame)
        {
            _shownFrame = frame.WantsShown ? frame.FrameId : 0;
            platform.FrameCount++;
            _frame.Clear();
            _frame.Draw(frame.Picture);
            _background = frame.Background;
            return PresentResult.Shown;
        }

        public void Resize(SizeF64 size)
        {
            _metrics = platform.GetMetrics(size);
            sink.Resized(_metrics);
        }

        public Bitmap Capture()
        {
            var options = new RenderOptions { Background = _background, Transform = Matrix3x2F64.CreateScale(_metrics.Scale) };
            return _frame.ToBitmap(_metrics.Pixels, options);
        }

        public void Dispose()
        {
            platform._windows.Remove(this);
            if (ReferenceEquals(platform._window, this))
            {
                platform._window = null;
            }
        }
    }

    private WindowMetrics GetMetrics(SizeF64 size)
        => new(size, new Size32((int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale)), scale);
}
