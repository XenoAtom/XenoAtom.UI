// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>The platform of SDL, which counts what goes through it, and lets a script run something on the window thread.</summary>
internal sealed class WatchedPlatform(SdlPlatform inner) : IWindowPlatform
{
    private readonly ConcurrentQueue<Action> _posted = new();
    private readonly ConcurrentDictionary<IWindowSink, WatchedWindow> _windows = new();
    private readonly ConcurrentQueue<string> _events = new();
    private long _activity;
    private volatile bool _isPresenting;

    // What SDL gives back with an event.
    private GCHandle<WatchedPlatform> _self;

    /// <summary>Gets each size in pixels that a window has got from the system, and each frame with the size of its layout.</summary>
    public ConcurrentQueue<(long Time, Size32 Size, bool IsFrame)> Sizes { get; } = new();

    /// <summary>Gets whether a frame is drawn now. A driver that draws with the CPU can take seconds for the first ones.</summary>
    public bool IsPresenting => _isPresenting;

    /// <summary>Gets how many calls of <see cref="Do"/> the window thread has not run yet.</summary>
    public int Unanswered => _posted.Count;

    /// <summary>Gets or sets what runs on the window thread in each frame, before the window system gets it.</summary>
    public Action? Presenting { get; set; }

    /// <summary>Gets a number that grows with each frame and each event.</summary>
    public long Activity => Interlocked.Read(ref _activity);

    public PlatformFeatures Features => inner.Features;

    public SdlPlatform Inner => inner;

    /// <summary>Gets the window system that SDL has chosen. Only the window thread may ask SDL.</summary>
    public string? Driver { get; private set; }

    public AppIdentity? Identity => inner.Identity;

    public GraphicsInfo? Graphics => inner.Graphics;

    public IPlatformLauncher Launcher => inner.Launcher;

    public IPlatformTrash? Trash => inner.Trash;

    public IPlatformColorSampler? ColorSampler => inner.ColorSampler;

    public IPlatformClipboard Clipboard => inner.Clipboard;

    public IPlatformDialogs Dialogs => field ??= new WatchedDialogs(inner);

    public void Start(IPlatformSink sink)
    {
        inner.Start(sink);
        Driver = SDL_GetCurrentVideoDriver();

        // Before the platform itself hears of the size, also while the system does not come back.
        _self = new GCHandle<WatchedPlatform>(this);
        unsafe
        {
            SdlException.Check(SDL_AddEventWatch(new(&Watch), (void*)GCHandle<WatchedPlatform>.ToIntPtr(_self)));
        }
    }

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        var watched = new WatchedWindow(this, sink);
        watched.Inner = (SdlWindow)inner.Create(request with { Owner = (request.Owner as WatchedWindow)?.Inner, PlacedIn = (request.PlacedIn as WatchedWindow)?.Inner }, watched);
        _windows[sink] = watched;
        return watched;
    }

    public WatchedWindow Get(Window window) => _windows[window.View!];

    /// <summary>Gets the window of a popup, or <see langword="null"/> while it has none.</summary>
    public WatchedWindow? Get(Layer layer) => layer.View is { } view ? _windows.GetValueOrDefault(view) : null;

    public int GetFrames(Window window) => _windows.TryGetValue(window.View!, out var watched) ? watched.Frames : 0;

    /// <summary>Writes the last events of all windows, to find out why a check has failed.</summary>
    public void WriteEvents()
    {
        foreach (var text in _events.TakeLast(100))
        {
            Console.WriteLine($"         {text}");
        }
    }

    /// <summary>Runs something on the window thread, and lets no frame come inside of an event of the system.</summary>
    public T WithoutFrames<T>(Func<T> action)
    {
        var drawsInEvents = inner.DrawsInEvents;
        inner.DrawsInEvents = false;
        try
        {
            return action();
        }
        finally
        {
            inner.DrawsInEvents = drawsInEvents;
        }
    }

    /// <summary>Gets whether a frame comes inside of the event with a new size.</summary>
    public bool DrawsInEvents => inner.DrawsInEvents;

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

    public void UseScreenReaders(IScreenReaderBridge bridge) => inner.UseScreenReaders(bridge);

    public void Dispose()
    {
        if (_self.IsAllocated)
        {
            unsafe
            {
                SDL_RemoveEventWatch(new(&Watch), (void*)GCHandle<WatchedPlatform>.ToIntPtr(_self));
            }

            _self.Dispose();
        }

        inner.Dispose();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe byte Watch(void* data, SDL_Event* e)
    {
        if (e->type == SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED)
        {
            GCHandle<WatchedPlatform>.FromIntPtr((nint)data).Target.Sizes.Enqueue((Stopwatch.GetTimestamp(), new Size32(e->window.data1, e->window.data2), false));
        }

        return 1;
    }

    private sealed class WatchedDialogs(SdlPlatform inner) : IPlatformDialogs
    {
        public ValueTask<FileList> ShowAsync(FileDialogRequest request, CancellationToken cancellationToken)
            => inner.Dialogs.ShowAsync(request with { Owner = (request.Owner as WatchedWindow)?.Inner }, cancellationToken);
    }

    internal sealed class WatchedWindow(WatchedPlatform platform, IWindowSink sink) : IPlatformWindow, IWindowSink
    {
        private int _frames;
        private int _updates;
        private int _activations;
        private StrongBox<TextInputRequest>? _textRequest;

        public SdlWindow Inner { get; set; } = null!;

        /// <summary>Gets the number of frames that the window has shown.</summary>
        public int Frames => Volatile.Read(ref _frames);

        /// <summary>Gets how often the application has asked for another size, title or limit.</summary>
        public int Updates => Volatile.Read(ref _updates);

        /// <summary>Gets how often the framework has asked the system to make this the active window.</summary>
        public int Activations => Volatile.Read(ref _activations);

        /// <summary>Gets the size of the first frame that the window has shown.</summary>
        public SizeF64? FirstFrame { get; private set; }

        /// <summary>Gets all input in its order.</summary>
        public ConcurrentQueue<InputEvent> Inputs { get; } = new();

        public ConcurrentQueue<TextInputEvent> Texts { get; } = new();

        /// <summary>Gets what has come from the drag of another program, in its order.</summary>
        public ConcurrentQueue<InputEvent> Drags { get; } = new();

        /// <summary>Gets whether the system has taken a drag of this window.</summary>
        public bool HasDraggedOut { get; private set => Volatile.Write(ref field, value); }

        /// <summary>Gets what the window system knows about the text, after it has answered.</summary>
        public StrongBox<TextInputRequest>? TextRequest => Volatile.Read(ref _textRequest);

        public WindowMetrics? Metrics => Inner.Metrics;

        public bool CanPresent => Inner.CanPresent;

        public void Update(in WindowRequest request)
        {
            var start = Stopwatch.GetTimestamp();
            Inner.Update(request);
            Interlocked.Increment(ref _updates);
            Count(details: $"{request.Size}, now {Inner.Metrics?.Size} after {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F1} ms");
        }

        public void SetState(WindowState state) => Inner.SetState(state);

        public void SetSize(SizeF64 size) => Inner.SetSize(size);

        public void Activate()
        {
            Inner.Activate();
            Interlocked.Increment(ref _activations);
            Count();
        }

        public IPlatformWindow? FindWindow(PointF64 position, out PointF64 place)
        {
            var found = Inner.FindWindow(position, out place);
            return platform._windows.Values.FirstOrDefault(window => ReferenceEquals(window.Inner, found));
        }

        public bool DragOut(DropContent content)
        {
            Count(details: $"{content.Files} {content.Text}");
            return HasDraggedOut = Inner.DragOut(content);
        }

        public PresentResult Present(in WindowFrame frame)
        {
            var start = Stopwatch.GetTimestamp();
            Count(details: $"begins, {frame.Metrics.Pixels}");
            PresentResult result;
            platform._isPresenting = true;
            try
            {
                platform.Presenting?.Invoke();
                result = Inner.Present(frame);
            }
            finally
            {
                platform._isPresenting = false;
            }

            if (result == PresentResult.Shown)
            {
                FirstFrame ??= frame.Metrics.Size;
                platform.Sizes.Enqueue((Stopwatch.GetTimestamp(), frame.Metrics.Pixels, true));
                Interlocked.Increment(ref _frames);
            }

            Count(details: $"{result} after {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F1} ms");
            return result;
        }

        public void RequestFrame() => Inner.RequestFrame();

        public void SetCursor(CursorShape cursor) => Inner.SetCursor(cursor);

        public void SetTextInput(in TextInputRequest? request)
        {
            Inner.SetTextInput(request);
            Count(details: request is { } text ? $"{text.Kind} {text.Area} {text.Caret}" : "none");
            Volatile.Write(ref _textRequest, request is { } next ? new StrongBox<TextInputRequest>(next) : null);
        }

        public void SetMenu(ImmutableArray<SystemMenuItem> menus) => ((IPlatformWindow)Inner).SetMenu(menus);

        public void SetProgress(WindowProgress progress)
        {
            Count(details: $"{progress.Kind} {progress.Value}");
            ((IPlatformWindow)Inner).SetProgress(progress);
        }

        public void MenuChosen(SystemMenuItem item) => sink.MenuChosen(item);

        public void SetResponding(bool isResponding) => ((IPlatformWindow)Inner).SetResponding(isResponding);

        public void Dispose() => Inner.Dispose();

        public void Resized(in WindowMetrics metrics)
        {
            Count(details: $"{metrics}");
            sink.Resized(metrics);
        }

        public void StateChanged(WindowState state)
        {
            Count(details: $"{state}");
            sink.StateChanged(state);
        }

        public void FrameDue(in FrameTiming timing) => sink.FrameDue(timing);

        public void FrameShown(long frameId, in FrameTiming timing) => sink.FrameShown(frameId, timing);

        public void Input(in InputEvent input)
        {
            Count(details: $"{input.Kind} {input.Position} {input.Button} {input.Key}");
            Inputs.Enqueue(input);
            sink.Input(input);
        }

        public void Drag(in InputEvent input, DropContent? content)
        {
            Count(details: $"{input.Kind} {input.Position} {content?.Files} {content?.Text}");
            Drags.Enqueue(input);
            sink.Drag(input, content);
        }

        public void DragOutEnded(DropEffect effect)
        {
            Count(details: $"{effect}");
            sink.DragOutEnded(effect);
        }

        public void TextInput(in TextInputEvent input)
        {
            Count(details: $"{input.Kind} \"{input.Text}\" {input.Caret} {input.SelectionLength}");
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

        public IWindowSemantics? Semantics => sink.Semantics;

        private void Count([CallerMemberName] string name = "", string? details = null)
        {
            Interlocked.Increment(ref platform._activity);
            platform._events.Enqueue($"{ApplicationInfo.GetTime(TimeProvider.System).TotalMilliseconds % 100000:F0} {Inner?.Id}: {name} {details}");
        }
    }
}
