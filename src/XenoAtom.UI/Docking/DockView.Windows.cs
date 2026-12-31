// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Docking;

public partial class DockView : IDragOutside
{
    // The windows beside the main one that are open now, by their name in the layout, and the place that the layout has given to one that floats.
    private readonly Dictionary<string, (Window Window, DockGround Ground, RectF64? Place)> _windows = [];

    // Has the windows that float inside of the main one, above its panes. It is there from the first one on.
    private WindowArea? _area;

    // They open and close also while the main window is minimized and has no frames.
    private IDisposable? _windowFollower;

    /// <summary>
    /// Gets or sets whether a pane can have a window of the system. By default <see langword="true"/>. Otherwise, and on a window system with one window, it floats inside of the main one. An app that
    /// wants neither says so with <see cref="Accepts"/>.
    /// </summary>
    [Bindable]
    public partial bool CanHaveWindows { get; set; } = true;

    /// <summary>Gets whether a pane that leaves the main window gets one of the system.</summary>
    internal bool HasSeveralWindows => CanHaveWindows && (Application.Current.Features & PlatformFeatures.SeveralWindows) != 0;

    /// <inheritdoc/>
    bool IDragOutside.HoldsSource => _drag is { HomeWindow: not null };

    /// <summary>Gets the groups of the window beside the main one with which the user works, or <see langword="null"/>.</summary>
    private DockGround? ActiveGround
    {
        get
        {
            foreach (var (window, ground, _) in _windows.Values)
            {
                if (window.IsActive)
                {
                    return ground;
                }
            }

            return null;
        }
    }

    /// <summary>Gets the window in which a part of the layout is, when it is open.</summary>
    internal Window? FindOpenWindow(string? id) => id is null ? Window : _windows.TryGetValue(id, out var open) ? open.Window : null;

    /// <inheritdoc/>
    bool IDragOutside.HasPlaceIn(Window window)
    {
        if (ReferenceEquals(window, SystemWindow))
        {
            return true;
        }

        foreach (var (own, _, _) in _windows.Values)
        {
            if (ReferenceEquals(own, window))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    void IDragOutside.MoveOutside(PointF64 position)
    {
        if (_drag is not { } drag)
        {
            return;
        }

        if (!drag.IsOutside)
        {
            if (drag.HomeWindow is null && drag.Ground?.SystemWindow is { } last && ReferenceEquals(last, drag.Source) && IsAtEdge(last.Bind.Size.Peek(), position))
            {
                // A hand that shakes at the edge would open and close a window again and again.
                return;
            }

            LeaveGround(drag);
            (drag.IsOutside, drag.IsLifted) = (true, false);

            // It flies from the hand only inside of a window.
            drag.Tab.GetEffects().Flight = null;
            drag.Tab.Page.GetEffects().Flight = null;
            Version++;
        }

        // A pane that is alone in its window has all that it could get.
        Preview(drag.IsAlone ? null : DockPlace.Window(drag.WindowSize));
        HoldWindow(drag);
    }

    private static bool IsAtEdge(SizeF64 size, PointF64 point) => new RectF64(-DockGround.Shake, -DockGround.Shake, size.Width + DockGround.Shake, size.Height + DockGround.Shake).Contains(point);

    /// <inheritdoc/>
    void IDragOutside.Miss()
    {
        if (_drag is { } drag)
        {
            LeaveGround(drag);
            Preview(null);
            HoldWindow(drag);
        }
    }

    /// <inheritdoc/>
    bool IDragOutside.DropOutside()
    {
        if (_drag is not { } drag || (!drag.IsAlone && drag.Place is null))
        {
            return false;
        }

        drag.IsDropped = true;
        if (!drag.IsAlone && FindDropped(drag) is { } next)
        {
            Change(next, drag.Panes);
            SystemWindow?.Announce(Describe(drag.Pane, drag.Place));
        }

        return true;
    }

    /// <summary>Says to the window at the pointer how it is held.</summary>
    private void HoldWindow(DockDrag drag)
    {
        var id = !drag.HoldsWindows ? null : drag.HomeWindow ?? (drag.IsOutside ? Bind.Previewed.Peek()?.WindowOf(drag.Key)?.Id : null);
        if (id is not null && _windows.TryGetValue(id, out var open))
        {
            open.Window.Grip = CreateGrip(drag, open.Ground);
        }
    }

    private WindowGrip CreateGrip(DockDrag drag, DockGround? ground) => new((ground?.GetTabCorner(drag.Tab) ?? default) + new SizeF64(drag.Grip.X, drag.Grip.Y)) { IsUnseen = drag.HomeWindow is not null && !drag.IsOutside };

    /// <summary>The user holds no window any more.</summary>
    private void LetWindowGo(DockDrag drag)
    {
        if (!drag.IsDropped && FindOpenWindow(drag.HomeWindow) is { Grip: { } grip } home)
        {
            home.Grip = grip with { IsCanceled = true, IsUnseen = false };
        }

        // During the drag none has closed that was kept for the pointer, and none has opened that nobody could hold.
        Application.Current.Dispatcher.Post(() =>
        {
            foreach (var (window, _, _) in _windows.Values)
            {
                window.Grip = null;
            }

            if (_drag is null && _windowFollower is not null)
            {
                ShowWindows(Bind.Layout.Peek().Windows);
            }
        });
    }

    /// <summary>Opens the windows that the layout has, and closes those that it does not have any more.</summary>
    private void ShowWindows(ImmutableArray<DockWindow> wanted)
    {
        foreach (var (id, open) in _windows)
        {
            if (_drag?.SourceId != id && !Has(wanted, id))
            {
                _windows.Remove(id);
                Leave(open.Window);
                open.Window.Close();
            }
        }

        var later = _drag is { HoldsWindows: false } drag ? Bind.Previewed.Peek()?.WindowOf(drag.Key)?.Id : null;
        foreach (var window in wanted)
        {
            if (_windows.ContainsKey(window.Id))
            {
                Place(window);
            }
            else if (window.Id != later && HasThere(window))
            {
                Open(window);
            }
        }

        bool Has(ImmutableArray<DockWindow> windows, string id)
        {
            foreach (var window in windows)
            {
                if (window.Id == id)
                {
                    return HasThere(window);
                }
            }

            return false;
        }
    }

    /// <summary>A window closes. When the user has worked there, the pane before gets the keyboard.</summary>
    private void Leave(Window window)
    {
        // One that floats has the keyboard of the main window also while the user works with another app. It is the active one of its area also while the keyboard is beside the area.
        var hasKeyboard = window.IsInner
            ? ReferenceEquals(_area?.ActiveWindow, window) && (window.SystemWindow?.FocusedNow is not { } focused || window.IsSelfOrAround(focused))
            : window.IsActive;
        if (hasKeyboard && _focusNext is null)
        {
            FocusBack();
        }
    }

    /// <summary>Gets whether a window has a pane to show. One that floats goes with its last pane when this is at the pointer.</summary>
    private bool HasThere(DockWindow window)
    {
        var lifted = FloatsInside(window) ? Lifted : null;
        foreach (var group in DockLayout.GroupsOf(window.Content))
        {
            if (GetOpen(group).Exists(pane => lifted?.Has(pane.Key) != true))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether a window floats inside of the main one, and is none of the system.</summary>
    private bool FloatsInside(DockWindow window) => window.Place is not null || !HasSeveralWindows;

    /// <summary>Gives a window that is open the place that the layout has for it now. What the user has moved is in the layout already.</summary>
    private void Place(DockWindow wanted)
    {
        var (window, ground, last) = _windows[wanted.Id];
        var isInside = FloatsInside(wanted);
        if (isInside != window.IsInner && _drag is null)
        {
            // It goes from the screen into the main window, or back, with all that is in it.
            Show(window, isInside);
            last = null;
            foreach (var row in _rows.Values)
            {
                if (ReferenceEquals(row.Parent, ground))
                {
                    row.IsFloating = isInside;
                }
            }
        }

        var place = isInside && wanted.Place is { } corner ? new RectF64(corner, wanted.Size) : (RectF64?)null;
        if (place is { } next && place != last && window.IsInner)
        {
            _area!.SetPlace(window, next);
        }

        _windows[wanted.Id] = (window, ground, place);
    }

    private void Show(Window window, bool isInside)
    {
        // Inside, the window has both from the dock around it.
        (window.ScopeAround, window.PlaceOfKeys) = isInside ? (null, null) : (Scope, this);
        if (!isInside)
        {
            Application.Current.Show(window);
            return;
        }

        if (_area is null)
        {
            _area = new WindowArea(isOver: true);
            _area.PlaceChanged += (_, e) => OnWindowMoved(e.Window, e.To);
            AddChild(_area);
        }

        _area.Show(window);
    }

    /// <summary>The user has moved a window that floats, or given it another size.</summary>
    private void OnWindowMoved(Window window, RectF64 place)
    {
        foreach (var (id, open) in _windows)
        {
            if (ReferenceEquals(open.Window, window) && CanChange)
            {
                _windows[id] = open with { Place = place };
                Layout = Bind.Layout.Peek().WithWindowPlace(id, place);
                return;
            }
        }
    }

    /// <summary>Finds the panes below the pointer: those of the window in front that floats there, or those of the main one.</summary>
    /// <param name="ground">The one that has found the pointer.</param>
    /// <param name="point">Where the pointer is in it.</param>
    internal DockGround FindGround(DockGround ground, PointF64 point)
    {
        if (!ReferenceEquals(ground, _main) || _area is null)
        {
            return ground;
        }

        var origin = ground.GetPositionInWindow();
        point = new PointF64(origin.X + point.X, origin.Y + point.Y);
        var windows = _area.Windows;
        for (var i = windows.Count - 1; i >= 0; i--)
        {
            if (windows[i] is { Content: DockGround other, IsEffectivelyVisible: true } && new RectF64(other.GetPositionInWindow(), other.Bind.Size.Peek()).Contains(point))
            {
                return other;
            }
        }

        return ground;
    }

    /// <summary>Finds where the window of the pane at the pointer would float, whole in the main one and with the tab below the hand.</summary>
    /// <param name="drag">The pane.</param>
    /// <param name="pointer">Where the pointer is in the window.</param>
    /// <returns>The place in the window, or <see langword="null"/> when the pane goes somewhere else.</returns>
    internal RectF64? FindFloatingPlace(DockDrag drag, PointF64 pointer)
    {
        return drag.Place is { Kind: DockPlace.PlaceKind.Window } && !HasSeveralWindows ? GetFloatingPlace(drag, pointer) : null;
    }

    private RectF64 GetFloatingPlace(DockDrag drag, PointF64 pointer)
    {
        var (area, size) = (_main.GetShownArea(), drag.WindowSize);
        size = new SizeF64(Math.Min(size.Width, area.Width), Math.Min(size.Height, area.Height));
        var left = pointer.X - drag.Grip.X - (IsRightToLeft ? size.Width - drag.TabSize.Width : 0);
        left = Math.Round(Math.Clamp(left, area.Left, area.Right - size.Width));
        return RectF64.FromSize(left, Math.Round(Math.Clamp(pointer.Y - drag.Grip.Y, area.Top, area.Bottom - size.Height)), size.Width, size.Height);
    }

    /// <summary>Gets how large the window of a pane is that floats. Like this, something of what is below it is seen.</summary>
    private SizeF64 GetFloatingSize(SizeF64 size)
    {
        const double Largest = 2 / 3d;
        var area = _main.Area.Size;
        return new SizeF64(Math.Round(Math.Min(size.Width, area.Width * Largest)), Math.Round(Math.Min(size.Height, area.Height * Largest)));
    }

    /// <summary>Gets a place with the corner of a window that floats, which follows the pointer.</summary>
    private DockPlace GetExact(DockDrag drag, DockPlace place)
    {
        if (place.Kind != DockPlace.PlaceKind.Window || HasSeveralWindows)
        {
            return place;
        }

        // A layout counts from the start of the text.
        var (area, window) = (_main.GetShownArea(), GetFloatingPlace(drag, drag.PointInWindow));
        var left = IsRightToLeft ? area.Right - window.Right : window.Left - area.Left;
        return DockPlace.Floating(RectF64.FromSize(left, window.Top - area.Top, window.Width, window.Height));
    }

    /// <summary>Gets the layout after the drop, or <see langword="null"/> when nothing moves. The rules are asked again: since the last move the app can have changed them, and what is there.</summary>
    private DockLayout? FindDropped(DockDrag drag)
    {
        Preview(drag.Wanted);
        if (drag.Place is not { } place || !IsRight(drag, place) || Bind.Previewed.Peek() is not { } next)
        {
            return null;
        }

        // The one that is previewed has the window already that is at the pointer.
        var exact = GetExact(drag, place);
        return exact == place ? next : drag.GetNext(Bind.Layout.Peek(), exact);
    }

    private void Open(DockWindow wanted)
    {
        var id = wanted.Id;
        var ground = new DockGround(this, id);
        var hasDocument = false;
        foreach (var group in DockLayout.GroupsOf(wanted.Content))
        {
            hasDocument |= GetOpen(group).Exists(static pane => pane.IsDocument);
        }

        var window = new Window("")
        {
            Content = ground,
            TitleBar = null,
            Width = wanted.Size.Width,
            Height = wanted.Size.Height,
            PlacementKey = $"{(string.IsNullOrEmpty(Name) ? "dock" : Name)}/{id}",

            MinWidth = s_minGroup.Width,
            MinHeight = s_minGroup.Height,

            // Tools stay above the documents to which they belong.
            Owner = hasDocument ? null : SystemWindow,
            IsTool = !hasDocument,
        };
        window.Bind.FlowDirection.BindTo(new Computed<FlowDirection>(() => IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight));
        window.Bind.Title.BindTo(new Computed<string>(() => GetTitle(id)));
        window.Closing += async e =>
        {
            // When the main window closes or the system ends, the app decides, and the layout keeps the windows for the next time.
            if (e.Reason == CloseReason.User && !window.IsAskedWithOwner && Bind.Layout.Peek().FindWindow(id) is { } content)
            {
                // The question is about this window. While it is open, a pane can go somewhere else, also into a new window with the same name.
                await CloseAsync(DockLayout.GroupsOf(content.Content).SelectMany(GetOpen), pane => ReferenceEquals(FindOpenWindow(id), window) && Bind.Layout.Peek().WindowOf(pane.Key)?.Id == id).ConfigureAwait(true);

                // Somebody can have said no, and some panes cannot be closed. The layout has the window as long as it has a pane.
                e.IsCanceled = Bind.Layout.Peek().FindWindow(id) is { } left && HasThere(left);
                if (!e.IsCanceled)
                {
                    Leave(window);
                }
            }
        };
        window.Closed += (_, _) =>
        {
            if (_windows.TryGetValue(id, out var open) && ReferenceEquals(open.Window, window))
            {
                _windows.Remove(id);
            }
        };
        if (_drag is { IsOutside: true, HomeWindow: null } drag && Bind.Previewed.Peek()?.WindowOf(drag.Key)?.Id == id)
        {
            window.Grip = CreateGrip(drag, null);
        }

        _windows.Add(id, (window, ground, null));
        Show(window, FloatsInside(wanted));
        Place(wanted);
    }

    /// <inheritdoc/>
    internal override void OnScopeChanged()
    {
        foreach (var (window, _, _) in _windows.Values)
        {
            window.ScopeAround = window.IsInner ? null : Scope;
        }
    }

    /// <summary>Gets what the system shows for a window: the pane that was used last in it.</summary>
    private string GetTitle(string id)
    {
        // While its only pane is at the pointer over another window, it is there still, and has its name.
        if ((Shown.FindWindow(id) ?? Layout.FindWindow(id)) is { } window)
        {
            foreach (var group in DockLayout.GroupsOf(window.Content))
            {
                if (group.Selected is { } selected && Find(selected) is { } pane)
                {
                    return pane.Title;
                }
            }
        }

        return "";
    }

    private void StartWindows()
    {
        _windowFollower ??= Application.Current.Dispatcher.Follow(
            () =>
            {
                ReadPanes();
                return (Shown.Windows, Version, CanHaveWindows);
            },
            next => ShowWindows(next.Windows));
    }

    /// <summary>The view leaves its window, and the others with its panes close. The layout keeps them. Those that float inside go with the view.</summary>
    private void EndWindows()
    {
        _windowFollower?.Dispose();
        _windowFollower = null;
        foreach (var (id, open) in _windows.ToArray())
        {
            if (!open.Window.IsInner)
            {
                _windows.Remove(id);
                open.Window.Close();
            }
        }
    }
}
