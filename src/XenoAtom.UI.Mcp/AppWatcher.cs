// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp.Agents;

namespace XenoAtom.UI.Mcp;

/// <summary>
/// Hears when something in an application is different, for one reader. The end of a turn is not enough: a question of a reader is a turn too, so two readers would
/// wake each other without an end. So it compares a few numbers there, which allocates nothing, and nothing runs while the application rests.
/// </summary>
internal sealed class AppWatcher(Application application, WatchRequest request) : IThreadPoolWorkItem
{
    /// <summary>What to say when the work has no input, such as what follows an <see langword="await"/>.</summary>
    public const string UnknownWork = "code without an input, such as after an await";

    // The clock of a test stands still, and a thread hangs in real time.
    private static readonly TimeSpan s_longWork = TimeSpan.FromSeconds(1);

    private readonly Lock _lock = new();
    private TaskCompletionSource? _waiting;
    private bool _isSignaled;
    private bool _hasChange;
    private bool _hasEnded;
    private (string Text, TimeSpan Time)? _hanging;

    // Only on the UI thread.
    private ChangeLog? _changes;
    private FrameLog? _frames;
    private int _stamp;

    // Counts what the UI thread has begun, so that a guard knows whether it still works on the same.
    private int _begun;
    private int _isGuarded;

    /// <summary>Gets what the UI thread works on for a long time, or <see langword="null"/>.</summary>
    public (string Text, TimeSpan Time)? Hanging
    {
        get
        {
            lock (_lock)
            {
                return _hanging;
            }
        }
    }

    /// <summary>Gets or sets what ends a question to the UI thread when this is found hanging.</summary>
    public CancellationTokenSource? Asking
    {
        get;
        set
        {
            lock (_lock)
            {
                field = value;
            }
        }
    }

    /// <summary>Begins to listen, on the UI thread.</summary>
    public void Start()
    {
        var inspector = AppInspector.Get(application);
        (_changes, _frames) = (inspector.Changes, inspector.Frames);
        application.TurnEnded += OnTurnEnded;
        application.Ended += OnEnded;
        AgentDesk.Get(application).Changed += OnOtherChange;
        _changes.WorkBegan += OnWorkBegan;
        if (request.HasFrames)
        {
            _frames.FrameDrawn += OnOtherChange;
        }
    }

    /// <summary>Stops listening. It can come without a start, and twice.</summary>
    public void Stop()
    {
        application.TurnEnded -= OnTurnEnded;
        application.Ended -= OnEnded;
        AgentDesk.Get(application).Changed -= OnOtherChange;
        _changes?.WorkBegan -= OnWorkBegan;
        _frames?.FrameDrawn -= OnOtherChange;
    }

    /// <summary>Reads the state on the UI thread.</summary>
    public AppState Read(AppInspector inspector)
    {
        // The next turn that has another stamp comes after this look.
        _stamp = GetStamp();
        lock (_lock)
        {
            _hasChange = false;
        }

        var windows = new List<WindowInfo>();
        string? pointer = null;
        foreach (var window in application.Windows)
        {
            var focus = window.FocusedVisual is { } focused ? inspector.GetNode(focused).ToString() : null;
            windows.Add(new WindowInfo(inspector.GetNode(window).ToString(), window.SceneNumber, window.Size.Width, window.Size.Height, window.Scale, window.IsActive, focus));
            if (request.HasPointer && window.HoveredVisual is { } hovered)
            {
                // What is in a secret is told of nobody.
                pointer = inspector.GetNode(Secrets.Find(hovered) ?? hovered).ToString();
            }
        }

        return new AppState(windows, inspector.Changes.LastNumber, MessageLog.Get(application).Total, PointerTarget: pointer);
    }

    /// <summary>Waits until something is different, or was since the last wait.</summary>
    /// <exception cref="XenoAtom.JsonRpc.JsonRpcException">The application has ended.</exception>
    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        Task waiting;
        lock (_lock)
        {
            if (!_isSignaled && !_hasEnded)
            {
                _waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                waiting = _waiting.Task;
            }
            else
            {
                waiting = Task.CompletedTask;
            }

            _isSignaled = false;
        }

        await waiting.WaitAsync(cancellationToken).ConfigureAwait(false);
        lock (_lock)
        {
            _isSignaled = false;
        }
    }

    /// <summary>Gets whether the UI thread has changed something since the last call.</summary>
    public bool TakeChange()
    {
        lock (_lock)
        {
            var hasChange = _hasChange || _hasEnded;
            _hasChange = false;
            return hasChange;
        }
    }

    /// <summary>Says that something is different.</summary>
    public void TellChange() => Signal(isChange: true);

    private void Signal(bool isChange)
    {
        TaskCompletionSource? waiting;
        lock (_lock)
        {
            _hasChange |= isChange;
            _isSignaled = true;
            (waiting, _waiting) = (_waiting, null);
        }

        waiting?.TrySetResult();
    }

    private void OnTurnEnded()
    {
        var stamp = GetStamp();
        bool wasHanging;
        lock (_lock)
        {
            wasHanging = _hanging is not null;
            _hanging = null;
        }

        if (stamp != _stamp || wasHanging)
        {
            _stamp = stamp;
            TellChange();
        }
    }

    private void OnEnded()
    {
        lock (_lock)
        {
            _hasEnded = true;
        }

        TellChange();
    }

    // The UI thread has nothing to do with it, and can rest.
    private void OnOtherChange() => Signal(isChange: false);

    /// <summary>Gets a number that is another one when the state is. The hash of an object is in its header, so it needs no memory.</summary>
    private int GetStamp()
    {
        var hash = new HashCode();
        var windows = application.Windows;
        for (var i = 0; i < windows.Count; i++)
        {
            var window = windows[i];
            hash.Add(window.Number);
            hash.Add(window.SceneNumber);
            hash.Add(window.IsActive);
            hash.Add(window.Size.Width);
            hash.Add(window.Size.Height);
            hash.Add(window.Scale);
            hash.Add(RuntimeHelpers.GetHashCode(window.FocusedVisual));
            hash.Add(request.HasPointer ? RuntimeHelpers.GetHashCode(window.HoveredVisual) : 0);
        }

        hash.Add(_changes?.LastNumber ?? 0);
        hash.Add(MessageLog.Get(application).Total);
        return hash.ToHashCode();
    }

    private void OnWorkBegan()
    {
        Interlocked.Increment(ref _begun);
        if (Interlocked.Exchange(ref _isGuarded, 1) == 0)
        {
            ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
        }
    }

    void IThreadPoolWorkItem.Execute() => _ = GuardAsync();

    /// <summary>Looks from time to time whether the UI thread comes back, and ends when it has.</summary>
    private async Task GuardAsync()
    {
        while (true)
        {
            var begun = Volatile.Read(ref _begun);
            await Task.Delay(s_longWork).ConfigureAwait(false);
            var activity = application.Changes?.GetActivity();
            if (activity is null)
            {
                Volatile.Write(ref _isGuarded, 0);

                // Something can have begun in between, and found a guard that was about to leave.
                if (application.Changes?.GetActivity() is null || Interlocked.Exchange(ref _isGuarded, 1) != 0)
                {
                    return;
                }
            }
            else if (begun == Volatile.Read(ref _begun))
            {
                var isNew = false;
                lock (_lock)
                {
                    // When it still works now, the end of the turn comes after this and takes it back.
                    if (application.Changes?.GetActivity() is var (text, time))
                    {
                        isNew = _hanging is null;
                        _hanging = (text, time > s_longWork ? time : s_longWork);

                        // Who asks goes on in another thread, and not in this lock.
                        _ = Asking?.CancelAsync();
                    }
                }

                if (isNew)
                {
                    TellChange();
                }
            }
        }
    }
}
