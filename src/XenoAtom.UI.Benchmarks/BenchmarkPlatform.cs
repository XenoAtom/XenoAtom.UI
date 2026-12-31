// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Benchmarks;

/// <summary>A window system without a screen. A frame ends where it would go to the GPU, or is drawn with the CPU.</summary>
internal sealed class BenchmarkPlatform(bool drawsPixels, PlatformFeatures features) : IWindowPlatform
{
    // The first one is the main window.
    private readonly List<BenchmarkWindow> _windows = [];
    private bool _isWoken;

    public PlatformFeatures Features => features;

    public bool DrawsPixels => drawsPixels;

    /// <summary>Gets whether somebody has woken the window thread since its last turn.</summary>
    public bool HasWork => _isWoken;

    public void Start(IPlatformSink sink)
    {
    }

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        var window = new BenchmarkWindow(this, sink, CreateMetrics(request.Size));
        _windows.Add(window);
        return window;
    }

    public void Resize(SizeF64 size) => _windows[0].Sink.Resized(CreateMetrics(size));

    /// <summary>The user moves the pointer over the first window, with a button down or up.</summary>
    public void Input(in InputEvent input) => _windows[0].Sink.Input(input);

    /// <summary>Tells each window that it is time for the next frame, when it has asked for one.</summary>
    /// <returns>Whether one has.</returns>
    public bool Tick()
    {
        var isWanted = false;
        foreach (var window in _windows)
        {
            if (window.IsFrameWanted)
            {
                (isWanted, window.IsFrameWanted) = (true, false);
                window.Sink.FrameDue(default);
            }
        }

        return isWanted;
    }

    public void Wait(bool mayBlock) => _isWoken = false;

    public void Wake() => _isWoken = true;

    public void Dispose()
    {
    }

    private static WindowMetrics CreateMetrics(SizeF64 size) => new(size, new Size32((int)size.Width, (int)size.Height), 1);

    private sealed class BenchmarkWindow(BenchmarkPlatform platform, IWindowSink sink, WindowMetrics metrics) : IPlatformWindow
    {
        private readonly BitmapRenderer? _renderer = platform.DrawsPixels ? new BitmapRenderer() : null;
        private readonly RedrawHistory _history = new();
        private WritableBitmap? _pixels;

        public IWindowSink Sink => sink;

        public bool IsFrameWanted { get; set; }

        public WindowMetrics? Metrics => metrics;

        public void Update(in WindowRequest request)
        {
        }

        public void SetState(WindowState state)
        {
        }

        public void Activate()
        {
        }

        public PresentResult Present(in WindowFrame frame)
        {
            if (_renderer is not null)
            {
                // As a window without a GPU does it: only the pixels that change.
                var size = metrics.Pixels;
                var options = new RenderOptions { Background = frame.Background, Transform = Matrix3x2F64.CreateScale(metrics.Scale) };
                _pixels ??= new WritableBitmap(size, BitmapFormat.Bgra8Srgb, BitmapAlpha.PremultipliedEncoded);
                _history.Update(frame.Picture, options);
                if (_history.HasChanges(size))
                {
                    _history.EndFrame(_renderer.Render(_pixels, frame.Picture, options with { Area = _history.GetArea(size, age: 1), History = _history }));
                }
            }

            return PresentResult.Shown;
        }

        public void RequestFrame() => IsFrameWanted = true;

        public void SetCursor(CursorShape cursor)
        {
        }

        public void SetTextInput(in TextInputRequest? request)
        {
        }

        public void Dispose() => platform._windows.Remove(this);
    }
}
