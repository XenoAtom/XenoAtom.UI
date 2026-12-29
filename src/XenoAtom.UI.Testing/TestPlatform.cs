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
    private TestWindow? _window;
    private bool _isWoken;

    public int FrameCount { get; private set; }

    /// <summary>Gets whether the next turn has something to do.</summary>
    public bool HasWork => _isWoken || _events.Count > 0;

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        var window = new TestWindow(this, request, sink);
        _window ??= window;
        return window;
    }

    public void Send(in InputEvent input) => _events.Enqueue(input);

    public void Resize(SizeF64 size) => GetWindow().Resize(size);

    public Bitmap Capture() => GetWindow().Capture();

    public void Wait(bool mayBlock)
    {
        _isWoken = false;
        while (_events.TryDequeue(out var input))
        {
            _window?.Sink.Input(input);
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

        public IWindowSink Sink => sink;

        public WindowMetrics Metrics { get; private set; } = platform.GetMetrics(request.Size);

        public void SetTitle(string title)
        {
        }

        public PresentResult Present(PictureRecorder frame, Color background)
        {
            platform.FrameCount++;
            _frame.Clear();
            _frame.Draw(frame);
            _background = background;
            return PresentResult.Shown;
        }

        public void Resize(SizeF64 size)
        {
            Metrics = platform.GetMetrics(size);
            sink.Resized(Metrics);
        }

        public Bitmap Capture()
        {
            var options = new RenderOptions { Background = _background, Transform = Matrix3x2F64.CreateScale(Metrics.Scale) };
            return _frame.ToBitmap(Metrics.Pixels, options);
        }

        public void Dispose()
        {
            if (ReferenceEquals(platform._window, this))
            {
                platform._window = null;
            }
        }
    }

    private WindowMetrics GetMetrics(SizeF64 size)
        => new(size, new Size32((int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale)), scale);
}
