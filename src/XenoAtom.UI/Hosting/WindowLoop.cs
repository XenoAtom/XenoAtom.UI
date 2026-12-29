// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>The work of the window thread: events of the system, and frames. It waits until there is one of them.</summary>
internal sealed class WindowLoop(IWindowPlatform platform)
{
    private readonly Lock _lock = new();
    private readonly List<WindowView> _views = [];
    private List<Action> _posted = [];
    private List<Action> _running = [];
    private volatile bool _isDone;

    public IWindowPlatform Platform => platform;

    /// <summary>Gets or sets the UI thread's work, when it is done on the window thread too.</summary>
    public UILoop? SingleThreadLoop { get; set; }

    public bool IsDone => _isDone;

    /// <summary>Runs something on the window thread. Any thread can call it.</summary>
    public void Post(Action action)
    {
        lock (_lock)
        {
            _posted.Add(action);
        }

        platform.Wake();
    }

    /// <summary>Makes <see cref="Run"/> return. Any thread can call it.</summary>
    public void End()
    {
        _isDone = true;
        platform.Wake();
    }

    public void Run()
    {
        while (!_isDone)
        {
            platform.Wait(mayBlock: !HasWork());
            Turn();
        }
    }

    /// <summary>Does what is there to do, without waiting.</summary>
    public void Turn()
    {
        RunPosted();
        for (var i = 0; i < _views.Count; i++)
        {
            _views[i].Draw();
        }
    }

    /// <summary>Gets whether a window has to be drawn although nothing happens.</summary>
    public bool HasWork()
    {
        foreach (var view in _views)
        {
            if (view.NeedsFrame)
            {
                return true;
            }
        }

        return false;
    }

    public void Add(WindowView view) => _views.Add(view);

    public void Remove(WindowView view) => _views.Remove(view);

    /// <summary>The end on the window thread, also after an exception.</summary>
    public void CloseAll()
    {
        while (_views.Count > 0)
        {
            _views[^1].Destroy();
        }
    }

    private void RunPosted()
    {
        lock (_lock)
        {
            if (_posted.Count == 0)
            {
                return;
            }

            (_running, _posted) = (_posted, _running);
        }

        try
        {
            foreach (var action in _running)
            {
                action();
            }
        }
        finally
        {
            _running.Clear();
        }
    }
}
