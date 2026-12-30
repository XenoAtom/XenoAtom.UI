// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Mcp.Offline;

/// <summary>
/// Draws the frames of a window as a system without a GPU does, so that a test can count the pixels. Nobody sees them. It uses one thread, because the numbers of the caches
/// are then the same on each computer.
/// </summary>
internal sealed class PlayedMeter(PlayedMeter.Shared shared, PlayedMeter.LastFrameGetter getLastFrame) : IFrameMeter
{
    private RedrawHistory _history = new();
    private WritableBitmap? _pixels;

    public bool IsOn
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;
            (LastFrame, _pixels, _history) = (null, null, new RedrawHistory());
            if (value && getLastFrame(out var options, out var size) is { } picture)
            {
                // A system has drawn the frames before this moment too. So the next one costs the same whenever somebody begins to look.
                Draw(picture, options, size, wantsShown: false);
                LastFrame = null;
            }
        }
    }

    public RenderStatistics? LastFrame { get; private set; }

    public PixelArea LastChanges { get; private set; }

    public bool AwaitsGpuTimes => false;

    public int ReadGpuTimes(Span<FrameGpuTime> times) => 0;

    /// <summary>Draws a frame, when it is on.</summary>
    public void Present(PictureRecorder picture, in RenderOptions options, Size32 size, bool wantsShown)
    {
        LastFrame = null;
        if (IsOn)
        {
            Draw(picture, options, size, wantsShown);
        }
    }

    private void Draw(PictureRecorder picture, in RenderOptions options, Size32 size, bool wantsShown)
    {
        if (_pixels?.Size != size)
        {
            _pixels = new WritableBitmap(size, BitmapFormat.Bgra8Srgb, BitmapAlpha.PremultipliedEncoded);
            _history.Invalidate();
        }

        _history.Update(picture, options);
        if (!_history.HasChanges(size) && !wantsShown)
        {
            return;
        }

        var area = _history.GetArea(size, age: 1);
        var renderer = shared.Renderer;
        renderer.CollectsStatistics = true;
        _history.EndFrame(renderer.Render(_pixels, picture, options with { Area = area }));
        (LastFrame, LastChanges) = (renderer.LastStatistics, area);
    }

    /// <summary>Gets what the window shows, or <see langword="null"/> before its first frame.</summary>
    internal delegate PictureRecorder? LastFrameGetter(out RenderOptions options, out Size32 size);

    /// <summary>What the windows of a platform share.</summary>
    internal sealed class Shared
    {
        public BitmapRenderer Renderer => field ??= new BitmapRenderer { MaxThreads = 1 };
    }
}
