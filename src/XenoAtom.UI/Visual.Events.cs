// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI;

public partial class Visual
{
    private VisualInput? _input;

    /// <summary>Called on the way down to the visual under the pointer when a button goes down. A handler that uses it gets the pointer in its place.</summary>
    [RoutedEvent(RoutingStrategy.Tunnel)]
    public partial event PointerEventHandler? PreviewPointerPressed;

    /// <summary>Called when a button of the pointer goes down over this visual, or over one in it that has not used it.</summary>
    /// <remarks>Who sets <see cref="PointerEvent.IsHandled"/> gets all events of the pointer until the button goes up.</remarks>
    [RoutedEvent]
    public partial event PointerEventHandler? PointerPressed;

    /// <summary>Called on the way down to the visual under the pointer, or to the one that holds it, when the pointer moves.</summary>
    [RoutedEvent(RoutingStrategy.Tunnel)]
    public partial event PointerEventHandler? PreviewPointerMoved;

    /// <summary>Called when the pointer moves over this visual, or anywhere while this visual holds it.</summary>
    [RoutedEvent]
    public partial event PointerEventHandler? PointerMoved;

    /// <summary>Called when a button of the pointer goes up.</summary>
    [RoutedEvent]
    public partial event PointerEventHandler? PointerReleased;

    /// <summary>Called when a wheel is turned, or fingers scroll.</summary>
    [RoutedEvent]
    public partial event PointerEventHandler? PointerScrolled;

    /// <summary>
    /// Called when the left button, a finger or a pen has gone down and up at this visual, and nobody has used that. <see cref="PointerEvent.ClickCount"/> is 2 for a
    /// double click.
    /// </summary>
    /// <remarks>Prefer a <see cref="Controls.Button"/>, which a key and a screen reader can press too.</remarks>
    [RoutedEvent]
    public partial event PointerEventHandler? PointerClicked;

    /// <summary>
    /// Called when the left button, a finger or a pen stays down for half a second at the same place. Who sets <see cref="PointerEvent.IsHandled"/> ends the press: it
    /// becomes no click.
    /// </summary>
    /// <remarks>When nobody uses it, a finger and a pen ask for the menu, see <see cref="ContextRequested"/>.</remarks>
    [RoutedEvent]
    public partial event PointerEventHandler? PointerHeld;

    /// <summary>
    /// Called when somebody asks what can be done here: with the right button, with a finger that stays down, or with Shift+F10 or the key for a menu.
    /// </summary>
    [RoutedEvent]
    public partial event EventHandler<ContextRequestedEventArgs>? ContextRequested;

    /// <summary>Called on the way down to the visual with the keyboard when a key goes down.</summary>
    [RoutedEvent(RoutingStrategy.Tunnel)]
    public partial event KeyEventHandler? PreviewKeyDown;

    /// <summary>Called when a key goes down while this visual, or one in it that has not used the key, has the keyboard.</summary>
    [RoutedEvent]
    public partial event KeyEventHandler? KeyDown;

    /// <summary>Called when a key goes up.</summary>
    [RoutedEvent]
    public partial event KeyEventHandler? KeyUp;

    /// <summary>
    /// Gets or sets the picture of the pointer over this visual, or <see langword="null"/> for the one of the visual around it. While a visual holds the pointer, its
    /// picture stays.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public CursorShape? Cursor
    {
        get => _input?.Cursor;
        set
        {
            if (value is not null || _input is not null)
            {
                GetInput().Cursor = value;
            }
        }
    }

    /// <summary>Gets or sets how the keyboard goes through the controls in this visual. By default each one is a stop of the Tab key.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public FocusScope FocusScope
    {
        get => _input?.FocusScope ?? FocusScope.None;
        set
        {
            if (value != FocusScope.None || _input is not null)
            {
                GetInput().FocusScope = value;
            }
        }
    }

    /// <summary>Gets the commands of this visual. Their keys work while the keyboard is in it, after those of the visuals in it. A window has those for all of it.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public CommandCollection Commands
    {
        get
        {
            var input = GetInput();
            return (CommandCollection)(input.Commands ??= new CommandCollection());
        }
    }

    /// <summary>
    /// Gets or sets whether the pointer finds this visual and what is in it. When it does not, the one behind gets the pointer. By default <see langword="true"/>.
    /// </summary>
    /// <remarks>The keyboard and a screen reader still find them: see <see cref="IsEnabled"/>.</remarks>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool IsHitTestVisible
    {
        get => _input?.IsHitTestVisible ?? true;
        set
        {
            if (!value || _input is not null)
            {
                GetInput().IsHitTestVisible = value;
            }
        }
    }

    /// <summary>Gets what this visual has for the input, or <see langword="null"/>.</summary>
    internal VisualInput? Input => _input;

    /// <summary>Begins to watch a value, now or when this visual comes into a window.</summary>
    internal void AddWatch(ValueWatch watch)
    {
        GetInput().Add(watch);
        if (SystemWindow is { } window && !_isLeaving)
        {
            watch.Start(this, window);
        }
    }

    /// <summary>Adds a handler for an event of this visual or of one in it, such as the click of each button in a panel.</summary>
    /// <typeparam name="THandler">The type of the handler.</typeparam>
    /// <param name="routed">The event, such as <c>Button.ClickedEvent</c>.</param>
    /// <param name="handler">The handler. It is called after those that were added before, and as often as it was added.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void AddHandler<THandler>(RoutedEvent<THandler> routed, THandler handler)
        where THandler : Delegate
    {
        ArgumentNullException.ThrowIfNull(routed);
        ArgumentNullException.ThrowIfNull(handler);
        GetInput().Add(routed, handler);
    }

    /// <summary>Removes a handler. It does nothing when the handler is not there.</summary>
    /// <typeparam name="THandler">The type of the handler.</typeparam>
    /// <param name="routed">The event.</param>
    /// <param name="handler">The handler.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void RemoveHandler<THandler>(RoutedEvent<THandler> routed, THandler handler)
        where THandler : Delegate
    {
        ArgumentNullException.ThrowIfNull(routed);
        ArgumentNullException.ThrowIfNull(handler);
        VerifyAccess();
        _input?.Remove(routed, handler);
    }

    /// <summary>Gets whether anybody hears of an event of this visual. Ask it before work that is only for the event.</summary>
    /// <param name="routed">The event.</param>
    /// <returns>Whether this visual, or one around it that the event reaches, has a handler.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="routed"/> is <see langword="null"/>.</exception>
    protected bool HasListener(RoutedEvent routed)
    {
        ArgumentNullException.ThrowIfNull(routed);
        for (var visual = this; visual is not null; visual = routed.Strategy == RoutingStrategy.Direct ? null : visual.PlaceParent)
        {
            if (visual._input?.Find(routed) is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Tells the handlers of this visual and of those around it about something that says nothing more. Without a handler it creates nothing.</summary>
    /// <param name="routed">The event.</param>
    /// <returns>Whether a handler has used it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="routed"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    protected bool Raise(RoutedEvent<EventHandler<RoutedEventArgs>> routed) => HasListener(routed) && Raise(routed, new RoutedEventArgs());

    /// <summary>Tells the handlers of this visual and of those around it about something.</summary>
    /// <typeparam name="TArgs">The type of what the event says.</typeparam>
    /// <param name="routed">The event.</param>
    /// <param name="e">What it says. Ask <see cref="HasListener"/> before you create it.</param>
    /// <returns>Whether a handler has used it.</returns>
    /// <remarks>
    /// The handlers are those that are around when the event begins. A visual that a handler takes out of the window does not hear of it any more, and those
    /// around it still do.
    /// </remarks>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    protected bool Raise<TArgs>(RoutedEvent<EventHandler<TArgs>> routed, TArgs e)
        where TArgs : RoutedEventArgs
    {
        ArgumentNullException.ThrowIfNull(routed);
        ArgumentNullException.ThrowIfNull(e);
        VerifyAccess();
        e.Begin(this);
        if (routed.Strategy == RoutingStrategy.Direct)
        {
            (_input?.Find(routed) as EventHandler<TArgs>)?.Invoke(this, e);
            return e.IsHandled;
        }

        using var route = new EventRoute(this);
        for (var i = 0; i < route.Count && !e.IsHandled; i++)
        {
            var visual = route[routed.Strategy == RoutingStrategy.Tunnel ? route.Count - 1 - i : i];
            (visual?._input?.Find(routed) as EventHandler<TArgs>)?.Invoke(visual, e);
        }

        return e.IsHandled;
    }

    /// <summary>Asks for what can be done with this visual.</summary>
    /// <param name="position">The place of the pointer in the window, or <see langword="null"/>.</param>
    /// <returns>Whether somebody has shown it.</returns>
    internal bool RequestContext(PointF64? position)
        => HasListener(ContextRequestedEvent) && Raise(ContextRequestedEvent, new ContextRequestedEventArgs(position));

    internal VisualInput GetInput()
    {
        VerifyAccess();
        if (_input is null)
        {
            _input = new VisualInput();

            // The pictures could not read it until now.
            InvalidatePictures(this);
        }

        return _input;

        static void InvalidatePictures(Visual visual)
        {
            if (visual.SystemWindow is not null)
            {
                visual.Group?.Invalidate();
                foreach (var child in visual.UntrackedChildren)
                {
                    InvalidatePictures(child);
                }
            }
        }
    }
}
