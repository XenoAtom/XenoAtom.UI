// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.ExceptionServices;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI;

/// <summary>An application with its windows. All its code runs on one thread, the UI thread, and never on the one of the window system.</summary>
/// <remarks>
/// <code>
/// Application.Run(Desktop.Vulkan, () =>
/// {
///     var count = new State&lt;int&gt;(0);
///     return new Window("Counter")
///     {
///         Content = new VStack(
///             new TextBlock(() => $"Clicked {count.Value} times"),
///             new Button("Click").Primary().Click(() => count.Value++))
///     };
/// });
/// </code>
/// </remarks>
public sealed class Application
{
    [ThreadStatic]
    private static Application? t_current;

    private readonly List<Window> _windows = [];
    private readonly WindowLoop _windowLoop;
    private int _lastNumber;

    internal Application(UILoop loop, WindowLoop windowLoop)
    {
        Loop = loop;
        _windowLoop = windowLoop;
        Queue = new RunQueue(loop.RequestFrame);
        Queue.LoopDetected += static found => Trace.TraceWarning($"XenoAtom.UI: values change each other without an end. {found}");
        t_current = this;
    }

    /// <summary>
    /// Called with an exception of a handler, or of a visual that measures, arranges or draws. With a method here the application goes on, without one
    /// it ends, and <see cref="Run"/> throws the exception.
    /// </summary>
    public event Action<Exception>? Failed;

    /// <summary>Gets the application of the calling thread.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread of an application.</exception>
    public static Application Current => t_current ?? throw new InvalidOperationException("No application runs on this thread.");

    /// <summary>Gets the way to the UI thread from another one.</summary>
    public Dispatcher Dispatcher => Loop.Dispatcher ?? throw new InvalidOperationException("The application has ended.");

    /// <summary>Gets the windows that are open.</summary>
    public IReadOnlyList<Window> Windows => _windows;

    /// <summary>Gets the theme of the application. A window or a visual can use another one.</summary>
    public Theme Theme => Scope.Theme;

    /// <summary>Called after a turn in which something ran.</summary>
    internal event Action? TurnEnded;

    /// <summary>Called when the application ends.</summary>
    internal event Action? Ended;

    /// <summary>Gets or sets the inspector, when somebody has asked for it. The type is not named here, so that an app without one does not contain it.</summary>
    internal object? Inspector { get; set; }

    internal UILoop Loop { get; }

    internal RunQueue Queue { get; }

    internal StyleScope Scope { get; } = new();

    internal TextService Texts { get; } = new();

    /// <summary>Runs an application, until its last window is closed.</summary>
    /// <param name="platform">The window system, such as <c>Desktop.Vulkan</c>. It is disposed at the end.</param>
    /// <param name="create">Creates the first window. It runs on the UI thread, as all other code of the application.</param>
    /// <remarks>
    /// Call this method on the main thread of the program. It becomes the thread of the window system, which shows the frames, and the application gets
    /// a thread of its own. So a slow handler never stops a window that is moved.
    /// </remarks>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static void Run(IWindowPlatform platform, Func<Window> create)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(create);
        using (platform)
        {
            var windows = new WindowLoop(platform);
            using var loop = new UILoop(windows, create);
            var thread = new Thread(loop.RunThread) { Name = "XenoAtom.UI", IsBackground = true };
            thread.Start();
            try
            {
                windows.Run();
            }
            finally
            {
                // The window system can have failed, and then the application does not know yet that it has to end.
                loop.RequestShutdown();
                thread.Join();
                windows.CloseAll();
            }

            loop.ThrowIfFailed();
        }
    }

    /// <summary>Changes the theme of all windows.</summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="theme"/> is <see langword="null"/>.</exception>
    public Application Use(Theme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        Scope.Use(theme);
        return this;
    }

    /// <summary>Changes how all controls look, in all windows.</summary>
    /// <param name="skin">The skin.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="skin"/> is <see langword="null"/>.</exception>
    public Application Use(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        Scope.Use(skin);
        return this;
    }

    /// <summary>Changes the numbers and colors of one type of control, in all windows.</summary>
    /// <param name="style">The style. It replaces one of the same type.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="style"/> is <see langword="null"/>.</exception>
    public Application Use(IControlStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        Scope.Use(style);
        return this;
    }

    /// <summary>Changes how one type of control looks, in all windows.</summary>
    /// <param name="renderer">The renderer. It replaces one for the same type of control.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="renderer"/> is <see langword="null"/>.</exception>
    public Application Use(ControlRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        Scope.Use(renderer);
        return this;
    }

    /// <summary>Opens a window.</summary>
    /// <param name="window">The window.</param>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The window is open already, or the calling thread is not the UI thread.</exception>
    public void Show(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        Dispatcher.VerifyAccess();
        if (window.Application is not null)
        {
            throw new InvalidOperationException($"{window} is open already.");
        }

        var size = new SizeF64(Choose(window.Width, 960), Choose(window.Height, 640));
        var view = new WindowView(window, Loop, _windowLoop, new WindowRequest(window.Title, size));
        window.Open(this, view);
        _windows.Add(window);
        _windowLoop.Post(view.Create);

        static double Choose(double value, double other) => value >= 1 && double.IsFinite(value) ? value : other;
    }

    /// <summary>Closes all windows and ends the application.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Shutdown()
    {
        Dispatcher.VerifyAccess();
        while (_windows.Count > 0)
        {
            Remove(_windows[^1]);
        }

        Loop.End();
    }

    internal void Remove(Window window)
    {
        if (!_windows.Remove(window))
        {
            return;
        }

        var view = window.View!;
        window.Leave();
        _windowLoop.Post(view.Destroy);
        if (_windows.Count == 0)
        {
            Loop.End();
        }
    }

    /// <summary>Runs what has changed, and gives the new pictures to the window thread.</summary>
    internal void Frame()
    {
        Queue.Flush();
        foreach (var window in _windows)
        {
            window.Publish();
        }
    }

    /// <summary>Gets a number for a visual that comes into a window for the first time.</summary>
    internal int TakeNumber() => ++_lastNumber;

    internal void EndTurn() => TurnEnded?.Invoke();

    /// <summary>Tells the application about an exception.</summary>
    /// <returns>Whether the application goes on.</returns>
    internal bool Report(Exception exception)
    {
        if (Failed is not { } failed)
        {
            return false;
        }

        failed(exception);
        return true;
    }

    /// <summary>The end on the UI thread, also after an exception.</summary>
    internal void Release()
    {
        foreach (var window in _windows)
        {
            _windowLoop.Post(window.View!.Destroy);
        }

        _windows.Clear();
        Ended?.Invoke();
        Texts.Dispose();
        t_current = null;
    }
}
