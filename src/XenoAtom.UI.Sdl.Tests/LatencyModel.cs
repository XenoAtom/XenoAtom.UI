// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>
/// A display, a pointer and an app on a clock that stands still while something works. The platform of SDL, its window and both loops are the real ones. The display has a
/// few images and shows them one after the other, as Vulkan does with FIFO. The two threads run one at a time, always the one that is first on the clock, so each run is
/// the same on every computer.
/// </summary>
internal sealed class LatencyModel : TimeProvider
{
    private const int Width = 520;
    private const int Height = 24;

    // The pointer begins again at the left edge after so many pixels, and goes one of them in a millisecond.
    private const int Way = 500;

    private readonly Actor _windowThread = new("window");
    private readonly Actor _uiThread = new("UI");
    private readonly Queue<(int Place, TimeSpan Ready)> _queue = new();
    private readonly Queue<(int? Place, long Frame)> _composed = new();
    private readonly Queue<(long Frame, TimeSpan Time)> _shown = new();
    private readonly Queue<(long Frame, TimeSpan Time)> _presents = new();
    private long _taken;
    private readonly List<double> _ages = [];
    private long _now = TimeSpan.FromSeconds(1).Ticks;
    private long _nextMove;
    private TimeSpan _lastRefresh = TimeSpan.FromSeconds(1);
    private readonly Random _random = new(1);
    private int _place = -1;
    private bool _isShowing;
    private int _repeats;
    private Exception? _failure;
    private SdlWindow? _window;
    private bool _isEnded;

    /// <summary>Gets how often the display shows an image in a second.</summary>
    public double Rate { get; init; } = 60;

    /// <summary>Gets how often it really does, when the system tells <see cref="Rate"/>.</summary>
    public double? RealRate { get; init; }

    /// <summary>Gets another rate that the display goes to and fro with, as one with a variable rate does.</summary>
    public double? OtherRate { get; init; }

    /// <summary>Gets how late a thread wakes at most. It is another time each time, and the same in each run.</summary>
    public TimeSpan Lateness { get; init; }

    /// <summary>Gets how long the pointer moves.</summary>
    public TimeSpan Length { get; init; } = TimeSpan.FromMilliseconds(1900);

    public int Images { get; init; } = 3;

    /// <summary>Gets the moves of the pointer in a second, or 0 while it rests.</summary>
    public int Moves { get; init; } = 1000;

    /// <summary>Gets how many moves come at once. Then none comes for as long as they would take alone.</summary>
    public int Pack { get; init; } = 1;

    /// <summary>Gets how long the display waits after a refresh until the pointer begins to move, as a part of its interval.</summary>
    public double Phase { get; init; } = .3;

    /// <summary>Gets whether something else in the window moves all the time.</summary>
    public bool HasMotion { get; init; }

    /// <summary>Gets whether something in the window moves by 24 pixels in a second, as the curve of a scope does.</summary>
    public bool HasSlowWay { get; init; }

    /// <summary>Gets how long the pointer rests at first. The ages count from its first move.</summary>
    public TimeSpan Rest { get; init; }

    /// <summary>Gets the time after the first move that does not count.</summary>
    public TimeSpan Skipped { get; init; } = TimeSpan.FromMilliseconds(200);

    /// <summary>Gets whether somebody reads the log of the frames, with a GPU whose times come late.</summary>
    public bool HasLog { get; init; }

    /// <summary>Gets how long the UI thread works for a move.</summary>
    public TimeSpan UpdateTime { get; init; } = TimeSpan.FromMilliseconds(.4);

    /// <summary>Gets how long the window thread draws a frame.</summary>
    public TimeSpan DrawTime { get; init; } = TimeSpan.FromMilliseconds(.6);

    /// <summary>Gets how long the GPU works for a frame.</summary>
    public TimeSpan GpuTime { get; init; } = TimeSpan.FromMilliseconds(1);

    /// <summary>Gets how long a frame waits for an image, as <c>VulkanPresenter.Patience</c>.</summary>
    public TimeSpan Patience { get; init; }

    /// <summary>
    /// Gets whether the driver always says that an image is free, and waits for it while it takes the frame. MoltenVK does so, and others do when their queue is full.
    /// </summary>
    public bool WaitsInPresent { get; init; }

    /// <summary>Gets the frames for which there is no image at the first try, counted from 1.</summary>
    public int[] Refused { get; init; } = [];

    /// <summary>Gets the frames that the display does not tell about. No driver has to.</summary>
    public int[] Untold { get; init; } = [];

    /// <summary>Gets the frames after which the window thread wakes one refresh too late.</summary>
    public int[] LateAfter { get; init; } = [];

    private int _lastRefused;
    private long _lastLate;

    private TimeSpan LastWait { get; set; }

    /// <summary>Gets for how long the driver has done so, for all frames together.</summary>
    public TimeSpan TimeInPresent { get; private set; }

    /// <summary>Gets whether the display tells when it has shown a frame.</summary>
    public bool TellsShown { get; init; }

    /// <summary>Gets how many refreshes a compositor needs for a frame after it has taken it.</summary>
    public int Compositor { get; init; }

    private TimeSpan Interval => TimeSpan.FromSeconds(1 / (RealRate ?? Rate));

    /// <summary>Gets when the display shows the next image. A variable rate changes twice in three seconds.</summary>
    private TimeSpan GetNextRefresh()
        => _lastRefresh + (OtherRate is { } other ? TimeSpan.FromSeconds(1 / ((RealRate ?? Rate) + ((other - (RealRate ?? Rate)) * (.5 - (.5 * Math.Cos(_lastRefresh.TotalSeconds * Math.Tau / 3)))))) : Interval);

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => Interlocked.Read(ref _now);

    // Nothing in the model waits for a timer.
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) => new NoTimer();

    private TimeSpan Now => new(Interlocked.Read(ref _now));

    // The model begins after a second, because a time of 0 means nothing in some places.
    private TimeSpan MoveStart => TimeSpan.FromSeconds(1) + Rest + (Interval * (2 + Phase));

    public LatencyResult Run()
    {
        SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "dummy");
        try
        {
            _nextMove = Moves == 0 ? long.MaxValue : MoveStart.Ticks;
            var surfaces = new SoftwareSurfaces();
            var platform = new ModelPlatform(this, new SdlPlatform(new DefaultSurfaces(new ModelSurfaces(this, surfaces, new DisplayImages(this))), static _ => null));
            var windows = new WindowLoop(platform, new ApplicationInfo { TimeProvider = this }) { Waiting = (isReady, time) => Wait(_windowThread, isReady, Now + time) };
            var ui = new UILoop(windows, CreateWindow);
            var first = new Thread(() => Work(_windowThread, () => RunWindows(platform, windows))) { IsBackground = true };
            var second = new Thread(() => Work(_uiThread, () => RunApplication(ui))) { IsBackground = true };
            first.Start();
            second.Start();
            _windowThread.Go.Release();
            Assert.IsTrue(first.Join(60_000) && second.Join(60_000), "The model hangs.");
            ui.Dispose();
            if (_failure is not null)
            {
                throw new InvalidOperationException("The model has failed.", _failure);
            }

            _ages.Sort();
            return new LatencyResult(_ages[_ages.Count / 2], _ages[(int)(_ages.Count * .95)], _ages[^1], _repeats, _ages.Count, Updates, LongestWait.TotalMilliseconds);
        }
        finally
        {
            SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
        }
    }

    /// <summary>Gets how often the app has handled a move.</summary>
    public int Updates { get; private set; }

    /// <summary>Gets the longest time in which the window thread has waited for an image, and taken no event.</summary>
    public TimeSpan LongestWait { get; private set; }

    private Window CreateWindow()
    {
        if (HasLog)
        {
            // It listens until the model ends.
            _ = AppInspector.Get(Application.Current).Frames.Listen();
        }

        return new Window("Test") { Width = Width, Height = Height, Content = CreateContent() };
    }

    private Visual CreateContent() => HasMotion ? new VStack(new Bar(this), new Breath()) : HasSlowWay ? new VStack(new Bar(this), new Drift()) : new Bar(this);

    private void RunWindows(ModelPlatform platform, WindowLoop windows)
    {
        try
        {
            windows.Start();
            while (!windows.IsDone && !_isEnded)
            {
                platform.Wait(false);
                windows.Turn();
                if (!windows.HasWork())
                {
                    var due = _window?.FrameDueAt ?? TimeSpan.MaxValue;
                    if (due < TimeSpan.MaxValue && _window!.FrameCount is var count && count != _lastLate && LateAfter.Contains((int)count))
                    {
                        _lastLate = count;
                        due += TimeSpan.FromSeconds(1 / Rate);
                    }

                    Wait(_windowThread, static () => SDL_HasEvents(SDL_EventType.SDL_EVENT_FIRST, SDL_EventType.SDL_EVENT_LAST), due);
                }
            }
        }
        finally
        {
            windows.CloseAll();
            platform.Dispose();
        }
    }

    private void RunApplication(UILoop ui)
    {
        ui.Open();
        while (!ui.IsDone && !_isEnded)
        {
            ui.Turn();
            if (!ui.HasWork())
            {
                Wait(_uiThread, () => ui.WaitForSignal(TimeSpan.Zero), TimeSpan.MaxValue);
            }
        }

        ui.Close();
    }

    private void Work(Actor actor, Action work)
    {
        actor.Go.Wait();
        try
        {
            work();
        }
        catch (Exception exception)
        {
            _failure ??= exception;
            _isEnded = true;
        }

        actor.IsDone = true;
        Next();
    }

    /// <summary>Works for a while. The other thread and the display go on.</summary>
    private void Spend(Actor actor, TimeSpan time) => Wait(actor, null, Now + time);

    /// <summary>Waits until something is true, or until a time.</summary>
    private void Wait(Actor actor, Func<bool>? isReady, TimeSpan until)
    {
        (actor.IsReady, actor.Until) = (isReady, until);
        Next();
        actor.Go.Wait();
        if (isReady is not null && Lateness > TimeSpan.Zero && !_isEnded)
        {
            Spend(actor, Lateness * _random.NextDouble());
        }
    }

    /// <summary>Lets the thread go on that is first on the clock.</summary>
    private void Next()
    {
        while (true)
        {
            foreach (var actor in (ReadOnlySpan<Actor>)[_windowThread, _uiThread])
            {
                if (!actor.IsDone && (_isEnded || actor.Until <= Now || actor.IsReady?.Invoke() == true))
                {
                    actor.Go.Release();
                    return;
                }
            }

            if (_windowThread.IsDone && _uiThread.IsDone)
            {
                return;
            }

            var refresh = GetNextRefresh();
            var next = TimeSpan.FromTicks(Math.Min(refresh.Ticks, _nextMove));
            next = _windowThread.IsDone || next < _windowThread.Until ? next : _windowThread.Until;
            next = _uiThread.IsDone || next < _uiThread.Until ? next : _uiThread.Until;
            Interlocked.Exchange(ref _now, Math.Max(_now, next.Ticks));
            if (Now >= refresh)
            {
                Refresh();
            }

            if (Now.Ticks >= _nextMove)
            {
                Move();
            }
        }
    }

    private void Refresh()
    {
        _lastRefresh = GetNextRefresh();
        var hasNew = _queue.TryPeek(out var image) && image.Ready <= Now;
        if (hasNew)
        {
            _queue.Dequeue();
            _isShowing = true;
        }

        _composed.Enqueue(hasNew ? (image.Place, ++_taken) : (null, 0));
        hasNew = false;
        if (_composed.Count > Compositor && _composed.Dequeue() is { Place: { } place } frame)
        {
            (_place, hasNew) = (place, true);
            if (TellsShown && !Untold.Contains((int)frame.Frame))
            {
                _shown.Enqueue((frame.Frame, Now));
            }
        }

        var time = Now - MoveStart;
        if (time >= Skipped && time < Length)
        {
            _ages.Add((time.TotalMilliseconds - _place + Way) % Way);
            _repeats += hasNew ? 0 : 1;
        }

        _isEnded |= time >= Length;
    }

    private void Move()
    {
        for (var i = Pack - 1; i >= 0; i--)
        {
            Move(Now - TimeSpan.FromTicks(TimeSpan.TicksPerSecond / Moves * i));
        }

        _nextMove += TimeSpan.TicksPerSecond / Moves * Pack;
    }

    private void Move(TimeSpan time)
    {
        var e = default(SDL_Event);
        e.motion.type = SDL_EventType.SDL_EVENT_MOUSE_MOTION;
        (e.motion.windowID, e.motion.x, e.motion.y) = (_window!.Id, (float)(Math.Max(0, Math.Round((time - MoveStart).TotalMilliseconds)) % Way), 2);
        PlayedPlatform.Push(e);
    }

    private sealed class Actor(string name)
    {
        public string Name => name;

        public SemaphoreSlim Go { get; } = new(0);

        public Func<bool>? IsReady { get; set; }

        public TimeSpan Until { get; set; }

        public volatile bool IsDone;
    }

    private sealed class NoTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => default;
    }

    /// <summary>A bar from the left edge to the pointer. So each picture says to which place of the pointer it belongs.</summary>
    private sealed class Bar(LatencyModel model) : Visual
    {
        private readonly State<double> _end = new(0);

        protected internal override bool IsPointerTarget => true;

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(LatencyModel.Width, 4));

        protected override void OnRender(DrawContext context)
            => context.Fill(new RectF64(0, 0, _end.Value, 4), Color.Parse("#ff0000"));

        protected internal override void OnPointerMoved(ref PointerEvent e)
        {
            model.Updates++;
            model.Spend(model._uiThread, model.UpdateTime);
            _end.Value = e.GetPosition(this).X;
        }
    }

    /// <summary>Something that has another color in each frame, without the app.</summary>
    private sealed class Breath : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(16, 16));

        protected override void OnRender(DrawContext context)
        {
            using (context.Pulsing(Pulse.Breathe(new Motion(TimeSpan.FromSeconds(1)), .1)))
            {
                context.Fill(context.Bounds, Color.Parse("#0000ff"));
            }
        }
    }

    /// <summary>Something that moves slowly, without the app.</summary>
    private sealed class Drift : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(LatencyModel.Width, 16));

        protected override void OnRender(DrawContext context)
        {
            using (context.Clipping(context.Bounds))
            using (context.Passing(new WayPoint(default, default), new(TimeSpan.FromSeconds(1000), new PointF64(24_000, 0))))
            {
                for (var i = -50; i < 20; i++)
                {
                    context.Fill(RectF64.FromSize(i * 26, 0, 13, 16), Color.Parse("#0000ff"));
                }
            }
        }
    }

    /// <summary>The images of the display.</summary>
    private sealed class DisplayImages(LatencyModel model) : WindowPixels
    {
        private readonly nint _pixels = Marshal.AllocHGlobal(Width * Height * 4);

        public override Size32 GetSize(Size32 size, out bool hasLostFrame)
        {
            hasLostFrame = false;
            return size;
        }

        public override bool TryGet(Size32 size, out WindowImage image)
        {
            image = new WindowImage(_pixels, size.Width * 4, BitmapFormat.Bgra8Srgb, IsTransparent: false, Age: 0);
            var frame = (int)model._window!.FrameCount + 1;
            if (model._lastRefused != frame && model.Refused.Contains(frame))
            {
                model._lastRefused = frame;
                return false;
            }

            if (IsFree() || model.WaitsInPresent)
            {
                return true;
            }

            var start = model.Now;
            if (model.Patience > TimeSpan.Zero)
            {
                model.Wait(model._windowThread, IsFree, start + model.Patience);
                model.LongestWait = TimeSpan.FromTicks(Math.Max(model.LongestWait.Ticks, (model.Now - start).Ticks));
            }

            return IsFree();
        }

        public override unsafe void Show(in PixelArea changes)
        {
            var row = new ReadOnlySpan<uint>((void*)_pixels, Width);
            var end = row.IndexOfAnyExcept(row[0]);
            var isRed = (row[0] & 0xffffff) == 0xff0000;
            model.Spend(model._windowThread, model.DrawTime);
            model.LastWait = TimeSpan.Zero;
            if (!IsFree())
            {
                var start = model.Now;
                model.Wait(model._windowThread, IsFree, TimeSpan.MaxValue);
                model.TimeInPresent += model.LastWait = model.Now - start;
            }

            model._queue.Enqueue((isRed ? end < 0 ? Width : end : 0, model.Now + model.GpuTime));
        }

        public override void Dispose() => Marshal.FreeHGlobal(_pixels);

        private bool IsFree() => model._queue.Count + (model._isShowing ? 1 : 0) < model.Images;
    }

    private sealed class ModelSurfaces(LatencyModel model, SoftwareSurfaces inner, WindowPixels pixels) : WindowSurfaces
    {
        public override SDL_WindowFlags WindowFlags => 0;

        public override WindowSurface Create(SDL_Window window, bool isTransparent) => new ModelSurface(model, inner.Create(pixels));

        public override void Dispose() => inner.Dispose();
    }

    private sealed class ModelSurface(LatencyModel model, WindowSurface inner) : WindowSurface
    {
        public override PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
        {
            var (count, result) = (inner.FrameCount, inner.Present(frame, metrics));
            if (model.HasLog && inner.FrameCount != count)
            {
                model._presents.Enqueue((inner.FrameCount, model.Now));
            }

            return result;
        }

        public override long FrameCount => inner.FrameCount;

        public override bool? IsTransparent => inner.IsTransparent;

        public override IFrameMeter Meter { get; } = model.HasLog ? new LateMeter(model) : inner.Meter;

        public override TimeSpan LastWait => model.LastWait;

        public override bool TryReadShown(out long frame, out TimeSpan age)
        {
            var isRead = model._shown.TryDequeue(out var shown);
            (frame, age) = (shown.Frame, isRead ? model.Now - shown.Time : default);
            return isRead;
        }

        public override void Invalidate() => inner.Invalidate();

        public override void Dispose() => inner.Dispose();
    }

    /// <summary>A GPU that tells the time for a frame more than two refreshes later.</summary>
    private sealed class LateMeter(LatencyModel model) : IFrameMeter
    {
        private long _told;

        public bool IsOn { get; set; }

        public RenderStatistics? LastFrame => null;

        public PixelArea LastChanges => default;

        public bool AwaitsGpuTimes => IsOn && _told < model._window!.FrameCount;

        public int ReadGpuTimes(Span<FrameGpuTime> times)
        {
            _told = model._presents.TryPeek(out var first) && model.Now - first.Time > TimeSpan.FromSeconds(2.2 / model.Rate) ? model._presents.Dequeue().Frame : _told;
            return 0;
        }
    }

    /// <summary>The platform of SDL, whose window the model asks when it wants a frame.</summary>
    private sealed class ModelPlatform(LatencyModel model, SdlPlatform inner) : IWindowPlatform
    {
        public PlatformFeatures Features => inner.Features;

        public void Start(IPlatformSink sink) => inner.Start(sink);

        public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
        {
            model._window = (SdlWindow)inner.Create(request, sink);
            model._window.Interval = TimeSpan.FromSeconds(1 / model.Rate);
            return model._window;
        }

        public void Wait(bool mayBlock) => inner.Wait(mayBlock);

        public void Wake() => inner.Wake();

        public void Dispose() => inner.Dispose();
    }
}

/// <summary>How old the place of the pointer is on the display, in milliseconds.</summary>
/// <param name="Middle">In the middle of all refreshes.</param>
/// <param name="P95">In 95 of 100 refreshes it is not older.</param>
/// <param name="Worst">The oldest one.</param>
/// <param name="Repeats">The refreshes without a new picture.</param>
/// <param name="Refreshes">All refreshes.</param>
/// <param name="Updates">How often the app has handled a move.</param>
/// <param name="LongestWait">The longest time in which the window thread took no event, because it waited for an image.</param>
internal readonly record struct LatencyResult(double Middle, double P95, double Worst, int Repeats, int Refreshes, int Updates, double LongestWait);
