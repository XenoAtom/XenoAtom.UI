// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Tests;

/// <summary>An application with a real UI thread. The thread of the test is the window thread, and the test moves the clock.</summary>
internal sealed class ThreadedRun : IDisposable
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(20);

    private readonly ScriptedPlatform _platform = new();
    private readonly ManualResetEventSlim _isAsleep = new();
    private readonly ManualResetEventSlim _canGoOn = new();
    private readonly WindowLoop _windows;
    private readonly UILoop _ui;
    private readonly Thread _thread;

    public ThreadedRun(Func<Window> create)
    {
        _windows = new WindowLoop(_platform, new ApplicationInfo { TimeProvider = Time });
        _ui = new UILoop(_windows, create);
        _windows.Start();
        _thread = new Thread(_ui.RunThread) { IsBackground = true };
        _thread.Start();
        Until(() => _platform.Windows is [{ Frames.Count: > 0 }]);
        Run(static () => { });
    }

    public ManualTime Time { get; } = new();

    public ScriptedWindow Window => _platform.Windows[0];

    public IPlatformSink Sink => _platform.Sink;

    /// <summary>Runs something on the UI thread, and then all frames that came of it until now.</summary>
    public void Run(Action action)
    {
        // The second one runs in a turn after the one that has made the scene.
        Post(action);
        Post(static () => { });
        Turn();
    }

    /// <summary>Lets a handler of the application sleep until <see cref="WakeUp"/>.</summary>
    public void FallAsleep()
    {
        _isAsleep.Reset();
        _canGoOn.Reset();
        _ui.Post(() =>
        {
            _isAsleep.Set();
            _canGoOn.Wait(s_timeout);
        });
        Assert.IsTrue(_isAsleep.Wait(s_timeout));
        Turn();
    }

    public void WakeUp()
    {
        _canGoOn.Set();
        Run(static () => { });
    }

    /// <summary>Does the work of the window thread, until it would wait.</summary>
    public void Turn()
    {
        do
        {
            _windows.Turn();
        }
        while (_windows.HasWork());
    }

    public void Until(Func<bool> condition) => Assert.IsTrue(SpinWait.SpinUntil(() =>
    {
        _windows.Turn();
        return condition();
    }, s_timeout));

    public void Dispose()
    {
        _canGoOn.Set();
        _platform.Sink.Stopping();
        SpinWait.SpinUntil(() =>
        {
            _windows.Turn();
            return _windows.IsDone;
        }, s_timeout);
        _thread.Join(s_timeout);
        _windows.CloseAll();
        _ui.Dispose();
        _isAsleep.Dispose();
        _canGoOn.Dispose();
    }

    private void Post(Action action)
    {
        var isDone = false;
        _ui.Post(() =>
        {
            action();
            Volatile.Write(ref isDone, true);
        });
        Until(() => Volatile.Read(ref isDone));
    }
}
