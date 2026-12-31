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

    public bool IsBlocked(Visual visual)
    {
        if (!HasModal())
        {
            return false;
        }

        for (var around = visual; around is not null; around = around.Parent)
        {
            if (around is Window window && FindModal(window, visual) is not null)
            {
                return true;
            }
        }

        return false;
    }

    public Window? FindModal(Window owner) => FindModal(owner, owner) is { } modal ? FindModal(modal) ?? modal : null;

    /// <summary>Finds an open window that keeps a visual in its owner from being used. It does not keep what is in itself, nor the windows that belong to it.</summary>
    private Window? FindModal(Window owner, Visual visual)
    {
        var windows = system.Application!.OpenWindows;
        for (var i = windows.Count - 1; i >= 0; i--)
        {
            if (windows[i] is { IsModal: true, IsInner: true, IsClosing: false } modal && ReferenceEquals(modal.Owner, owner) && !IsOf(modal, visual))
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
            if (windows[i] is { IsModal: true, IsInner: true })
            {
                return true;
            }
        }

        return false;
    }

    public bool IsCovered(Visual visual, RectF64 bounds)
    {
        for (var around = visual; around is not null; around = around.PlaceParent)
        {
            if (around is Layer)
            {
                return false;
            }
        }

        // What is in a window over the content lies above all areas in the content.
        var over = system.Over is { } last && last.IsSelfOrAround(visual) ? last : null;
        foreach (var area in _areas)
        {
            if (over?.IsSelfOrAround(area) == false)
            {
                continue;
            }

            // Those that come later lie above. When the visual is not in one of them, all do.
            for (var i = area.Borders.FindIndex(border => border.IsSelfOrAround(visual)) + 1; i < area.Borders.Count; i++)
            {
                var border = area.Borders[i];
                if (border.IsEffectivelyVisible && new RectF64(border.ShownWindow.GetPositionInWindow(), border.ShownWindow.Bind.Size.Peek()).IntersectsWith(bounds))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public void OnPressed(Visual? found)
    {
        for (var around = found; around is not null; around = around.Parent)
        {
            if (around is Window window && FindModal(window) is { } modal && !IsOf(modal, found!))
            {
                Activate(modal);
                return;
            }
        }

        if (FindInner(found) is { } pressed)
        {
            Activate(pressed);
        }
    }

    /// <summary>Brings a window to the front and gives it the keyboard, or the one that has to be closed before it.</summary>
    public void Activate(Window window)
    {
        window = FindModal(window) ?? window;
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
        if (system.IsClosing || Active is not { } active || !border.IsSelfOrAround(active))
        {
            return;
        }

        var next = default(WindowBorder);
        if (border.ShownWindow.Owner is { IsInner: true } owner && owner.IsEffectivelyVisible && ReferenceEquals(owner.SystemWindow, system))
        {
            Activate(owner);
            return;
        }

        foreach (var area in _areas)
        {
            foreach (var other in area.Borders)
            {
                if (!ReferenceEquals(other, border) && !border.IsSelfOrAround(other) && other.IsEffectivelyVisible && other.LastUse > (next?.LastUse ?? 0))
                {
                    next = other;
                }
            }
        }

        if (next is not null && next.LastUse > _outsideUse)
        {
            Activate(next.ShownWindow);
        }
        else
        {
            GoOutside();
        }
    }

    /// <summary>The keyboard goes to what is outside of all windows in areas.</summary>
    /// <returns>Whether a control there has it.</returns>
    private bool GoOutside()
    {
        if (_outside is { } outside && ReferenceEquals(outside.SystemWindow, system) && system.SetFocus(outside))
        {
            return true;
        }

        if (system.FocusFirst(system))
        {
            return true;
        }

        system.FocusRoot(system);
        return false;
    }

    public void Navigate(in InputEvent input)
    {
        switch (input.Key)
        {
            case Key.F6 when (input.Modifiers & ~KeyModifiers.Shift) == KeyModifiers.Control:
                GoToNext(isBackwards: (input.Modifiers & KeyModifiers.Shift) != 0);
                break;
            case Key.F4 when input.Modifiers == KeyModifiers.Control:
                Active?.RequestClose();
                break;

            // On a Mac Option+- writes a dash.
            case Key.Minus when input.Modifiers == (system.Application!.KeyboardStyle == KeyboardStyle.Mac ? KeyModifiers.Control : KeyModifiers.Alt) && Active is { } active:
                (active.InnerPlace as WindowBorder)?.OpenMenu(position: null);
                break;
        }
    }

    /// <summary>Goes to the next window in the order in which they were opened. After the last one comes what is outside of them.</summary>
    public void GoToNext(bool isBackwards)
    {
        system.DismissLayers();
        var windows = system.Application!.OpenWindows;
        var index = Active is { } active ? IndexOf(windows, active) : isBackwards ? windows.Count : -1;
        for (index += isBackwards ? -1 : 1; index >= 0 && index < windows.Count; index += isBackwards ? -1 : 1)
        {
            if (windows[index] is { IsInner: true, IsEffectivelyVisible: true } next && ReferenceEquals(next.SystemWindow, system))
            {
                Activate(next);
                system.ShowFocus();
                return;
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
        }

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
