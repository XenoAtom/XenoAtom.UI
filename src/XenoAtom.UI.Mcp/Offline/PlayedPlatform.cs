// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Mcp.Offline;

/// <summary>
/// A window system without windows, for a test and for an app that an agent uses where nobody has a screen. Somebody else says what the user does, and frames stay in memory.
/// </summary>
internal class PlayedPlatform(PlayedOptions options, PlayedClock clock) : IWindowPlatform
{
    // The rate of the display.
    private const int FramesPerSecond = 60;

    public const PlatformFeatures AllFeatures = PlatformFeatures.SeveralWindows | PlatformFeatures.Popups | PlatformFeatures.Transparency
        | PlatformFeatures.TextInput | PlatformFeatures.TextAroundCaret | PlatformFeatures.FrameShown | PlatformFeatures.Covered | PlatformFeatures.DragAndDrop | PlatformFeatures.DragOut | PlatformFeatures.HeldWindows;

    /// <summary>What the system drags to another application now, from <see cref="IPlatformWindow.DragOut"/>.</summary>
    internal sealed record DraggedOut(PlatformWindow Window, DropContent Content);

    /// <summary>Takes what the system drags to another application now.</summary>
    internal DraggedOut? TakeDraggedOut() => Interlocked.Exchange(ref _draggedOut, null);

    /// <summary>Gets or sets what runs on the window thread when a drag to other applications begins, and says whether the system takes it.</summary>
    internal Func<bool>? DraggingOut { get; set; }

    /// <summary>Gets what the system drags to another application now.</summary>
    internal DraggedOut? PeekDraggedOut() => Volatile.Read(ref _draggedOut);

    // What the user does. The window thread does it, as the one of a real system.
    private readonly Queue<(PlatformWindow? Window, InputEvent Input, Action? Action)> _events = new();
    private readonly List<PlatformWindow> _windows = [];
    private readonly List<PlatformWindow> _popups = [];
    private readonly object _lock = new();
    private readonly PlayedMeter.Shared _meters = new();

    // The window or the popup with the pointer. While a button is down there, all events go to it.
    private PlatformWindow? _pointerWindow;
    private bool _isHeld;

    // Where the mouse is on the desk with all windows.
    private PointF64 _mouse;
    private bool _isWoken;

    // What WaitForWake waits for, while it does.
    private TaskCompletionSource? _pulse;
    private bool _isWaiting;
    private bool _hasEnded;
    private int _created;
    private DraggedOut? _draggedOut;

    // The window of the application over which the system drags what has gone out, on the window thread.
    private PlatformWindow? _outOver;

    public PlatformFeatures Features => options.Features;

    /// <summary>Gets what connects each window with a screen reader, or <see langword="null"/>.</summary>
    public IScreenReaderBridge? ScreenReaders { get; private set; } = options.ScreenReaders;

    public void UseScreenReaders(IScreenReaderBridge bridge) => ScreenReaders = bridge;

    public IPlatformClipboard? Clipboard { get; set; }

    public IPlatformLauncher? Launcher { get; set; }

    public IPlatformDialogs? Dialogs { get; set; }

    public IPlatformTrash? Trash { get; set; }

    public IPlatformColorSampler? ColorSampler { get; set; }

    public int FrameCount { get; private set; }

    /// <summary>Gets the windows in the order in which they were created.</summary>
    public IReadOnlyList<PlatformWindow> Windows => _windows;

    /// <summary>Gets the popups that have a window of their own.</summary>
    public IReadOnlyList<PlatformWindow> Popups => _popups;

    /// <summary>Gets whether the next turn has something to do. A frame that comes later is not work for now.</summary>
    public bool HasWork
    {
        get
        {
            lock (_lock)
            {
                return HasWorkNow();
            }
        }
    }

    /// <summary>Gets whether another thread waits in <see cref="Wait"/>, and has nothing to do. Until the next event or wake it does not go on.</summary>
    public bool IsResting
    {
        get
        {
            lock (_lock)
            {
                return _hasEnded || (_isWaiting && !HasWorkNow());
            }
        }
    }

    /// <summary>Gets or sets what the window thread calls each time before it waits.</summary>
    public Action? Rests { get; set; }

    /// <summary>Gets or sets whether a window keeps its size when the application asks for another one, as under a window manager that says no.</summary>
    public bool KeepsSizes { get; set; }

    /// <summary>Gets the bytes that the window thread had allocated when it began to wait.</summary>
    public long AllocatedByItsThread { get; private set; }

    /// <summary>Gets when a window gets its next frame, or <see langword="null"/> when none has asked for one.</summary>
    public TimeSpan? NextFrame
    {
        get
        {
            lock (_lock)
            {
                return GetNextFrame();
            }
        }
    }

    /// <summary>Gets whether something moves in a window of the application, or in a popup of it, and will arrive. What repeats does not count.</summary>
    public bool IsMoving(Window window)
        => _windows.Exists(screen => screen.Window == window && screen.IsMoving) || _popups.Exists(screen => screen.Window == window && screen.IsMoving);

    /// <summary>Gets whether something moves in any window, and will arrive.</summary>
    public bool IsAnythingMoving
    {
        get
        {
            lock (_lock)
            {
                return _windows.Exists(static screen => screen.IsMoving) || _popups.Exists(static screen => screen.IsMoving);
            }
        }
    }

    /// <summary>Gets the picture of the pointer in the window that has it.</summary>
    public CursorShape Cursor => _pointerWindow?.Cursor ?? CursorShape.Default;

    /// <summary>Gets the application, from its start on.</summary>
    public IPlatformSink Sink { get; private set; } = null!;

    public SystemSettings Settings { get; private set; } = options.SystemSettings;

    public void Start(IPlatformSink sink)
    {
        Sink = sink;
        sink.SettingsChanged(Settings);
    }

    public void ChangeSettings(SystemSettings settings) => Do(() =>
    {
        Settings = settings;
        Sink.SettingsChanged(settings);
    });

    /// <summary>Runs something on the window thread before the next turn ends.</summary>
    public void Do(Action action)
    {
        lock (_lock)
        {
            _events.Enqueue((null, default, action));
            Pulse();
        }
    }

    public virtual IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        var window = new PlatformWindow(this, request, sink);
        lock (_lock)
        {
            (request.Kind == WindowKind.Popup ? _popups : _windows).Add(window);
            window.FollowMouse();
        }

        return window;
    }

    public void Send(PlatformWindow window, in InputEvent input)
    {
        lock (_lock)
        {
            _events.Enqueue((window, input, null));
            Pulse();
        }
    }

    /// <summary>Gives an event to the window or the popup that gets it.</summary>
    private void Handle(PlatformWindow window, in InputEvent input)
    {
        if (input.Kind is InputEventKind.PointerMoved or InputEventKind.PointerReleased && Volatile.Read(ref _draggedOut) is { } dragged)
        {
            DragAsSystem(window, input, dragged);
            return;
        }

        if (input.Kind is not (>= InputEventKind.PointerMoved and <= InputEventKind.PointerCanceled))
        {
            window.Sink.Input(input);
            return;
        }

        var position = input.Position;
        if (input.Kind == InputEventKind.PointerReleased && window.IsHeldByUser)
        {
            // The hand rests, and the window has come to it since the last event.
            position = new PointF64(_mouse.X - window.Left, _mouse.Y - window.Top);
        }
        else if (input.Kind is InputEventKind.PointerMoved or InputEventKind.PointerReleased)
        {
            _mouse = new PointF64(window.Left + position.X, window.Top + position.Y);
        }

        // A popup lies over its window, and beside it. The place in the event is the one in the window.
        var target = _isHeld && _pointerWindow?.Root == window ? _pointerWindow : FindPopup(window, position) ?? window;

        // There is one pointer. It leaves a window when it comes to another one.
        if (_pointerWindow is { } old && old != target)
        {
            old.Sink.Input(new InputEvent { Kind = InputEventKind.PointerLeft, Time = input.Time });
        }

        _pointerWindow = target;
        _isHeld = input.Kind == InputEventKind.PointerPressed || (_isHeld && input.Kind is InputEventKind.PointerMoved or InputEventKind.PointerScrolled);
        var place = target.Place;
        target.Sink.Input(input with { Position = new PointF64(position.X - place.Left, position.Y - place.Top) });

        // Only now, because the place in the event is the one in the window as it was.
        foreach (var held in _windows)
        {
            held.FollowMouse();
        }
    }

    /// <summary>
    /// The system has the pointer, as with SDL after <see cref="IPlatformWindow.DragOut"/>: it drags over the windows that take drops, and tells what it is only at the drop, which it
    /// takes as a copy. A drop over no window of the application is for another one, and waits for <see cref="TakeDraggedOut"/>.
    /// </summary>
    private void DragAsSystem(PlatformWindow window, in InputEvent input, DraggedOut dragged)
    {
        var over = window.FindWindow(input.Position, out var place) is PlatformWindow { TakesDrops: true } found ? found : null;
        if (_outOver is { } old && old != over)
        {
            _outOver = null;
            old.Sink.Drag(new InputEvent { Kind = InputEventKind.DragLeft, Time = input.Time }, null);
        }

        if (over is null)
        {
            return;
        }

        var drag = new InputEvent { Position = place, Modifiers = input.Modifiers, Time = input.Time };
        if (input.Kind == InputEventKind.PointerReleased)
        {
            _outOver = null;
            Interlocked.CompareExchange(ref _draggedOut, null, dragged);
            over.Sink.Drag(drag with { Kind = InputEventKind.Dropped }, dragged.Content);
            dragged.Window.Sink.DragOutEnded(DropEffect.Copy);
            return;
        }

        var kind = _outOver is null ? InputEventKind.DragEntered : InputEventKind.DragMoved;
        _outOver = over;
        over.Sink.Drag(drag with { Kind = kind }, null);
    }

    public void Send(PlatformWindow window, TextInputEvent text) => Do(() => window.Sink.TextInput(text));

    private PlatformWindow? FindPopup(PlatformWindow window, PointF64 position)
    {
        for (var i = _popups.Count - 1; i >= 0; i--)
        {
            if (_popups[i].Root == window && _popups[i].Place.Contains(position))
            {
                return _popups[i];
            }
        }

        return null;
    }

    public void Wait(bool mayBlock)
    {
        lock (_lock)
        {
            while (mayBlock && !HasWorkNow())
            {
                if (!_isWaiting)
                {
                    // Only once, and not each time when it looks again and finds nothing.
                    _isWaiting = true;
                    AllocatedByItsThread = GC.GetAllocatedBytesForCurrentThread();
                    Rests?.Invoke();
                }

                if (GetNextFrame() is { } next && clock.GetWait(next) is { } wait)
                {
                    Monitor.Wait(_lock, wait);
                }
                else
                {
                    Monitor.Wait(_lock);
                }
            }

            _isWaiting = _isWoken = false;
        }

        while (TakeEvent() is { } item)
        {
            if (item.Window is { } target)
            {
                Handle(target, item.Input);
            }
            else
            {
                item.Action!();
            }
        }

        foreach (var window in _windows)
        {
            window.TellFrames();
        }

        foreach (var popup in _popups)
        {
            popup.TellFrames();
        }
    }

    private (PlatformWindow? Window, InputEvent Input, Action? Action)? TakeEvent()
    {
        lock (_lock)
        {
            return _events.TryDequeue(out var item) ? item : null;
        }
    }

    private TimeSpan? GetNextFrame()
    {
        TimeSpan? next = null;
        foreach (var window in _windows)
        {
            if (window.FrameDue is { } due && !(due >= next))
            {
                next = due;
            }
        }

        foreach (var popup in _popups)
        {
            if (popup.FrameDue is { } due && !(due >= next))
            {
                next = due;
            }
        }

        return next;
    }

    /// <summary>The windows belong to the thread in <see cref="Wait"/>. Another one asks only while it waits there.</summary>
    private bool HasWorkNow()
    {
        if (_isWoken || _events.Count > 0)
        {
            return true;
        }

        foreach (var window in _windows)
        {
            if (window.HasNews)
            {
                return true;
            }
        }

        foreach (var popup in _popups)
        {
            if (popup.HasNews)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Lets a window thread that waits see that the clock was moved.</summary>
    public void LookAgain()
    {
        lock (_lock)
        {
            Pulse();
        }
    }

    /// <summary>Waits a while until no other thread works on the windows.</summary>
    /// <returns>Whether this thread can look at them now.</returns>
    public bool CanLook(TimeSpan patience) => !options.HasOwnThread || SpinWait.SpinUntil(() => IsResting, patience);

    /// <summary>The window thread has ended.</summary>
    public void End()
    {
        lock (_lock)
        {
            _hasEnded = true;
        }
    }

    public void Wake()
    {
        lock (_lock)
        {
            _isWoken = true;
            Pulse();
        }
    }

    /// <summary>Waits until something is posted, also when that was before this call.</summary>
    public void WaitForWake(TimeSpan timeout)
    {
        Task pulse;
        lock (_lock)
        {
            if (_isWoken)
            {
                return;
            }

            pulse = (_pulse ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
        }

        // Tests that run in parallel can hold all threads of the pool, and wait here for work that needs one. For a thread that waits for a task, the pool begins another one at once.
        pulse.Wait((int)Math.Min(Math.Ceiling(timeout.TotalMilliseconds), int.MaxValue));
    }

    // In the lock.
    private void Pulse()
    {
        Monitor.PulseAll(_lock);
        _pulse?.SetResult();
        _pulse = null;
    }

    public virtual void Dispose()
    {
    }

    /// <summary>Called on the window thread when a window that is no popup has closed. It is in no list any more.</summary>
    private protected virtual void OnClosed(PlatformWindow window)
    {
    }

    internal sealed class PlatformWindow(PlayedPlatform platform, in WindowRequest request, IWindowSink sink) : IPlatformWindow
    {
        private readonly PictureRecorder _frame = new();
        private Color _background;
        private WindowMetrics? _frameMetrics;
        private readonly PlatformWindow? _owner = request.Owner as PlatformWindow;
        private readonly bool _isPopup = request.Kind == WindowKind.Popup;
        private WindowRequest _request = request;
        private WindowMetrics _metrics = platform.CreateMetrics(request);
        private long _shownFrame;
        private PlayedMeter? _meter;
        private readonly IPlayedPresenter? _presenter = platform.Options.CreatePresenter?.Invoke();

        // There is no handle, because there is no window of a system.
        private readonly IScreenReaderWindow? _screenReader = request.Kind != WindowKind.Popup && sink.Semantics is { } semantics ? platform.ScreenReaders?.Connect(default, semantics) : null;

        public IWindowSink Sink => sink;

        /// <summary>Gets the window over which this one was opened, or <see langword="null"/>.</summary>
        public PlatformWindow? Owner => _owner;

        public WindowMetrics? Metrics => _metrics;

        public IFrameMeter Meter => _meter ??= new PlayedMeter(platform._meters, GetLastFrame);

        public double Scale => _metrics.Scale;

        public WindowState State { get; private set; }

        /// <summary>Gets the window to which a popup belongs, also over other popups.</summary>
        public PlatformWindow Root => _isPopup && _owner is not null ? _owner.Root : this;

        /// <summary>Gets whether something from another application can be dropped on the window.</summary>
        public bool TakesDrops => _request.TakesDrops && (platform.Features & PlatformFeatures.DragAndDrop) != 0;

        /// <summary>Gets where the left edge of the window is on the desk. The windows stand side by side at first, with much room between them.</summary>
        public double Left { get; private set; } = request.Kind == WindowKind.Popup ? 0 : 10_000d * platform._created++;

        /// <summary>Gets where the upper edge of the window is on the desk.</summary>
        public double Top { get; private set; }

        /// <summary>Gets whether the user holds the window, but does not see it.</summary>
        public bool IsUnseen => _request.Grip is { IsUnseen: true };

        /// <summary>Gets whether the window goes with the mouse.</summary>
        public bool IsHeldByUser => _request.Grip is { IsCanceled: false };

        // Where the window was when the user took it.
        private PointF64? _taken;

        /// <summary>A window that the user holds goes with the mouse.</summary>
        public void FollowMouse()
        {
            if (_request.Grip is not { } grip)
            {
                FieldHelper.Clear(ref _taken);
                return;
            }

            _taken ??= new PointF64(Left, Top);
            (Left, Top) = grip.IsCanceled ? (_taken.Value.X, _taken.Value.Y) : (platform._mouse.X - grip.Place.X, platform._mouse.Y - grip.Place.Y);
        }

        public bool DragOut(DropContent content)
        {
            if ((platform.Features & PlatformFeatures.DragOut) == 0 || platform.DraggingOut?.Invoke() == false)
            {
                return false;
            }

            Volatile.Write(ref platform._draggedOut, new DraggedOut(this, content));
            return true;
        }

        public IPlatformWindow? FindWindow(PointF64 position, out PointF64 place)
        {
            // Without functions, because a test counts what a move allocates.
            var onDesk = new PointF64(Root.Left + Place.Left + position.X, Root.Top + Place.Top + position.Y);
            PlatformWindow? over = null;
            foreach (var window in platform._windows)
            {
                if (window._request.Grip is null && (window.State & WindowState.Hidden) == 0 && RectF64.FromSize(window.Left, window.Top, window._metrics.Size.Width, window._metrics.Size.Height).Contains(onDesk))
                {
                    over = window;
                }
            }

            foreach (var popup in platform._popups)
            {
                if (popup.Place.Contains(new PointF64(onDesk.X - popup.Root.Left, onDesk.Y - popup.Root.Top)))
                {
                    over = popup;
                }
            }

            place = over is null ? position : new PointF64(onDesk.X - over.Root.Left - over.Place.Left, onDesk.Y - over.Root.Top - over.Place.Top);
            return over;
        }

        /// <summary>Gets the place in the coordinates of the <see cref="Root"/>.</summary>
        public RectF64 Place
        {
            get
            {
                var origin = _isPopup && _owner is not null ? _owner.Place : default;
                return RectF64.FromSize(origin.Left + _metrics.PlaceInOwner.X, origin.Top + _metrics.PlaceInOwner.Y, _metrics.Size.Width, _metrics.Size.Height);
            }
        }

        /// <summary>Gets when the frame comes that the window has asked for.</summary>
        public TimeSpan? FrameDue
        {
            get;
            private set
            {
                // The test asks for the next frame, also while this thread works.
                lock (platform._lock)
                {
                    field = value;
                }
            }
        }

        /// <summary>Gets whether the window has asked for a frame, and not only for what repeats.</summary>
        public bool IsMoving => FrameDue is not null && sink is not WindowView { OnlyRepeats: true };

        public int FrameCount { get; private set; }

        /// <summary>Gets whether something of a secret can be in the last frame.</summary>
        public bool HasSecret { get; private set; }

        /// <summary>Gets the window of the application, which hot reload can replace, or <see langword="null"/> in a test of this platform.</summary>
        public Window? Window => (sink as WindowView)?.Window;

        public bool HasNews => _shownFrame != 0 || FrameDue <= platform.Clock.Now;

        public void Update(in WindowRequest newRequest)
        {
            _request = newRequest;
            FollowMouse();
            if (_isPopup && platform.CreateMetrics(newRequest) is var metrics && metrics != _metrics)
            {
                _metrics = metrics;
                sink.Resized(_metrics);
            }
            else if (newRequest.SizeToContent && newRequest.Size != _metrics.Size)
            {
                ChangeMetrics(newRequest.Size, _metrics.Scale);
            }
        }

        public void SetSize(SizeF64 size)
        {
            if (!platform.KeepsSizes && !_isPopup && !_request.SizeToContent && (State & (WindowState.Maximized | WindowState.FullScreen)) == 0)
            {
                ChangeMetrics(size, _metrics.Scale);
            }
        }

        public void SetState(WindowState state) => ChangeState(state | (State & (WindowState.Active | WindowState.Covered)));

        public void ChangeState(WindowState state)
        {
            if (((state ^ State) & WindowState.Active) != 0)
            {
                _screenReader?.SetActive((state & WindowState.Active) != 0);
            }

            State = state;
            if ((state & WindowState.Active) != 0)
            {
                // Only one window has the keyboard.
                foreach (var window in platform._windows)
                {
                    if (window != this && (window.State & WindowState.Active) != 0)
                    {
                        window.ChangeState(window.State & ~WindowState.Active);
                    }
                }
            }

            if ((state & WindowState.Hidden) != 0)
            {
                FrameDue = null;
            }

            sink.StateChanged(state);
        }

        /// <summary>Gives the window the keyboard, and takes it from the others.</summary>
        public void Activate() => ChangeState((State | WindowState.Active) & ~(WindowState.Hidden | WindowState.Covered));

        public void RequestFrame()
        {
            // The first refresh of the display after now.
            var number = (Int128)platform.Clock.Now.Ticks * FramesPerSecond / TimeSpan.TicksPerSecond + 1;
            var due = (number * TimeSpan.TicksPerSecond + FramesPerSecond - 1) / FramesPerSecond;
            FrameDue ??= new TimeSpan((long)Int128.Min(due, long.MaxValue));
        }

        public CursorShape Cursor { get; private set; }

        public void SetCursor(CursorShape cursor) => Cursor = cursor;

        /// <summary>Gets where the text goes that the user writes, or <see langword="null"/>.</summary>
        public TextInputRequest? TextInput { get; private set; }

        public void SetTextInput(in TextInputRequest? textRequest) => TextInput = textRequest;

        /// <summary>Gets the menus that the system would show, with <see cref="PlatformFeatures.SystemMenu"/>.</summary>
        public ImmutableArray<SystemMenuItem> Menus { get; private set; } = [];

        public void SetMenu(ImmutableArray<SystemMenuItem> menus) => Menus = menus;

        /// <summary>Gets what the button in the task bar would show.</summary>
        public WindowProgress Progress { get; private set; }

        public void SetProgress(WindowProgress progress) => Progress = progress;

        /// <summary>Tells what became of the last frame, and that it is time for the next one.</summary>
        public void TellFrames()
        {
            var timing = new FrameTiming(platform.Clock.Now, TimeSpan.FromSeconds(1) / FramesPerSecond);
            if (_shownFrame is not 0 and var shown)
            {
                _shownFrame = 0;
                sink.FrameShown(shown, timing);
            }

            if (FrameDue <= platform.Clock.Now)
            {
                FrameDue = null;
                sink.FrameDue(timing);
            }
        }

        public PresentResult Present(in WindowFrame frame)
        {
            _shownFrame = frame.WantsShown && (platform.Features & PlatformFeatures.FrameShown) != 0 ? frame.FrameId : 0;
            platform.Options.Presenting?.Invoke();
            platform.FrameCount++;
            FrameCount++;
            _frame.Clear();
            _frame.Draw(frame.Picture);
            _background = frame.Background;
            HasSecret = (sink as WindowView)?.Scenes.Front.HasSecret == true;
            _frameMetrics = frame.Metrics;
            _meter?.Present(_frame, GetOptions(frame.Metrics), frame.Metrics.Pixels, frame.WantsShown);
            return _presenter?.Present(frame, _metrics) ?? PresentResult.Shown;
        }

        public void Resize(SizeF64 size) => ChangeMetrics(size, _metrics.Scale);

        public void SetScale(double scale)
        {
            ChangeMetrics(_metrics.Size, scale);
            foreach (var popup in platform._popups)
            {
                if (popup.Root == this)
                {
                    popup.Update(popup._request);
                }
            }
        }

        /// <summary>Draws the last frame, which can have another size than the window: a hidden one gets no new frame.</summary>
        public Bitmap Capture()
        {
            var metrics = _frameMetrics ?? throw new InvalidOperationException("There is no picture: the window has shown no frame yet.");
            return _frame.ToBitmap(metrics.Pixels, GetOptions(metrics));
        }

        private RenderOptions GetOptions(in WindowMetrics metrics) => new() { Background = _background, Transform = Matrix3x2F64.CreateScale(metrics.Scale) };

        private PictureRecorder? GetLastFrame(out RenderOptions renderOptions, out Size32 size)
        {
            (renderOptions, size) = _frameMetrics is { } metrics ? (GetOptions(metrics), metrics.Pixels) : default;
            return _frameMetrics is null ? null : _frame;
        }

        public void Dispose()
        {
            _screenReader?.Dispose();
            _presenter?.Dispose();
            lock (platform._lock)
            {
                platform._windows.Remove(this);
                platform._popups.Remove(this);
            }
            if (platform._pointerWindow == this)
            {
                (platform._pointerWindow, platform._isHeld) = (null, false);
            }

            if (!_isPopup)
            {
                platform.OnClosed(this);
            }
        }

        public static WindowMetrics CreateMetrics(SizeF64 size, double scale)
            => new(size, new Size32(Math.Max(1, (int)Math.Round(size.Width * scale)), Math.Max(1, (int)Math.Round(size.Height * scale))), scale);

        private void ChangeMetrics(SizeF64 size, double scale)
        {
            _metrics = CreateMetrics(size, scale);
            sink.Resized(_metrics);
        }
    }

    /// <summary>Finds the size of a window, and the place of a popup.</summary>
    private WindowMetrics CreateMetrics(in WindowRequest request)
    {
        if (request.Kind != WindowKind.Popup || request.Owner is not PlatformWindow owner)
        {
            return PlatformWindow.CreateMetrics(request.Size, options.Scale);
        }

        // The window is somewhere on a display of 1920 by 1080 units, and has 200 of them at its left and above it.
        var place = owner.Place;
        var isTransparent = (options.Features & PlatformFeatures.Transparency) != 0;
        var size = new SizeF64(request.Size.Width - request.Insets.Size.Width, request.Size.Height - request.Insets.Size.Height);
        var found = request.Placement.Find(size, RectF64.FromSize(-200 - place.Left, -200 - place.Top, 1920, 1080)).Inflate(isTransparent ? request.Insets : default);

        // As each system, it knows no part of a pixel. With one too few, a text would wrap.
        var (left, top) = (Math.Round(found.Left * owner.Scale) / owner.Scale, Math.Round(found.Top * owner.Scale) / owner.Scale);
        var pixels = new SizeF64(Math.Ceiling((found.Width * owner.Scale) - .001) / owner.Scale, Math.Ceiling((found.Height * owner.Scale) - .001) / owner.Scale);
        return PlatformWindow.CreateMetrics(pixels, owner.Scale) with { PlaceInOwner = new PointF64(left, top), IsTransparent = isTransparent };
    }

    private PlayedOptions Options => options;

    private PlayedClock Clock => clock;
}
