// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.Graphics;

namespace XenoAtom.UI.Vulkan;

/// <summary>
/// Notes when the display shows the frames of a window. The driver only lets a thread wait for this, so it has one of its own: a wait that takes long
/// stops no frame and no input. The thread starts with the first frame, and sleeps while there is none.
/// </summary>
/// <param name="wait">Waits for a present, for a limited time. It returns <see langword="false"/> when the display still has not shown it.</param>
internal sealed class DisplayWatch(Func<Swapchain, ulong, bool> wait) : IDisposable
{
    // More frames never wait for the display, and nobody needs the times of so many old ones.
    private const int MaxCount = 16;

    private readonly object _lock = new();
    private readonly Queue<(Swapchain Swapchain, ulong PresentId, long Frame, long FrameId)> _presents = new(MaxCount);
    private readonly Queue<(long Frame, long FrameId, long Timestamp)> _shown = new(MaxCount);
    private Thread? _thread;

    // It changes when the images are replaced. The end of a wait says nothing then.
    private int _generation;
    private bool _isDisposed;

    /// <summary>The window system has got a frame.</summary>
    /// <param name="swapchain">The swapchain with the frame.</param>
    /// <param name="presentId">The number of the frame in it.</param>
    /// <param name="frame">The number of the frame for <see cref="TryRead"/>.</param>
    /// <param name="frameId">The number that the application has given it.</param>
    public void Add(Swapchain swapchain, ulong presentId, long frame, long frameId)
    {
        lock (_lock)
        {
            if (_isDisposed || _presents.Count == MaxCount)
            {
                return;
            }

            _presents.Enqueue((swapchain, presentId, frame, frameId));
            Monitor.Pulse(_lock);
        }

        if (_thread is null)
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "XenoAtom.UI display" };
            _thread.Start();
        }
    }

    /// <summary>Reads the next frame that the display has shown, without waiting.</summary>
    /// <param name="frame">The number of the frame.</param>
    /// <param name="frameId">The number that the application has given it.</param>
    /// <param name="timestamp">When it was shown, on the clock of <see cref="Stopwatch"/>.</param>
    public bool TryRead(out long frame, out long frameId, out long timestamp)
    {
        lock (_lock)
        {
            var isRead = _shown.TryDequeue(out var shown);
            (frame, frameId, timestamp) = shown;
            return isRead;
        }
    }

    /// <summary>Forgets the frames that still wait. Called before their images are replaced.</summary>
    public void Forget()
    {
        lock (_lock)
        {
            _presents.Clear();
            _generation++;
        }
    }

    /// <summary>Ends the thread. It does not wait for it: the swapchain ends the wait when it is disposed, which takes some milliseconds.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            _isDisposed = true;
            _presents.Clear();
            _generation++;
            Monitor.Pulse(_lock);
        }
    }

    private void Run()
    {
        while (true)
        {
            (Swapchain Swapchain, ulong PresentId, long Frame, long FrameId) present;
            int generation;
            lock (_lock)
            {
                while (!_presents.TryDequeue(out present))
                {
                    if (_isDisposed)
                    {
                        return;
                    }

                    Monitor.Wait(_lock);
                }

                generation = _generation;
            }

            bool isShown;
            try
            {
                isShown = wait(present.Swapchain, present.PresentId);
            }
            catch (Exception exception) when (exception is GraphicsException or ObjectDisposedException)
            {
                // The window thread finds it too, and knows what to do.
                isShown = false;
            }

            var timestamp = Stopwatch.GetTimestamp();
            lock (_lock)
            {
                if (isShown && generation == _generation)
                {
                    if (_shown.Count == MaxCount)
                    {
                        _shown.Dequeue();
                    }

                    _shown.Enqueue((present.Frame, present.FrameId, timestamp));
                }
            }
        }
    }
}
