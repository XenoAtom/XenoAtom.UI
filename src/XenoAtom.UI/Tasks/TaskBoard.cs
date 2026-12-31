// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Tasks;

/// <summary>All tasks of an application. One without a task has no such object.</summary>
internal sealed class TaskBoard
{
    // How long the end of the application, or of a window, waits for work that was canceled.
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private readonly Dictionary<Window, WindowTasks> _windows = [];
    private int _lists;

    private TaskBoard(Application application)
    {
        Application = application;
        application.Leaving += OnLeaving;
        application.Ended += OnEnded;
    }

    public Application Application { get; }

    /// <summary>Gets the tasks that run, those that have failed, and those that a <see cref="Controls.TaskList"/> still shows.</summary>
    public BindableList<BackgroundTask> All { get; } = [];

    /// <summary>Gets whether a list shows the tasks, so that they need no messages.</summary>
    public bool HasList => _lists > 0;

    public static TaskBoard Get(Application application)
    {
        if (application.Tasks is not TaskBoard board)
        {
            application.Tasks = board = new TaskBoard(application);
        }

        return board;
    }

    public void Add(BackgroundTask task)
    {
        if (!All.Contains(task))
        {
            All.Add(task);
        }

        // A window that closes takes the keyboard from a field, and the app can write what is in it then. This work goes on to its end, and nobody asks for this window any more.
        if (!task.Window.IsClosing && !_windows.ContainsKey(task.Window))
        {
            _windows.Add(task.Window, new WindowTasks(this, task.Window));
        }
    }

    public void Remove(BackgroundTask task) => All.Remove(task);

    /// <summary>A list has come, or has gone.</summary>
    /// <param name="change">1 or -1.</param>
    public void ChangeLists(int change)
    {
        _lists += change;

        // The messages come and go after the layout in which the list does.
        Application.Dispatcher.Post(static board => board.UpdateToasts(), this);
    }

    /// <summary>Gets the tasks of a window that have not ended.</summary>
    public List<BackgroundTask> GetWorking(Window window)
    {
        var tasks = new List<BackgroundTask>();
        foreach (var task in All)
        {
            if (ReferenceEquals(task.Window, window) && task.IsWorking)
            {
                tasks.Add(task);
            }
        }

        return tasks;
    }

    private void UpdateToasts()
    {
        foreach (var task in All.ToArray())
        {
            if (!HasList && !task.IsWorking && task.State != BackgroundTaskState.Failed)
            {
                All.Remove(task);
            }

            task.UpdateToast();
        }
    }

    private void OnLeaving(Visual visual)
    {
        if (visual is not Window window)
        {
            return;
        }

        if (_windows.Remove(window, out var tasks))
        {
            tasks.Dispose();
        }

        foreach (var task in All.ToArray())
        {
            if (ReferenceEquals(task.Window, window))
            {
                task.Leave();
            }
        }
    }

    /// <summary>The application ends. Work that writes a file gets the time to end in order.</summary>
    private void OnEnded()
    {
        var works = new List<Task>();
        foreach (var task in All)
        {
            if (task.IsWorking)
            {
                task.CancelWork();
                task.LeaveApplication();
                if (!task.HadItsTime)
                {
                    works.Add(task.Work);
                }
            }
        }

        Task.WaitAll([.. works], Patience);
    }
}
