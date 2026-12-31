// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tasks;

/// <summary>What a window has to do with its tasks: it asks before it closes, and its button in the task bar shows how far they are.</summary>
internal sealed class WindowTasks : Run
{
    private readonly TaskBoard _board;
    private readonly Window _window;

    // The window of the system in whose button they are.
    private Window? _root;
    private bool _hasClosed;

    public WindowTasks(TaskBoard board, Window window)
    {
        (_board, _window) = (board, window);
        window.Closing += OnClosing;
        window.Closed += OnClosed;

        // Also while the window is minimized: this is when the user looks at the task bar.
        board.Application.Queue.Enqueue(this);
    }

    /// <inheritdoc/>
    public override int Order => Phase.Record.GetOrder(0);

    /// <inheritdoc/>
    public override string ToString() => $"Progress of {_window}";

    /// <inheritdoc/>
    protected override void Execute()
    {
        var root = _window.SystemWindow ?? _window;
        if (_root is not null && !ReferenceEquals(_root, root))
        {
            // The window has gone from an area to the screen, or back.
            Show(_root);
        }

        _root = root;
        Show(root);
    }

    /// <summary>The tasks of the window do not count any more for the window around it.</summary>
    public void ShowOthers()
    {
        if (_root is not null && !ReferenceEquals(_root, _window))
        {
            Show(_root);
        }
    }

    private void Show(Window root) => root.View?.SetProgress(GetProgress(root));

    /// <summary>Gets how far all tasks in a window of the system are, also those of the windows in its areas.</summary>
    private WindowProgress GetProgress(Window root)
    {
        var (working, known, failed, sum) = (0, 0, 0, 0.0);
        foreach (var task in _board.All)
        {
            if (task.HasLeftWindow || !ReferenceEquals(task.Window.SystemWindow ?? task.Window, root))
            {
                continue;
            }

            switch (task.State)
            {
                case BackgroundTaskState.Failed:
                    failed++;
                    break;
                case BackgroundTaskState.Running or BackgroundTaskState.Canceling:
                    working++;
                    if (task.Progress is { } progress)
                    {
                        known++;
                        sum += progress;
                    }

                    break;
            }
        }

        // The bar is as wide as a button, so a hundredth is enough.
        var value = known == 0 ? 0 : Math.Round(sum / working, 2);
        var kind = failed > 0 ? WindowProgressKind.Failed : known > 0 ? WindowProgressKind.Known : working > 0 ? WindowProgressKind.Unknown : WindowProgressKind.None;
        return new WindowProgress(kind, kind == WindowProgressKind.Failed && known == 0 ? 1 : value);
    }

    /// <inheritdoc/>
    protected override void OnInvalidated(in RunInvalidation invalidation) => _board.Application.Queue.Enqueue(this, invalidation);

    private async ValueTask OnClosing(WindowClosingEvent e)
    {
        // The app can start more while the user thinks. Or it closes the window itself, and what begins after that is asked about by another one of this kind.
        while (!_hasClosed && _board.GetWorking(_window) is { Count: > 0 } tasks)
        {
            var strings = UIStrings.Of(_window);
            var ends = Task.WhenAll(tasks.Select(static task => task.Completion));
            var stop = new DialogButton(strings.StopAndClose) { IsDangerous = true };
            var goOn = new DialogButton(strings.KeepRunning) { IsSafe = true };
            var dialog = new Dialog(tasks.Count == 1 ? strings.GetRunningTask(tasks[0].Name) : UIText.FillCount(strings.GetRunningTasks(tasks.Count), tasks.Count), null, stop, goOn);
            var answer = dialog.ShowAsync(_window);
            await Task.WhenAny(answer, ends).ConfigureAwait(true);
            if (!answer.IsCompleted)
            {
                dialog.Close();
                if (Array.Exists(await ends.ConfigureAwait(true), static state => state == BackgroundTaskState.Failed))
                {
                    // The user has to hear of the error first.
                    e.IsCanceled = true;
                    return;
                }

                continue;
            }

            if (await answer.ConfigureAwait(true) != stop)
            {
                e.IsCanceled = true;
                return;
            }

            var works = tasks.Select(static task => task.Work).ToArray();
            foreach (var task in tasks)
            {
                task.Cancel();
            }

            try
            {
                await ends.WaitAsync(TaskBoard.Patience, _board.Application.TimeProvider).ConfigureAwait(true);
            }
            catch (TimeoutException)
            {
                // Work that does not listen cannot hold the window, and then the application neither.
                // The user can have started one of them again meanwhile, and that is other work.
                for (var i = 0; i < works.Length; i++)
                {
                    tasks[i].HadItsTime |= ReferenceEquals(tasks[i].Work, works[i]);
                }

                return;
            }
        }
    }

    // One in an area that is in no window leaves nothing when it closes, so the board has not heard of it.
    private void OnClosed(object? sender, EventArgs e) => _board.Forget(_window);

    /// <summary>The window has closed.</summary>
    public new void Dispose()
    {
        base.Dispose();
        _hasClosed = true;
        _window.Closing -= OnClosing;
        _window.Closed -= OnClosed;
    }
}
