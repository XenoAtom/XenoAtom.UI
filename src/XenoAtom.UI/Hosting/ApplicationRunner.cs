// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>
/// Runs an application on one thread, together with its window system. This is for tests, for a system where a second thread is too much, and for a
/// program with a loop of its own. Others call <c>Application.Run</c>.
/// </summary>
/// <remarks>
/// It always starts the application. A program that wants only one process, see <see cref="ApplicationInfo"/>, calls <see cref="IWindowPlatform.GivesStartAway"/> itself before it creates a runner, and ends
/// when another process has taken the start. <c>Application.Run</c> does this.
/// </remarks>
public sealed class ApplicationRunner : IDisposable
{
    private readonly IWindowPlatform _platform;
    private readonly WindowLoop _windows;
    private readonly UILoop _ui;
    private bool _isDisposed;

    /// <summary>Starts an application and creates its first window.</summary>
    /// <param name="platform">The window system. It is disposed together with the runner.</param>
    /// <param name="create">Creates the first window.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ApplicationRunner(IWindowPlatform platform, Func<Window> create) : this(platform, new ApplicationInfo(), create)
    {
    }

    /// <summary>Starts an application that says something about itself, and creates its first window.</summary>
    /// <param name="platform">The window system. It is disposed together with the runner.</param>
    /// <param name="info">What the application says about itself.</param>
    /// <param name="create">Creates the first window.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The system knows the application by another id, or the first window needs what the platform cannot do.</exception>
    public ApplicationRunner(IWindowPlatform platform, ApplicationInfo info, Func<Window> create)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(create);
        _platform = platform;
        _windows = new WindowLoop(platform, info);
        _ui = new UILoop(_windows, create);
        _windows.SingleThreadLoop = _ui;
        try
        {
            _windows.Start();
            _ui.Open();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Gets whether the application goes on. It ends with its last window.</summary>
    public bool IsRunning => !_ui.IsDone;

    /// <summary>
    /// Gets whether the next <see cref="Turn()"/> has something to do although nothing happens, such as a frame for a value that has changed at the end of
    /// the last one.
    /// </summary>
    public bool HasWork => _ui.HasWork() || _windows.HasWork();

    /// <summary>Does all that is there to do, and returns.</summary>
    /// <remarks>An exception of the application comes out of this method, unless <see cref="Application.Failed"/> has a method.</remarks>
    /// <exception cref="ObjectDisposedException">The runner is disposed.</exception>
    public void Turn() => Turn(mayBlock: false);

    /// <summary>Runs the application until it ends.</summary>
    /// <exception cref="ObjectDisposedException">The runner is disposed.</exception>
    public void Run()
    {
        Turn();
        while (IsRunning)
        {
            Turn(mayBlock: !HasWork);
        }
    }

    /// <summary>Ends the application and closes its windows.</summary>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        try
        {
            _ui.Leave();
        }
        finally
        {
            try
            {
                _ui.Close();
            }
            finally
            {
                _windows.CloseAll();
                _ui.Dispose();
                _platform.Dispose();
            }
        }
    }

    private void Turn(bool mayBlock)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        _platform.Wait(mayBlock);

        // Requests of the application first, so that a new window tells its size, then the application, then what it wants to show.
        _windows.Turn();
        _ui.Turn();
        _windows.Turn();
        if (_ui.IsDone)
        {
            _ui.ThrowIfFailed();
        }
    }
}
