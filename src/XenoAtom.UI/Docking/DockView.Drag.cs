// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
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
        var (row, place) = (view.TabsPart.Bind.Size.Peek(), e.GetPosition(view.TabsPart));
        if (_drag is not null || view.Parent is not DockGround ground || !_byTab.TryGetValue(tab, out var pane) || !CanLift(pane) || (place.X > -LiftX && place.X < row.Width + LiftX && place.Y > -LiftY && place.Y < row.Height + LiftY))
        {
            return false;
        }

        var (grip, corner) = (view.Grip, view.ContentPart.GetPositionInWindow());
        view.CancelDrag();
        return Start(new DockDrag(this, [pane], tab, grip, new RectF64(corner, view.ContentPart.Bind.Size.Peek())) { Ground = ground, HomeWindow = HasHeldWindows ? GetWindowOf([pane]) : null });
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
            Ground = ground, HomeWindow = HasHeldWindows ? GetWindowOf(panes) : null, IsGroup = true, RowWidth = Math.Max(size.Width, width - view.Row.Bind.Spacing.Peek()),
        });
    }

    /// <summary>Gets the window that has nothing else than these panes.</summary>
    private string? GetWindowOf(List<DockPane> panes)
    {
        if (Bind.Layout.Peek().WindowOf(panes[0].Key) is not { } window)
        {
            return null;
        }

        foreach (var group in DockLayout.GroupsOf(window.Content))
        {
            if (GetOpen(group).Exists(pane => !panes.Contains(pane)))
            {
                return null;
            }
        }

        return window.Id;
    }

    private bool CanLift(DockPane pane) => CanChange && !Bind.IsLocked.Peek() && pane.Bind.CanMove.Peek();

    private bool Start(DockDrag drag)
    {
        _drag = drag;
        var data = new DragData(drag)
        {
            Allowed = DropEffect.Move,
            Target = drag.Ground,
            CreateOverlay = () => Lift(drag),
            Outside = HasHeldWindows && (CanHaveWindows || drag.HomeWindow is not null) ? this : null,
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

        drag.IsOutside = false;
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
    internal void Drop(DockDrag drag, DockGround ground)
    {
        if (drag.Place is not null && Bind.Previewed.Peek() is { } next && CanChange)
        {
            Change(next);
            ground.SystemWindow?.Announce(Describe(drag.Pane, drag.Place));
        }
    }

    /// <summary>Shows where all is when the pane goes to a place.</summary>
    /// <param name="place">The place, or <see langword="null"/> when it goes back.</param>
    internal void Preview(DockPlace? place)
    {
        if (_drag is not { } drag || (drag.Wanted == place && Bind.Previewed.Peek() is not null))
        {
            return;
        }

        var layout = Bind.Layout.Peek();
        drag.Wanted = place;
        drag.Place = place is { } wanted && IsRight(drag, wanted) ? place : null;
        Previewed = drag.Place is { } next ? drag.GetNext(layout, next) : layout;
    }

    /// <summary>Gets whether the app lets it go to a place.</summary>
    internal bool IsRight(DockDrag drag, DockPlace place)
    {
        if (Accepts is not { } accepts)
        {
            return true;
        }

        var next = drag.GetNext(Bind.Layout.Peek(), place);
        foreach (var pane in drag.Panes)
        {
            if (!accepts(pane, next))
            {
                return false;
            }
        }

        return true;
    }

    private DockCard Lift(DockDrag drag)
    {
        drag.Tab.View?.Remove(drag.Tab);
        drag.Tab.IsLifted = true;
        (drag.IsLifted, drag.HasLeft) = (true, true);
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
