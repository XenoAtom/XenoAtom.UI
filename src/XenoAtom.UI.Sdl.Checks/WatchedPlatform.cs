// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>The platform of SDL, which counts what goes through it, and lets a script run something on the window thread.</summary>
internal sealed class WatchedPlatform(SdlPlatform inner) : IWindowPlatform
{
    private readonly ConcurrentQueue<Action> _posted = new();
    private readonly ConcurrentDictionary<IWindowSink, WatchedWindow> _windows = new();
    private long _activity;

    /// <summary>Gets a number that grows with each frame and each event.</summary>
    public long Activity => Interlocked.Read(ref _activity);

    public PlatformFeatures Features => inner.Features;

    public AppIdentity? Identity => inner.Identity;

    public IPlatformLauncher Launcher => inner.Launcher;

    public void Start(IPlatformSink sink) => inner.Start(sink);

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        var watched = new WatchedWindow(this, sink);
        watched.Inner = (SdlWindow)inner.Create(request, watched);
        _windows[sink] = watched;
        return watched;
    }

    public WatchedWindow Get(Window window) => _windows[window.View!];

    public int GetFrames(Window window) => _windows.TryGetValue(window.View!, out var watched) ? watched.Frames : 0;

    /// <summary>Runs something on the window thread, and waits for it.</summary>
    public Task<T> Do<T>(Func<T> action)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _posted.Enqueue(() =>
        {
            try
            {
                done.SetResult(action());
            }
            catch (Exception exception)
            {
                done.SetException(exception);
            }
        });
        Wake();
        return done.Task;
    }

    public void Wait(bool mayBlock)
    {
        inner.Wait(mayBlock);
        while (_posted.TryDequeue(out var action))
        {
            action();
        }
    }

    public void Wake() => inner.Wake();

    public void Dispose() => inner.Dispose();

    internal sealed class WatchedWindow(WatchedPlatform platform, IWindowSink sink) : IPlatformWindow, IWindowSink
    {
        private int _frames;

        public SdlWindow Inner { get; set; } = null!;

        /// <summary>Gets the number of frames that the window has shown.</summary>
        public int Frames => Volatile.Read(ref _frames);

        /// <summary>Gets all input in its order.</summary>
        public ConcurrentQueue<InputEvent> Inputs { get; } = new();

        public ConcurrentQueue<TextInputEvent> Texts { get; } = new();

        public WindowMetrics? Metrics => Inner.Metrics;

        public void Update(in WindowRequest request) => Inner.Update(request);

        public void SetState(WindowState state) => Inner.SetState(state);

        public void Activate() => Inner.Activate();

        public PresentResult Present(in WindowFrame frame)
        {
            var result = Inner.Present(frame);
            if (result == PresentResult.Shown)
            {
                Interlocked.Increment(ref _frames);
            }

            Count();
            return result;
        }

        public void RequestFrame() => Inner.RequestFrame();

        public void SetCursor(CursorShape cursor) => Inner.SetCursor(cursor);

        public void SetTextInput(in TextInputRequest? request) => Inner.SetTextInput(request);

        public void SetResponding(bool isResponding) => ((IPlatformWindow)Inner).SetResponding(isResponding);

        public void Dispose() => Inner.Dispose();

        public void Resized(in WindowMetrics metrics)
        {
            Count();
            sink.Resized(metrics);
        }

        public void StateChanged(WindowState state)
        {
            Count();
            sink.StateChanged(state);
        }

        public void FrameDue(in FrameTiming timing) => sink.FrameDue(timing);

        public void FrameShown(long frameId, in FrameTiming timing) => sink.FrameShown(frameId, timing);

        public void Input(in InputEvent input)
        {
            Count();
            Inputs.Enqueue(input);
            sink.Input(input);
        }

        public void TextInput(in TextInputEvent input)
        {
            Count();
            Texts.Enqueue(input);
            sink.TextInput(input);
        }

        public void CloseRequested(CloseReason reason)
        {
            Count();
            sink.CloseRequested(reason);
        }

        public void Exposed()
        {
            Count();
            sink.Exposed();
        }

        public void DrawNow() => sink.DrawNow();

        private void Count() => Interlocked.Increment(ref platform._activity);
    }
}
