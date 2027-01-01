// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>Draws the frames with the GPU, and with the CPU from the moment on when this does not work. It does not go back.</summary>
/// <param name="gpu">What draws until then.</param>
internal sealed class DefaultSurfaces(WindowSurfaces gpu) : WindowSurfaces
{
    private readonly List<Surface> _surfaces = [];
    private readonly WindowSurfaces _gpu = gpu;
    private WindowSurfaces? _cpu;

    /// <summary>Gets what makes the renderer for the CPU. A test has another one.</summary>
    internal Func<WindowSurfaces> CreateCpu { get; init; } = static () => new SoftwareSurfaces();

    private WindowSurfaces Current => _cpu ?? _gpu;

    public override SDL_WindowFlags WindowFlags => Current.WindowFlags;

    public override void Start(string? cacheFolder)
    {
        _gpu.Lost += OnLost;
        _gpu.FrameFailed += OnFrameFailed;
        _gpu.Start(cacheFolder);
    }

    public override WindowSurface Create(SDL_Window window, bool isTransparent)
    {
        var surface = new Surface(this, window, isTransparent);
        _surfaces.Add(surface);
        return surface;
    }

    public override void Dispose()
    {
        if (_cpu is null)
        {
            _gpu.Dispose();
        }
        else
        {
            _cpu.Dispose();
        }
    }

    private WindowSurface CreateInner(SDL_Window window, bool isTransparent)
    {
        if (_cpu is null)
        {
            try
            {
                var surface = _gpu.Create(window, isTransparent);
                TakeGraphics();
                return surface;
            }
            catch (Exception exception) when (exception is PlatformNotSupportedException or SdlException || _gpu.GetFailure(exception) != SurfaceFailure.None)
            {
                // The outer exception is for a program that has only the GPU.
                FallBack(exception.InnerException is { } inner && _gpu.GetFailure(inner) != SurfaceFailure.None ? inner : exception);
            }
        }

        return _cpu!.Create(window, isTransparent);
    }

    /// <summary>Tells which GPU draws. After a loss it can be another one.</summary>
    private void TakeGraphics()
    {
        if (_cpu is null)
        {
            Graphics = _gpu.Graphics;
        }
    }

    private void FallBack(Exception exception)
    {
        _cpu = CreateCpu();
        Graphics = (_cpu.Graphics ?? new GraphicsInfo("CPU", IsCpu: true)) with { FallbackReason = exception.Message };
        foreach (var surface in _surfaces)
        {
            surface.Replace();
        }

        Release(_gpu);
        OnLost();
    }

    private void Release(IDisposable part)
    {
        try
        {
            part.Dispose();
        }
        catch (Exception exception) when (exception is SdlException || _gpu.GetFailure(exception) != SurfaceFailure.None)
        {
            // The driver has failed. The window still closes, or goes on with the CPU.
        }
    }

    /// <summary>Shows the frames of a window with one or the other. It is the meter too, because who measures keeps the one of the first frame.</summary>
    private sealed class Surface : WindowSurface, IFrameMeter
    {
        private readonly DefaultSurfaces _surfaces;
        private readonly SDL_Window _window;
        private bool _isTransparent;
        private WindowSurface _inner;

        private long _earlierFrames;

        // The last frame has failed.
        private bool _hasFailed;
        private bool _isMeasuring;

        public Surface(DefaultSurfaces surfaces, SDL_Window window, bool isTransparent)
        {
            (_surfaces, _window, _isTransparent) = (surfaces, window, isTransparent);
            _inner = surfaces.CreateInner(window, isTransparent);
        }

        public override bool? IsTransparent => _inner.IsTransparent;

        // The count of the renderer before this one stays.
        public override long FrameCount => _earlierFrames + _inner.FrameCount;

        public override TimeSpan LastWait => _inner.LastWait;

        public override bool TryReadShown(out long frame, out TimeSpan age)
        {
            var isRead = _inner.TryReadShown(out frame, out age);
            frame += _earlierFrames;
            return isRead;
        }

        public override bool IsUrgent
        {
            get => _inner.IsUrgent;
            set => _inner.IsUrgent = value;
        }

        public override int? WaitingFrames => _inner.WaitingFrames;

        public override Action? ImageReady
        {
            get => _inner.ImageReady;
            set => _inner.ImageReady = value;
        }

        public override bool CanRest => _inner.CanRest;

        public override void Rest() => _inner.Rest();

        public override IFrameMeter Meter => this;

        public bool IsOn
        {
            get => _isMeasuring;
            set => _inner.Meter.IsOn = _isMeasuring = value;
        }

        public RenderStatistics? LastFrame => _inner.Meter.LastFrame;

        public PixelArea LastChanges => _inner.Meter.LastChanges;

        public bool AwaitsGpuTimes => _inner.Meter.AwaitsGpuTimes;

        public int ReadGpuTimes(Span<FrameGpuTime> times) => _inner.Meter.ReadGpuTimes(times);

        public override PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
        {
            try
            {
                var result = _inner.Present(frame, metrics);
                _hasFailed &= result != PresentResult.Shown;
                _surfaces.TakeGraphics();

                // After a no, the window has no room for a shadow any more, and the next renderer has to know it.
                _isTransparent &= _inner.IsTransparent != false;
                return result;
            }
            catch (Exception exception) when (_surfaces._cpu is null && _surfaces._gpu.GetFailure(exception) is var failure and not SurfaceFailure.None)
            {
                // One frame can fail and the next one work. A device that is lost was already tried a second time.
                if (_hasFailed || failure == SurfaceFailure.Lost)
                {
                    _surfaces.FallBack(exception);
                }

                _hasFailed = true;
                return PresentResult.Again;
            }
        }

        public void Replace()
        {
            var (isUrgent, imageReady) = (_inner.IsUrgent, _inner.ImageReady);
            _earlierFrames += _inner.FrameCount;
            _surfaces.Release(_inner);
            _inner = _surfaces._cpu!.Create(_window, _isTransparent);
            (_inner.IsUrgent, _inner.ImageReady) = (isUrgent, imageReady);
            if (_isMeasuring)
            {
                _inner.Meter.IsOn = true;
            }
        }

        public override void Invalidate() => _inner.Invalidate();

        public override void Dispose()
        {
            _surfaces._surfaces.Remove(this);
            _surfaces.Release(_inner);
        }
    }
}
