// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>
/// Runs an application on one thread, together with its window system. This is for tests, for a system where a second thread is too much, and for a
/// program with a loop of its own. Others call <c>Application.Run</c>.
/// </summary>
/// <remarks>
/// <para>
/// It always starts the application. A program that wants only one process, see <see cref="ApplicationInfo"/>, calls <see cref="IWindowPlatform.GivesStartAway"/> itself before it creates a runner, and ends
/// when another process has taken the start. <c>Application.Run</c> does this.
/// </para>
/// <para>
/// While a runner is alive, its reactive <see cref="Dispatcher"/> and synchronization context own the calling thread so <see langword="await"/> continuations and cross-thread posts return to it.
/// One runner can run on a thread at a time; dispose it to restore the thread's previous synchronization context and culture.
/// </para>
/// </remarks>
public sealed class ApplicationRunner : IDisposable
{
    private readonly IWindowPlatform _platform;
    private readonly WindowLoop _windows;
    private readonly UILoop _ui;
    private bool _isInWait;
    private bool _isDisposed;

    /// <summary>
    /// Starts an application without a first window, for a host that opens and closes windows itself. It runs until <see cref="Application.Shutdown"/> or <see cref="Dispose"/>.
    /// </summary>
    /// <param name="platform">The window system. It is disposed together with the runner.</param>
    /// <exception cref="ArgumentNullException"><paramref name="platform"/> is <see langword="null"/>.</exception>
    public ApplicationRunner(IWindowPlatform platform) : this(platform, new ApplicationInfo())
    {
    }

    /// <summary>
    /// Starts an application that says something about itself, without a first window, for a host that opens and closes windows itself.
    /// It runs until <see cref="Application.Shutdown"/> or <see cref="Dispose"/>.
    /// </summary>
    /// <param name="platform">The window system. It is disposed together with the runner.</param>
    /// <param name="info">What the application says about itself.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The system knows the application by another id.</exception>
    public ApplicationRunner(IWindowPlatform platform, ApplicationInfo info) : this(platform, info, create: null, hasCreate: false)
    {
    }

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
    public ApplicationRunner(IWindowPlatform platform, ApplicationInfo info, Func<Window> create) : this(platform, info, create, hasCreate: true)
    {
    }

    private ApplicationRunner(IWindowPlatform platform, ApplicationInfo info, Func<Window>? create, bool hasCreate)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(info);
        if (hasCreate)
        {
            ArgumentNullException.ThrowIfNull(create);
        }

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

    /// <summary>Gets the application.</summary>
    /// <exception cref="ObjectDisposedException">The runner is disposed.</exception>
    public Application Application
    {
        get
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            return _ui.Application!;
        }
    }

    /// <summary>Gets whether the application goes on. It ends with its last window, or with <see cref="Application.Shutdown"/> when it was started without a first window.</summary>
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
        if (_isInWait || _windows.IsInSingleThreadTurn || _ui.IsInTurn)
        {
            return;
        }

        _isInWait = true;
        try
        {
            _platform.Wait(mayBlock);
        }
        finally
        {
            _isInWait = false;
        }

        // Requests of the application first, so that a new window tells its size, then the application, then what it wants to show.
        _windows.RunSingleThreadTurn();
        if (_ui.IsDone)
        {
            _ui.ThrowIfFailed();
        }
    }
}
