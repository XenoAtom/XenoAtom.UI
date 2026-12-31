// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Docking;

public partial class DockView
{
    // So far a tab leaves its row before it is lifted. To the side it is further, because that is also the way to another place in the row.
    private const double LiftY = 10;
    private const double LiftX = 24;

    // The edge of the whole area, where a side of its own begins.
    private const double Band = 24;

    // The same where a row of tabs is: there the pointer means the tabs.
    private const double RowBand = 6;

    // How deep the sides of a group are, as a part of it and in units.
    private const double SidePart = .3;
    private const double LeastSide = 30;
    private const double LargestSide = 260;

    // So much the hand can shake at the border of two places.
    private const double Shake = 6;

    // A new side takes this much of the window at most.
    private const double LargestEdge = .4;

    private DockDrag? _drag;

    /// <summary>The pointer moves a tab that it holds. When it leaves the row, the pane goes with it.</summary>
    /// <returns>Whether the pane is at the pointer from now on.</returns>
    internal bool TryLift(TabView view, Tab tab, in PointerEvent e)
    {
        var (row, place) = (view.TabsPart.Bind.Size.Peek(), e.GetPosition(view.TabsPart));
        if (_drag is not null || !_byTab.TryGetValue(tab, out var pane) || !CanLift(pane) || (place.X > -LiftX && place.X < row.Width + LiftX && place.Y > -LiftY && place.Y < row.Height + LiftY))
        {
            return false;
        }

        var (grip, corner) = (view.Grip, view.ContentPart.GetPositionInWindow());
        view.CancelDrag();
        return Start(new DockDrag(this, [pane], tab, grip, new RectF64(corner, view.ContentPart.Bind.Size.Peek())));
    }

    /// <summary>The pointer takes a whole group by the free part of its row.</summary>
    internal bool TryLiftGroup(TabView view)
    {
        if (_drag is not null || view.OpenTab is not { } tab || !_byTab.TryGetValue(tab, out var open))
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
            IsGroup = true, RowWidth = Math.Max(size.Width, width - view.Row.Bind.Spacing.Peek()),
        });
    }

    private bool CanLift(DockPane pane) => CanChange && !Bind.IsLocked.Peek() && pane.Bind.CanMove.Peek();

    private bool Start(DockDrag drag)
    {
        _drag = drag;
        var data = new DragData(drag)
        {
            Allowed = DropEffect.Move,
            Target = this,
            CreateOverlay = () => Lift(drag),
            Ended = _ => End(drag),
        };
        if (!SystemWindow!.StartDrag(drag.IsGroup ? this : drag.Tab, data))
        {
            End(drag);
            return false;
        }

        return true;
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
        _signs.Place = drag.Place;
        Previewed = drag.Place is { } next ? drag.GetNext(layout, next) : layout;
    }

    /// <summary>Gets whether the app lets it go to a place.</summary>
    private bool IsRight(DockDrag drag, DockPlace place)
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

    private void AddDropTarget()
    {
        this.Drop<DockView, DockDrag>(
            (e, drag) =>
            {
                if (drag is not null && ReferenceEquals(drag.View, this))
                {
                    e.Effect = DropEffect.Move;
                    Preview(FindPlace(drag, e.GetPosition(this)));
                }
                else
                {
                    e.Effect = DropEffect.None;
                }
            },
            (_, drag) =>
            {
                if (drag.Place is not null && Bind.Previewed.Peek() is { } next && CanChange)
                {
                    Change(next);
                    SystemWindow?.Announce(Describe(drag.Pane, drag.Place));
                }
            });
    }

    private DockCard Lift(DockDrag drag)
    {
        drag.Tab.View?.Remove(drag.Tab);
        drag.Tab.IsLifted = true;
        drag.IsLifted = true;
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
        if (drag.IsLifted)
        {
            FocusLater(drag.Key);
        }
    }

    /// <summary>Gives the light the place where the pane lands.</summary>
    private void ArrangeRoom(ArrangeContext context, DockDrag drag)
    {
        var (room, tab) = (default(RectF64), default(RectF64));
        var overlap = context.Round(TimbreTabView.Overlap);
        if (_shown.Find(drag.Key) is var (group, place))
        {
            var top = Math.Min(place.Bottom, place.Top + drag.TabSize.Height);
            room = new RectF64(place.Left, Math.Max(place.Top, top - overlap), place.Right, place.Bottom);
            var row = _views.TryGetValue(group.Id, out var view) && ReferenceEquals(view.Parent, this) ? view : null;
            IsRoomEmpty = row is null;
            var left = place.Left + (row is null ? 0 : GetGapLeft(row));
            tab = new RectF64(left, place.Top, Math.Max(left, Math.Min(place.Right, left + drag.RowWidth)), top);
        }

        ShowSigns(drag);
        context.Arrange(_signs, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(_room, room, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(_roomTab, tab, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <summary>Gets where the others in a row make room, from the start of the row. Their sizes do not change by it.</summary>
    private static double GetGapLeft(TabView view)
    {
        var (left, spacing) = (0d, view.Row.Spacing);
        for (var i = 0; i < view.Tabs.Count && i < view.Row.Gap?.Index; i++)
        {
            left += view.Tabs[i].IsPresent ? view.Tabs[i].Size.Width + spacing : 0;
        }

        return left;
    }

    /// <summary>Finds where a pane goes when the pointer is here. The place stays the same while the hand only shakes.</summary>
    private DockPlace? FindPlace(DockDrag drag, PointF64 point)
    {
        if (IsRightToLeft)
        {
            // The layout is mirrored, and so is what it is asked.
            point = new PointF64(_size.Width - point.X, point.Y);
        }

        drag.Point = point;
        ShowSigns(drag);
        var next = Hit(drag, point);
        if (next == drag.Wanted || Bind.Previewed.Peek() is null)
        {
            return next;
        }

        foreach (var shift in (ReadOnlySpan<SizeF64>)[new(-Shake, 0), new(Shake, 0), new(0, -Shake), new(0, Shake)])
        {
            if (Hit(drag, point + shift) == drag.Wanted)
            {
                return drag.Wanted;
            }
        }

        return next;
    }

    /// <summary>Shows where the pane can go, in the layout that the user sees: at the sides of the group below the pointer, and at those of the whole area.</summary>
    private void ShowSigns(DockDrag drag)
    {
        var isWhole = drag.Place is { Kind: DockPlace.PlaceKind.Edge or DockPlace.PlaceKind.DocumentsEdge };
        var isBeside = drag.Place is { Kind: DockPlace.PlaceKind.Beside };
        var area = default(RectF64?);
        if (isBeside)
        {
            // The panes have made room, so of the four sides only the one is left that is used.
            area = _shown.Find(drag.Key)?.Bounds;
        }
        else if (!isWhole && _base.FindAt(drag.Point) is var (over, _) && CanJoin(drag, over))
        {
            area = _shown.FindPlace(over.Id);
        }

        _signs.Pane = area is { } place ? new RectF64(place.Left, Math.Min(place.Bottom, place.Top + drag.TabSize.Height), place.Right, place.Bottom) : null;
        _signs.HasUsedOnly = isBeside;
        _signs.Whole = !drag.Pane.IsDocument ? _area : Bind.Layout.Peek().Documents is DockSplit ? _shown.Documents : (RectF64?)null;
    }

    /// <summary>Gets whether a pane can go beside or into a group. A document stays among the documents, and a group needs another pane.</summary>
    private bool CanJoin(DockDrag drag, DockGroup group) => FindOther(group, drag) is { } other && !(drag.Pane.IsDocument && Bind.Layout.Peek().SideOf(other) is not null);

    private DockPlace? Hit(DockDrag drag, PointF64 point)
    {
        var (isDocument, bounds) = (drag.Pane.IsDocument, _area);
        var over = _base.FindAt(point);
        var band = over is { } row && point.Y < row.Bounds.Top + drag.TabSize.Height ? RowBand : Band;
        if (!isDocument && bounds.Contains(point) && FindSide(bounds, point, band, band) is { } edge)
        {
            return DockPlace.Edge(edge, GetEdgeLength(edge, drag));
        }

        if (isDocument && _base.Documents.Contains(point) && Bind.Layout.Peek().Documents is DockSplit && FindSide(_base.Documents, point, band, band) is { } side)
        {
            return DockPlace.DocumentsEdge(side);
        }

        if (over is var (group, place))
        {
            return HitGroup(drag, group, place, point);
        }

        return _base.IsEmpty && _base.Documents.Contains(point) ? DockPlace.Documents : null;
    }

    private DockPlace? HitGroup(DockDrag drag, DockGroup group, RectF64 place, PointF64 point)
    {
        // A place is named after another pane.
        if (!CanJoin(drag, group) || FindOther(group, drag) is not { } other)
        {
            return null;
        }

        var isHome = group.IndexOf(drag.Key) >= 0;
        var top = place.Top + drag.TabSize.Height;
        if (point.Y < top)
        {
            return HitRow(drag, group, point.X - place.Left);
        }

        var content = new RectF64(place.Left, top, place.Right, place.Bottom);
        return FindSide(content, point, GetDepth(content.Width), GetDepth(content.Height)) is { } side ? DockPlace.Beside(other, side) : isHome ? null : DockPlace.With(other);

        static double GetDepth(double length) => Math.Min(length / 3, Math.Clamp(length * SidePart, LeastSide, LargestSide));
    }

    /// <summary>Finds the place in a row: the middle of the tab in the hand against the middles of the others.</summary>
    private DockPlace? HitRow(DockDrag drag, DockGroup group, double x)
    {
        using var untracked = Run.Untracked();
        if (!_views.TryGetValue(group.Id, out var view))
        {
            return null;
        }

        var middle = x - (IsRightToLeft ? drag.TabSize.Width - drag.Grip.X : drag.Grip.X) + (drag.TabSize.Width / 2);
        var (left, last) = (0d, default(DockKey?));
        foreach (var tab in view.Tabs)
        {
            var width = tab.IsPresent ? tab.Size.Width : 0;
            var key = _byTab[tab].Key;
            if (middle < left + (width / 2))
            {
                return DockPlace.Before(key);
            }

            left += width > 0 ? width + view.Row.Spacing : 0;
            last = key;
        }

        return last is { } end ? DockPlace.With(end) : null;
    }

    /// <summary>Finds the edge of an area that is near to a point.</summary>
    /// <param name="area">The area.</param>
    /// <param name="point">The point.</param>
    /// <param name="width">How deep the sides at the left and at the right are.</param>
    /// <param name="height">How deep those above and below are.</param>
    private static DockSide? FindSide(RectF64 area, PointF64 point, double width, double height)
    {
        // Against its own depth, so the corners are divided by a diagonal.
        ReadOnlySpan<double> ways = [(point.X - area.Left) / width, (point.Y - area.Top) / height, (area.Right - point.X) / width, (area.Bottom - point.Y) / height];
        var least = 0;
        for (var i = 1; i < ways.Length; i++)
        {
            least = ways[i] < ways[least] ? i : least;
        }

        return ways[least] < 1 ? (DockSide)least : null;
    }

    private DockKey? FindOther(DockGroup group, DockDrag drag)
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

    /// <summary>Gets how wide a new side is: as wide as the pane was at its old side, when that had the same direction.</summary>
    private double GetEdgeLength(DockSide edge, DockDrag drag)
    {
        var isUpright = edge is DockSide.Left or DockSide.Right;
        var all = isUpright ? _area.Width : _area.Height;
        var length = DockRules.GetDefaultLength(edge);
        if (_base.Find(drag.Key) is var (_, place) && Bind.Layout.Peek().SideOf(drag.Key) is { } old && (old is DockSide.Left or DockSide.Right) == isUpright)
        {
            length = isUpright ? place.Width : place.Height;
        }

        return Math.Max(1, Math.Round(Math.Min(length, all * LargestEdge)));
    }
}
