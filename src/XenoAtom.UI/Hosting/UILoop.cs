// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Reflection.Metadata;
using System.Runtime.ExceptionServices;
using XenoAtom.Collections;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Hosting;

/// <summary>
/// The work of the UI thread: what was posted, events, and then one frame for all changes. It waits until there is one of them.
/// </summary>
internal sealed class UILoop : DispatcherHost, IDisposable
{
    /// <summary>How long a message can wait before the application counts as hanging.</summary>
    internal static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>How soon two updates of live values follow each other without a frame of a window between them.</summary>
    internal static readonly TimeSpan LiveInterval = TimeSpan.FromSeconds(1.0 / 60);

    /// <summary>How long an update of live values waits when no frame comes, because nobody can see a window.</summary>
    internal static readonly TimeSpan LivePatience = TimeSpan.FromMilliseconds(100);

    // How many frames one turn can have.
    public const int MaxRounds = 16;

    private readonly WindowLoop _windows;
    private readonly Func<Window>? _create;
    private readonly AutoResetEvent _signal = new(false);
    private readonly Lock _lock = new();
    private UnsafeList<UIMessage> _messages = new();
    private UnsafeList<UIMessage> _handled = new();
    private int _next;
    private bool _isFrameRequested;
    private bool _isPostponed;
    private bool _hasRun;
    private WakeReasons _messageReasons;
    private bool _isDone;
    private volatile bool _hasPosted;
    private volatile bool _isInTurn;
    private volatile bool _isShutdownRequested;
    private volatile ExceptionDispatchInfo? _failure;
    private UIMessage _syncMessage;
    private bool _syncHandled;

    // The one of the thread before the application began.
    private CultureInfo? _outerCulture;

    // How often the application runs after its end what it has posted meanwhile.
    private const int MaxLastRounds = 16;
    private bool _hasRunLast;

    // Since when the first message waits, whether a timer looks after it, and whether the window thread has said that the application hangs.
    private long _waitingSince;
    private WeakReference<Window>? _firstWindow;

    // The messages that were taken together with the one that runs now.
    private int _remaining;

    // The windows whose input the turn that runs has handled.
    private UnsafeList<WindowView> _answered = new();
    private ITimer? _watch;

    // The updates of live values that wait for the next frame, when the last ones ran, and what wakes the loop when no frame comes.
    private UnsafeList<PostedAction> _live = new();
    private long _liveTime;
    private bool _hasLive;
    private int _otherPosts;
    private bool _hasTicked;
    private bool _isLiveAsked;
    private ITimer? _liveTimer;
    private bool _isWatched;
    private bool _isReportedLate;

    public UILoop(WindowLoop windows, Func<Window>? create)
    {
        _windows = windows;
        _create = create;
        windows.UI = this;
    }

    /// <summary>Gets the application, from its start on.</summary>
    public Application? Application { get; private set; }

    /// <summary>Gets what creates the first window, or <see langword="null"/> when the host opens windows itself.</summary>
    public Func<Window>? Create => _create;

    /// <summary>Gets whether the UI thread is currently executing a turn.</summary>
    public bool IsInTurn => _isInTurn;

    /// <summary>Gets or sets the first window. It can be closed, and then this alone does not keep it in memory.</summary>
    public Window? FirstWindow
    {
        get => _firstWindow?.TryGetTarget(out var window) == true ? window : null;
        set => _firstWindow = value is null ? null : new WeakReference<Window>(value);
    }

    /// <summary>Gets whether there was a first window, also when nothing is left of it.</summary>
    public bool HasFirstWindow => _firstWindow is not null;

    /// <summary>Gets how often another thread has posted something. A test wants to know whether one was in between.</summary>
    public int OtherPosts => Volatile.Read(ref _otherPosts);

    /// <summary>Gets how often live values have changed, which come from other threads too.</summary>
    public int LiveRuns { get; private set; }

    /// <summary>Gets or sets whether live values change without a wait for the next frame. A test waits for other threads while its clock stands still, so no frame would come.</summary>
    public bool TakesLiveAtOnce { get; set; }

    /// <summary>Gets or sets how much work of the library other threads do now for what is shown, such as a sort of very many items. Each comes back to the UI thread, which alone counts.</summary>
    /// <remarks>Random actions wait for it, because they have to go the same way each time.</remarks>
    public int OtherWork { get; set; }

    /// <summary>Gets whether the application has ended.</summary>
    public bool IsDone => _isDone;

    /// <summary>Gives an event to the UI thread.</summary>
    public void Post(in UIMessage message)
    {
        lock (_lock)
        {
            // Of many moves only the last one counts.
            if (!IsWaiting)
            {
                Watch();
            }

            if (_messages.Count > 0)
            {
                ref var last = ref _messages.UnsafeGetRefAt(_messages.Count - 1);
                if (message.Kind == last.Kind && ReferenceEquals(message.View, last.View) && (message.Kind == UIMessageKind.Resized || (message.Kind is UIMessageKind.Input or UIMessageKind.Drag && !message.IsSyncInput && !last.IsSyncInput && message.Input.Replaces(last.Input))))
                {
                    last = message.Kind is UIMessageKind.Input or UIMessageKind.Drag ? message with { Input = message.Input.Replace(last.Input) } : message;
                    return;
                }
            }

            _messages.Add(message);
        }

        WakeLoop();
    }

    /// <summary>Runs something for a tool, unless its window is closed. Any thread can call this. The log does not count it as work of the app.</summary>
    public void PostTool(WindowView view, Action action) => Post(new UIMessage(view, UIMessageKind.Tool) { Action = action });

    /// <summary>Runs something with the application, and nothing after its end. Any thread can call this, also before the start.</summary>
    public void PostWithApplication(Action<Application> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        lock (_lock)
        {
            // After the end there is nothing to wake.
            if (!_isDone)
            {
                Post(() =>
                {
                    if (!_isDone && Application is { } application)
                    {
                        action(application);
                    }
                });
            }
        }
    }

    /// <summary>Makes the turn that runs end with a frame, or the next one.</summary>
    public void RequestFrame()
    {
        _isFrameRequested = true;
        if (!_isInTurn)
        {
            WakeLoop();
        }
    }

    /// <summary>Makes the turn that runs end with <see cref="Application.EndTurn"/>, or the next one, also when nothing else runs in it.</summary>
    public void RequestTurn()
    {
        FinishTurn();
        WakeLoop();
    }

    /// <summary>Does the same without a wake. This is for a change in a turn, or in a test between two turns.</summary>
    public void FinishTurn() => _hasRun = true;

    /// <summary>Ends the application after this turn.</summary>
    public void End()
    {
        _isDone = true;
        if (!_isInTurn)
        {
            WakeLoop();
        }
    }

    /// <summary>Ends the application. Any thread can call it.</summary>
    public void RequestShutdown()
    {
        _isShutdownRequested = true;
        WakeLoop();
    }

    /// <summary>The whole life of the UI thread.</summary>
    public void RunThread()
    {
        try
        {
            Open();
            while (!_isDone)
            {
                Turn();
                if (!_isDone && !HasWork())
                {
                    _signal.WaitOne();
                }
            }

            RunLast();
        }
        catch (Exception exception)
        {
            _failure = ExceptionDispatchInfo.Capture(exception);
        }
        finally
        {
            Close();
            _windows.End();
        }
    }

    /// <summary>Starts the application on the calling thread, and shows its first window when one was given.</summary>
    public void Open()
    {
        Start();

        // An await goes on with it too: it belongs to what flows from the one method to the next.
        _outerCulture = CultureInfo.CurrentCulture;
        var culture = _windows.Application.Culture;
        if (!ReferenceEquals(_outerCulture, culture))
        {
            CultureInfo.CurrentCulture = culture;
        }

        Application = new Application(this, _windows);
        if (_create is not null)
        {
            var window = _create() ?? throw new InvalidOperationException("The application has created no window.");
            FirstWindow = window;
            Application.OpenFirst(window);
        }

        if (MetadataUpdater.IsSupported)
        {
            // Only during development. Otherwise the compiler leaves it out.
            HotReload.Watch(Application);
        }
    }

    /// <summary>Gets whether the application has not answered yet all that was posted before this call.</summary>
    public bool IsBusy => HasMessages || _isInTurn;

    /// <summary>Does what is there to do, without waiting.</summary>
    public void Turn()
    {
        if (_isInTurn)
        {
            return;
        }

        // Before the messages are taken, so that one of the two always tells of them.
        _isInTurn = true;
        try
        {
            RunTurn();
        }
        finally
        {
            _isInTurn = false;

            // A window can wait for the answer, and not each input makes a scene.
            for (var i = 0; i < _answered.Count; i++)
            {
                _answered[i].OnAnswered();
            }

            _answered.Clear();
        }
    }

    /// <summary>Handles an input event synchronously on the calling thread in single-thread mode and returns whether the window used it.</summary>
    public bool HandleInputNow(in UIMessage message)
    {
        if (_isDone)
        {
            return false;
        }

        if (_isInTurn || _windows.IsInSingleThreadTurn)
        {
            // Conservatively claim the event while queuing it, so the host never double-handles an event that will still run here.
            Post(message);
            return true;
        }

        _isInTurn = true;
        var isHandled = false;
        try
        {
            if (_isShutdownRequested)
            {
                _isShutdownRequested = false;
                Application!.Shutdown();
            }

            _hasPosted = false;
            Try(static loop => loop.RunPosted());
            RunMessages();
            if (!_isDone)
            {
                _syncMessage = message;
                // Conservatively assume handled if a handler throws and Application.Failed swallows it, so the host does not double-handle it.
                _syncHandled = true;
                try
                {
                    Try(static loop => loop._syncHandled = loop.Handle(in loop._syncMessage));
                    isHandled = _syncHandled;
                }
                finally
                {
                    _syncMessage = default;
                }

                if (message.InputNumber > 0)
                {
                    message.View.OnHandled(message.InputNumber);
                    if (_answered.Count == 0 || !ReferenceEquals(_answered[_answered.Count - 1], message.View))
                    {
                        _answered.Add(message.View);
                    }
                }

                _hasRun = true;
            }

            RunLast();
        }
        finally
        {
            _isInTurn = false;
            for (var i = 0; i < _answered.Count; i++)
            {
                _answered[i].OnAnswered();
            }

            _answered.Clear();
        }

        if (!_isDone && HasWork())
        {
            WakeLoop();
        }

        return isHandled;
    }

    private void RunTurn()
    {
        if (_isDone)
        {
            RunLast();
            return;
        }

        if (_isShutdownRequested)
        {
            _isShutdownRequested = false;
            Application!.Shutdown();
        }

        _hasPosted = false;
        Try(static loop => loop.RunPosted());
        var reasons = _hasRun ? WakeReasons.Code : WakeReasons.None;
        RunMessages();
        if (_live.Count > 0 && IsTimeForLive())
        {
            reasons |= WakeReasons.Code;
            Try(static loop => loop.RunLive());
        }

        _hasTicked = false;
        reasons |= _messageReasons;
        _messageReasons = WakeReasons.None;
        _isFrameRequested |= _isPostponed;
        _isPostponed = false;
        RunFrames();
        if (_hasRun && !_isDone)
        {
            _hasRun = false;
            Application!.Frames?.EndTurn(reasons);
            Try(static loop => loop.Application!.EndTurn());
        }

        RunLast();
    }

    /// <summary>
    /// Runs what the end of the application has posted, once: a dialog that closes with the last window gives its answer, and who waits for it goes on on this thread
    /// and can use its controls. It has an end in each case: it waits for nothing, and what posts itself again and again does not keep the application.
    /// </summary>
    public void RunLast()
    {
        if (!_isDone || _hasRunLast)
        {
            return;
        }

        _hasRunLast = true;
        _hasRun = true;
        for (var round = 0; _hasRun && round < MaxLastRounds; round++)
        {
            Try(static loop =>
            {
                loop.RunLive();
                loop._hasRun = loop.RunPosted();
                if (loop.Application is { Windows.Count: > 0 } application)
                {
                    // Nobody sees a window that opens now. When it is a dialog, who asks gets its safe answer.
                    loop._hasRun = true;
                    application.Shutdown();
                }
            });
        }
    }

    /// <summary>Closes all windows that are open, and does what this has posted. Who waits for the answer of a dialog goes on.</summary>
    public void Leave()
    {
        if (!_isDone && Application is { } application)
        {
            try
            {
                application.Shutdown();
            }
            catch (Exception exception)
            {
                // Who disposes an application can do so because of another error, which this one must not hide.
                if (!application.Report(exception))
                {
                    DebugOutput.WriteError($"a window has failed while it was closed. {exception}");
                }
            }
        }

        var failure = _failure;
        RunLast();
        if (!ReferenceEquals(failure, _failure))
        {
            // There is no other turn that could tell it.
            ThrowIfFailed();
        }
    }

    /// <summary>
    /// Runs frames until nothing is new. An error of the application is told to it, and the caller goes on. When the windows change each other without an end,
    /// <see cref="IsFrameRequested"/> stays.
    /// </summary>
    public void RunFrames()
    {
        for (var round = 0; _isFrameRequested && !_isDone; round++)
        {
            _isFrameRequested = false;
            if (round == MaxRounds)
            {
                // Windows that keep changing each other show their last layout until something else happens. Otherwise no event and no end would come through.
                _isPostponed = true;
                Application!.Warn("the windows change each other without an end.");
                break;
            }

            _hasRun = true;
            Try(static loop => loop.Application!.Frame());
        }
    }

    /// <summary>Ends the application on its thread. What was posted later does not run.</summary>
    public void Close()
    {
        _isDone = true;
        try
        {
            Application?.Release();
        }
        finally
        {
            if (_outerCulture is not null && !ReferenceEquals(CultureInfo.CurrentCulture, _outerCulture))
            {
                CultureInfo.CurrentCulture = _outerCulture;
            }

            Stop();
        }
    }

    /// <summary>Handles an error of the application that comes after an <c>await</c>, on the UI thread.</summary>
    public void Fail(ExceptionDispatchInfo error)
    {
        if (Dispatcher is null)
        {
            // The application has ended, and nobody is left to hear of it.
            return;
        }

        if (!_isDone)
        {
            Post(error.Throw);
        }
        else if (!Application!.Report(error.SourceException))
        {
            // It was the last window that has failed to close.
            _failure ??= error;
        }
    }

    public void ThrowIfFailed() => _failure?.Throw();

    /// <summary>Gets whether a message has waited too long. The window thread asks, and is woken when the answer changes.</summary>
    public bool CheckIsLate()
    {
        lock (_lock)
        {
            return _isReportedLate = IsWaiting && _windows.TimeProvider.GetElapsedTime(_waitingSince) >= Patience;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            // From here on the timer does not wake a platform that is gone.
            _isDone = true;
            _watch?.Dispose();
            _liveTimer?.Dispose();
        }

        _signal.Dispose();
    }

    /// <summary>Makes <see cref="WaitForSignal"/> return, the next one when none runs. Any thread can call it.</summary>
    public void SignalWork() => _signal.Set();

    /// <summary>Sleeps until something is posted, for a loop that is not <see cref="RunThread"/>.</summary>
    /// <returns>Whether something was, also when that was before this call.</returns>
    public bool WaitForSignal(TimeSpan timeout)
    {
        // The wait counts whole milliseconds and leaves out the rest. A loop that waits for its last part would run without any sleep until then.
        return _signal.WaitOne((int)Math.Min(Math.Ceiling(timeout.TotalMilliseconds), int.MaxValue));
    }

    /// <summary>Something was posted to the dispatcher.</summary>
    protected override void Wake()
    {
        _hasPosted = true;
        if (Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            Interlocked.Increment(ref _otherPosts);
        }

        WakeLoop();
    }

    private void WakeLoop()
    {
        if (_windows.SingleThreadLoop is null)
        {
            _signal.Set();
        }
        else
        {
            _windows.WakePlatform();
        }
    }

    /// <summary>Gets whether something has changed since the last frame.</summary>
    public bool IsFrameRequested => _isFrameRequested || _isPostponed;

    /// <summary>Gets whether the next turn has something to do without any event.</summary>
    public bool HasWork()
    {
        if (_isDone)
        {
            return false;
        }

        if (_hasPosted || _isShutdownRequested || _hasRun || (_live.Count > 0 && IsLiveReady()))
        {
            return true;
        }

        lock (_lock)
        {
            return _messages.Count > 0 || _isFrameRequested;
        }
    }

    /// <summary>Gets whether the window system has told something that the application has not handled yet.</summary>
    public bool HasMessages
    {
        get
        {
            lock (_lock)
            {
                return IsWaiting;
            }
        }
    }

    /// <summary>Gets whether a message waits. The one that runs does not.</summary>
    private bool IsWaiting => _messages.Count > 0 || _remaining > 0;

    /// <summary>
    /// Looks after the first message that waits. A timer that is set does not move for each message, so it runs at most once in this time while the
    /// user does something, and not at all after it.
    /// </summary>
    private void Watch()
    {
        _waitingSince = _windows.TimeProvider.GetTimestamp();
        if (_isWatched || _windows.SingleThreadLoop is not null)
        {
            return;
        }

        _isWatched = true;
        if (_watch is null)
        {
            _watch = _windows.TimeProvider.CreateTimer(static loop => ((UILoop)loop!).OnWatch(), this, Patience, Timeout.InfiniteTimeSpan);
        }
        else
        {
            _watch.Change(Patience, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnWatch()
    {
        lock (_lock)
        {
            if (!IsWaiting || _isDone)
            {
                _isWatched = false;
                return;
            }

            var rest = Patience - _windows.TimeProvider.GetElapsedTime(_waitingSince);
            if (rest > TimeSpan.Zero)
            {
                _watch!.Change(rest, Timeout.InfiniteTimeSpan);
                return;
            }

            _isWatched = false;
            _windows.Platform.Wake();
        }
    }

    /// <summary>The application goes on, so from here on the time counts for the next message.</summary>
    private void TakeMessage()
    {
        lock (_lock)
        {
            _remaining--;
            if (IsWaiting)
            {
                Watch();
            }

            if (_isReportedLate)
            {
                _isReportedLate = false;
                _windows.Platform.Wake();
            }
        }
    }

    /// <inheritdoc/>
    protected override void Run(PostedAction action)
    {
        if (action.IsLiveUpdate && !_isDone)
        {
            // Another thread can write a value much more often than the display shows a frame.
            _live.Add(action);
            return;
        }

        // Who posts something after a value expects to read it.
        RunLive();
        _hasRun = true;
        action.Invoke();
    }

    private void RunLive()
    {
        if (_live.Count == 0)
        {
            return;
        }

        (_hasRun, _hasLive, _isLiveAsked) = (true, true, false);
        LiveRuns++;
        _liveTime = _windows.TimeProvider.GetTimestamp();
        while (_live.Count > 0)
        {
            _live.Pop().Invoke();
        }
    }

    /// <summary>Gets whether the live values are ready to run now, without arming a timer.</summary>
    private bool IsLiveReady()
        => _hasTicked || !_hasLive || TakesLiveAtOnce || _windows.TimeProvider.GetElapsedTime(_liveTime) >= (_isLiveAsked ? LivePatience : LiveInterval);

    /// <summary>Gets whether the live values can change now. Otherwise it makes the loop turn again with the next frame.</summary>
    private bool IsTimeForLive()
    {
        // While the loop waits for a frame, the display gives the pace, also a slow one.
        if (IsLiveReady())
        {
            return true;
        }

        if (!_isLiveAsked)
        {
            _isLiveAsked = true;
            Application!.FrameClock.AskForTick();
            if (_liveTimer is null)
            {
                _liveTimer = _windows.TimeProvider.CreateTimer(static loop => ((UILoop)loop!).WakeForLive(), this, LivePatience, Timeout.InfiniteTimeSpan);
            }
            else
            {
                _liveTimer.Change(LivePatience, Timeout.InfiniteTimeSpan);
            }
        }

        return false;
    }

    private void WakeForLive()
    {
        lock (_lock)
        {
            if (!_isDone)
            {
                Wake();
            }
        }
    }

    private void RunMessages()
    {
        lock (_lock)
        {
            (_handled, _messages) = (_messages, _handled);
            _remaining = _handled.Count;
        }

        _hasRun |= _handled.Count > 0;
        for (_next = 0; _next < _handled.Count && !_isDone; _next++)
        {
            TakeMessage();
            var current = _handled[_next];
            var syncNumber = current.InputNumber;
            var isSync = current.IsSyncInput && syncNumber > 0;
            if (isSync && !current.View.TryBeginSyncInput(syncNumber))
            {
                // The synchronous caller already timed out and gave the event back to the host; skip dispatch to prevent double-handling.
                current.View.OnHandled(syncNumber);
                if (_answered.Count == 0 || !ReferenceEquals(_answered[_answered.Count - 1], current.View))
                {
                    _answered.Add(current.View);
                }

                continue;
            }

            // Conservatively report handled if a handler throws and Application.Failed swallows it.
            _syncHandled = true;
            try
            {
                Try(static loop => loop._syncHandled = loop.Handle(loop._handled[loop._next]));
            }
            finally
            {
                if (isSync)
                {
                    current.View.CompleteSyncInput(syncNumber, _syncHandled);
                }
            }

            if (syncNumber > 0)
            {
                current.View.OnHandled(syncNumber);
                if (_answered.Count == 0 || !ReferenceEquals(_answered[_answered.Count - 1], current.View))
                {
                    _answered.Add(current.View);
                }
            }
        }

        lock (_lock)
        {
            _remaining = 0;
        }

        _handled.Clear();
    }

    private bool Handle(in UIMessage message)
    {
        var window = message.View.Window;
        if (message is { Kind: UIMessageKind.Input, Input.Kind: not InputEventKind.PointerMoved } or { Kind: UIMessageKind.TextInput })
        {
            window.UpdateWatches();
        }

        var reason = message.Kind switch
        {
            UIMessageKind.Input or UIMessageKind.TextInput or UIMessageKind.Scrolled => WakeReasons.Input,
            UIMessageKind.Tool => WakeReasons.None,
            _ => WakeReasons.Window,
        };
        if (message.View.Popup is { } popup)
        {
            if (ReferenceEquals(popup.View, message.View))
            {
                _messageReasons |= reason;
                return window.HandlePopup(popup, message);
            }

            return false;
        }

        if (!ReferenceEquals(window.View, message.View))
        {
            // The window was closed meanwhile.
            return false;
        }

        _messageReasons |= reason;
        switch (message.Kind)
        {
            case UIMessageKind.Input:
                return window.HandleInput(message.View, message.Input);
            case UIMessageKind.Drag:
                window.HandleDrag(message.Input, message.Dropped);
                break;
            case UIMessageKind.DraggedOut or UIMessageKind.DragOutEnded:
                window.HandleDragOut(message);
                break;
            case UIMessageKind.TextInput:
                window.HandleText(message.Text, message.TextSession);
                break;
            case UIMessageKind.Resized:
                message.View.MetricsVersion = message.MetricsVersion;
                message.View.Metrics = message.Metrics;
                window.Resize(message.Metrics);
                break;
            case UIMessageKind.Answered or UIMessageKind.Tool:
                message.Action!();
                break;
            case UIMessageKind.StateChanged:
                window.ChangeState(message.State);
                break;
            case UIMessageKind.Tick:
                _hasTicked = true;
                Application!.FrameClock.Tick(message.Time);
                break;
            case UIMessageKind.Scrolled:
                message.View.Motions.Hear(window);
                break;
            case UIMessageKind.SceneSeen:
                window.OnSceneSeen(message.View, message.SceneNumber, message.Time);
                break;
            case UIMessageKind.CloseRequested:
                window.RequestCloseBySystem(message.CloseReason);
                break;
        }

        return false;
    }

    /// <summary>Runs code of the application. When it fails, the application decides whether it goes on.</summary>
    private void Try(Action<UILoop> action)
    {
        try
        {
            action(this);
        }
        catch (Exception exception) when (Application!.Report(exception))
        {
            // What has not run yet comes in the next turn.
            _hasRun = true;
        }
    }
}
