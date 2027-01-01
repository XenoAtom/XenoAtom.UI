// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using XenoAtom.Collections;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Hosting;

/// <summary>
/// The side of a window that lives on the window thread. It draws the newest scene, and says what is under the pointer in the scene that the user sees.
/// </summary>
internal sealed class WindowView(Window window, UILoop ui, WindowLoop windows, WindowRequest request, WindowView? owner, Layer? popup = null) : IWindowSink, IWindowSemantics
{
    // While nobody has told how often the display shows a frame.
    private static readonly TimeSpan s_usualInterval = TimeSpan.FromSeconds(1) / 60;

    // How long a window that is resized waits for its content. This is the time of a frame at 60 Hz.
    private static readonly TimeSpan s_resizePatience = TimeSpan.FromMilliseconds(16);

    // How long a synchronous input query waits for the UI thread in two-thread mode.
    private static readonly TimeSpan s_syncInputPatience = TimeSpan.FromMilliseconds(200);

    // For how many frames nobody waits for an application that was too slow for the last one.
    private const int FramesWithoutWait = 15;

    private readonly LookChange _look = new();
    private readonly AutoResetEvent _published = new(false);
    private readonly MotionClock _clock = new();
    private PictureRecorder _frame = new();
    private Color _frameBackground;
    private PointerFilter? _scrollInput;
    private IPlatformWindow? _platformWindow;
    private long _sentMetrics;

    // The size for which the application had no scene in time.
    private long _missedMetrics;
    private long _frameId;
    private UnsafeList<WindowPartArea> _parts = new();

    // The scene that the window shows, and whether the next frame is one of the app. It is not when only the overlay of a tool has another picture.
    private long _shownScene;
    private bool _isFrameOfApp = true;
    private long _shownOverlay;

    // What writes the frames of this window into the log, while there is one.
    private volatile ViewFrameRecorder? _recorder;

    // Whether somebody who listens has asked how often the display shows a frame. Another size can come with another display.
    private bool _hasAskedInterval;

    private bool _hasScene;
    private bool _isDrawing;

    // What the UI thread has told last.
    private WindowProgress _progress;

    // Whether everything that has a target was there in the last frame. What repeats has none.
    private bool _isLastWayDone;

    // What the window shows is old.
    private bool _isStale;

    // The window has the keyboard.
    private bool _isActive;

    // Nobody can see the window.
    private bool _isHidden;

    // The platform has said that a frame has no use now, and will tell when it has.
    private bool _isRefused;

    // The system has no window for it.
    private bool _hasFailed;

    // The platform has told something new about the window. It can do so while it shows a frame, and then its answer is older than this.
    private bool _hasNews;

    // There is no image for a frame until the next FrameDue.
    private bool _waitsForFrame;
    private bool _isFrameRequested;
    private bool _isSecondTry;

    // Whether the UI thread wants to know when it is time for the next frame.
    private bool _isTickWanted;
    private Action? _wantTick;

    private volatile Window _window = window;

    // Wakes this thread for something that changes at a known time, such as a caret that blinks. Between this it sleeps.
    private readonly Lock _pulseLock = new();
    private ITimer? _pulseTimer;
    private bool _isDestroyed;
    private Action? _changePulse;

    // Until when the next frame has to be there while something moves. The refreshes of the display before it need none.
    private TimeSpan _nextStep;

    // When the next frame is needed at the latest, also for a pulse, and how many refreshes since the last one needed none. The first try for a frame says it, because from then on
    // somebody wants one.
    private TimeSpan _nextNeed = TimeSpan.MaxValue;
    private int? _leftOut;

    // What the user has done while a frame was shown. It comes after it.
    private UnsafeList<UIMessage> _waiting = new();

    // The user has scrolled since the last frame.
    private bool _isScrolled;

    // What has scrolled it, for the log. The application does not get these inputs.
    private FrameInput? _scrollCause;

    // The last move of the pointer, while a frame waits for the display. The next frame has the newest one, and none of those before it is seen.
    private InputEvent _heldMove;

    // A tool moves something above the window, and the next refresh needs a frame because of it.
    private bool _isToolMoving;

    // The application has got an input since the last frame, and has perhaps not answered yet.
    private bool _awaitsAnswer;

    // The numbers of the newest input that it has got, that it has handled, and whose scene is there. The UI thread writes the last two.
    private long _sentInput;
    private long _handledInput;
    private long _answeredInput;

    // Two-thread synchronous input query state: 0 = None, 1 = Pending, 2 = Running, 3 = DoneFalse, 4 = DoneTrue, 5 = TimedOut.
    private const int SyncNone = 0;
    private const int SyncPending = 1;
    private const int SyncRunning = 2;
    private const int SyncDoneFalse = 3;
    private const int SyncDoneTrue = 4;
    private const int SyncTimedOut = 5;
    private readonly Lock _syncInputLock = new();
    private long _syncInputNumber;
    private long _canceledSyncInput;
    private int _syncInputState;
    private Func<bool>? _isAnswered;
    private Func<bool>? _isSyncInputDone;
    private Func<bool>? _hasNewestSize;
    private int _framesWithoutWait;

    // The scene from which on the UI thread wants to know that one was seen, or 0. The UI thread writes it.
    private long _watchedScene;

    // The same number after the UI thread was told, while the window still shows it.
    private long _toldScene;

    // The first frame that shows it, and the number of the scene in it.
    private (long Watched, long FrameId, long Scene) _watchedFrame;

    // When the frame that is due will be seen.
    private TimeSpan? _due;

    // The last event of the pointer. While the pointer rests, another visual can come under it.
    private InputEvent _pointer;
    private bool _hasPointer;

    /// <summary>Gets whether a button is down since a press in this window, on the window thread.</summary>
    internal bool HasButtonDown => _pointer.HeldButtons != 0 && _hasPointer;

    // When a button of the mouse went down or up last, in this window or a popup of it.
    private TimeSpan _buttonTime;

    // The last event of something from another application that is over the window, for the same reason.
    private InputEvent _outsideDrag;

    // The hint with a window of its own over which the pointer is.
    private WindowView? _pointerHint;

    // The UI thread writes it.
    private volatile CursorShape _cursor;
    private Action? _applyCursor;

    // Where the text goes. The UI thread writes it. A structure of this size needs a lock.
    private readonly Lock _textLock = new();
    private (TextInputRequest? Request, int Session) _text;
    private Action? _applyText;

    // The session of the platform. Only the window thread uses it.
    private int _shownTextSession;

    /// <summary>Gets or sets the window of the app. Hot reload puts another one into its place, on the UI thread.</summary>
    public Window Window
    {
        get => _window;
        set => _window = value;
    }

    /// <summary>Gets the window to which this one belongs, or <see langword="null"/>.</summary>
    public WindowView? Owner => owner;

    /// <summary>Gets or sets the window in which this one was seen before, until it is created.</summary>
    public WindowView? PlacedIn { get; set; }

    /// <summary>Gets the layer whose content is in this window, or <see langword="null"/> for all that <see cref="Window"/> has.</summary>
    public Layer? Popup => popup;

    public SceneBuffers Scenes { get; } = new();

    public IWindowSemantics Semantics => this;

    /// <summary>
    /// Gets what the two threads tell each other about what moves in this window. It belongs to the window of the system: hot reload keeps it, and an event
    /// that comes late, after the window was closed and opened again, does not reach the new one.
    /// </summary>
    public ViewMotions Motions { get; } = new();

    /// <summary>Gets or sets the number of the metrics that the UI thread knows. Only the UI thread uses it.</summary>
    public long MetricsVersion { get; set; }

    /// <summary>Gets or sets the metrics that the UI thread knows. Only the UI thread uses it.</summary>
    public WindowMetrics Metrics { get; set; }

    /// <summary>Gets whether the window can show a newer frame now.</summary>
    public bool NeedsFrame => _isStale && CanShowFrames && !_waitsForFrame;

    /// <summary>Gets whether it has something to show and somebody can see it.</summary>
    public bool CanShowFrames => _hasScene && !_isHidden && !_isRefused && !_hasFailed;

    /// <summary>Gets whether there is a scene that the user will see, but does not see yet. Only the window thread uses it, after <see cref="Draw"/>.</summary>
    public bool HasUnseen => _platformWindow is not null && CanShowFrames && !ReferenceEquals(Scenes.Front, Scenes.Shown);

    /// <summary>
    /// Gets whether something moves without the UI thread. Then the window asks for one frame after the other. Only the window thread uses it.
    /// </summary>
    public bool IsMoving
    {
        get;
        private set
        {
            field = value;
            AskForMotion();
        }
    }

    /// <summary>
    /// Gets whether it asks for frames only for what repeats and never ends. Who waits until nothing moves does not wait for this. Only the window thread uses it.
    /// </summary>
    public bool OnlyRepeats => _isLastWayDone && IsMoving && !_isTickWanted && !_isStale;

    public TimeProvider TimeProvider => windows.TimeProvider;

    /// <summary>Gets the time between two frames.</summary>
    public TimeSpan FrameInterval => Timing.Interval > TimeSpan.Zero ? Timing.Interval : s_usualInterval;

    /// <summary>Gets when the frame that is drawn now will be seen.</summary>
    public FrameTiming Timing { get; private set; }

    /// <summary>Creates the window. Its first scene makes it visible.</summary>
    public void Create()
    {
        if (owner is { _platformWindow: null } && popup is null)
        {
            // The system could not create the owner. The UI thread hears of it, and closes this window too.
            return;
        }

        try
        {
            if (owner is { _platformWindow: null })
            {
                throw new InvalidOperationException("The popup in which it is has no window either.");
            }

            // Without the other window its coordinates mean nothing.
            var first = GetRequest();
            _platformWindow = windows.Platform.Create(PlacedIn is not { } seen ? first : seen._platformWindow is { } place ? first with { PlacedIn = place } : first with { Placement = default }, this);
            PlacedIn = null;
        }
        catch (Exception exception)
        {
            TellFailed(exception);
            return;
        }

        windows.Add(this);
        if (_platformWindow.Metrics is { } metrics)
        {
            Resized(metrics);
        }
    }

    /// <inheritdoc/>
    public void Failed(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (_platformWindow is not null && !_hasFailed)
        {
            // The UI thread can give it a scene until it hears of it, so it closes the window as each other one.
            _hasFailed = true;
            TellFailed(exception);
        }
    }

    private void TellFailed(Exception exception) => ui.Post(() =>
    {
        if (popup is not null)
        {
            popup.OnWindowFailed(this, exception);
        }
        else
        {
            _window.FailToOpen(this, exception);
        }
    });

    /// <summary>Called on the UI thread, which closes the window.</summary>
    public void Close() => windows.Post(Destroy);

    public void Destroy()
    {
        if (_platformWindow is { } platformWindow)
        {
            _recorder?.End();
            (_platformWindow, _recorder) = (null, null);
            windows.Holder = ReferenceEquals(windows.Holder, this) ? null : windows.Holder;
            windows.Remove(this);
            windows.Scenes?.OnClosed(this);
            platformWindow.Dispose();
        }

        if (owner is not null && ReferenceEquals(owner._pointerHint, this))
        {
            owner._pointerHint = null;
        }

        lock (_pulseLock)
        {
            // From here on the timer does not wake a platform that is gone.
            _isDestroyed = true;
            _pulseTimer?.Dispose();
        }

        _published.Dispose();
    }

    /// <summary>Called on the UI thread, which wants a message when it is time for the next frame.</summary>
    public void RequestTick() => windows.Post(_wantTick ??= () =>
    {
        _isTickWanted = true;
        AskForMotion();
    });

    /// <summary>
    /// Called on the UI thread, which wants to know when somebody has seen a scene with this number or a later one and nothing in it moves, and when the
    /// window cannot show it any more. Call it before <see cref="Publish"/>.
    /// </summary>
    /// <param name="number">The number, or 0 when it does not want to know it any more.</param>
    public void WatchScene(long number) => Volatile.Write(ref _watchedScene, number);

    /// <summary>Called on the UI thread, with a scene in the buffers.</summary>
    public void Publish()
    {
        Scenes.Publish();
        OnAnswered();
        windows.WakePlatform();
    }

    /// <summary>Called on the UI thread, when the application wants another title, icon or limit of the size.</summary>
    /// <param name="newRequest">All that it wants now.</param>
    /// <param name="answered">Runs on the UI thread after what the platform has told because of this, or <see langword="null"/>.</param>
    public void Update(WindowRequest newRequest, Action? answered = null) => windows.Post(() =>
    {
        request = newRequest;
        _platformWindow?.Update(GetRequest());
        if (answered is not null)
        {
            ui.Post(new UIMessage(this, UIMessageKind.Answered) { Action = answered });
        }
    });

    /// <summary>Called on the UI thread.</summary>
    public void SetState(WindowState state) => windows.Post(() => _platformWindow?.SetState(state));

    /// <summary>Asks for another size.</summary>
    public void SetSize(SizeF64 size) => windows.Post(() => _platformWindow?.SetSize(size));

    /// <summary>Called on the UI thread, for the picture of the pointer over this window.</summary>
    public void SetCursor(CursorShape cursor)
    {
        if (_cursor != cursor)
        {
            _cursor = cursor;
            windows.Post(_applyCursor ??= () => _platformWindow?.SetCursor(_cursor));
        }
    }

    /// <summary>
    /// Gets or sets a number that changes when the input method has to begin again, such as for another field. Only the UI thread uses it. A text says in which
    /// session it was written.
    /// </summary>
    public int TextSession { get; set; }

    /// <summary>Gets whether the platform was told where a text goes. Only the UI thread uses it.</summary>
    public bool TakesText => _text.Request is not null;

    /// <summary>Called on the UI thread, for the place of the text that the user writes, in the session of now.</summary>
    public void SetTextInput(in TextInputRequest? textRequest)
    {
        lock (_textLock)
        {
            if (_text == (textRequest, TextSession))
            {
                return;
            }

            _text = (textRequest, TextSession);
        }

        windows.Post(_applyText ??= ApplyTextInput);
    }

    /// <summary>Called on the UI thread, for the menus that the system shows.</summary>
    public void SetMenu(ImmutableArray<SystemMenuItem> menus) => windows.Post(() => _platformWindow?.SetMenu(menus));

    /// <summary>Called on the UI thread, for the button of the window in the task bar.</summary>
    public void SetProgress(WindowProgress progress)
    {
        if (progress != _progress)
        {
            _progress = progress;
            windows.Post(() => _platformWindow?.SetProgress(progress));
        }
    }

    public void MenuChosen(SystemMenuItem item)
    {
        if (item.Chosen is { } chosen)
        {
            ui.Post(new UIMessage(this, UIMessageKind.Answered) { Action = chosen });
        }
    }

    /// <summary>Called on the UI thread, for a dialog of the system.</summary>
    /// <returns>The files. The platform can answer on any thread, and what waits runs there at once.</returns>
    public Task<FileList> ShowAsync(IPlatformDialogs dialogs, FileDialogRequest dialog, CancellationToken cancellationToken)
    {
        var answer = new TaskCompletionSource<FileList>();
        windows.Post(() => _ = ShowAsync(dialogs, dialog, answer, cancellationToken));
        return answer.Task;
    }

    private async Task ShowAsync(IPlatformDialogs dialogs, FileDialogRequest dialog, TaskCompletionSource<FileList> answer, CancellationToken cancellationToken)
    {
        try
        {
            var files = _platformWindow is { } owner && !cancellationToken.IsCancellationRequested
                ? await dialogs.ShowAsync(dialog with { Owner = owner }, cancellationToken).ConfigureAwait(false) : FileList.Empty;
            answer.TrySetResult(files);
        }
        catch (OperationCanceledException)
        {
            answer.TrySetCanceled(cancellationToken);
        }
        catch (Exception exception)
        {
            answer.TrySetException(exception);
        }
    }

    /// <summary>Called on the UI thread.</summary>
    public void Activate() => windows.Post(() => _platformWindow?.Activate());

    /// <summary>Activates the window if the other one is still active then. Called on the UI thread, which can be late.</summary>
    public void ActivateInsteadOf(WindowView other) => windows.Post(() =>
    {
        if (other._isActive)
        {
            _platformWindow?.Activate();
        }
    });

    public void SetResponding(bool isResponding) => _platformWindow?.SetResponding(isResponding);

    public void Resized(in WindowMetrics metrics)
    {
        ui.Post(new UIMessage(this, UIMessageKind.Resized) { Metrics = metrics, MetricsVersion = ++_sentMetrics });
        (_isStale, _isRefused, _hasNews) = (true, false, true);
        (_isFrameOfApp, _hasAskedInterval) = (true, false);
    }

    public void StateChanged(WindowState state)
    {
        windows.Holder?.ReleaseMove();
        ui.Post(new UIMessage(this, UIMessageKind.StateChanged) { State = state });
        _isActive = (state & WindowState.Active) != 0;
        var isHidden = (state & WindowState.Hidden) != 0;
        if (isHidden || _isHidden)
        {
            // A request ends when the window is hidden.
            (_isFrameRequested, _waitsForFrame, _isSecondTry) = (false, false, false);
            _scrollInput?.Cancel();
            FieldHelper.Clear(ref _scrollCause);
        }

        // What blinks has rested while nobody could see it.
        _isStale |= _isHidden && !isHidden && Scenes.Front is var scene && (scene.NextPulse < TimeSpan.MaxValue || scene.NextStep < TimeSpan.MaxValue);
        (_isHidden, _isRefused, _hasNews) = (isHidden, false, true);
        if (isHidden)
        {
            WaitForPulse(TimeSpan.MaxValue);
            _look.Forget();
            GetFrames()?.Pause();
        }

        AskForMotion();
    }

    public void FrameDue(in FrameTiming timing)
    {
        if (!_isFrameRequested)
        {
            return;
        }

        (_isFrameRequested, _waitsForFrame, _isSecondTry) = (false, false, false);
        Timing = timing;
        _due = timing.Time;

        // What a move changes comes with the next frame, so one that has waited for this refresh gets it.
        var isLeftOut = IsMoving && !_isStale && !_awaitsAnswer && !ReferenceEquals(windows.Holder, this) && CanLeaveOut(timing);
        _isStale |= _isToolMoving || (IsMoving && !isLeftOut);
        _isFrameOfApp |= IsMoving && !isLeftOut;
        ReleaseMove();
        if (_recorder?.FrameDue() == true || isLeftOut)
        {
            RequestFrame();
        }

        if (_isTickWanted)
        {
            _isTickWanted = false;
            var now = ApplicationInfo.GetTime(windows.TimeProvider);

            // When the frame waits for the answer to a move, what the move has changed can come with the tick.
            var number = _awaitsAnswer ? ++_sentInput : 0;
            ui.Post(new UIMessage(this, UIMessageKind.Tick) { Time = timing.Time > now ? timing.Time : now, InputNumber = number });
        }
    }

    /// <summary>
    /// Gets whether what moves can wait for the next refresh of the display. A timer would drift against the display, so the window asks for each refresh, and draws nothing in this one.
    /// </summary>
    private bool CanLeaveOut(in FrameTiming timing)
        => timing.Interval > TimeSpan.Zero && Scenes.Front.NextPulse > timing.Time && timing.Time + timing.Interval <= _nextStep;

    /// <summary>Gets how many refreshes needed no frame between the last one and a time at which somebody wants the next one.</summary>
    private int CountLeftOut(TimeSpan time)
    {
        var (interval, last) = (Timing.Interval, _clock.Time);
        return interval > TimeSpan.Zero && _nextNeed < TimeSpan.MaxValue
            ? Math.Max(0, (int)Math.Min(Math.Round((time - last) / interval), Math.Floor((_nextNeed - last) / interval)) - 1)
            : 0;
    }

    public void FrameShown(long frameId, in FrameTiming timing)
    {
        if (_watchedFrame is { Watched: not 0 } watched && frameId >= watched.FrameId)
        {
            TellSeen(watched.Watched, watched.Scene, timing.Time);
        }

        GetFrames()?.Shown(frameId, timing.Time);
    }

    /// <summary>A tool shows something else above the window. The frame of it is not one of the application.</summary>
    public void DrawAgain() => _isStale = true;

    /// <summary>An engine has something new to show. Only the window thread calls it.</summary>
    public void DrawEngine() => _isStale = _isFrameOfApp = true;

    /// <summary>The user has scrolled something. As a change of the app, it does not wait for the time of a frame.</summary>
    public void OnScrolled() => _isScrolled = _isStale = _isFrameOfApp = true;

    /// <summary>
    /// Gets what writes into the log of the window. A popup writes into the one of its window. A window that was opened again has another view, and this one writes nothing
    /// into its log.
    /// </summary>
    private ViewFrameRecorder? GetFrames()
    {
        var main = this;
        while (main is { Popup: not null, Owner: { } next })
        {
            main = next;
        }

        if (_window.Frames is not { } frames || !ReferenceEquals(frames.View, main))
        {
            return null;
        }

        if (_recorder is not { } recorder || !ReferenceEquals(recorder.Owner, frames))
        {
            _recorder?.End();
            _recorder = recorder = frames.OpenView(this);
        }

        return recorder;
    }

    /// <summary>Gets what writes the frames into the log, or <see langword="null"/>. The window thread changes it.</summary>
    public ViewFrameRecorder? Recorder => _recorder;

    /// <summary>Called on the UI thread when nobody listens any more.</summary>
    public void EndRecording() => windows.Post(() =>
    {
        if (_window.Frames is null)
        {
            _recorder?.End();
            _recorder = null;
        }
    });

    public void Input(in InputEvent input)
    {
        if (!(double.IsFinite(input.Position.X) && double.IsFinite(input.Position.Y) && double.IsFinite(input.Scroll.X) && double.IsFinite(input.Scroll.Y)))
        {
            // A driver can be wrong, and nothing can be at such a place.
            return;
        }

        if (!input.IsFromProgram && windows.Tool?.Keeps(this, input) == true)
        {
            return;
        }

        if (input.IsPointer && !IsPointerFrom(hint: null, input.Kind))
        {
            return;
        }

        TakeInput(input);
    }

    public bool HandleInput(in InputEvent input)
    {
        if (ui.IsDone || _platformWindow is null || !(double.IsFinite(input.Position.X) && double.IsFinite(input.Position.Y) && double.IsFinite(input.Scroll.X) && double.IsFinite(input.Scroll.Y)))
        {
            return false;
        }

        if (!input.IsFromProgram && windows.Tool?.Keeps(this, input) == true)
        {
            return true;
        }

        if (input.IsPointer && !IsPointerFrom(hint: null, input.Kind))
        {
            return false;
        }

        if (input.IsPointer && popup is { IsPassive: true })
        {
            if (_platformWindow?.Metrics?.PlaceInOwner is { } place && owner!.IsPointerFrom(this, input.Kind))
            {
                return owner.HandleInput(input with { Position = new PointF64(place.X + input.Position.X, place.Y + input.Position.Y) });
            }

            return false;
        }

        windows.Holder?.ReleaseMove();
        if (_isDrawing)
        {
            // Conservatively claim the event while deferring it, so the host never double-handles it.
            _waiting.Add(new UIMessage(this, UIMessageKind.Input) { Input = input });
            return true;
        }

        if (!TryPrepareInput(input, out var resolved, out var handledOnWindowThread))
        {
            return handledOnWindowThread;
        }

        var number = ++_sentInput;
        _awaitsAnswer = true;
        var message = new UIMessage(this, UIMessageKind.Input) { Input = resolved, InputNumber = number, IsSyncInput = true };
        if (windows.SingleThreadLoop is { } loop)
        {
            return loop.HandleInputNow(message);
        }

        lock (_syncInputLock)
        {
            _syncInputNumber = number;
            _syncInputState = SyncPending;
        }

        ui.Post(message);
        _isSyncInputDone ??= () =>
        {
            lock (_syncInputLock)
            {
                return _syncInputState is SyncDoneFalse or SyncDoneTrue;
            }
        };
        WaitUntil(_isSyncInputDone, s_syncInputPatience);
        lock (_syncInputLock)
        {
            if (_syncInputState == SyncPending)
            {
                // Beat the UI thread before dispatch started: record the canceled high-water mark so even overlapping timeouts never double-deliver.
                _syncInputState = SyncTimedOut;
                _canceledSyncInput = number;
                _syncInputNumber = 0;
                return false;
            }

            // If Running (timed out mid-handler) or DoneTrue, conservatively report handled to prevent double-handling.
            var isHandled = _syncInputState != SyncDoneFalse;
            if (_syncInputState is SyncDoneFalse or SyncDoneTrue)
            {
                _syncInputNumber = 0;
            }

            return isHandled;
        }
    }

    /// <summary>Claims a pending synchronous input query on the UI thread before dispatching it.</summary>
    /// <returns><see langword="true"/> when dispatch should run; <see langword="false"/> when the caller already timed out and gave the event to the host.</returns>
    public bool TryBeginSyncInput(long number)
    {
        lock (_syncInputLock)
        {
            if (number <= _canceledSyncInput)
            {
                return false;
            }

            if (_syncInputNumber == number)
            {
                if (_syncInputState != SyncPending)
                {
                    return false;
                }

                _syncInputState = SyncRunning;
            }

            return true;
        }
    }

    /// <summary>Records the answer of a synchronous input query on the UI thread.</summary>
    public void CompleteSyncInput(long number, bool isHandled)
    {
        lock (_syncInputLock)
        {
            if (_syncInputNumber != number || _syncInputState != SyncRunning)
            {
                return;
            }

            _syncInputState = isHandled ? SyncDoneTrue : SyncDoneFalse;
        }

        try
        {
            _published.Set();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>
    /// Gets or sets whether the user drags something of the application, and the button went down in this window. Then each event says which window is below the pointer, and nothing scrolls with a
    /// finger. The UI thread sets it.
    /// </summary>
    public bool IsDragging
    {
        // The button can have gone down in a popup, whose events come to that one.
        get => popup is not null && owner is not null ? owner.IsDragging : Volatile.Read(ref field);
        set => Volatile.Write(ref field, value);
    }

    /// <summary>
    /// Gets or sets what other applications can take of what is dragged, or <see langword="null"/>. When the pointer leaves all windows of the application, a drag of the system goes on
    /// with it. The UI thread sets it before <see cref="IsDragging"/>.
    /// </summary>
    public DragOutRequest? DragOutContent
    {
        get => popup is not null && owner is not null ? owner.DragOutContent : Volatile.Read(ref field);
        set => Volatile.Write(ref field, value);
    }

    /// <summary>Gets the number by which the UI thread knows the window in <see cref="InputEvent.TargetWindow"/>.</summary>
    public int Number { get; } = windows.TakeNumber();

    public void Drag(in InputEvent input, DropContent? content)
    {
        if (!(double.IsFinite(input.Position.X) && double.IsFinite(input.Position.Y)))
        {
            return;
        }

        windows.Holder?.ReleaseMove();
        HandleDrag(new UIMessage(this, UIMessageKind.Drag) { Input = input, Dropped = content });
    }

    private void HandleDrag(in UIMessage message)
    {
        if (_isDrawing)
        {
            _waiting.Add(message);
            return;
        }

        var isOver = message.Input.Kind != InputEventKind.DragLeft;
        var input = message.Input with { Target = isOver ? Scenes.Shown.HitTest(message.Input.Position) : 0 };
        _outsideDrag = input.Kind is InputEventKind.DragEntered or InputEventKind.DragMoved ? input : default;
        PostInput(message with { Input = input });
    }

    /// <summary>Handles an event, or keeps a move until the next frame.</summary>
    private void TakeInput(in InputEvent input)
    {
        if (input.IsPointer && popup is { IsPassive: true })
        {
            // The pointer goes through a hint, also when this has a window. After that has gone, nobody knows where the event was.
            if (_platformWindow?.Metrics?.PlaceInOwner is { } place && owner!.IsPointerFrom(this, input.Kind))
            {
                owner.TakeInput(input with { Position = new PointF64(place.X + input.Position.X, place.Y + input.Position.Y) });
            }

            return;
        }

        if (!ReferenceEquals(windows.Holder, this) || !input.Replaces(_heldMove))
        {
            // The order stays, also between two windows.
            windows.Holder?.ReleaseMove();
        }

        // The frame that was asked for with the first one brings all of them.
        var isHolding = ReferenceEquals(windows.Holder, this);
        var newest = isHolding ? input.Replace(_heldMove) : input;
        if (isHolding || CanHold(input))
        {
            (_heldMove, windows.Holder) = (newest, this);
            RequestFrame();
            return;
        }

        windows.Holder = null;
        ProcessInput(newest);
    }

    /// <summary>
    /// Gets whether a move waits for the next frame: while the last one waits for the display, nobody would see it. A pen can draw, and then each of its points counts. A tool
    /// waits for an answer.
    /// </summary>
    private bool CanHold(in InputEvent input)
        => input is { Kind: InputEventKind.PointerMoved, PointerKind: not PointerKind.Pen, IsFromProgram: false } && CanShowFrames && !_isDrawing && _platformWindow is { CanPresent: false };

    /// <summary>Gives the move that waits to who wants it.</summary>
    private void ReleaseMove()
    {
        if (ReferenceEquals(windows.Holder, this))
        {
            windows.Holder = null;
            ProcessInput(_heldMove);
        }
    }

    /// <summary>Runs something on the UI thread after the move that waits now, if there is one. The UI thread calls this.</summary>
    public void PostAfterMove(Action action) => windows.Post(() =>
    {
        windows.Holder?.ReleaseMove();
        PostToApplication(action);
    });

    /// <summary>Gives something that the user has done to the application, which can change the next frame.</summary>
    private void PostInput(in UIMessage message)
    {
        _awaitsAnswer = true;
        ui.Post(message with { InputNumber = ++_sentInput });
    }

    /// <summary>Called on the UI thread after it has handled an input, and before it makes a scene of it.</summary>
    public void OnHandled(long input) => _handledInput = input;

    /// <summary>Called on the UI thread when all that it has handled is in a scene, or has changed nothing.</summary>
    public void OnAnswered()
    {
        Volatile.Write(ref _answeredInput, _handledInput);
        try
        {
            _published.Set();
        }
        catch (ObjectDisposedException)
        {
            // The window is closed, or the window system has failed. The application hears of it soon.
        }
    }

    /// <summary>
    /// Waits a moment for the scene with the newest input. Otherwise a window in which something else moves would show it one refresh later. An application that is slow
    /// does not hold up what moves.
    /// </summary>
    private void WaitForAnswer()
    {
        if (_framesWithoutWait > 0)
        {
            _framesWithoutWait--;
            return;
        }

        // A scene alone is no answer: it can be the one of an input before this.
        _isAnswered ??= () => Volatile.Read(ref _answeredInput) >= _sentInput;
        _framesWithoutWait = WaitUntil(_isAnswered, FrameInterval / 2) ? 0 : FramesWithoutWait;
    }

    /// <summary>
    /// Waits a moment for the scene of the newest size. Otherwise the old one is drawn into the new window, and the right one comes a refresh later. An application that is still busy
    /// with a size before is too slow for this one too, and would only hold up the edge that the user pulls.
    /// </summary>
    private void WaitForNewSize(TimeSpan patience)
    {
        _hasNewestSize ??= () => GetNewestMetrics() >= _sentMetrics;
        if (GetNewestMetrics() >= _missedMetrics && !WaitUntil(_hasNewestSize, patience))
        {
            _missedMetrics = _sentMetrics;
        }
    }

    /// <summary>Waits until the UI thread has told what the window waits for, or until a time is over.</summary>
    private bool WaitUntil(Func<bool> isReady, TimeSpan patience)
    {
        if (windows.Waiting is { } waiting)
        {
            waiting(isReady, patience);
            return isReady();
        }

        var start = windows.TimeProvider.GetTimestamp();
        while (!isReady())
        {
            // The wait counts whole milliseconds, and the last part of one is worth it too.
            var rest = patience - windows.TimeProvider.GetElapsedTime(start);
            if (rest <= TimeSpan.Zero || !_published.WaitOne((int)Math.Ceiling(rest.TotalMilliseconds)))
            {
                return isReady();
            }
        }

        return true;
    }

    /// <summary>
    /// Gets whether an event of the pointer counts: one that comes from this window, or from the one of a hint through which the pointer goes. When the pointer goes
    /// from one to the other, the first one can say that it has left after the second one has it.
    /// </summary>
    private bool IsPointerFrom(WindowView? hint, InputEventKind kind)
    {
        if (kind == InputEventKind.PointerLeft || (kind == InputEventKind.PointerCanceled && hint is not null))
        {
            return ReferenceEquals(_pointerHint, hint);
        }

        _pointerHint = hint;
        return true;
    }

    private void ProcessInput(in InputEvent input)
    {
        if (_isDrawing)
        {
            _waiting.Add(new UIMessage(this, UIMessageKind.Input) { Input = input });
            return;
        }

        if (TryPrepareInput(input, out var resolved, out _))
        {
            PostInput(new UIMessage(this, UIMessageKind.Input) { Input = resolved });
        }
    }

    /// <summary>Prepares an input event on the window thread: resolves pointer targets and soft scrolling.</summary>
    /// <returns><see langword="true"/> when the event must be sent to the UI thread; <see langword="false"/> when it ended on the window thread.</returns>
    private bool TryPrepareInput(in InputEvent input, out InputEvent resolved, out bool handledOnWindowThread)
    {
        handledOnWindowThread = false;
        if (!input.IsPointer)
        {
            resolved = input;
            return true;
        }

        if (input is { PointerKind: PointerKind.Mouse, Kind: InputEventKind.PointerPressed or InputEventKind.PointerReleased })
        {
            GetPlace().Root._buttonTime = input.Time;
        }

        if (_scrollInput is null && Scenes.Shown.Scrolls.Length > 0)
        {
            _scrollInput = _window.CreateScrollInput?.Invoke(ui, this, _clock);
        }

        if (_window.IsBlocked)
        {
            // Only the window that must be closed first scrolls.
            _scrollInput?.Cancel();
        }
        else if (IsDragging && input.Kind != InputEventKind.PointerScrolled)
        {
            // The finger moves what is dragged.
            _scrollInput?.Cancel();
        }
        else if (_scrollInput?.Handle(input, ApplicationInfo.GetTime(windows.TimeProvider)) == true)
        {
            _scrollCause = !_isScrolled ? null : _scrollCause is { } cause ? cause with { Newest = input.Time } : new FrameInput(input.Kind, input.FirstTime ?? input.Time, input.Time);
            resolved = default;
            handledOnWindowThread = true;
            return false;
        }

        var isOver = input.Kind is not (InputEventKind.PointerLeft or InputEventKind.PointerCanceled);
        var pointer = !isOver ? input with { Target = 0 } : IsDragging ? FindDropTarget(input) : input with { Target = FindTarget(input) };
        if (pointer is { TargetWindow: -1, Kind: InputEventKind.PointerMoved, PointerKind: PointerKind.Mouse, HeldButtons: not 0, IsFromProgram: false } && IsDragging && DragOutContent is { } request && TryDragOut(request))
        {
            resolved = default;
            handledOnWindowThread = true;
            return false;
        }

        if (input.PointerKind == PointerKind.Mouse)
        {
            (_hasPointer, _pointer) = (isOver, pointer);
        }

        resolved = pointer;
        return true;
    }

    /// <summary>
    /// Finds what is under the pointer. While a button is down, the system gives each event to the window in which it was pressed, also over a popup that lies above it. So
    /// a user who holds the button on the way into a menu is over an item of it.
    /// </summary>
    private int FindTarget(in InputEvent input)
    {
        var isTouch = input.PointerKind == PointerKind.Touch;
        return (input.HeldButtons != 0 || input.Kind == InputEventKind.PointerReleased) && windows.HitTestPopups(this, input.Position, isTouch) is not 0 and var target
            ? target : Scenes.Shown.HitTest(input.Position, isTouch);
    }

    /// <summary>Finds the window of the application that is on top below the pointer, and what is there in it.</summary>
    private InputEvent FindDropTarget(in InputEvent input)
    {
        if (input.IsFromProgram)
        {
            return FindDropTargetOfProgram(input);
        }

        if (_platformWindow?.FindWindow(input.Position, out var position) is not { } found || windows.Find(found) is not { } view)
        {
            return input with { Target = 0, TargetWindow = -1 };
        }

        var (root, place) = view.GetPlace();
        var inRoot = new PointF64(place.X + position.X, place.Y + position.Y);
        var target = view.FindTarget(input with { Position = position });
        if (target == 0 && !ReferenceEquals(view, root))
        {
            // The room for the shadow of a popup is over the window.
            target = root.Scenes.Shown.HitTest(inRoot);
        }

        return ReferenceEquals(root, GetPlace().Root)
            ? input with { Target = target, TargetWindow = 0 }
            : input with { Target = target, TargetWindow = root.Number, TargetPosition = inRoot };
    }

    /// <summary>
    /// The system knows only where the mouse is, and not the pointer of a program. So a program says itself that this one is over another window, and it is never outside of all windows.
    /// </summary>
    private InputEvent FindDropTargetOfProgram(in InputEvent input)
    {
        var (own, place) = GetPlace();
        var (root, position) = input.TargetWindow != 0 && windows.Find(input.TargetWindow) is { } other
            ? (other, input.TargetPosition)
            : (own, new PointF64(place.X + input.Position.X, place.Y + input.Position.Y));
        var (view, inView) = windows.FindPointerView(root, position);
        var target = view.FindTarget(input with { Position = inView });
        if (target == 0 && !ReferenceEquals(view, root))
        {
            target = root.Scenes.Shown.HitTest(position);
        }

        return ReferenceEquals(root, own)
            ? input with { Target = target, TargetWindow = 0 }
            : input with { Target = target, TargetWindow = root.Number, TargetPosition = position };
    }

    /// <summary>The pointer has left all windows of the application: the system can go on with the drag, during the event of the pointer, as it wants.</summary>
    private bool TryDragOut(DragOutRequest request)
    {
        // The popup of the press can close before the end, and the window hears of it.
        var root = GetPlace().Root;
        if (_platformWindow is not { } platformWindow || request.Time < root._buttonTime || !request.TryTake())
        {
            return false;
        }

        if (!request.TryStart(platformWindow))
        {
            if (request.Refuse())
            {
                DragOutEnded(DropEffect.None);
            }

            return false;
        }

        // The events of the pointer go to the system now.
        root.IsDragging = false;
        _hasPointer = false;
        root.PostInput(new UIMessage(root, UIMessageKind.DraggedOut));
        return true;
    }

    public void DragOutEnded(DropEffect effect) => ui.Post(new UIMessage(GetPlace().Root, UIMessageKind.DragOutEnded) { Effect = effect });

    /// <summary>Gets whether this is the window of the platform.</summary>
    public bool IsOf(IPlatformWindow platformWindow) => ReferenceEquals(platformWindow, _platformWindow);

    /// <summary>Gets the window that is no popup, and the place of this one in it.</summary>
    public (WindowView Root, PointF64 Place) GetPlace()
    {
        if (popup is null || owner is null)
        {
            return (this, default);
        }

        var (root, place) = owner.GetPlace();
        var own = _platformWindow?.Metrics?.PlaceInOwner ?? default;
        return (root, new PointF64(place.X + own.X, place.Y + own.Y));
    }

    /// <summary>Gets whether the pointer finds something in this window of a popup.</summary>
    public bool IsOver(PointF64 position)
        => popup is { IsPassive: false } && !_isHidden && _platformWindow?.Metrics is { } metrics && new RectF64(0, 0, metrics.Size.Width, metrics.Size.Height).Contains(position);

    public void TextInput(in TextInputEvent input)
    {
        windows.Holder?.ReleaseMove();
        var message = new UIMessage(this, UIMessageKind.TextInput) { Text = input, TextSession = _shownTextSession };
        if (_isDrawing)
        {
            _waiting.Add(message);
        }
        else
        {
            PostInput(message);
        }
    }

    /// <summary>The frame that is shown belongs to the places from before an event that came with it.</summary>
    private void HandleWaiting()
    {
        for (var i = 0; i < _waiting.Count; i++)
        {
            var message = _waiting[i];
            if (message.Kind == UIMessageKind.Input)
            {
                // From which window it comes was clear when it came.
                ProcessInput(message.Input);
            }
            else if (message.Kind == UIMessageKind.Drag)
            {
                HandleDrag(message);
            }
            else if (message.Kind == UIMessageKind.CloseRequested)
            {
                ui.Post(message);
            }
            else
            {
                PostInput(message);
            }
        }

        _waiting.Clear();
    }

    private void ApplyTextInput()
    {
        if (_platformWindow is not { } platformWindow)
        {
            return;
        }

        TextInputRequest? textRequest;
        int session;
        lock (_textLock)
        {
            (textRequest, session) = _text;
        }

        if (session != _shownTextSession)
        {
            // The input method leaves what it has in work, and what it says while it stops belongs to the old session. No key comes between the two calls.
            platformWindow.SetTextInput(null);
            _shownTextSession = session;
        }

        platformWindow.SetTextInput(textRequest);
    }

    public void CloseRequested(CloseReason reason)
    {
        windows.Holder?.ReleaseMove();
        var message = new UIMessage(this, UIMessageKind.CloseRequested) { CloseReason = reason };
        if (_isDrawing)
        {
            _waiting.Add(message);
        }
        else
        {
            ui.Post(message);
        }
    }

    public void Exposed()
    {
        (_isStale, _isRefused, _hasNews) = (true, false, true);
        _isFrameOfApp = true;
    }

    public void DrawNow()
    {
        if (_isDrawing || _isHidden || _platformWindow is null || (windows.SingleThreadLoop is not null && ui.IsInTurn))
        {
            return;
        }

        ReleaseMove();
        if (windows.SingleThreadLoop is { } loop)
        {
            loop.Turn();
        }
        else
        {
            WaitForNewSize(s_resizePatience);
        }

        // The system waits for this frame, so it is worth a try also when there was no image before.
        _waitsForFrame = false;
        Draw(isUrgent: true);
        if (_isSecondTry)
        {
            // The next turn of the loop, which would try it again, comes only when the user releases the edge.
            Draw(isUrgent: true);
        }
    }

    public IDisposable Read(Action<SemanticUpdate> reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return new SemanticReading(this, ui, windows, reader);
    }

    public void Perform(NodeRef target, SemanticActions actions, string? value, ActionOrigin origin)
        => PostToApplication(() => SemanticReading.Perform(ui.Application!, target, actions, value, origin));

    public void SetNumber(NodeRef target, double value, ActionOrigin origin) => PostToApplication(() => SemanticReading.SetNumber(ui.Application!, target, value, origin));

    public void SelectText(NodeRef target, SemanticSelection selection) => PostToApplication(() => SemanticReading.SelectText(ui.Application!, target, selection));

    /// <summary>Runs something for a tool on the UI thread, unless the application has ended. Any thread can call it.</summary>
    public void PostToApplication(Action action)
    {
        try
        {
            ui.Post(() =>
            {
                if (!ui.IsDone)
                {
                    action();
                }
            });
        }
        catch (ObjectDisposedException)
        {
            // The application has just ended.
        }
    }

    /// <summary>Shows the newest scene when the window does not show it yet.</summary>
    /// <param name="isUrgent">Whether the system waits for the frame.</param>
    public void Draw(bool isUrgent = false)
    {
        if (_platformWindow is not { } platformWindow || _isDrawing)
        {
            return;
        }

        TakeScene();
        if (!NeedsFrame)
        {
            return;
        }

        if (!isUrgent && !platformWindow.CanPresent)
        {
            // It would wait behind the last one. The newest scene of then is drawn instead.
            _waitsForFrame = true;
            RequestFrame();
            return;
        }

        // It can be time for this frame before the display has told it. An urgent one has had its wait, for the new size.
        ReleaseMove();
        if (windows.Tool is { } tool)
        {
            var now = ApplicationInfo.GetTime(windows.TimeProvider);
            tool.BeginFrame(this, _due > now ? _due.Value : now);
            if (!ReferenceEquals(platformWindow, _platformWindow))
            {
                return;
            }
        }

        var awaitsSize = Scenes.Front.MetricsVersion < _sentMetrics;
        if ((_awaitsAnswer || awaitsSize) && !isUrgent && windows.SingleThreadLoop is null)
        {
            if (awaitsSize)
            {
                WaitForNewSize(FrameInterval / 2);
            }

            if (_awaitsAnswer)
            {
                WaitForAnswer();
            }

            if (!ReferenceEquals(platformWindow, _platformWindow))
            {
                return;
            }

            // Windows can handle a message of the window while its thread waits, and the frame for that one has been drawn already.
            TakeScene();
            if (!NeedsFrame)
            {
                return;
            }
        }

        _awaitsAnswer = false;

        // The driver can send another event while it shows the frame.
        _isDrawing = true;
        SceneHost? openScenes = null;
        try
        {
            var scene = Scenes.Front;

            // Another window can come into the place of this one while the frame is drawn. It is still a frame of this one.
            var frames = GetFrames();
            frames?.BeginFrame(
                platformWindow, scene.Number, !_isFrameOfApp ? OverlayPart.All : scene.OverlayVersion != _shownOverlay ? OverlayPart.Some : OverlayPart.None, Timing.Interval);
            var scrollCause = _scrollCause;
            if (scrollCause is { } cause)
            {
                frames?.AddInput(cause);
            }

            var hasMoved = IsMoving || _isScrolled;
            _isScrolled = false;
            FieldHelper.Clear(ref _scrollCause);
            var frameTime = GetFrameTime();
            var leftOut = _leftOut ??= CountLeftOut(frameTime);
            _clock.Scrolls.BeginFrame(frameTime - FrameInterval);
            _look.Begin(scene, ref _frame, frameTime - FrameInterval, _frameBackground);
            _frame.Clear();
            _frameBackground = scene.Background;
            var isMoving = MoveTo(scene, frameTime);
            var scenes = windows.Scenes;
            scenes?.BeginFrame(this, _clock.Time);
            openScenes = scenes;
            scene.Collector = scenes;
            scene.DrawTo(_frame);
            scene.Collector = null;
            isMoving |= _look.DrawTo(_frame, _clock.Time);
            _isToolMoving = windows.Tool?.Draw(this, _frame, _clock.Time) == true;
            var isFrameOfApp = _isFrameOfApp;

            // What asks for a frame from here on wants another one than this.
            (_isStale, _hasNews, _isFrameOfApp) = (false, false, false);
            _isLastWayDone = !isMoving;
            _nextStep = isMoving || scene.NextPulse <= _clock.Time ? _clock.Time : scene.NextStep;
            IsMoving = _nextStep < TimeSpan.MaxValue;
            _nextNeed = _nextStep < scene.NextPulse ? _nextStep : scene.NextPulse;
            var time = _clock.Time;
            if (frames is not null && !_hasAskedInterval)
            {
                // Only the answer to a request tells how often the display shows a frame.
                _hasAskedInterval = true;
                RequestFrame();
            }

            frames?.BeginPresent(_frameId + 1, time, leftOut, IsMoving, scene.MissesMade(_clock));
            var watched = Volatile.Read(ref _watchedScene);
            var isAwaited = watched != 0 && watched != _toldScene && scene.Number >= watched && !isMoving;
            var canTellShown = (windows.Features & PlatformFeatures.FrameShown) != 0;
            if (isAwaited && _watchedFrame.Watched != watched)
            {
                _watchedFrame = (watched, _frameId + 1, scene.Number);
            }

            var result = Present(platformWindow, new WindowFrame
            {
                Picture = _frame,
                Background = scene.Background,
                Metrics = scene.Metrics,
                FrameId = ++_frameId,
                WantsShown = canTellShown && (isAwaited || (frames is not null && isFrameOfApp)),
                Parts = GetParts(scene),
                Scenes = scenes is null ? default : scenes.Frame,
            });
            openScenes = null;
            scenes?.EndFrame(this, result);
            if (frames?.EndFrame(result) == true && result == PresentResult.Shown)
            {
                RequestFrame();
            }

            if (result == PresentResult.Hidden)
            {
                frames?.Pause();
            }

            if (result == PresentResult.Shown)
            {
                (_shownScene, _shownOverlay, _leftOut) = (scene.Number, scene.OverlayVersion, null);
                scene.MarkShown();
                _look.MarkShown();

                // An image that has to wait for the display comes up to one frame later.
                var late = ApplicationInfo.GetTime(windows.TimeProvider) - time - FrameInterval;
                _clock.MarkShown(late > TimeSpan.Zero ? late : TimeSpan.Zero);
                if (isAwaited && !canTellShown)
                {
                    TellSeen(watched, scene.Number, ApplicationInfo.GetTime(windows.TimeProvider));
                }

                Motions.Share(_clock, scene.Number);
            }
            else
            {
                if (_watchedFrame.FrameId == _frameId)
                {
                    // A later frame tells nothing about this one.
                    FieldHelper.Clear(ref _watchedFrame);
                }

                // Nobody has seen it, so nothing has started with it, and the pointer is still over what was there before.
                _isFrameOfApp |= isFrameOfApp;
                _isScrolled = hasMoved || isMoving;
                _scrollCause = result == PresentResult.Hidden ? null : scrollCause;
                Motions.Restore(_clock);
            }

            if (_isToolMoving && result == PresentResult.Shown)
            {
                RequestFrame();
            }

            WaitForPulse(result == PresentResult.Hidden || _isHidden ? TimeSpan.MaxValue : scene.NextPulse);
            Handle(result, hasMoved || isMoving);
        }
        finally
        {
            // An exception costs this window, and the scenes of the others go on.
            openScenes?.EndFrame(this, PresentResult.Again);
            _isDrawing = false;
            HandleWaiting();
        }
    }

    private void TellSeen(long watched, long scene, TimeSpan time)
    {
        FieldHelper.Clear(ref _watchedFrame);
        _toldScene = watched;
        ui.Post(new UIMessage(this, UIMessageKind.SceneSeen) { SceneNumber = scene, Time = time });
    }

    /// <summary>The system has no use for a frame, so nobody sees the window. The next frame that is shown begins anew.</summary>
    private void TellUnseen()
    {
        var wasTold = _toldScene != 0;
        FieldHelper.Clear(ref _watchedFrame);
        _toldScene = 0;
        if (wasTold && Volatile.Read(ref _watchedScene) != 0)
        {
            ui.Post(new UIMessage(this, UIMessageKind.SceneSeen));
        }
    }

    /// <summary>Gets when the frame that is drawn now will be seen. A change that is drawn at once does not wait for the time of a frame.</summary>
    private TimeSpan GetFrameTime()
    {
        var now = ApplicationInfo.GetTime(windows.TimeProvider);
        var time = _due > now ? _due.Value : now;
        FieldHelper.Clear(ref _due);

        // Nothing goes back, also when the frame before was seen later than this one.
        return time > _clock.Time ? time : _clock.Time;
    }

    /// <summary>Brings everything in a scene to its place at a time.</summary>
    /// <returns>Whether something moves after it.</returns>
    private bool MoveTo(Scene scene, TimeSpan time)
    {
        _clock.BeginFrame(time);
        return scene.ResolveFrame(_clock, time - FrameInterval);
    }

    /// <summary>Draws again when a pulse changes. While something moves, a frame comes anyway.</summary>
    private void WaitForPulse(TimeSpan next)
    {
        if (next == TimeSpan.MaxValue || IsMoving)
        {
            _pulseTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        _changePulse ??= () =>
        {
            _isStale = _isFrameOfApp = true;
        };
        _pulseTimer ??= windows.TimeProvider.CreateTimer(static view => ((WindowView)view!).OnPulse(), this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        // A timer can be a little early, and then the frame would show nothing new. It cannot wait for more than some weeks.
        var rest = next - ApplicationInfo.GetTime(windows.TimeProvider);
        _pulseTimer.Change(TimeSpan.FromMilliseconds(Math.Clamp(Math.Ceiling(rest.TotalMilliseconds), 0, int.MaxValue)), Timeout.InfiniteTimeSpan);
    }

    /// <summary>Called on any thread.</summary>
    private void OnPulse()
    {
        lock (_pulseLock)
        {
            if (!_isDestroyed)
            {
                windows.Post(_changePulse!);
            }
        }
    }

    /// <summary>Gets the parts with which the user moves the window, when the system draws no title.</summary>
    private ReadOnlySpan<WindowPartArea> GetParts(Scene scene)
    {
        if (request.Frame == WindowFrameKind.System)
        {
            return default;
        }

        scene.GetParts(ref _parts);
        return _parts.AsSpan();
    }

    private PresentResult Present(IPlatformWindow platformWindow, in WindowFrame frame)
    {
        try
        {
            return platformWindow.Present(frame);
        }
        catch (Exception exception)
        {
            // The application decides whether it goes on. The window tries it again only when something happens to it, so an error does not come
            // with each frame.
            var error = ExceptionDispatchInfo.Capture(exception);
            ui.Post(error.Throw);
            return PresentResult.Hidden;
        }
    }

    /// <param name="result">What has become of the frame.</param>
    /// <param name="hasMoved">Whether something in it can be at another place than in the last one.</param>
    private void Handle(PresentResult result, bool hasMoved)
    {
        switch (result)
        {
            case PresentResult.Shown:
                _isSecondTry = false;
                OnShown(hasMoved);
                break;
            case PresentResult.Again when !_isSecondTry:
                _isStale = _isSecondTry = true;
                break;
            case PresentResult.Again or PresentResult.Later:
                _isStale = true;
                if (!_isHidden)
                {
                    _waitsForFrame = true;
                    RequestFrame();
                }

                break;
            case PresentResult.Hidden:
                _isStale = true;
                _isRefused = !_hasNews;
                _isFrameRequested = _isSecondTry = false;

                // No frame comes that would take it.
                ReleaseMove();
                TellUnseen();
                break;
        }
    }

    /// <summary>Asks for the next frame of something that moves, when somebody can see it.</summary>
    private void AskForMotion()
    {
        if ((IsMoving || _isTickWanted) && CanShowFrames)
        {
            RequestFrame();
        }
    }

    private void RequestFrame()
    {
        if (!_isFrameRequested && _platformWindow is { } platformWindow)
        {
            _isFrameRequested = true;
            platformWindow.RequestFrame();
        }
    }

    private WindowRequest GetRequest() => request with { Owner = owner?._platformWindow };

    private long GetNewestMetrics()
    {
        TakeScene();
        return Scenes.Front.MetricsVersion;
    }

    private void TakeScene()
    {
        if (!Scenes.TryTake())
        {
            return;
        }

        _hasScene = true;
        _isStale = true;
        _isFrameOfApp |= Scenes.Front.Number != _shownScene;
        _clock.Scrolls.Take(Scenes.Front, _clock.Time, ApplicationInfo.GetTime(windows.TimeProvider) - FrameInterval);
    }

    /// <summary>The user sees another scene, or something in it has moved. While the pointer rests, another visual can be under it now. No person has moved it.</summary>
    private void OnShown(bool hasMoved)
    {
        // While a button is down, the events go to who has taken the press, also when it moves with the pointer. The next event looks again.
        var isNew = Scenes.SetShown() | hasMoved;
        if (isNew && _outsideDrag.Kind != InputEventKind.None && Scenes.Shown.HitTest(_outsideDrag.Position) != _outsideDrag.Target)
        {
            HandleDrag(new UIMessage(this, UIMessageKind.Drag) { Input = _outsideDrag with { Kind = InputEventKind.DragMoved, Time = ApplicationInfo.GetTime(windows.TimeProvider) } });
        }

        // A window that the user holds has moved since the last event, so the place in it says nothing any more.
        if (isNew && _hasPointer && IsDragging && request.Grip is null && FindDropTarget(_pointer) is var next && next.Target != _pointer.Target)
        {
            _pointer = next with { Kind = InputEventKind.PointerMoved, Time = ApplicationInfo.GetTime(windows.TimeProvider), Button = PointerButton.None, Scroll = default };
            ui.Post(new UIMessage(this, UIMessageKind.Input) { Input = _pointer });
        }

        if (isNew && _hasPointer && _pointer.HeldButtons == 0 && Scenes.Shown.HitTest(_pointer.Position) is var target && target != _pointer.Target)
        {
            _pointer = _pointer with { Kind = InputEventKind.PointerMoved, Time = ApplicationInfo.GetTime(windows.TimeProvider), Button = PointerButton.None, Scroll = default, Target = target, IsFromProgram = true, FirstTime = null };
            ui.Post(new UIMessage(this, UIMessageKind.Input) { Input = _pointer });
        }
    }
}
