// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Hosting;

/// <summary>The work of the window thread: events of the system, and frames. It waits until there is one of them.</summary>
internal sealed class WindowLoop(IWindowPlatform platform, ApplicationInfo info) : IPlatformSink
{
    private readonly Lock _lock = new();
    private readonly List<WindowView> _views = [];

    /// <summary>Gets whether a button of the pointer is down in a window, on the window thread.</summary>
    public bool HasButtonDown => _views.Exists(static view => view.HasButtonDown);

    // Who waits until a window shows its newest scene. Only the window thread uses it.
    private readonly List<(WindowView View, Action Tell)> _awaited = [];
    private List<Action> _posted = [];
    private List<Action> _running = [];
    private volatile bool _hasPosted;
    private volatile int _singleThreadTurnThreadId;
    private bool _isResponding = true;
    private bool _isStarted;
    private volatile bool _isDone;
    private int _lastNumber;
    private SceneHost? _scenes;

    public IWindowPlatform Platform => platform;

    /// <summary>Gets what the platform can do. It is known after <see cref="Start"/>, and the UI thread reads it too.</summary>
    public PlatformFeatures Features { get; private set; }

    public ApplicationInfo Application => info;

    public AppIdentity? Identity { get; private set; }

    /// <summary>Gets the settings of the system that were known before the application runs.</summary>
    public SystemSettings FirstSettings { get; private set; }

    public TimeProvider TimeProvider => info.TimeProvider;

    /// <summary>Gets or sets the work of the UI thread.</summary>
    public UILoop UI { get; set; } = null!;

    /// <summary>Gets or sets the UI thread's work, when it is done on the window thread too.</summary>
    public UILoop? SingleThreadLoop { get; set; }

    /// <summary>Gets whether the calling thread is currently running a single-threaded turn.</summary>
    public bool IsInSingleThreadTurn => _singleThreadTurnThreadId != 0 && _singleThreadTurnThreadId == Environment.CurrentManagedThreadId;

    /// <summary>Wakes the platform, unless the calling thread is in the middle of a single-threaded turn that will check for remaining work at its end.</summary>
    public void WakePlatform()
    {
        if (!IsInSingleThreadTurn)
        {
            platform.Wake();
        }
    }

    /// <summary>Runs one single-threaded turn: window work, UI work, and window work again, waking the platform only if more work remains.</summary>
    /// <returns>Whether more work remains for the next turn.</returns>
    public bool RunSingleThreadTurn()
    {
        if (IsInSingleThreadTurn || SingleThreadLoop!.IsInTurn)
        {
            return false;
        }

        _singleThreadTurnThreadId = Environment.CurrentManagedThreadId;
        try
        {
            Turn();
            SingleThreadLoop.Turn();
            Turn();
        }
        finally
        {
            _singleThreadTurnThreadId = 0;
        }

        var hasWork = SingleThreadLoop.HasWork() || HasWork();
        if (hasWork)
        {
            platform.Wake();
        }

        return hasWork;
    }

    /// <summary>Gets or sets the window that keeps a move of the pointer until its next frame, or <see langword="null"/>. Whatever else the user does comes after this move.</summary>
    public WindowView? Holder { get; set; }

    /// <summary>Gets what waits until something is true, but not longer than a time. A test with a clock of its own has another one.</summary>
    internal Action<Func<bool>, TimeSpan>? Waiting { get; init; }

    /// <summary>Gets or sets what a tool does in the windows, or <see langword="null"/>. Only the window thread uses it.</summary>
    public WindowTool? Tool { get; set; }

    /// <summary>Gets or sets what draws the views of engines, or <see langword="null"/> when there was none yet. The first view sets it on the UI thread.</summary>
    public SceneHost? Scenes
    {
        get => Volatile.Read(ref _scenes);
        set => Volatile.Write(ref _scenes, value);
    }

    public bool IsDone => _isDone;

    /// <summary>Starts the window system, before the application runs.</summary>
    /// <exception cref="InvalidOperationException">The system knows the application by another id.</exception>
    public void Start()
    {
        platform.Start(this);
        _isStarted = true;
        Features = platform.Features;
        Identity = platform.Identity;
        if (Identity is { AppId: var id })
        {
            if (Application.AppId is { } own && own != id)
            {
                throw new InvalidOperationException($"The application says that its id is \"{own}\", but the system knows it as \"{id}\".");
            }

            info = info with { AppId = id };
        }
    }

    /// <summary>Runs something on the window thread. Any thread can call it.</summary>
    public void Post(Action action)
    {
        lock (_lock)
        {
            _posted.Add(action);
            _hasPosted = true;
        }

        WakePlatform();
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
        CheckResponding();
        for (var i = 0; i < _views.Count; i++)
        {
            _views[i].Draw();
        }

        Scenes?.Turn();

        for (var i = _awaited.Count - 1; i >= 0; i--)
        {
            if (_awaited[i] is var (view, tell) && !view.HasUnseen)
            {
                _awaited.RemoveAt(i);
                tell();
            }
        }
    }

    /// <summary>
    /// Runs something as soon as a window shows all that the UI thread has given to it until now, or nobody can see the window. The pointer is over what is shown, so what it does
    /// after this goes to the newest scene. Only the window thread calls it, in what was posted: the frame comes after that.
    /// </summary>
    public void TellWhenShown(WindowView view, Action tell) => _awaited.Add((view, tell));

    /// <summary>Gets whether a window has to be drawn although nothing happens.</summary>
    public bool HasWork()
    {
        if (_hasPosted)
        {
            return true;
        }

        foreach (var view in _views)
        {
            if (view.NeedsFrame)
            {
                return true;
            }
        }

        return false;
    }

    public void Add(WindowView view)
    {
        _views.Add(view);
        if (!_isResponding)
        {
            view.SetResponding(false);
        }
    }

    /// <summary>Gives a window its number. The UI thread calls it.</summary>
    public int TakeNumber() => ++_lastNumber;

    /// <summary>Finds the view of a window of the platform.</summary>
    public WindowView? Find(IPlatformWindow window)
    {
        foreach (var view in _views)
        {
            if (view.IsOf(window))
            {
                return view;
            }
        }

        return null;
    }

    public void Remove(WindowView view) => _views.Remove(view);

    /// <summary>Finds a window by its <see cref="WindowView.Number"/>, or <see langword="null"/> when it has closed.</summary>
    public WindowView? Find(int number) => _views.Find(view => view.Number == number);

    /// <summary>Finds which window the system would give the pointer to: a popup with a window of its own lies over its window.</summary>
    /// <param name="root">The window that is no popup.</param>
    /// <param name="position">The place in it.</param>
    /// <returns>The window, and the place in this one.</returns>
    public (WindowView View, PointF64 Position) FindPointerView(WindowView root, PointF64 position)
    {
        for (var i = _views.Count - 1; i >= 0; i--)
        {
            if (_views[i].Popup is not null && _views[i].GetPlace() is var (other, place) && ReferenceEquals(other, root)
                && new PointF64(position.X - place.X, position.Y - place.Y) is var inPopup && _views[i].IsOver(inPopup) && _views[i].Scenes.Shown.HitTest(inPopup) != 0)
            {
                return (_views[i], inPopup);
            }
        }

        return (root, position);
    }

    /// <summary>Draws a window and its popups again, because a tool shows something else in them.</summary>
    public void DrawAgain(WindowView root)
    {
        foreach (var view in _views)
        {
            if (ReferenceEquals(view.GetPlace().Root, root))
            {
                view.DrawAgain();
            }
        }
    }

    /// <summary>Finds what is at a place in the popups of one window, the one on top first. Around what a popup shows is room for its shadow, and there the next one counts.</summary>
    /// <param name="view">The window, or a popup of it.</param>
    /// <param name="position">The place in it.</param>
    /// <param name="isFinger">Whether a finger is there.</param>
    /// <returns>The number of the visual, or 0.</returns>
    public int HitTestPopups(WindowView view, PointF64 position, bool isFinger)
    {
        var (root, origin) = view.GetPlace();
        for (var i = _views.Count - 1; i >= 0; i--)
        {
            if (_views[i].Popup is not null && _views[i].GetPlace() is var (otherRoot, place) && ReferenceEquals(otherRoot, root)
                && new PointF64(origin.X + position.X - place.X, origin.Y + position.Y - place.Y) is var inPopup && _views[i].IsOver(inPopup)
                && _views[i].Scenes.Shown.HitTest(inPopup, isFinger) is not 0 and var target)
            {
                return target;
            }
        }

        return 0;
    }

    /// <summary>
    /// Gets whether something moves in a window that shows frames, and will arrive. Nobody knows this yet of a scene that no frame had. Only the window thread uses it.
    /// </summary>
    public bool IsMoving => _views.Exists(static view => view.CanShowFrames && (view.Scenes.HasNew || view is { IsMoving: true, OnlyRepeats: false }));

    /// <summary>The end on the window thread, also after an exception.</summary>
    public void CloseAll()
    {
        while (_views.Count > 0)
        {
            _views[^1].Destroy();
        }

        Scenes?.CloseAll();
    }

    void IPlatformSink.Stopping() => UI.RequestShutdown();

    void IPlatformSink.SettingsChanged(in SystemSettings settings)
    {
        if (!_isStarted)
        {
            FirstSettings = settings;
            return;
        }

        var copy = settings;
        UI.Post(() => UI.Application?.ChangeSettings(copy));
    }

    void IPlatformSink.Activated(in ActivationRequest request)
    {
        // It can come before the application is there. It runs then after the first window has opened.
        var copy = request;
        UI.Post(() => UI.Application?.Open(copy));
    }

    void IPlatformSink.Post(Action<Application> action) => UI.PostWithApplication(action);

    bool IPlatformSink.Turn()
    {
        if (SingleThreadLoop is not null)
        {
            return RunSingleThreadTurn();
        }

        Turn();
        return HasWork();
    }

    private void CheckResponding()
    {
        if (SingleThreadLoop is null && UI.CheckIsLate() == _isResponding)
        {
            _isResponding = !_isResponding;
            foreach (var view in _views)
            {
                view.SetResponding(_isResponding);
            }
        }
    }

    private void RunPosted()
    {
        lock (_lock)
        {
            _hasPosted = false;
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
