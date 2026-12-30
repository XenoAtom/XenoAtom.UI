// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Benchmarks;

/// <summary>A window system without a screen. A frame ends where it would go to the GPU.</summary>
internal sealed class BenchmarkPlatform : IWindowPlatform
{
    private IWindowSink? _sink;
    private bool _isWoken;
    private bool _isFrameWanted;

    public PlatformFeatures Features => default;

    /// <summary>Gets whether somebody has woken the window thread since its last turn.</summary>
    public bool HasWork => _isWoken;

    public void Start(IPlatformSink sink)
    {
    }

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        _sink = sink;
        return new BenchmarkWindow(this, CreateMetrics(request.Size));
    }

    public void Resize(SizeF64 size) => _sink!.Resized(CreateMetrics(size));

    /// <summary>Tells the window that it is time for the next frame, when it has asked for one.</summary>
    public bool Tick()
    {
        var isWanted = _isFrameWanted;
        _isFrameWanted = false;
        if (isWanted)
        {
            _sink!.FrameDue(default);
        }

        return isWanted;
    }

    public void Wait(bool mayBlock) => _isWoken = false;

    public void Wake() => _isWoken = true;

    public void Dispose()
    {
    }

    private static WindowMetrics CreateMetrics(SizeF64 size) => new(size, new Size32((int)size.Width, (int)size.Height), 1);

    private sealed class BenchmarkWindow(BenchmarkPlatform platform, WindowMetrics metrics) : IPlatformWindow
    {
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

        public PresentResult Present(in WindowFrame frame) => PresentResult.Shown;

        public void RequestFrame() => platform._isFrameWanted = true;

        public void SetCursor(CursorShape cursor)
        {
        }

        public void SetTextInput(in TextInputRequest? request)
        {
        }

        public void Dispose()
        {
        }
    }
}
