// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.ExceptionServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Testing;

/// <summary>
/// Runs an application as <see cref="Application.Run(IWindowPlatform, ApplicationInfo, Func{Window})"/> does, but the test is the UI thread. The window
/// thread sleeps between two turns, so a test can look at everything.
/// </summary>
internal sealed class TwoThreadRunner : ITestRunner
{
    // A computer can be busy, but not that long.
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(60);

    private readonly TestPlatform _platform;
    private readonly WindowLoop _windows;
    private readonly UILoop _ui;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _hasStarted = new();
    private volatile ExceptionDispatchInfo? _failure;
    private bool _isFailureTold;

    public TwoThreadRunner(TestPlatform platform, ApplicationInfo info, Func<Window> create)
    {
        _platform = platform;
        _windows = new WindowLoop(platform, info);
        _ui = new UILoop(_windows, create);
        platform.Rests = _ui.SignalWork;
        _thread = new Thread(RunWindows) { Name = "XenoAtom.UI.Testing windows", IsBackground = true };
        _thread.Start();
        try
        {
            _hasStarted.Wait();
            ThrowIfFailed();
            _ui.Open();
        }
        catch
        {
            _isFailureTold = true;
            Dispose();
            throw;
        }
    }

    // As in Application.Run, the application ends with its window system.
    public bool IsRunning => !_ui.IsDone && !_isFailureTold;

    public bool HasFailed => _failure is not null && !_isFailureTold;

    // The window thread posts before it rests. So when it rests, all that it has posted is seen after it.
    public bool HasWork => (!IsRestless && !_platform.IsResting) || _ui.HasWork() || IsSignaled();

    /// <summary>
    /// Gets or sets whether a turn ends as soon as the test has nothing to do, while the window thread still works. Then both work at the same time, as in a
    /// real application, and what a test sees depends on the moment.
    /// </summary>
    public bool IsRestless { get; set; }

    public long AllocatedByWindowThread => _platform.AllocatedByItsThread;

    public void Turn()
    {
        // The test can have moved the clock, so that a frame is due.
        _platform.LookAgain();
        ThrowIfFailed();
        _ui.WaitForSignal(TimeSpan.Zero);
        _ui.Turn();

        // While the window thread works, this thread sleeps, but it goes on as soon as there is something for it: the two work at the same time. After the
        // last window there is no other turn, so this one waits until all is done.
        while (!IsRestless && !_platform.IsResting && (!_ui.HasWork() || _ui.IsDone))
        {
            if (!_ui.WaitForSignal(s_patience))
            {
                throw new TestFailedException(string.Create(CultureInfo.InvariantCulture, $"The window thread still works after {s_patience.TotalSeconds} seconds. Does it wait for something that only the application can do?"));
            }

            if (!_ui.IsDone)
            {
                _ui.SignalWork();
                break;
            }
        }

        ThrowIfFailed();
        if (_ui.IsDone)
        {
            _ui.ThrowIfFailed();
        }
    }

    public void Wake() => _ui.SignalWork();

    public void WaitForWork(TimeSpan timeout)
    {
        // Tests that run in parallel can hold all threads of the pool, and wait here for work that needs one. For a thread that waits for a task, the pool begins another one at once.
        var isSignaled = Thread.CurrentThread.IsThreadPoolThread
            ? Task.Factory.StartNew(() => _ui.WaitForSignal(timeout), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).GetAwaiter().GetResult()
            : _ui.WaitForSignal(timeout);
        if (isSignaled)
        {
            _ui.SignalWork();
        }
    }

    public void Dispose()
    {
        try
        {
            _ui.Leave();
        }
        finally
        {
            _ui.Close();
            _windows.End();
            if (!_thread.Join(s_patience))
            {
                throw new TestFailedException("The window thread does not end.");
            }

            _ui.Dispose();
            _hasStarted.Dispose();
        }

        ThrowIfFailed();
    }

    /// <summary>Gets whether something is posted, and leaves it for the next turn.</summary>
    private bool IsSignaled()
    {
        if (!_ui.WaitForSignal(TimeSpan.Zero))
        {
            return false;
        }

        _ui.SignalWork();
        return true;
    }

    private void ThrowIfFailed()
    {
        if (_failure is { } failure && !_isFailureTold)
        {
            // The next one would be the same.
            _isFailureTold = true;
            failure.Throw();
        }
    }

    private void RunWindows()
    {
        try
        {
            try
            {
                _windows.Start();
                _hasStarted.Set();
                _windows.Run();
            }
            finally
            {
                _windows.CloseAll();
                _platform.Dispose();
            }
        }
        catch (Exception exception)
        {
            _failure = ExceptionDispatchInfo.Capture(exception);
        }
        finally
        {
            _platform.End();
            _hasStarted.Set();
            _ui.SignalWork();
        }
    }
}
