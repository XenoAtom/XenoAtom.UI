// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

/// <summary>All windows in the areas of one window of the system: which one has the keyboard, and which one keeps others from being used.</summary>
internal sealed class InnerWindows(Window system) : IInnerWindows
{
    private readonly List<WindowArea> _areas = [];

    // It grows with each use of a window. The one of what is outside of all of them counts too: after a close the user goes back to what they used before.
    private long _lastUse;
    private long _outsideUse;
    private Visual? _outside;

    public Window? Active { get; private set; }

    /// <summary>Gets the windows of a window of the system. The first area makes them.</summary>
    public static InnerWindows Get(Window system) => (InnerWindows)(system.Inner ??= new InnerWindows(system));

    /// <summary>Gets the area over the content of a window, for the other windows of an app on a system that shows only one.</summary>
    public static WindowArea GetOver(Window system) => (WindowArea)(system.Over ??= new WindowArea(isOver: true));

    public void Add(WindowArea area) => _areas.Add(area);

    /// <summary>An area leaves the window with all that is in it.</summary>
    public void Remove(WindowArea area)
    {
        _areas.Remove(area);
        if (Active is { } active && area.IsSelfOrAround(active))
        {
            Active = null;
            area.ShowStates(null);
        }
    }

    public bool IsBlocked(Visual visual) => FindBlocking(visual) is not null;

    /// <summary>Finds the window that has to be closed before a visual can be used. It can be on the screen.</summary>
    private Window? FindBlocking(Visual? visual)
    {
        if (!HasModal())
        {
            return null;
        }

        for (var around = visual; around is not null; around = around.Parent)
        {
            if (around is Window window && FindModal(window, visual!) is { } modal)
            {
                return FindModal(modal) ?? modal;
            }
        }

        return null;
    }

    public Window? FindModal(Window owner) => FindModal(owner, owner) is { } modal ? FindModal(modal) ?? modal : null;

    /// <summary>
    /// Finds an open window that keeps a visual in its owner from being used. It does not keep what is in itself, nor the windows that belong to it. It can be on the screen when its owner is in an area.
    /// </summary>
    private Window? FindModal(Window owner, Visual visual)
    {
        var windows = system.Application!.OpenWindows;
        for (var i = windows.Count - 1; i >= 0; i--)
        {
            if (windows[i] is { IsModal: true, IsClosing: false, IsMoving: false } modal && ReferenceEquals(modal.Owner, owner) && (modal.IsInner || owner.IsInner) && !IsOf(modal, visual))
            {
                return modal;
            }
        }

        return null;
    }

    private static bool IsOf(Window modal, Visual visual)
    {
        for (var around = visual; around is not null; around = around.Parent)
        {
            for (var window = around as Window; window is not null; window = window.Owner)
            {
                if (ReferenceEquals(window, modal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool HasModal()
    {
        var windows = system.Application!.OpenWindows;
        for (var i = 0; i < windows.Count; i++)
        {
            if (windows[i].IsModal)
            {
                return true;
            }
        }

        return false;
    }

    public void AddAbove(Visual visual, ref List<RectF64>? places)
    {
        var layer = Window.GetLayer(visual);

        // What is in a window over the content lies above all areas in the content.
        var over = system.Over is { } last && last.IsSelfOrAround(visual) ? last : null;
        foreach (var area in _areas)
        {
            if (over?.IsSelfOrAround(area) == false || !ReferenceEquals(Window.GetLayer(area), layer))
            {
                // A menu or a dialog lies above all windows. An area can also be in a dialog.
                continue;
            }

            if (FindInner(area) is { } around && !around.IsSelfOrAround(visual))
            {
                // Its windows are in another window, which counts for them.
                continue;
            }

            // Those that come later lie above. When the visual is not in one of them, all do.
            for (var i = area.Borders.FindIndex(border => border.IsSelfOrAround(visual)) + 1; i < area.Borders.Count; i++)
            {
                var border = area.Borders[i];
                if (border.IsEffectivelyVisible)
                {
                    (places ??= []).Add(new RectF64(border.ShownWindow.GetPositionInWindow(), border.ShownWindow.Bind.Size.Peek()));
                }
            }
        }
    }

    public void OnPressed(Visual? found)
    {
        if ((FindBlocking(found) ?? FindInner(found)) is { } pressed)
        {
            Activate(pressed);
        }
    }

    /// <summary>Brings a window to the front and gives it the keyboard, or the one that has to be closed before it.</summary>
    public void Activate(Window window)
    {
        window = FindBlocking(window) ?? window;
        if (!window.IsInner)
        {
            // It is on the screen, where another one can wait for its answer again.
            (window.GetModalWindow() ?? window).Activate();
            return;
        }

        if (!ReferenceEquals(window.SystemWindow, system))
        {
            window.Activate();
            return;
        }

        for (Visual? around = window; around is not null; around = around.Parent)
        {
            (around as WindowBorder)?.BringToFront();
        }

        if (system.IsClosing || !window.IsEffectivelyVisible)
        {
            return;
        }

        var dialog = system.FindModalLayer(window);
        if (dialog is null or { InnerOwner: not null })
        {
            // A dialog over all of them keeps the keyboard.
            system.FocusRoot((Visual?)dialog ?? window);
        }
    }

    public void OnFocusMoved()
    {
        if (system.Application is null || system.IsClosing)
        {
            return;
        }

        // While nobody has the keyboard for a moment, such as when a menu closes, the same window goes on.
        if (system.KeyPlace is { } place)
        {
            var next = FindInner(place);
            if (next is null)
            {
                (_outside, _outsideUse) = (place, ++_lastUse);
            }

            if (!ReferenceEquals(next, Active))
            {
                Active = next;
                for (Visual? around = next; around is not null; around = around.Parent)
                {
                    if (around is WindowBorder border)
                    {
                        border.LastUse = ++_lastUse;
                        border.Area.SetActive(border.ShownWindow);

                        // Code of the app can have given it the keyboard.
                        border.BringToFront();
                    }
                }

                UpdateStates();
                return;
            }
        }

        Mirror();
    }

    public void UpdateStates()
    {
        var active = system.IsActive ? Active : null;
        for (var i = 0; i < _areas.Count; i++)
        {
            _areas[i].ShowStates(active);
        }

        Mirror();

        // Code of the app runs here, and can open and close others.
        for (var i = 0; i < _areas.Count;)
        {
            i = _areas[i].TellState() ? 0 : i + 1;
        }
    }

    public void ShowDialogs()
    {
        foreach (var area in _areas)
        {
            foreach (var border in area.Borders)
            {
                border.Scrim = system.FindScrim(border.ShownWindow);
            }
        }
    }

    public void Mirror()
    {
        var focused = system.FocusedNow;
        foreach (var area in _areas)
        {
            foreach (var border in area.Borders)
            {
                var window = border.ShownWindow;
                window.MirrorFocus(window.IsSelfOrAround(focused) ? focused : null, system.IsFocusVisible);
                window.MirrorScale(system.Scale);
            }
        }
    }

    /// <summary>The window with the keyboard goes. The user goes on where they were before.</summary>
    public void GoBackFrom(WindowBorder border)
    {
        if (system.IsClosing || Active is not { } active || !GoesWith(border, active))
        {
            return;
        }

        using var handOver = system.HandFocusOver();
        var next = default(WindowBorder);
        if (border.ShownWindow.Owner is { IsInner: true } owner && owner.IsEffectivelyVisible && !IsLeaving(owner) && ReferenceEquals(owner.SystemWindow, system))
        {
            Activate(owner);
            return;
        }

        foreach (var area in _areas)
        {
            foreach (var other in area.Borders)
            {
                if (!GoesWith(border, other.ShownWindow) && other.IsEffectivelyVisible && !IsLeaving(other.ShownWindow) && other.LastUse > (next?.LastUse ?? 0))
                {
                    next = other;
                }
            }
        }

        if (next is not null && next.LastUse > _outsideUse)
        {
            Activate(next.ShownWindow);
        }
        else if (!GoOutside())
        {
            system.FocusNothingIn(system);
        }
    }

    /// <summary>A window has gone. Without a control elsewhere that can have the keyboard, it was still there until now.</summary>
    public void Forget(WindowBorder border)
    {
        if (Active is { } active && border.IsSelfOrAround(active))
        {
            OnFocusMoved();
            if (Active is { } still && border.IsSelfOrAround(still))
            {
                Active = null;
                if (!system.IsClosing)
                {
                    UpdateStates();
                }
            }
        }
    }

    public void Forget(Visual visual)
    {
        if (ReferenceEquals(visual, _outside))
        {
            _outside = null;
        }
    }

    /// <summary>Gets whether a window goes when another one does: it is in it, or belongs to it.</summary>
    private static bool GoesWith(WindowBorder border, Window window)
    {
        for (Window? around = window; around is not null; around = around.BelongsTo)
        {
            if (border.IsSelfOrAround(around))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether a window closes now, or closes with one that does.</summary>
    private static bool IsLeaving(Window window)
    {
        for (Window? around = window; around is not null; around = around.BelongsTo)
        {
            if (around.IsClosing || around.IsMoving)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The keyboard goes to what is outside of all windows in areas.</summary>
    /// <returns>Whether a control there has it.</returns>
    private bool GoOutside()
    {
        if (_outside is { } outside && ReferenceEquals(outside.SystemWindow, system) && system.SetFocus(outside))
        {
            return true;
        }

        return system.FocusFirst(system);
    }

    public bool Navigate(in InputEvent input)
    {
        switch (input.Key)
        {
            case Key.F6 when (input.Modifiers & ~KeyModifiers.Shift) == KeyModifiers.Control:
                return GoToNext(isBackwards: (input.Modifiers & KeyModifiers.Shift) != 0);
            case Key.F4 when input.Modifiers == KeyModifiers.Control && Active is { } closing:
                // One that waits for a modal window comes to the front with this one, as when its button closes it.
                closing.RequestCloseBySystem(CloseReason.User);
                return true;

            // On a Mac Option+- writes a dash.
            case Key.Minus when input.Modifiers == (system.Application!.KeyboardStyle == KeyboardStyle.Mac ? KeyModifiers.Control : KeyModifiers.Alt) && Active is { InnerPlace: WindowBorder border }:
                border.OpenMenu(position: null);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Goes to the next window in the order in which they were opened. After the last one comes what is outside of them.</summary>
    /// <returns><see langword="true"/> when focus moved or a layer was dismissed.</returns>
    public bool GoToNext(bool isBackwards)
    {
        var hadDismissed = system.HasDismissed;
        system.DismissLayers();
        if (system.Application is not { OpenWindows: var windows } || system.FindModalLayer(inner: null) is not null)
        {
            // A menu that closes can close the window, and a dialog over all of them comes first.
            return hadDismissed;
        }

        var index = Active is { } active ? IndexOf(windows, active) : isBackwards ? windows.Count : -1;
        for (index += isBackwards ? -1 : 1; index >= 0 && index < windows.Count; index += isBackwards ? -1 : 1)
        {
            if (windows[index] is { IsInner: true, IsEffectivelyVisible: true } next && ReferenceEquals(next.SystemWindow, system) && !IsBlocked(next))
            {
                Activate(next);
                system.ShowFocus();
                return true;
            }
        }

        if (Active is not null)
        {
            var before = Active;
            if (!GoOutside())
            {
                // There is nothing to use, so the way goes around.
                Active = null;
                GoToNext(isBackwards);
                if (Active is null)
                {
                    Activate(before);
                }
            }
            else
            {
                system.ShowFocus();
            }

            return true;
        }

        return hadDismissed;

        static int IndexOf(IReadOnlyList<Window> windows, Window window)
        {
            for (var i = 0; i < windows.Count; i++)
            {
                if (ReferenceEquals(windows[i], window))
                {
                    return i;
                }
            }

            return -1;
        }
    }

    /// <summary>Finds the innermost window in an area around a visual, also from a menu of it.</summary>
    private static Window? FindInner(Visual? visual)
    {
        for (; visual is not null; visual = visual.Parent)
        {
            switch (visual)
            {
                case WindowBorder border:
                    return border.ShownWindow;
                case Window window:
                    return window.IsInner ? window : null;
            }
        }

        return null;
    }
}
