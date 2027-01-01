// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Controls;

/// <summary>The code of an application, or of a 3D engine, that draws what a <see cref="SceneView{TState}"/> shows. Derive from a class for a GPU, or from <see cref="BitmapSceneEngine{TState}"/>.</summary>
/// <remarks>
/// <para>
/// All its methods run on the window thread, which draws all windows, and never on the UI thread. So it must not touch a visual or a value of the UI: what it draws comes as
/// <see cref="SceneEngine{TState}.State"/>, and <see cref="Post"/> is the way back. A slow frame is a slow frame of the window.
/// </para>
/// <para>An engine belongs to one view. It is released when its view leaves the window or the device is lost, and can be used again after it.</para>
/// </remarks>
public abstract class SceneEngine
{
    private readonly Lock _lock = new();

    // What work on other threads has brought.
    private readonly Queue<Action<bool>> _loaded = new();
    private readonly List<Task> _loads = [];
    private CancellationTokenSource? _canceled;
    private SceneDrawing? _drawing;
    private volatile int _life;
    private volatile bool _isAlive;

    // The view or the device goes, and nothing begins any more.
    private bool _isEnding;

    private protected SceneEngine()
    {
    }

    /// <summary>Gets or sets the view to which it belongs.</summary>
    internal SceneView? Owner { get; set; }

    /// <summary>Gets whether it draws into memory, which each window can show.</summary>
    internal virtual bool IsForMemory => false;

    /// <summary>Gets whether no work on another thread runs.</summary>
    internal bool HasLoaded => _loads.TrueForAll(static load => load.IsCompleted);

    /// <summary>Frees all that the engine has made. The GPU has finished all its frames.</summary>
    /// <remarks>
    /// After it returns, the device can be gone: threads of the engine that still use the device have to end before. Those of <c>Load</c> have ended. It also comes when only a part was made
    /// before an exception.
    /// </remarks>
    protected virtual void Release()
    {
    }

    /// <summary>Lets the engine draw again with the next frame, because something other than its state has changed. Any thread can call it.</summary>
    protected void Redraw()
    {
        if (_isAlive)
        {
            _drawing?.Redraw();
        }
    }

    /// <summary>Runs something on the UI thread, such as with a result that the GPU has given. Any thread can call it.</summary>
    /// <param name="action">What to run. It does not run when the engine was released or the view has left its window meanwhile.</param>
    /// <returns>Whether it can still run. After the engine was released it is <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
    protected bool Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var life = _life;
        if (!_isAlive || _drawing is not { } drawing)
        {
            return false;
        }

        drawing.PostToUI(_ =>
        {
            if (_isAlive && _life == life && Owner!.IsInWindow)
            {
                action();
            }
        });
        return true;
    }

    /// <summary>Makes something large on another thread, such as the buffers of a mesh, so that no window stands still meanwhile.</summary>
    /// <typeparam name="T">What is made.</typeparam>
    /// <param name="work">
    /// Makes it, on a thread of the pool. It can use the device. It has to return soon after the token is canceled, because the device waits for it before it goes.
    /// </param>
    /// <param name="loaded">Takes it, on the window thread between two frames. Then the engine draws again.</param>
    /// <remarks>
    /// <para>
    /// Call it in a method of the engine. When the engine is released before the end, the result is disposed of if it is <see cref="IDisposable"/>. An object of Metal is not, so put it into a class
    /// that is. A load that begins while the engine ends does nothing.
    /// </para>
    /// <para>
    /// An exception of <paramref name="work"/> makes the view <see cref="SceneStatus.Failed"/>, except when the device is lost: then the engine is made again, and loads again.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The result is a <see cref="Task"/>, whose end nobody would wait for.</exception>
    /// <exception cref="InvalidOperationException">The engine is released.</exception>
    protected void Load<T>(Func<CancellationToken, T> work, Action<T> loaded)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (typeof(Task).IsAssignableFrom(typeof(T)))
        {
            throw new ArgumentException("An asynchronous function has to give a result.", nameof(work));
        }

        Load(token => Task.FromResult(work(token)), loaded);
    }

    /// <summary>Makes something large with an asynchronous function, such as one that reads a file.</summary>
    /// <typeparam name="T">What is made.</typeparam>
    /// <param name="work">
    /// Makes it, on threads of the pool. It can use the device. It has to end soon after the token is canceled, because the device waits for it before it goes.
    /// </param>
    /// <param name="loaded">Takes it, on the window thread between two frames. Then the engine draws again.</param>
    /// <inheritdoc cref="Load{T}(Func{CancellationToken, T}, Action{T})" path="/remarks"/>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The engine is released.</exception>
    protected void Load<T>(Func<CancellationToken, Task<T>> work, Action<T> loaded)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(loaded);
        if (!_isAlive || _drawing is not { } drawing)
        {
            throw new InvalidOperationException("The engine is released, so there is no device for which something could be loaded.");
        }

        if (_isEnding)
        {
            // The last images have finished, and one of them has asked for more.
            return;
        }

        var token = (_canceled ??= new CancellationTokenSource()).Token;
        _loads.RemoveAll(static load => load.IsCompleted);
        _loads.Add(Task.Run(RunAsync, CancellationToken.None));

        async Task RunAsync()
        {
            Action<bool> result;
            try
            {
                var value = await work(token).ConfigureAwait(false);
                result = isWanted =>
                {
                    if (isWanted)
                    {
                        loaded(value);
                    }
                    else
                    {
                        (value as IDisposable)?.Dispose();
                    }
                };
            }
            catch (Exception exception)
            {
                var error = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception);
                result = isWanted =>
                {
                    if (isWanted)
                    {
                        error.Throw();
                    }
                };
            }

            lock (_lock)
            {
                _loaded.Enqueue(result);
            }

            drawing.Wake();
        }
    }

    /// <summary>Makes what draws an engine for memory.</summary>
    internal virtual SceneSurface CreateSurface(SceneDrawing drawing) => throw new System.Diagnostics.UnreachableException();

    /// <summary>The engine draws from now on.</summary>
    internal void Begin(SceneDrawing drawing) => (_drawing, _isEnding, _isAlive) = (drawing, false, true);

    /// <summary>Tells the work on other threads that nobody needs it. Nothing new begins after it.</summary>
    internal void CancelLoads()
    {
        _isEnding = true;
        try
        {
            _canceled?.Cancel();
        }
        catch (Exception exception)
        {
            // Of a function that the application has registered with the token
            Report(exception);
        }
    }

    /// <summary>Waits until the work on other threads has returned.</summary>
    internal void WaitForLoads() => Task.WaitAll(_loads);

    /// <summary>Takes what other threads have made.</summary>
    /// <returns>Whether there was something.</returns>
    internal bool RunLoaded(SceneSurface surface)
    {
        var hasNew = false;
        while (TakeLoaded() is { } loaded)
        {
            loaded(true);
            hasNew = true;
        }

        return hasNew;
    }

    /// <summary>Ends the engine. Nobody uses what it has made.</summary>
    internal void End()
    {
        _canceled?.Dispose();
        (_isAlive, _canceled) = (false, null);
        _life++;
        _loads.Clear();
        while (TakeLoaded() is { } loaded)
        {
            Try(() => loaded(false));
        }

        Try(Release);

        void Try(Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                Report(exception);
            }
        }
    }

    /// <summary>Tells the application of an error at a moment at which the view cannot show it.</summary>
    internal void Report(Exception exception) => _drawing?.PostToUI(application => application.ReportPart(exception, GetType().Name));

    private Action<bool>? TakeLoaded()
    {
        lock (_lock)
        {
            return _loaded.TryDequeue(out var loaded) ? loaded : null;
        }
    }
}

/// <summary>A <see cref="SceneEngine"/> that draws a state.</summary>
/// <typeparam name="TState">What it draws: a value, such as a <see langword="record"/> <see langword="struct"/>, with all that a frame needs from the UI.</typeparam>
public abstract class SceneEngine<TState> : SceneEngine
{
    /// <summary>Initializes a new instance of the <see cref="SceneEngine{TState}"/> class.</summary>
    protected SceneEngine()
    {
    }

    /// <summary>Gets what the view shows now, which its <see cref="SceneView{TState}.State"/> has given. It is set before the first method of the engine is called.</summary>
    protected TState State { get; private set; } = default!;

    internal void Take(TState state) => State = state;
}
