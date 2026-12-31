// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Docking;

public partial class DockView
{
    // So far a tab leaves its row before it is lifted. To the side it is further, because that is also the way to another place in the row.
    private const double LiftY = 10;
    private const double LiftX = 24;

    private DockDrag? _drag;

    /// <summary>Gets what the user drags now, or <see langword="null"/>.</summary>
    internal DockDrag? Drag => _drag;

    /// <summary>Gets the same once it is at the pointer and in no row any more.</summary>
    internal DockDrag? Lifted => _drag is { IsLifted: true } drag ? drag : null;

    /// <summary>Gets whether the user sees what a drag would do.</summary>
    internal bool IsPreviewing => Bind.Previewed.Peek() is not null;

    /// <summary>The pointer moves a tab that it holds. When it leaves the row, the pane goes with it.</summary>
    /// <returns>Whether the pane is at the pointer from now on.</returns>
    internal bool TryLift(TabView view, Tab tab, in PointerEvent e)
    {
        var (row, place) = (view.TabsPart.Bind.Size.Peek(), e.GetHeldPosition(view.TabsPart));
        if (_drag is not null || view.Parent is not DockGround ground || !_byTab.TryGetValue(tab, out var pane) || !CanLift(pane) || (place.X > -LiftX && place.X < row.Width + LiftX && place.Y > -LiftY && place.Y < row.Height + LiftY))
        {
            return false;
        }

        var (grip, corner) = (view.Grip, view.ContentPart.GetPositionInWindow());
        view.CancelDrag();
        var from = new RectF64(corner, view.ContentPart.Bind.Size.Peek());
        return Start(new DockDrag(this, [pane], tab, grip, from)
        {
            Ground = ground, Rows = GetRowPlaces(), IsAlone = !ground.IsInside && IsAlone([pane]), HoldsWindows = HoldsWindows(ground), WindowSize = GetWindowSize(from.Size, tab, ground, [pane]),
        });
    }

    /// <summary>The pointer takes a whole group by the free part of its row.</summary>
    internal bool TryLiftGroup(TabView view)
    {
        if (_drag is not null || view.Parent is not DockGround ground || view.OpenTab is not { } tab || !_byTab.TryGetValue(tab, out var open))
        {
            return false;
        }

        if (Bind.Layout.Peek().GroupOf(open.Key) is not { } group)
        {
            return false;
        }

        var panes = GetOpen(group);
        panes.Remove(open);
        panes.Insert(0, open);
        if (!panes.TrueForAll(CanLift))
        {
            return false;
        }

        // The open tab goes to the pointer, wherever it was in the row.
        var (size, width) = (tab.Bind.Size.Peek(), 0d);
        foreach (var other in view.Tabs)
        {
            width += other.Bind.Size.Peek().Width + view.Row.Bind.Spacing.Peek();
        }

        return Start(new DockDrag(this, panes, tab, new PointF64(size.Width / 2, size.Height / 2), new RectF64(view.ContentPart.GetPositionInWindow(), view.ContentPart.Bind.Size.Peek()))
        {
            Ground = ground, Rows = GetRowPlaces(), IsAlone = !ground.IsInside && IsAlone(panes), HoldsWindows = HoldsWindows(ground), IsGroup = true, RowWidth = Math.Max(size.Width, width - view.Row.Bind.Spacing.Peek()),
            WindowSize = GetWindowSize(view.ContentPart.Bind.Size.Peek(), tab, ground, panes),
        });
    }

    /// <summary>Gets whether these panes have a window of their own, with nothing else in it.</summary>
    private bool IsAlone(List<DockPane> panes)
        => Bind.Layout.Peek().WindowOf(panes[0].Key) is { } window && DockLayout.GroupsOf(window.Content).All(group => GetOpen(group).TrueForAll(panes.Contains));

    private bool HoldsWindows(DockGround ground) => HasSeveralWindows && (Application.Current.Features & PlatformFeatures.HeldWindows) != 0 && ground.SystemWindow!.IsPressOfMouse;

    /// <summary>Gets how large a window of its own is: as the panes were seen, and one that floats and has nothing else stays as it is.</summary>
    private SizeF64 GetWindowSize(SizeF64 content, Tab tab, DockGround ground, List<DockPane> panes)
    {
        if (ground.IsInside && IsAlone(panes))
        {
            return ground.Bind.Size.Peek();
        }

        var size = new SizeF64(Math.Max(DockDrag.LeastWidth, content.Width), Math.Max(DockDrag.LeastHeight, content.Height + tab.Bind.Size.Peek().Height));
        return HasSeveralWindows ? size : GetFloatingSize(size);
    }

    /// <summary>Gets where all rows of tabs are in their groups now.</summary>
    internal Dictionary<int, DockRowPlace> GetRowPlaces()
    {
        var places = new Dictionary<int, DockRowPlace>(_rows.Count);
        foreach (var (id, row) in _rows)
        {
            var tabs = new Dictionary<Visual, double>(row.Tabs.Count);
            foreach (var tab in row.Tabs)
            {
                if (tab.Bind.Size.Peek().Width is > 0 and var width)
                {
                    tabs.Add(tab, width);
                }
            }

            places.Add(id, new DockRowPlace(row.Bind.RowInsets.Peek().Left, row.Bind.Size.Peek().Width - row.Row.Bind.Size.Peek().Width, tabs));
        }

        return places;
    }

    /// <summary>Gets whether the user can take a pane to another place.</summary>
    private bool CanLift(DockPane pane) => CanChange && !Bind.IsLocked.Peek() && pane.Bind.CanMove.Peek();

    /// <summary>Gets whether the user can move a tab in its row.</summary>
    internal bool CanLift(Tab tab) => _byTab.TryGetValue(tab, out var pane) && CanLift(pane);

    private bool Start(DockDrag drag)
    {
        _drag = drag;
        var data = new DragData(drag)
        {
            Allowed = DropEffect.Move,

            // The main window finds what floats in it.
            Target = drag.Ground is { WindowId: not null, IsInside: false } other ? other : this,
            CreateOverlay = () => Lift(drag),
            Outside = HasSeveralWindows || drag.HomeWindow is not null ? this : null,
            Ended = _ => End(drag),
        };
        if (!drag.Ground!.SystemWindow!.StartDrag(drag.IsGroup ? drag.Ground : drag.Tab, data))
        {
            End(drag);
            return false;
        }

        return true;
    }

    /// <summary>The pointer with a pane is over a window.</summary>
    internal void MoveOver(DockDrag drag, DockGround ground, PointF64 point)
    {
        if (!ReferenceEquals(drag.Ground, ground))
        {
            LeaveGround(drag);
            drag.Ground = ground;
            Version++;
        }

        var origin = ground.GetPositionInWindow();
        (drag.IsOutside, drag.PointInWindow) = (false, new PointF64(origin.X + point.X, origin.Y + point.Y));
        Preview(ground.FindPlace(drag, point));
        HoldWindow(drag);
    }

    /// <summary>The pointer leaves a window, or the part of it with the panes.</summary>
    private void LeaveGround(DockDrag drag)
    {
        if (drag.Ground is { } ground)
        {
            ground.HideSigns();
            drag.Ground = null;
            Version++;
        }
    }

    /// <summary>The user has let a pane go over a window.</summary>
    internal void Drop(DockDrag drag)
    {
        if (FindDropped(drag) is { } next)
        {
            Change(next, drag.Panes);
            (drag.Ground?.SystemWindow ?? SystemWindow)?.Announce(Describe(drag.Pane, drag.Place));
        }
    }

    /// <summary>Shows where all is when the pane goes to a place. The app can change the layout during the drag, so this counts from the one that is there now.</summary>
    /// <param name="place">The place, or <see langword="null"/> when it goes back.</param>
    internal void Preview(DockPlace? place)
    {
        if (_drag is not { } drag)
        {
            return;
        }

        using var untracked = Run.Untracked();
        var (layout, canGo) = (Layout, CanGo(drag));
        var isSame = ReferenceEquals(drag.Layout, layout) && Previewed is not null;

        // For a window that floats it is one place wherever the pointer is, and the app can want only a part of the window.
        var isAskedAgain = place is { Kind: DockPlace.PlaceKind.Window } && !HasSeveralWindows && Accepts is not null;
        if (isSame && drag.Wanted == place && drag.CanGo == canGo && !isAskedAgain)
        {
            return;
        }

        (drag.Wanted, drag.Layout, drag.CanGo) = (place, layout, canGo);
        var next = canGo && place is { } wanted && IsRight(drag, wanted) ? place : null;
        if (!isSame || next != drag.Place)
        {
            drag.Place = next;
            Previewed = next is { } right ? drag.GetNext(layout, right) : layout;
        }
    }

    /// <summary>Something has changed that is not the place of the pointer. The hand can rest, and the user sees it at once.</summary>
    private void PreviewAgain()
    {
        if (_drag is { } drag && Bind.Previewed.Peek() is not null)
        {
            Preview(drag.Wanted);
        }
    }

    /// <summary>Gets whether what is dragged can go anywhere: the user may move all of it, and it is there as it was lifted. A function that reads it runs again when it changes.</summary>
    private bool CanGo(DockDrag drag)
    {
        var layout = Layout;
        if (!CanChange || IsLocked || layout.GroupOf(drag.Key) is not { } group)
        {
            return false;
        }

        for (var i = 0; i < drag.Panes.Count; i++)
        {
            var pane = drag.Panes[i];
            if (!pane.CanMove || layout.Find(pane.Key) is not { IsClosed: false } || !ReferenceEquals(Find(pane.Key), pane) || (drag.IsGroup && group.IndexOf(pane.Key) < 0))
            {
                return false;
            }
        }

        if (drag.IsGroup)
        {
            // Nobody has asked one that has come since then.
            foreach (var item in group.Items)
            {
                if (!item.IsClosed && !drag.Has(item.Key) && Find(item.Key) is not null)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Gets whether the panes can go to a place: the one after which it is named is seen there, and the app lets them.</summary>
    internal bool IsRight(DockDrag drag, DockPlace place)
    {
        var layout = Bind.Layout.Peek();
        return HasTarget(layout, place) && (place.Key.IsEmpty || !layout.GroupOf(place.Key)!.IsFolded) && (Accepts is null || IsAccepted(drag.Panes, drag.GetNext(layout, GetExact(drag, place))));
    }

    /// <summary>Gets whether the pane is open after which a place is named, if it is one of these.</summary>
    private bool HasTarget(DockLayout layout, DockPlace place) => place.Key.IsEmpty || (layout.Find(place.Key) is { IsClosed: false } && Find(place.Key) is not null);


    private bool IsAccepted(IReadOnlyList<DockPane> panes, DockLayout next)
    {
        if (Accepts is { } accepts)
        {
            foreach (var pane in panes)
            {
                if (!accepts(pane, next))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private DockCard Lift(DockDrag drag)
    {
        drag.Tab.View?.Remove(drag.Tab);
        drag.Tab.IsLifted = true;
        (drag.IsLifted, drag.HasLeft) = (true, true);
        drag.PeekedGroup = Bind.Layout.Peek().GroupOf(drag.Key) is { IsFolded: true } folded ? folded.Id : null;
        Peeked = null;
        Previewed ??= Bind.Layout.Peek();
        Version++;
        return new DockCard(drag);
    }

    private void End(DockDrag drag)
    {
        if (!ReferenceEquals(_drag, drag))
        {
            return;
        }

        _drag = null;
        Previewed = null;
        if (drag.PeekedGroup is { } id && Bind.Layout.Peek().GroupOf(drag.Key) is { IsFolded: true } group && group.Id == id)
        {
            // It has not gone anywhere, so it is seen as before.
            Peeked = drag.Key;
        }

        LetWindowGo(drag);
        Version++;
        if (drag.HasLeft || drag.IsOutside)
        {
            FocusLater(drag.Key);
        }
    }

    internal DockKey? FindOther(DockGroup group, DockDrag drag)
    {
        foreach (var item in group.Items)
        {
            if (!drag.Has(item.Key) && !item.IsClosed && Find(item.Key) is not null)
            {
                return item.Key;
            }
        }

        return null;
    }

    private DockKey? FindOther(DockGroup group, DockKey key)
    {
        foreach (var item in group.Items)
        {
            if (item.Key != key && !item.IsClosed && Find(item.Key) is not null)
            {
                return item.Key;
            }
        }

        return null;
    }
}
