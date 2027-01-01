// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI;

public partial class Window
{
    // What an application can choose. The other states only come from the system.
    private const WindowState Choices = WindowState.Hidden | WindowState.Maximized | WindowState.FullScreen;

    // What the system has said last, and not what the application has asked for: a system can refuse to minimize a window.
    private bool _isHidden;
    private bool _isAsking;
    private volatile bool _isBlocked;
    private Window? _owner;

    // How often the content can change its mind when it gets the size that it wants.
    private const int MaxSizeRounds = 8;

    // How long the content has to rest until the size that was refused is asked for once more.
    private static readonly TimeSpan s_sizeRest = TimeSpan.FromMilliseconds(100);

    // What the content needs, and which question to the platform has no answer yet.
    private SizeF64 _contentSize;
    private int _sizeQuestions;
    private bool _awaitsSize;

    // The size of the window when the platform was asked last, how often its answer has led to the next question, and the wish that was not asked any more.
    private SizeF64 _askedAt;
    private int _sizeRounds;
    private SizeF64 _refusedSize;
    private bool _hasAskedAgain;
    private UITimer? _sizeTimer;

    // Whether somebody could see the window since it is open.
    private bool _hasPublished;

    /// <summary>
    /// Called when the user or the system wants to close the window, but not after <see cref="Close"/>. It can say no, also after an <c>await</c>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// window.Closing += async e => e.IsCanceled = !await SaveChangesAsync();
    /// </code>
    /// While an answer is open, another request to close does nothing. When the system ends the application, nobody is asked. What has to end with the window belongs into
    /// <see cref="Closed"/>.
    /// </remarks>
    public event Func<WindowClosingEvent, ValueTask>? Closing;

    /// <summary>
    /// Called when the window has closed, whoever has closed it: the user, <see cref="Close"/>, the end of the application, or a system that has refused it. Its visuals are detached.
    /// </summary>
    /// <remarks>
    /// <code>
    /// var log = new StreamReader("log.txt");
    /// window.Closed += (_, _) => log.Dispose();
    /// </code>
    /// When this was the last window, the application ends after it. It goes on when a handler shows another one, but not while it ends anyway.
    /// </remarks>
    public event EventHandler? Closed;

    /// <summary>
    /// Called after <see cref="State"/> has changed, such as when the user goes to another application. What is shown does not need it: a function that reads
    /// <see cref="State"/> or <see cref="IsActive"/> runs again by itself. It is not called when the window closes.
    /// </summary>
    /// <remarks>
    /// <code>
    /// window.StateChanged += (_, _) =>
    /// {
    ///     if (!window.IsActive)
    ///     {
    ///         password.Clear();
    ///     }
    /// };
    /// </code>
    /// </remarks>
    public event EventHandler? StateChanged;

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
            var old = Bind.ShownState.Peek();
            _wantedState = value & Choices;
            ShownState = _wantedState | (Bind.ShownState.Peek() & ~Choices);
            if (_place is { } place)
            {
                place.OnStateChosen(old);
                return;
            }

            if (View is { } view)
            {
                // While this one comes into the place of another one, the system does not hear of it.
                if (ReferenceEquals(view.Window, this))
                {
                    view.SetState(_wantedState);
                }

                WatchState();
            }

            TellState(old);
        }
    }

    /// <summary>
    /// Gets or sets the window to which this one belongs. It stays above it, is hidden with it, and is closed before it. When the owner stands in a
    /// <see cref="Controls.WindowArea"/>, this one opens there too. Set it before the window opens.
    /// </summary>
    /// <exception cref="InvalidOperationException">The window is open.</exception>
    /// <exception cref="ArgumentException">The value belongs to this window.</exception>
    public Window? Owner
    {
        get => _owner;
        set
        {
            VerifyIsClosed();
            for (var window = value; window is not null; window = window.BelongsTo)
            {
                if (ReferenceEquals(window, this))
                {
                    throw new ArgumentException($"{value} belongs to {this} already.", nameof(value));
                }
            }

            _owner = value;
        }
    }

    /// <summary>
    /// Gets or sets the native window or view in which this window is embedded, or <see langword="null"/> for a window of its own. Set it before the window opens.
    /// </summary>
    /// <remarks>
    /// An embedded window has no frame or title bar of its own, and lives inside a parent that another system owns, such as a plug-in host.
    /// It cannot also have an <see cref="Owner"/> or be shown inside a <see cref="Controls.WindowArea"/>, and a window system that does not support embedding rejects it when it opens.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The window is open.</exception>
    /// <exception cref="ArgumentException">The handle is zero.</exception>
    public NativeWindow? NativeParent
    {
        get;
        set
        {
            VerifyIsClosed();
            if (value is { Handle: 0 })
            {
                throw new ArgumentException("A native parent needs a handle.", nameof(value));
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

    /// <summary>
    /// Gets or sets who draws the title and the edges of the window. By default the application does, with the <see cref="TitleBar"/>. A window system that cannot do
    /// this draws them itself, as with <see cref="WindowFrameKind.System"/>. Set it before the window opens.
    /// </summary>
    /// <exception cref="InvalidOperationException">The window is open.</exception>
    public WindowFrameKind FrameKind
    {
        get;
        set
        {
            VerifyIsClosed();
            field = value;
        }
    } = WindowFrameKind.Content;

    /// <summary>
    /// Gets where the system draws its own buttons over the content, as macOS does, in units. The application leaves this place free. It is empty when the
    /// application draws the buttons, or the system draws the whole title.
    /// </summary>
    [Bindable]
    public partial RectF64 SystemButtons { get; private set; }

    /// <summary>
    /// Gets or sets whether the window is as large as its content needs, also when this changes, such as for a dialog. The user cannot change its size then.
    /// The <see cref="TitleBar"/> counts too, so the title is not cut off. <see cref="Visual.MinWidth"/>, <see cref="Visual.MaxHeight"/> and the two others are its limits. Set it before the window opens.
    /// </summary>
    /// <exception cref="InvalidOperationException">The window is open.</exception>
    public bool SizeToContent
    {
        get;
        set
        {
            VerifyIsClosed();
            field = value;
        }
    }

    // What a window system gets: a length of 0 has no limit.
    private SizeF64 LeastSize => new(GetMin(MinWidth), GetMin(MinHeight));

    private SizeF64 LargestSize => new(GetMin(MaxWidth), GetMin(MaxHeight));

    /// <summary>Gets whether the app has said how wide or how high the window can be.</summary>
    internal bool HasLargestSize => LargestSize != default;

    /// <summary>Gets or sets the icon, which a <see cref="Controls.TitleBar"/> shows too, or <see langword="null"/> for the one of the application: <see cref="ApplicationInfo.Icon"/>, or that of the program.</summary>
    [Bindable]
    public partial Bitmap? Icon { get; set; }

    [Bindable]
    private partial WindowState ShownState { get; set; }

    // The state that the application has chosen before the window opens, or later.
    private WindowState _wantedState;

    /// <summary>Gets or sets whether something in this window takes what the user drops from another application. It stays while the window is open.</summary>
    [Bindable]
    internal partial bool TakesDrops { get; set; }

    /// <summary>Gets or sets what ends the wait for a dialog of the system over this window, or <see langword="null"/> while there is none.</summary>
    [Bindable]
    internal partial CancellationTokenSource? SystemDialog { get; set; }

    /// <summary>Gets or sets whether the visuals come into the window at this moment. A close waits for the end of this.</summary>
    internal bool IsOpening { get; set; }

    /// <summary>Gets or sets whether somebody has closed the window while it was opening, or on its way to another place.</summary>
    internal bool HasToClose { get; set; }

    /// <summary>Gets or sets whether the visuals leave the window at this moment.</summary>
    internal bool IsClosing { get; set; }

    /// <summary>Gets or sets whether the window goes from an area to the screen, or back. Its visuals leave for a moment, and it stays open.</summary>
    internal bool IsMoving { get; set; }

    /// <summary>Gets whether nobody can see the window.</summary>
    internal bool IsHidden => _isHidden;

    /// <summary>Gets whether there is a size, and somebody who can see the window.</summary>
    private bool CanFrame => View is { MetricsVersion: not 0 } && !_isHidden;

    /// <summary>
    /// Closes the window without a question, and before it those that belong to it. When it was the last one, the application ends.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Close()
    {
        VerifyAccess();
        if (IsMoving)
        {
            HasToClose = true;
        }
        else if (_place is { } place)
        {
            place.Close();
        }
        else
        {
            Application?.Remove(this);
        }
    }

    /// <summary>Closes the window as the user does: <see cref="Closing"/> can say no.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void RequestClose() => RequestClose(CloseReason.User);

    /// <summary>
    /// Asks the system for another size, as when the user drags an edge. It stays within <see cref="Visual.MinWidth"/>, <see cref="Visual.MaxHeight"/> and the two others. The size comes a
    /// little later, so <see cref="Visual.ScrollIntoView()"/> in the same turn can still use the size from before. The system can refuse it, for example while the window is maximized. It does nothing while the window is closed: then
    /// <see cref="Visual.Width"/> and <see cref="Visual.Height"/> are the size with which it opens.
    /// </summary>
    /// <param name="size">The size of the content, in units.</param>
    /// <exception cref="ArgumentOutOfRangeException">A length is not a positive number.</exception>
    /// <exception cref="InvalidOperationException">
    /// The calling thread is not the UI thread, or the window is as large as its content, see <see cref="SizeToContent"/>.
    /// </exception>
    public void Resize(SizeF64 size)
    {
        VerifyAccess();
        if (!(size.Width > 0 && size.Height > 0 && double.IsFinite(size.Width + size.Height)))
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "The lengths of a window are positive numbers.");
        }

        if (SizeToContent)
        {
            throw new InvalidOperationException($"{this} is as large as its content, so nobody can change its size.");
        }

        if (_place is { } place)
        {
            place.Resize(LimitSize(size));
        }
        else
        {
            View?.SetSize(LimitSize(size));
        }
    }

    /// <summary>Gets the size within the limits of the app.</summary>
    internal SizeF64 LimitSize(SizeF64 size)
    {
        var (min, max) = (LeastSize, LargestSize);
        return new SizeF64(Limit(size.Width, min.Width, max.Width), Limit(size.Height, min.Height, max.Height));

        static double Limit(double length, double min, double max) => Math.Max(max > 0 ? Math.Min(length, max) : length, min);
    }

    /// <summary>Brings the window to the front and gives it the keyboard, where the system allows it. It does nothing while the window is closed.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Activate()
    {
        VerifyAccess();
        if (_place is { } place)
        {
            place.Activate();
        }
        else
        {
            View?.Activate();
        }
    }

    /// <summary>Gives this window the keyboard, which the system has given to one that waits for it. The user can have gone to another application meanwhile, and stays there.</summary>
    private void ActivateInsteadOf(Window other)
    {
        if (_place is null && other.View is { } view)
        {
            View?.ActivateInsteadOf(view);
        }
        else
        {
            Activate();
        }
    }

    /// <summary>Shows the user the window that must be closed first, also when it is minimized.</summary>
    private void BringBack()
    {
        if ((Bind.ShownState.Peek() & WindowState.Hidden) != 0)
        {
            State &= ~WindowState.Hidden;
        }

        Activate();
    }

    /// <summary>The window system hands over the wish to close the window.</summary>
    internal void RequestCloseBySystem(CloseReason reason)
    {
        if (reason == CloseReason.System && Owner?.Application is not null)
        {
            // The system asks all windows to close, and the owner asks this one.
            return;
        }

        if (reason == CloseReason.User && (GetModalWindow() ?? Inner?.FindModal(this)) is { } modal)
        {
            modal.BringBack();
            return;
        }

        RequestClose(reason);
    }

    internal void RequestClose(CloseReason reason)
    {
        VerifyAccess();
        if (Application is { } application && !_isAsking)
        {
            using var context = LoopContext.Enter();
            var opening = _opening!;
            var canClose = AskAllAsync(opening, reason);
            if (!canClose.IsCompleted)
            {
                _ = CloseAsync(application, opening, canClose.AsTask());
            }
            else if (canClose.GetAwaiter().GetResult() && ReferenceEquals(_opening, opening))
            {
                Close();
            }
        }
    }

    /// <summary>Gets whether the user must close another window before this one can be used. The window thread reads it.</summary>
    internal bool IsBlocked => _isBlocked;

    /// <summary>A window has come or gone.</summary>
    internal void UpdateBlocked()
    {
        var isBlocked = GetModalWindow() is not null;
        if (_isBlocked != isBlocked)
        {
            _isBlocked = isBlocked;
            MenuOwner?.Invalidate();
            InvalidateScene();
        }
    }

    /// <summary>Gets the window that the user must close before this one can be used, or <see langword="null"/>.</summary>
    internal Window? GetModalWindow()
    {
        if (Application is { OpenWindows: { Count: > 1 } windows })
        {
            for (var i = windows.Count - 1; i >= 0; i--)
            {
                // One in an area of this window keeps what is behind it itself.
                if (windows[i] is { IsModal: true } window && ReferenceEquals(window.Owner, this) && !ReferenceEquals(window.SystemWindow, this))
                {
                    return window.GetModalWindow() ?? window;
                }
            }
        }

        return null;
    }

    /// <summary>The user begins to work with another window that must be closed first. This is the window of the system.</summary>
    /// <param name="owner">The window that waits: this one, or one in an area of it. The others in the area go on.</param>
    internal void OnModalOpened(Window owner)
    {
        if (!ReferenceEquals(owner, this))
        {
            if (_captured is { } captured && IsBehindModalLayer(captured))
            {
                CancelPointer();
            }

            HideTooltip();
            CloseFloats(onlyBlocked: true);
            return;
        }

        CancelPointer();
        HideTooltip();
        _focused?.OnFocusLost();
        DismissLayers();
    }

    /// <summary>The system says how the window is shown.</summary>
    internal void ChangeState(WindowState state)
    {
        var old = Bind.ShownState.Peek();
        var wasHidden = _isHidden;
        ShownState = state;
        _isHidden = (state & WindowState.Hidden) != 0;
        Motions.IsUnseen |= _isHidden;
        if (wasHidden && !_isHidden)
        {
            // What has changed meanwhile has asked for a frame only once, and got none.
            Application!.Loop.RequestFrame();
        }

        WatchStates();
        if ((state & WindowState.Active) != 0)
        {
            Application!.LastActive = this;
        }

        // The last steps, because a handler of the application can fail. The windows in this one get their state nevertheless: nobody looks at a question in a window that is behind.
        try
        {
            if ((old & ~state & WindowState.Active) != 0)
            {
                Deactivate();
            }

            TellState(old);
        }
        finally
        {
            Inner?.UpdateStates();
            if ((state & ~old & WindowState.Active) != 0 && _place is null && GetModalWindow() is { } modal && (modal.Bind.ShownState.Peek() & WindowState.Hidden) == 0)
            {
                // The user has clicked on the title of the system or has used a key of it, so no press comes here. This window would take the keys and do nothing with them. One that is
                // minimized stays so: the system itself makes this window active when the user does that.
                modal.ActivateInsteadOf(this);
            }
        }
    }

    private void TellState(WindowState old)
    {
        if (Bind.ShownState.Peek() != old)
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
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

    /// <summary>The application has ended. Its visuals stay as they are, and answers that come later are for nobody.</summary>
    internal void Abandon()
    {
        Overlay?.Dispose();
        LastScene?.Reset(default, default, 0, 0);
        LeaveWatches();
        (Application, View, Frames, Overlay, LastScene, Inner, _opening) = (null, null, null, null, null, null, null);
    }

    /// <summary>Gets or sets how the user holds the window, or <see langword="null"/>. Only with <see cref="PlatformFeatures.HeldWindows"/> it goes with the pointer.</summary>
    [Bindable]
    internal partial WindowGrip? Grip { get; set; }

    /// <summary>Gets what the system should know when the window opens.</summary>
    /// <param name="application">The application that opens the window. The window itself does not know it yet.</param>
    internal WindowRequest CreateRequest(Application application)
    {
        return _request = new WindowRequest(Title, Seen is { } last && !SizeToContent ? last.Place.Size : new SizeF64(Choose(Width, 960), Choose(Height, 640)))
        {
            Parent = NativeParent,
            Key = PlacementKey,

            // The system would keep the whole window around the owner from its user. The owner waits, and its neighbours go on.
            IsModal = IsModal && Owner is not { IsInner: true },
            MinSize = LeastSize,
            MaxSize = LargestSize,
            Icon = Icon ?? application.Info.Icon,
            State = _wantedState,
            Frame = NativeParent is not null ? WindowFrameKind.None : FrameKind,
            SizeToContent = SizeToContent,
            TakesDrops = TakesDrops,
            IsTool = IsTool,
            HasFixedSize = !CanResize,
            IsAlwaysOnTop = IsAlwaysOnTop,
            IsTransparent = IsTransparent,
            Placement = Seen is { } seen ? new PopupPlacement(seen.Place, PopupSide.Over, PopupChanges.Slide)
                : Beside is null && IsTool && Owner is { IsInner: false } owner && owner.Bind.Size.Peek() is { Width: > 0 } size ? GetPlaceOfTool(new RectF64(default, size), owner.IsRightToLeft)
                : TakeStart(default),
            Grip = Grip,
        };

        static double Choose(double value, double other) => value >= 1 && double.IsFinite(value) ? value : other;
    }

    /// <summary>Finds the size that the content needs. The run that calls this runs again when the content needs another one.</summary>
    private void MeasureContent(ArrangeContext context)
    {
        var content = UntrackedContent;
        if (!SizeToContent || (content is null && _titlePlace is null))
        {
            return;
        }

        var (min, max, title) = (LeastSize, LargestSize, MeasureTitle(context));
        var room = new LayoutConstraints(max.Width > 0 ? max.Width : double.PositiveInfinity, max.Height > 0 ? Math.Max(0, max.Height - title.Height) : double.PositiveInfinity);
        var natural = content is null ? default : context.Measure(content, room).Natural;
        _contentSize = new SizeF64(Limit(Math.Max(natural.Width, title.Width), min.Width, max.Width), Limit(natural.Height + title.Height, min.Height, max.Height));

        static double Limit(double length, double min, double max) => Math.Max(1, Math.Max(min, max > 0 ? Math.Min(length, max) : length));
    }

    /// <summary>Asks the platform for the size of the content.</summary>
    /// <returns>Whether the window can show its content. The first scene waits for the answer, so nobody sees a window of another size.</returns>
    private bool FitContent()
    {
        if (!SizeToContent || _contentSize == default)
        {
            return true;
        }

        var size = Bind.Size.Peek();
        if (_contentSize == _request.Size && !_awaitsSize && Math.Abs(size.Width - _contentSize.Width) <= 1 && Math.Abs(size.Height - _contentSize.Height) <= 1)
        {
            // It fits, up to a pixel of the display. What the content wants later is a change of its own.
            (_sizeRounds, _hasAskedAgain) = (0, false);
        }

        if (_contentSize != _request.Size && (size != _askedAt || _contentSize != _refusedSize))
        {
            // With the same size of the window, the content itself has changed.
            _sizeRounds = size == _askedAt ? 1 : _sizeRounds + 1;
            _askedAt = size;
            if (_sizeRounds <= MaxSizeRounds)
            {
                FieldHelper.Clear(ref _refusedSize);
                AskForSize(View!, _contentSize);
            }
            else
            {
                _refusedSize = _contentSize;
                if (_hasAskedAgain)
                {
                    Application!.Warn($"the content of {this} wants another size with each size that it gets.");
                }
                else
                {
                    // It can also be content that changes by itself, such as one that grows, while the window is a step behind. That one ends.
                    (_sizeTimer ??= new UITimer(s_sizeRest, AskAgainForSize)).Start();
                }
            }
        }

        return !_awaitsSize || _hasPublished;
    }

    private void AskAgainForSize()
    {
        if (_refusedSize == _contentSize && View is { } view)
        {
            _hasAskedAgain = true;
            FieldHelper.Clear(ref _refusedSize);
            AskForSize(view, _contentSize);
        }
    }

    // Not in FitContent, because the function in it would allocate for each frame.
    private void AskForSize(WindowView view, SizeF64 size)
    {
        _request = _request with { Size = size };
        _awaitsSize = true;
        var question = ++_sizeQuestions;
        view.Update(_request, () =>
        {
            // It can also have said no. Then the content is seen in the size that there is.
            if (ReferenceEquals(View, view) && _sizeQuestions == question)
            {
                _awaitsSize = false;
                InvalidateScene();
            }
        });
    }

    private void SendRequest()
    {
        var request = GetNewRequest();
        if (IsMovedByContent != _wasMovedByContent)
        {
            // The parts of the window go to the system with a frame.
            _wasMovedByContent = !_wasMovedByContent;
            InvalidateScene();
        }

        if (request != _request)
        {
            if (_watches is not null && request.Title != _request.Title)
            {
                // The system shows it, so no picture has changed.
                InvalidateScene();
            }

            _request = request;
            View?.Update(request);
        }
    }

    /// <summary>Gets what the system should know now. The size stays, because the user or the content chooses it.</summary>
    private WindowRequest GetNewRequest()
        => _request with { Title = Title, MinSize = LeastSize, MaxSize = LargestSize, Icon = Icon ?? Application?.Info.Icon, SizeToContent = SizeToContent, Frame = NativeParent is not null ? WindowFrameKind.None : FrameKind, TakesDrops = TakesDrops, HasFixedSize = !CanResize, IsAlwaysOnTop = IsAlwaysOnTop, Grip = Grip };

    /// <summary>Tells the application that the window has closed. An error of a handler comes out.</summary>
    internal void TellClosed()
    {
        Application.CurrentOrNull?.OnWindowClosed(this);

        // Each handler hears of it: one that waits for the end must not wait for ever because of another one.
        ExceptionDispatchInfo? error = null;
        foreach (var handler in Delegate.EnumerateInvocationList(Closed))
        {
            try
            {
                handler(this, EventArgs.Empty);
            }
            catch (Exception exception)
            {
                error ??= ExceptionDispatchInfo.Capture(exception);
            }
        }

        error?.Throw();
    }

    private void LeaveHosting()
    {
        _isHidden = false;
        FieldHelper.Clear(ref _contentSize);
        FieldHelper.Clear(ref _askedAt);
        FieldHelper.Clear(ref _refusedSize);
        (_sizeRounds, _hasAskedAgain) = (0, false);
        _sizeTimer?.Stop();
        SystemDialog?.Cancel();
        SystemDialog = null;
        (_awaitsSize, _hasPublished) = (false, false);
        Motions.Leave();
        LeaveWatches();

        // A window that opens again is seen, also when it was minimized.
        _wantedState = Bind.ShownState.Peek() & Choices & ~WindowState.Hidden;
        ShownState = _wantedState;
    }

    private void VerifyIsClosed()
    {
        VerifyAccess();
        if (IsOpen)
        {
            throw new InvalidOperationException($"{this} is open. Close it first.");
        }
    }

    /// <summary>Waits for the answers of the application, and then closes the window.</summary>
    private async Task CloseAsync(Application application, object opening, Task<bool> canClose)
    {
        try
        {
            if (await canClose.ConfigureAwait(true) && ReferenceEquals(_opening, opening))
            {
                Close();
            }
        }
        catch (Exception exception)
        {
            // The error goes the way of all others.
            application.Loop.Fail(ExceptionDispatchInfo.Capture(exception));
        }
    }

    /// <summary>Gets whether a window to which this one belongs asks now whether it can close.</summary>
    internal bool IsAskedWithOwner
    {
        get
        {
            for (var owner = BelongsTo; owner is not null; owner = owner.BelongsTo)
            {
                if (owner._isAsking)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Asks this window and all that belong to it, also those that open while an answer is awaited.</summary>
    /// <returns>Whether it can close.</returns>
    private async ValueTask<bool> AskAllAsync(object opening, CloseReason reason)
    {
        var asked = new AskedWindows(Application!.OpenWindows.Count);
        Window? next = this;
        do
        {
            if (!await next.AskAsync(next._opening!, reason, asked).ConfigureAwait(true) || !ReferenceEquals(_opening, opening))
            {
                return false;
            }

            next = FindOwned(asked);
        }
        while (next is not null);

        return true;
    }

    /// <summary>Closes the windows of an area as a user does who closes the window around it.</summary>
    internal static async Task<bool> CloseAllAsync(WindowArea area)
    {
        // Also those that open while an answer is awaited, in this area or in one of its windows.
        var asked = new AskedWindows(area.SystemWindow?.Application?.OpenWindows.Count ?? area.Borders.Count);
        while (FindNext() is { } next)
        {
            var opening = next._opening!;
            if (!await next.AskAsync(opening, CloseReason.User, asked).ConfigureAwait(true) && ReferenceEquals(next._opening, opening))
            {
                return false;
            }
        }

        // One that opens because another one has closed was not asked, and stays.
        ExceptionDispatchInfo? error = null;
        foreach (var border in area.Borders.Where(border => asked.Contains(border.ShownWindow)).OrderByDescending(static border => border.Opened).ToArray())
        {
            try
            {
                if (asked.Contains(border.ShownWindow))
                {
                    border.ShownWindow.Close();
                }
            }
            catch (Exception exception)
            {
                error ??= ExceptionDispatchInfo.Capture(exception);
            }
        }

        error?.Throw();
        return true;

        Window? FindNext()
        {
            var windows = area.Borders.OrderByDescending(static border => border.Opened).Select(static border => border.ShownWindow).ToArray();
            return Array.Find(windows, window => !asked.Contains(window)) ?? windows.Select(window => window.FindOwned(asked)).FirstOrDefault(static window => window is not null);
        }
    }

    /// <summary>Finds a window that belongs to this one, or to one that does, and that nobody has asked.</summary>
    /// <remarks>The one that was opened last comes first. A window in an area belongs to the window around it when it has no owner.</remarks>
    private Window? FindOwned(AskedWindows asked)
    {
        // One in an area that is in no window has windows on the screen too.
        if ((Application ?? Application.CurrentOrNull) is not { OpenWindows: var windows })
        {
            return null;
        }

        for (var i = windows.Count - 1; i >= 0; i--)
        {
            var window = windows[i];
            for (var owner = window.BelongsTo; owner is not null; owner = owner.BelongsTo)
            {
                if (ReferenceEquals(owner, this) && !asked.Contains(window))
                {
                    return window;
                }
            }
        }

        return null;
    }

    /// <summary>Asks this window, and before it those that belong to it.</summary>
    /// <returns>Whether it can close.</returns>
    private async ValueTask<bool> AskAsync(object opening, CloseReason reason, AskedWindows asked)
    {
        if (_isAsking)
        {
            return false;
        }

        _isAsking = true;
        try
        {
            while (FindOwned(asked) is { } owned)
            {
                var other = owned._opening!;
                var canClose = await owned.AskAsync(other, reason, asked).ConfigureAwait(true);
                if (!ReferenceEquals(_opening, opening) || (!canClose && ReferenceEquals(owned._opening, other)))
                {
                    return false;
                }
            }

            asked.Add(opening);
            if (Closing is { } closing)
            {
                var e = new WindowClosingEvent(reason);
                foreach (var handler in Delegate.EnumerateInvocationList(closing))
                {
                    await handler(e).ConfigureAwait(true);
                    if (e.IsCanceled || !ReferenceEquals(_opening, opening))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
        finally
        {
            if (ReferenceEquals(_opening, opening))
            {
                _isAsking = false;
            }
        }
    }

    /// <summary>The windows that were asked whether they can close. One that was closed and is open again has not been asked.</summary>
    /// <param name="count">How many are open at the beginning.</param>
    private sealed class AskedWindows(int count)
    {
        private readonly List<object> _openings = [];

        public bool Contains(Window window) => window._opening is { } opening && _openings.Contains(opening);

        /// <exception cref="InvalidOperationException">Each window opens another one when it is asked.</exception>
        public void Add(object opening)
        {
            if (_openings.Count >= count + Application.MaxOpensAtEnd)
            {
                throw new InvalidOperationException("The windows cannot be closed: they open new ones again and again when they are asked.");
            }

            _openings.Add(opening);
        }
    }
}
