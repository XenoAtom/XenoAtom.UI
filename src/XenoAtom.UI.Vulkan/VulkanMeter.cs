// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Vulkan;
using XenoAtom.Graphics;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Vulkan;

/// <summary>Measures the frames of a renderer for the windows that share it. The renderer tells the times of the GPU for all of them together.</summary>
internal sealed class VulkanMeter
{
    // The renderer has room for 16 frames that the GPU still draws. One that is so much older than another one with a time gets none any more.
    private const int MaxDelay = 16;

    // When the frames of other windows keep all this room, no time comes at all.
    private const int MaxPending = 4 * MaxDelay;

    private readonly List<WindowMeter> _windows = [];

    // The frames that the GPU draws, the oldest one first.
    private readonly List<(long Number, WindowMeter Window, long FrameId)> _pending = [];

    // The one that measures now. After the loss of a device there is another one.
    private VulkanRenderer? _renderer;

    /// <summary>Gets for how many frames it waits for the time.</summary>
    internal int PendingCount => _pending.Count;

    private void Add(WindowMeter window) => _windows.Add(window);

    private void Remove(WindowMeter window, VulkanRenderer? current)
    {
        _windows.Remove(window);
        _pending.RemoveAll(frame => frame.Window == window);
        if (_windows.Count > 0)
        {
            return;
        }

        if (current is not null && ReferenceEquals(current, _renderer))
        {
            current.CollectsStatistics = false;
            current.MeasuresGpuTime = false;
        }

        _renderer = null;
    }

    private void Begin(VulkanRenderer renderer)
    {
        if (ReferenceEquals(renderer, _renderer))
        {
            return;
        }

        _pending.Clear();
        renderer.CollectsStatistics = true;
        if (renderer.CanMeasureGpuTime)
        {
            renderer.MeasuresGpuTime = true;
        }

        _renderer = renderer;
    }

    private bool IsPending(WindowMeter window)
    {
        foreach (var frame in _pending)
        {
            if (frame.Window == window)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gives each window the times of its frames.</summary>
    private void ReadTimes(VulkanRenderer? current)
    {
        if (current is null || !ReferenceEquals(current, _renderer))
        {
            // The device was lost, and its frames with it.
            _pending.Clear();
            return;
        }

        Span<GpuFrameTime> times = stackalloc GpuFrameTime[16];
        int count;
        try
        {
            do
            {
                count = current.ReadGpuTimes(times);
                foreach (var time in times[..count])
                {
                    Take(time);
                }
            }
            while (count == times.Length);
        }
        catch (GraphicsDeviceLostException)
        {
            // The next frame finds it too, and makes a new device.
            _pending.Clear();
        }
    }

    private void Take(in GpuFrameTime time)
    {
        var kept = 0;
        for (var i = 0; i < _pending.Count; i++)
        {
            var frame = _pending[i];
            if (frame.Number == time.FrameNumber)
            {
                frame.Window.AddTime(new FrameGpuTime(frame.FrameId, time.Time));
            }
            else if (frame.Number > time.FrameNumber - MaxDelay)
            {
                _pending[kept++] = frame;
            }
        }

        _pending.RemoveRange(kept, _pending.Count - kept);
    }

    /// <summary>The frames of one window.</summary>
    internal sealed class WindowMeter(VulkanGraphics graphics) : IFrameMeter
    {
        private readonly VulkanMeter _shared = graphics.Meter;
        private readonly Queue<FrameGpuTime> _times = new();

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
                if (value)
                {
                    _shared.Add(this);
                }
                else
                {
                    _shared.Remove(this, graphics.CurrentRenderer);
                    _times.Clear();
                    LastFrame = null;
                }
            }
        }

        public RenderStatistics? LastFrame { get; private set; }

        public PixelArea LastChanges { get; private set; }

        public bool AwaitsGpuTimes => _times.Count > 0 || _shared.IsPending(this);

        public int ReadGpuTimes(Span<FrameGpuTime> times)
        {
            _shared.ReadTimes(graphics.CurrentRenderer);
            var count = 0;
            while (count < times.Length && _times.TryDequeue(out var time))
            {
                times[count++] = time;
            }

            return count;
        }

        public void AddTime(in FrameGpuTime time) => _times.Enqueue(time);

        /// <summary>The last frame does not count any more.</summary>
        public void Forget() => LastFrame = null;

        /// <summary>Called before the renderer draws a frame.</summary>
        public void Begin(VulkanRenderer renderer)
        {
            if (IsOn)
            {
                _shared.Begin(renderer);
            }
        }

        /// <summary>Called when the GPU has got the frame.</summary>
        /// <param name="renderer">The renderer.</param>
        /// <param name="changes">What can differ from the frame before.</param>
        /// <param name="frameId">The number of the frame in the window.</param>
        public void End(VulkanRenderer renderer, in PixelArea changes, long frameId)
        {
            if (!IsOn)
            {
                return;
            }

            (LastFrame, LastChanges) = (renderer.LastStatistics, changes);
            if (renderer.MeasuresGpuTime && LastFrame is { DrawnPixels: > 0 })
            {
                if (_shared._pending.Count == MaxPending)
                {
                    _shared._pending.RemoveAt(0);
                }

                _shared._pending.Add((renderer.FrameNumber, this, frameId));
            }
        }
    }
}
