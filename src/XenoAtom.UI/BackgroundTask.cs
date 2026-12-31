// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Tasks;

namespace XenoAtom.UI;

/// <summary>Work that takes long, such as a copy of many files. It does not run on the UI thread, and the user sees how far it is and can cancel it.</summary>
/// <remarks>
/// <code>
/// BackgroundTask.Start(window, "Copy 300 files", async task =>
/// {
///     for (var i = 0; i &lt; files.Count; i++)
///     {
///         task.Report(i, files.Count, files[i].Name);
///         await CopyAsync(files[i], task.CancellationToken);
///     }
/// });
/// </code>
/// <para>
/// After a second a message in the corner of the window shows it, or a <see cref="Controls.TaskList"/> when the app has one. An error stays there with a button that starts the work again.
/// </para>
/// <para>A window whose tasks still run asks the user before it closes. A window that the app closes itself, and the end of the app, cancel them. The app waits up to five seconds for their end.</para>
/// </remarks>
public sealed class BackgroundTask
{
    // What ends sooner needs no message.
    private static readonly TimeSpan s_shortTime = TimeSpan.FromSeconds(1);

    private readonly Func<BackgroundTask, Task> _work;
    private readonly TaskBoard _board;
    private readonly TimeProvider _clock;
    private readonly UITimer _timer;
    private readonly State<(BackgroundTaskState State, Exception? Error)> _state = new((BackgroundTaskState.Running, null));
    private readonly LiveState<(double? Progress, string? Detail, TimeSpan? Left)> _live = new(default);

    // What the work says, from any of its threads.
    private readonly Lock _lock = new();
    private readonly RemainingTime _time = new();
    private (double? Progress, string? Detail) _said;
    private bool _isWorking;

    // How the work has ended, and whether the application has, so that no UI thread takes this.
    private BackgroundTaskState _end;
    private bool _hasLeft;

    private CancellationTokenSource _cancel = new();
    private TaskCompletionSource<BackgroundTaskState> _completion = CreateCompletion();

    // The message, whether the work is long enough for one, and whether the user has closed it.
    private Toast? _toast;
    private bool _isLong;
    private bool _isDismissed;

    private BackgroundTask(TaskBoard board, Window window, string name, Func<BackgroundTask, Task> work)
    {
        (_board, Window, Name, _work, _clock) = (board, window, name, work, board.Application.TimeProvider);
        _timer = new UITimer(s_shortTime, () =>
        {
            _isLong = true;
            UpdateToast();
        });
    }

    /// <summary>Gets what the work is called. It is the text that the user sees, such as "Copy 300 files".</summary>
    public string Name { get; }

    /// <summary>Gets the window to which the work belongs.</summary>
    public Window Window { get; }

    /// <summary>Gets where the work is. A function that reads it runs again after a change.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public BackgroundTaskState State => _state.Value.State;

    /// <summary>Gets why the work has failed, or <see langword="null"/>. A function that reads it runs again after a change.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public Exception? Error => _state.Value.Error;

    /// <summary>Gets how much is done, from 0 to 1, or <see langword="null"/> when nobody knows. A function that reads it runs again after a change, once in a frame.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public double? Progress => _live.Value.Progress;

    /// <summary>Gets with what the work is busy, such as the name of a file, or <see langword="null"/>. A function that reads it runs again after a change, once in a frame.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public string? Detail => _live.Value.Detail;

    /// <summary>
    /// Gets how long the work still takes, or <see langword="null"/> when nobody knows, as in the first two seconds. It comes from how fast <see cref="Progress"/> was in the last ten seconds. A function
    /// that reads it runs again after a change.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public TimeSpan? TimeLeft => _live.Value.Left;

    /// <summary>Gets what tells the work that it has to end. The work can read it on any thread, and gives it to what it calls.</summary>
    public CancellationToken CancellationToken => _cancel.Token;

    /// <summary>Gets a task that is complete when the work has ended, with how it has ended. An error is no error of this task. After <see cref="TryAgain"/> it is another one.</summary>
    public Task<BackgroundTaskState> Completion => _completion.Task;

    /// <summary>Gets whether the work has not ended yet.</summary>
    internal bool IsWorking => _state.Peek().State is BackgroundTaskState.Running or BackgroundTaskState.Canceling;

    /// <summary>Gets or sets whether its window has waited for its end in vain, so that the application does not wait once more.</summary>
    internal bool HadItsTime { get; set; }

    /// <summary>
    /// Gets whether the window has closed since the work has begun, or was closing then: it takes the keyboard from a field, and the app can write what is in it. Such work goes on to its end, and has
    /// nothing to do with the window when that is opened once more.
    /// </summary>
    internal bool HasLeftWindow { get; private set; }

    /// <summary>Gets the work itself, which ends without an error.</summary>
    internal Task Work { get; private set; } = Task.CompletedTask;

    /// <summary>Starts some work.</summary>
    /// <param name="owner">The window to which it belongs, or a visual in it. The work goes on when the visual goes away.</param>
    /// <param name="name">What the user reads, such as "Copy 300 files".</param>
    /// <param name="work">
    /// The work. It begins on a thread of its own and goes on in the pool after an <c>await</c>, so it touches no visual. It says how far it is with <see cref="Report(double)"/>, and ends when its <see cref="CancellationToken"/> says so.
    /// </param>
    /// <returns>The task.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public static BackgroundTask Start(Visual owner, string name, Func<BackgroundTask, Task> work)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(work);
        owner.VerifyAccess();
        if ((owner as Window ?? owner.Window) is not { Application: { } application } window)
        {
            throw new InvalidOperationException($"{owner} is not in a window.");
        }

        var task = new BackgroundTask(TaskBoard.Get(application), window, name, work) { HasLeftWindow = window.IsClosing };
        task._board.Add(task);
        task.Begin();
        return task;
    }

    /// <summary>Says how much is done. Any thread can call it, as often as it likes: the app hears of it once in a frame.</summary>
    /// <param name="progress">How much, from 0 to 1. With <see cref="double.NaN"/> nobody knows.</param>
    public void Report(double progress) => Report(progress, hasDetail: false, null);

    /// <summary>Says how much is done, and with what the work is busy now. Any thread can call it, as often as it likes.</summary>
    /// <param name="progress">How much, from 0 to 1. With <see cref="double.NaN"/> nobody knows.</param>
    /// <param name="detail">With what it is busy, such as the name of a file, or <see langword="null"/>.</param>
    public void Report(double progress, string? detail) => Report(progress, hasDetail: true, detail);

    /// <summary>Says how many parts are done, and with which one the work is busy now. Any thread can call it, as often as it likes.</summary>
    /// <param name="done">How many are done.</param>
    /// <param name="total">How many there are. With 0 nobody knows how much is done.</param>
    /// <param name="detail">With what it is busy, such as the name of a file, or <see langword="null"/>.</param>
    public void Report(long done, long total, string? detail) => Report(total > 0 ? (double)done / total : double.NaN, hasDetail: true, detail);

    /// <summary>Asks the work to end. It is <see cref="BackgroundTaskState.Canceled"/> when it has ended. It does nothing when the work has ended already.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Cancel()
    {
        Window.VerifyAccess();
        if (_state.Peek().State == BackgroundTaskState.Running)
        {
            _state.Value = (BackgroundTaskState.Canceling, null);
            CancelWork();
        }
    }

    /// <summary>Starts the same work once more, after it has failed or was canceled. Otherwise it does nothing.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the window has closed.</exception>
    public void TryAgain()
    {
        Window.VerifyAccess();
        if (_state.Peek().State is not (BackgroundTaskState.Failed or BackgroundTaskState.Canceled))
        {
            return;
        }

        if (Window.Application is null)
        {
            throw new InvalidOperationException($"The window of {this} has closed.");
        }

        (_cancel, _completion, HadItsTime, HasLeftWindow) = (new CancellationTokenSource(), CreateCompletion(), false, Window.IsClosing);
        _board.Add(this);
        _state.Value = (BackgroundTaskState.Running, null);
        Begin();
        UpdateToast();
    }

    /// <summary>Takes the work out of the list of the app, when it has ended.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Remove()
    {
        Window.VerifyAccess();
        if (!IsWorking)
        {
            _board.Remove(this);
            CloseToast();
        }
    }

    /// <inheritdoc/>
    public override string ToString() => $"BackgroundTask \"{Name}\"";

    /// <summary>Asks the work to end, without the UI thread. What listens to the token runs on another one.</summary>
    internal void CancelWork() => _ = _cancel.CancelAsync();

    /// <summary>The application ends, so the UI thread does not hear of the end of the work any more. Who waits for it still does.</summary>
    internal void LeaveApplication()
    {
        lock (_lock)
        {
            _hasLeft = true;
            if (_isWorking)
            {
                return;
            }
        }

        _completion.TrySetResult(_end);
    }

    /// <summary>Gets whether the work belongs to a window as it is open now.</summary>
    internal bool IsOf(Window window) => ReferenceEquals(Window, window) && !HasLeftWindow;

    /// <summary>The window has closed.</summary>
    internal void Leave()
    {
        HasLeftWindow = true;
        _timer.Stop();
        if (IsWorking)
        {
            Cancel();
        }
        else
        {
            _board.Remove(this);
        }
    }

    /// <summary>Shows the message, or takes it away.</summary>
    internal void UpdateToast()
    {
        var state = _state.Peek().State;
        var isWanted = !_board.HasList && !_isDismissed && !HasLeftWindow && Window.Application is not null && state switch
        {
            BackgroundTaskState.Failed => true,
            BackgroundTaskState.Done => _toast is not null,
            BackgroundTaskState.Canceled => false,
            _ => _isLong,
        };
        if (!isWanted)
        {
            CloseToast();
        }
        else if (_toast is null)
        {
            Toast? shown = null;
            shown = Toast.Show(Window, new TaskPanel(this) { Width = 300, Margin = new InsetsF64(0, 6), Left = () => OnToastLeft(shown) });
            shown.SetName(GetMessage);
            shown.StaysOpen = true;
            _toast = shown;
        }
        else
        {
            _toast.StaysOpen = state != BackgroundTaskState.Done;
        }
    }

    private void CloseToast()
    {
        // Forgotten first, so that it does not count as closed by the user.
        var toast = _toast;
        _toast = null;
        toast?.Close();
    }

    private static TaskCompletionSource<BackgroundTaskState> CreateCompletion() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets what a screen reader says: that it has begun, and how it has ended. It would say each step otherwise.</summary>
    private string GetMessage()
    {
        var strings = UIStrings.Of(Window);
        return _state.Value switch
        {
            (BackgroundTaskState.Done, _) => $"{Name}: {strings.TaskIsDone}",
            (BackgroundTaskState.Failed, { } error) => $"{Name}: {VisibleText.OfLines(error.Message)}",
            _ => Name,
        };
    }

    private void Report(double progress, bool hasDetail, string? detail)
    {
        lock (_lock)
        {
            if (!_isWorking)
            {
                // What the work has started, and has not waited for.
                return;
            }

            double? done = double.IsNaN(progress) ? null : Math.Clamp(progress, 0, 1);
            _said = (done, hasDetail ? detail : _said.Detail);
            _time.Add(ApplicationInfo.GetTime(_clock), done);
            _live.Set((done, _said.Detail, _time.Left));
        }
    }

    private void Begin()
    {
        lock (_lock)
        {
            (_isWorking, _said) = (true, default);
            _time.Clear();
            _live.Set(default);
        }

        (_isLong, _isDismissed) = (_toast is not null, false);
        _timer.Start();

        // Much of such work never waits, such as a loop that copies files, and would hold a thread of the pool for minutes.
        Work = Task.Factory.StartNew(RunAsync, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();
    }

    private async Task RunAsync()
    {
        var token = _cancel.Token;
        var (state, error) = (BackgroundTaskState.Done, default(Exception));
        try
        {
            await _work(this).ConfigureAwait(false);

            // Work that just returns when it was canceled has not done all.
            state = token.IsCancellationRequested ? BackgroundTaskState.Canceled : BackgroundTaskState.Done;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            state = BackgroundTaskState.Canceled;
        }
        catch (Exception exception)
        {
            (state, error) = (BackgroundTaskState.Failed, exception);
        }

        bool hasLeft;
        lock (_lock)
        {
            (_isWorking, _end, hasLeft) = (false, state, _hasLeft);
            if (state == BackgroundTaskState.Done)
            {
                _live.Set((1, null, null));
            }
            else
            {
                _live.Set((_said.Progress, _said.Detail, null));
            }
        }

        if (hasLeft)
        {
            _completion.TrySetResult(state);
            return;
        }

        try
        {
            _board.Application.Dispatcher.Post(static end => end.Task.End(end.State, end.Error), (Task: this, State: state, Error: error));
        }
        catch (InvalidOperationException)
        {
            // The app has ended without this work.
            _completion.TrySetResult(state);
        }
    }

    /// <summary>The work has ended.</summary>
    private void End(BackgroundTaskState state, Exception? error)
    {
        _timer.Stop();
        _state.Value = (state, error);
        if (state == BackgroundTaskState.Failed)
        {
            // The user hears of an error also after they have closed the message.
            _isDismissed = false;
        }

        UpdateToast();
        if (HasLeftWindow || Window.Application is null || (state != BackgroundTaskState.Failed && !_board.HasList))
        {
            _board.Remove(this);
        }

        _completion.TrySetResult(state);
    }

    private void OnToastLeft(Toast? toast)
    {
        if (toast is null || !ReferenceEquals(toast, _toast))
        {
            return;
        }

        // The user has closed it.
        (_toast, _isDismissed) = (null, true);
        if (_state.Peek().State == BackgroundTaskState.Failed)
        {
            _board.Remove(this);
        }
    }
}
