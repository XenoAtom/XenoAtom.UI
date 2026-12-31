// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI;

/// <summary>
/// Brings an open window to another place, with those that belong to it: from an area to the screen, back, or to another area. Nobody is asked and nobody hears of a close, because all of them stay open.
/// </summary>
/// <remarks>
/// The visuals leave the one place and come into the other one, so code of the app runs on the way. When it closes a window meanwhile, this one closes instead of opening again. When it fails, the windows
/// arrive nevertheless, and the first error comes at the end.
/// </remarks>
/// <param name="application">The application, or <see langword="null"/> when neither place is in a window that is open.</param>
/// <param name="open">Opens a window in the new place.</param>
internal sealed class WindowMove(Application? application, Action<Window> open)
{
    // A window that leaves can open another one, which leaves too. Without an end the move would have none.
    private const int MaxNew = 16;

    private readonly List<Window> _taken = [];
    private readonly long _start = Window.LastOpening;
    private WindowMove? _outer;
    private ExceptionDispatchInfo? _error;
    private int _new;

    /// <summary>Moves a window.</summary>
    /// <exception cref="InvalidOperationException">The visuals of a window that belongs to it come into their place at this moment.</exception>
    public void Run(Window window)
    {
        VerifyCanGo(window);
        if (application is null)
        {
            Go(window);
        }
        else
        {
            // Code of the app can move another one on the way.
            (_outer, application.Move) = (application.Move, this);
            try
            {
                Go(window);
            }
            finally
            {
                application.Move = _outer;
            }
        }

        _error?.Throw();
    }

    /// <summary>Closes the windows that stand nowhere now and belong to one that closes.</summary>
    public void CloseOwned(Window window)
    {
        for (var i = _taken.Count - 1; i >= 0; i--)
        {
            if (_taken[i] is { IsMoving: true } owned && ReferenceEquals(owned.Owner, window) && IsNowhere(owned))
            {
                Close(owned);
            }
        }

        _outer?.CloseOwned(window);
    }

    private static bool IsNowhere(Window window) => window.InnerPlace is null && window.View is null;

    private void Go(Window window)
    {
        TakeOut(window, _taken);
        for (var i = 0; i < _taken.Count; i++)
        {
            var next = _taken[i];
            if (!next.IsMoving)
            {
                // It has closed with the one to which it belongs.
                continue;
            }

            if (next.HasToClose || next.Owner is { IsOpen: false })
            {
                Close(next);
                continue;
            }

            // It can close when it arrives, and then it has told so.
            var hasClosed = false;
            next.Closed += OnClosed;
            next.IsMoving = false;
            try
            {
                open(next);
            }
            catch (Exception exception)
            {
                Keep(exception);
                if (!hasClosed && IsNowhere(next))
                {
                    Close(next);
                }
            }
            finally
            {
                next.Closed -= OnClosed;
            }

            void OnClosed(object? sender, EventArgs e) => hasClosed = true;
        }
    }

    private void VerifyCanGo(Window window)
    {
        if (application is null)
        {
            return;
        }

        foreach (var other in application.OpenWindows)
        {
            for (var owner = other.IsOpening ? other.Owner : null; owner is not null; owner = owner.Owner)
            {
                if (ReferenceEquals(owner, window))
                {
                    other.VerifyCanGo();
                }
            }
        }
    }

    /// <summary>Takes a window out of its place. The window system closes what belongs to a window together with it, so this goes first.</summary>
    /// <param name="window">The window.</param>
    /// <param name="taken">Gets the windows, each one before those that belong to it.</param>
    private void TakeOut(Window window, List<Window> taken)
    {
        // From here on a close waits until all have left.
        window.IsMoving = true;
        var area = (window.InnerPlace as WindowBorder)?.Area;
        TakeOwned(window, area, taken);
        taken.Insert(0, window);
        window.KeepFocus();
        try
        {
            if (window.InnerPlace is { } place)
            {
                window.Seen = window.SystemWindow?.View is { } around && place.SeenPlace is { } seen ? (around, seen) : null;
                place.Remove();
            }
            else
            {
                application!.TakeFromScreen(window);
            }
        }
        catch (Exception exception)
        {
            Keep(exception);
        }

        // What has left can have opened another one that belongs to it.
        var late = new List<Window>();
        TakeOwned(window, area, late);
        taken.AddRange(late);
    }

    private void TakeOwned(Window window, WindowArea? area, List<Window> taken)
    {
        while (FindOwned(window, area) is { } owned)
        {
            _new += owned.OpenedAt > _start ? 1 : 0;
            TakeOut(owned, taken);
        }
    }

    private Window? FindOwned(Window window, WindowArea? area)
    {
        if (application is not null)
        {
            var windows = application.OpenWindows;
            for (var i = windows.Count - 1; i >= 0; i--)
            {
                if (IsOwned(windows[i]))
                {
                    return windows[i];
                }
            }
        }

        // The application does not know those in an area that is in no window.
        return area?.Borders.FindLast(border => IsOwned(border.ShownWindow))?.ShownWindow;

        // One in an area of the window itself comes along with it.
        bool IsOwned(Window other)
        {
            if (other is { IsClosing: false, IsMoving: false } && (_new < MaxNew || other.OpenedAt <= _start) && !window.IsSelfOrAround(other))
            {
                for (var owner = other.Owner; owner is not null; owner = owner.Owner)
                {
                    if (ReferenceEquals(owner, window))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>Closes a window that stands nowhere, and before it those that belong to it.</summary>
    private void Close(Window window)
    {
        (window.IsMoving, window.IsClosing) = (false, true);
        if (application is not null)
        {
            Keep(application.RemoveOwned(window));
        }
        else
        {
            CloseOwned(window);
        }

        Keep(WindowArea.CloseIn(window));
        window.IsClosing = false;
        window.EndOpen();
        try
        {
            window.TellClosed();
        }
        catch (Exception exception)
        {
            Keep(exception);
        }
    }

    private void Keep(ExceptionDispatchInfo? error) => _error ??= error;

    private void Keep(Exception exception) => _error ??= ExceptionDispatchInfo.Capture(exception);
}
