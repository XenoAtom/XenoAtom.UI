// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

public partial class Window
{
    // Where this window stands in an area, or null for one on the screen.
    private IWindowPlace? _place;

    private static long s_lastOpening;

    // Another one each time that the window opens. It stays when the window goes from the screen into an area, or back.
    private Opening? _opening;

    // The area for the other windows of the app, the last child. Only a window system with one window needs it.
    private Visual? _over;

    /// <summary>Gets where this window stands in an area of another one, or <see langword="null"/> when the window system knows it.</summary>
    internal IWindowPlace? InnerPlace => _place;

    /// <summary>Gets whether this window stands in an area of another one.</summary>
    internal bool IsInner => _place is not null;

    /// <summary>Gets or sets the windows in this one. It is there as soon as this window has an area for them.</summary>
    internal IInnerWindows? Inner { get; set; }

    /// <summary>Gets or sets the area over the content with the other windows of the app, where the window system shows only this one. It is set once.</summary>
    internal Visual? Over
    {
        get => _over;
        set
        {
            _over = value;
            AddChild(value!);
        }
    }

    /// <summary>Gets whether somebody has shown this window and nobody has closed it. One in an area that is in no window now is open too.</summary>
    internal bool IsOpen => _opening is not null;

    /// <summary>Gets a number that is larger for a window that was opened later, or 0 when it is not open.</summary>
    internal long OpenedAt => _opening?.Number ?? 0;

    /// <summary>Gets the number of the window that was opened last.</summary>
    internal static long LastOpening => Volatile.Read(ref s_lastOpening);

    /// <summary>Gets the window with which this one closes: the <see cref="Owner"/>, or the one around the area.</summary>
    internal Window? BelongsTo => _owner ?? _place?.Around;

    /// <summary>Gets the visual that has the keyboard, before anybody has heard of it.</summary>
    internal Visual? FocusedNow => _focused;

    /// <summary>The window opens, or goes on in another place.</summary>
    internal void BeginOpen() => _opening ??= new Opening(Interlocked.Increment(ref s_lastOpening));

    /// <summary>The window has closed. When it opens again, it begins anew.</summary>
    internal void EndOpen()
    {
        (_opening, _isAsking, HasToClose, Seen, Beside) = (null, false, false, null, null);
        if (Input is { } input)
        {
            input.LastFocused = null;
        }
    }

    /// <summary>The window stands in an area from now on, or not any more.</summary>
    internal void SetPlace(IWindowPlace? place) => _place = place;

    /// <summary>Lets the area say with which state the window is shown. What the app has chosen stays.</summary>
    /// <param name="given">The states that the user and the owner give.</param>
    /// <returns>The state before.</returns>
    internal WindowState ShowState(WindowState given)
    {
        var old = Bind.ShownState.Peek();
        ShownState = _wantedState | given;
        WatchState();
        return old;
    }

    /// <summary>Gets the state that the app or the user has chosen for this window.</summary>
    internal WindowState ChosenState => _wantedState;

    /// <summary>Tells the app that the state is another one than before.</summary>
    internal void TellInnerState(WindowState old) => TellState(old);

    /// <summary>Takes over what it needs to know of the window around it.</summary>
    internal void MirrorScale(double scale) => Scale = scale;

    /// <summary>The window comes into another one with its area.</summary>
    internal override void StartBuild(Window window)
    {
        if (_place is not null)
        {
            Application = window.Application;
            Scale = window.Scale;
            Application!.AddOpen(this);
            MakeTitleBar();
        }
    }

    /// <summary>The window leaves the one around it with its area. It stays open.</summary>
    internal override void EndBuild()
    {
        if (_place is not null)
        {
            LeaveAround();
        }
    }

    private void LeaveAround()
    {
        if (Application is { } application)
        {
            application.RemoveOpen(this);
            Application = null;
            MirrorFocus(null, isFocusVisible: false);

            // Nobody sees it until it is in a window again.
            LeaveWatches();
        }
    }

    /// <exception cref="InvalidOperationException">The visuals of the window come into its place or leave it at this moment.</exception>
    internal void VerifyCanGo()
    {
        if (IsOpening || IsClosing || IsMoving)
        {
            throw new InvalidOperationException($"{this} opens, closes or goes to another place at this moment. Show it later.");
        }
    }

    /// <summary>The window leaves its area for good, or for another place.</summary>
    internal void LeaveArea()
    {
        // Code of the app can close it while its visuals still leave with the area.
        LeaveAround();
        _place = null;
        LeaveHosting();
    }

    /// <summary>
    /// Gets whether the pointer finds the window itself where nothing in it takes the pointer. In an area, what is behind it must not get a press.
    /// </summary>
    protected internal override bool IsPointerTarget => _place is not null;

    /// <inheritdoc/>
    internal override bool TakesWholePlace => true;

    private sealed class Opening(long number)
    {
        public long Number => number;
    }
}
