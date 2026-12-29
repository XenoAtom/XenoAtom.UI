// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

public partial class Window
{
    // What an application can choose. The other states only come from the system.
    private const WindowState Choices = WindowState.Hidden | WindowState.Maximized | WindowState.FullScreen;

    // What the system has said last, and not what the application has asked for: a system can refuse to minimize a window.
    private bool _isHidden;
    private bool _isAsking;

    /// <summary>
    /// Called when the user or the system wants to close the window, but not after <see cref="Close"/>. It can say no, also after an <c>await</c>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// window.Closing += async e => e.IsCanceled = !await SaveChangesAsync();
    /// </code>
    /// While an answer is open, another request to close does nothing. When the system ends the application, nobody is asked.
    /// </remarks>
    public event Func<WindowClosingEvent, ValueTask>? Closing;

    /// <summary>
    /// Gets or sets how the window is shown. An application can set <see cref="WindowState.Hidden"/> to minimize it, <see cref="WindowState.Maximized"/>,
    /// <see cref="WindowState.FullScreen"/> or <see cref="WindowState.None"/>. Only the system sets the others, and it can choose something else.
    /// </summary>
    public WindowState State
    {
        get => ShownState;
        set
        {
            VerifyAccess();
            _wantedState = value & Choices;
            ShownState = _wantedState | (Bind.ShownState.Peek() & ~Choices);
            if (View is { } view)
            {
                view.SetState(_wantedState);
            }
        }
    }

    /// <summary>
    /// Gets or sets the window to which this one belongs. It stays above it, and is closed before it. Set it before the window opens.
    /// </summary>
    /// <exception cref="InvalidOperationException">The window is open.</exception>
    /// <exception cref="ArgumentException">The value belongs to this window.</exception>
    public Window? Owner
    {
        get;
        set
        {
            VerifyIsClosed();
            for (var window = value; window is not null; window = window.Owner)
            {
                if (ReferenceEquals(window, this))
                {
                    throw new ArgumentException($"{value} belongs to {this} already.", nameof(value));
                }
            }

            field = value;
        }
    }

    /// <summary>Gets or sets whether the user must close this window before the <see cref="Owner"/> can be used again. Set it before the window opens.</summary>
    /// <exception cref="InvalidOperationException">The window is open.</exception>
    public bool IsModal
    {
        get;
        set
        {
            VerifyIsClosed();
            field = value;
        }
    }

    /// <summary>
    /// Gets or sets a name by which the system remembers the size and the place of the window between two runs, or <see langword="null"/>. Set it before
    /// the window opens.
    /// </summary>
    /// <exception cref="InvalidOperationException">The window is open.</exception>
    public string? PlacementKey
    {
        get;
        set
        {
            VerifyIsClosed();
            field = value;
        }
    }

    /// <summary>Gets or sets the smallest size to which the user can change the window, in units.</summary>
    [Bindable]
    public partial SizeF64 MinSize { get; set; }

    /// <summary>Gets or sets the largest size to which the user can change the window, in units. A length of 0 has no limit.</summary>
    [Bindable]
    public partial SizeF64 MaxSize { get; set; }

    /// <summary>Gets or sets the icon, or <see langword="null"/> for the one of the program.</summary>
    [Bindable]
    public partial Bitmap? Icon { get; set; }

    [Bindable]
    private partial WindowState ShownState { get; set; }

    // The state that the application has chosen before the window opens, or later.
    private WindowState _wantedState;

    /// <summary>Gets whether there is a size, and somebody who can see the window.</summary>
    private bool CanFrame => View is { MetricsVersion: not 0 } && !_isHidden;

    /// <summary>
    /// Closes the window without a question, and before it those that belong to it. When it was the last one, the application ends.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Close()
    {
        VerifyAccess();
        Application?.Remove(this);
    }

    /// <summary>Closes the window as the user does: <see cref="Closing"/> can say no.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void RequestClose() => RequestClose(CloseReason.User);

    /// <summary>Brings the window to the front and gives it the keyboard, where the system allows it. It does nothing while the window is closed.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Activate()
    {
        VerifyAccess();
        View?.Activate();
    }

    internal void RequestClose(CloseReason reason)
    {
        VerifyAccess();
        if (Application is { } application && !_isAsking)
        {
            _ = CloseAsync(application, View!, reason);
        }
    }

    /// <summary>Gets the window that the user must close before this one can be used, or <see langword="null"/>.</summary>
    private Window? GetModalWindow()
    {
        if (Application is { Windows: { Count: > 1 } windows })
        {
            for (var i = windows.Count - 1; i >= 0; i--)
            {
                if (windows[i] is { IsModal: true } window && ReferenceEquals(window.Owner, this))
                {
                    return window.GetModalWindow() ?? window;
                }
            }
        }

        return null;
    }

    /// <summary>The user begins to work with another window that must be closed first.</summary>
    internal void OnModalOpened()
    {
        CancelPointer();
        _focused?.OnFocusLost();
        DismissLayers();
    }

    /// <summary>The system says how the window is shown.</summary>
    internal void ChangeState(WindowState state)
    {
        var old = Bind.ShownState.Peek();
        ShownState = state;
        if ((old & ~state & WindowState.Active) != 0)
        {
            Deactivate();
        }

        var wasHidden = _isHidden;
        _isHidden = (state & WindowState.Hidden) != 0;
        if (wasHidden && !_isHidden)
        {
            // What has changed meanwhile has asked for a frame only once, and got none.
            Application!.Loop.RequestFrame();
        }
    }

    /// <summary>The system cannot create the window.</summary>
    internal void FailToOpen(WindowView view, Exception exception)
    {
        if (ReferenceEquals(View, view))
        {
            Close();
            ExceptionDispatchInfo.Throw(exception);
        }
    }

    internal WindowRequest CreateRequest()
    {
        return _request = new WindowRequest(Title, new SizeF64(Choose(Width, 960), Choose(Height, 640)))
        {
            Key = PlacementKey,
            IsModal = IsModal,
            MinSize = MinSize,
            MaxSize = MaxSize,
            Icon = Icon,
            State = _wantedState,
        };

        static double Choose(double value, double other) => value >= 1 && double.IsFinite(value) ? value : other;
    }

    private void SendRequest()
    {
        var request = _request with { Title = Title, MinSize = MinSize, MaxSize = MaxSize, Icon = Icon };
        if (request != _request)
        {
            _request = request;
            View?.Update(request);
        }
    }

    private void LeaveHosting()
    {
        _isAsking = _isHidden = false;

        // A window that opens again is seen, also when it was minimized.
        _wantedState = Bind.ShownState.Peek() & Choices & ~WindowState.Hidden;
        ShownState = _wantedState;
    }

    private void VerifyIsClosed()
    {
        VerifyAccess();
        if (Application is not null)
        {
            throw new InvalidOperationException($"{this} is open. Close it first.");
        }
    }

    private async Task CloseAsync(Application application, WindowView view, CloseReason reason)
    {
        try
        {
            if (await AskAsync(view, reason).ConfigureAwait(true) && ReferenceEquals(View, view))
            {
                Close();
            }
        }
        catch (Exception exception)
        {
            // The window stays open. The error goes the way of all others.
            if (ReferenceEquals(View, view))
            {
                var error = ExceptionDispatchInfo.Capture(exception);
                application.Loop.Post(error.Throw);
            }
        }
    }

    /// <summary>Asks this window and those that belong to it, the last one first.</summary>
    /// <returns>Whether it can close.</returns>
    private async ValueTask<bool> AskAsync(WindowView view, CloseReason reason)
    {
        if (_isAsking)
        {
            return false;
        }

        _isAsking = true;
        try
        {
            foreach (var owned in Application!.Windows.Where(window => ReferenceEquals(window.Owner, this)).Reverse().ToArray())
            {
                if (owned.View is { } ownedView)
                {
                    if (!await owned.AskAsync(ownedView, reason).ConfigureAwait(true) || !ReferenceEquals(View, view))
                    {
                        return false;
                    }
                }
            }

            if (Closing is { } closing)
            {
                var e = new WindowClosingEvent(reason);
                foreach (var handler in Delegate.EnumerateInvocationList(closing))
                {
                    await handler(e).ConfigureAwait(true);
                    if (e.IsCanceled || !ReferenceEquals(View, view))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
        finally
        {
            if (ReferenceEquals(View, view))
            {
                _isAsking = false;
            }
        }
    }
}
