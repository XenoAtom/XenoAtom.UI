// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Docking;

internal partial class DockGround
{
    // The edge of the whole area, where a side of its own begins.
    private const double Band = 24;

    // The same where a row of tabs is: there the pointer means the tabs.
    private const double RowBand = 6;

    // How deep the sides of a group are, as a part of it and in units.
    private const double SidePart = .3;
    private const double LeastSide = 30;
    private const double LargestSide = 260;

    // So much the hand can shake at the border of two places.
    internal const double Shake = 6;

    // A new side takes this much of the window at most.
    private const double LargestEdge = .4;

    private void AddDropTarget()
    {
        // The strips of the main window are in the view. They come and go with what a drag shows, and the pointer finds the panes also there.
        (WindowId is null ? (Visual)_view : this).Drop<Visual, DockDrag>(
            (e, drag) =>
            {
                if (drag is not null && ReferenceEquals(drag.View, _view))
                {
                    e.Effect = DropEffect.Move;
                    var ground = _view.FindGround(this, e.GetPosition(this));
                    _view.MoveOver(drag, ground, e.GetPosition(ground));
                }
                else
                {
                    e.Effect = DropEffect.None;
                }
            },
            (_, drag) => _view.Drop(drag));
    }

    /// <summary>Gives the light the place where the pane lands.</summary>
    private void ArrangeRoom(ArrangeContext context, DockDrag drag)
    {
        var (room, tab) = (default(RectF64), default(RectF64));
        var overlap = context.Round(TimbreTabView.Overlap);
        if (ReferenceEquals(drag.Ground, this) && _shown.Find(drag.Key) is var (group, place))
        {
            var top = Math.Min(place.Bottom, place.Top + drag.TabSize.Height);
            room = new RectF64(place.Left, Math.Max(place.Top, top - overlap), place.Right, place.Bottom);
            var row = _view.FindRow(group.Id) is { } known && ReferenceEquals(known.Parent, this) ? known : null;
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
        var (left, spacing) = (view.Bind.RowInsets.Peek().Left, view.Row.Spacing);
        for (var i = 0; i < view.Tabs.Count && i < view.Row.Gap?.Index; i++)
        {
            left += view.Tabs[i].IsPresent ? view.Tabs[i].Size.Width + spacing : 0;
        }

        return left;
    }

    /// <summary>Finds where a pane goes when the pointer is here. The place stays the same while the hand only shakes.</summary>
    public DockPlace? FindPlace(DockDrag drag, PointF64 point)
    {
        if (IsRightToLeft)
        {
            // The layout is mirrored, and so is what it is asked.
            point = new PointF64(_size.Width - point.X, point.Y);
        }

        drag.Point = point;
        ShowSigns(drag);
        var next = Hit(drag, point);
        if (next == drag.Wanted || !_view.IsPreviewing)
        {
            return next;
        }

        // Outside of the window is no place, and nobody shakes to there from the last pixel.
        var window = new RectF64(default, _size);
        foreach (var shift in (ReadOnlySpan<SizeF64>)[new(-Shake, 0), new(Shake, 0), new(0, -Shake), new(0, Shake)])
        {
            if (window.Contains(point + shift) && Hit(drag, point + shift) == drag.Wanted)
            {
                return drag.Wanted;
            }
        }

        return next;
    }

    /// <summary>Shows where the pane can go, in the layout that the user sees: at the sides of the group below the pointer, and at those of the whole area.</summary>
    public void ShowSigns(DockDrag drag)
    {
        _signs.Place = drag.Place;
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
        _signs.Whole = WindowId is not null ? null : !drag.HasDocument ? _shownArea : _view.Bind.Layout.Peek().Documents is DockSplit ? _shown.Documents : (RectF64?)null;
    }

    /// <summary>The pointer is over another window.</summary>
    public void HideSigns() => (_signs.Pane, _signs.Whole) = (null, null);

    /// <summary>Gets whether a pane can go beside or into a group. A document stays among the documents, and a group needs another pane.</summary>
    private bool CanJoin(DockDrag drag, DockGroup group) => _view.FindOther(group, drag) is { } other && _view.CanJoin(drag.HasDocument, other);

    /// <summary>Finds the place that a point means. It asks only what was there before the drag, never what is shown now: otherwise a preview could move what is below the pointer, without an end.</summary>
    public DockPlace? Hit(DockDrag drag, PointF64 point)
    {
        // Only the main window has sides. A strip of icons is a part of its side.
        var (hasSides, hasDocument, bounds) = (WindowId is null, drag.HasDocument, _area);
        var over = _base.FindAt(point);
        var band = over is { } row && point.Y < row.Bounds.Top + drag.TabSize.Height ? RowBand : Band;
        if (hasSides && !hasDocument && new RectF64(default, _size).Contains(point) && FindSide(bounds, point, band, band) is { } edge)
        {
            return DockPlace.Edge(edge, GetEdgeLength(edge, drag));
        }

        if (hasSides && hasDocument && _base.Documents.Contains(point) && _view.Bind.Layout.Peek().Documents is DockSplit && FindSide(_base.Documents, point, band, band) is { } side)
        {
            return DockPlace.DocumentsEdge(side);
        }

        if (over is var (group, place))
        {
            return HitGroup(drag, group, place, point);
        }

        return _base.IsEmpty && _base.Documents.Contains(point) ? DockPlace.Documents : bounds.Contains(point) ? Float(drag) : null;
    }

    private DockPlace? HitGroup(DockDrag drag, DockGroup group, RectF64 place, PointF64 point)
    {
        var top = place.Top + drag.TabSize.Height;

        // A place is named after another pane.
        if (!CanJoin(drag, group) || _view.FindOther(group, drag) is not { } other)
        {
            return point.Y < top ? null : Float(drag);
        }

        var isHome = group.IndexOf(drag.Key) >= 0;
        if (point.Y < top)
        {
            return HitRow(drag, group, point.X - place.Left);
        }

        var content = new RectF64(place.Left, top, place.Right, place.Bottom);
        return FindSide(content, point, GetDepth(content.Width), GetDepth(content.Height)) is { } side ? DockPlace.Beside(other, side) : Float(drag) ?? (isHome ? null : DockPlace.With(other));

        static double GetDepth(double length) => Math.Min(length / 3, Math.Clamp(length * SidePart, LeastSide, LargestSide));
    }

    /// <summary>Without other windows of the system, a pane floats where it is not over a row of tabs, nor at a side.</summary>
    private DockPlace? Float(DockDrag drag) => _view.HasSeveralWindows ? null : DockPlace.Window(drag.WindowSize);

    /// <summary>Finds the place in a row: the middle of the tab in the hand against the middles of the others.</summary>
    private DockPlace? HitRow(DockDrag drag, DockGroup group, double x)
    {
        using var untracked = Run.Untracked();
        if (_view.FindRow(group.Id) is not { } view)
        {
            return null;
        }

        var middle = x - (IsRightToLeft ? drag.TabSize.Width - drag.Grip.X : drag.Grip.X) + (drag.TabSize.Width / 2);
        var (left, last) = (drag.Rows.GetValueOrDefault(group.Id)?.Left ?? 0, default(DockKey?));
        for (var i = 0; i < view.Tabs.Count; i++)
        {
            var width = view.Row.GetWidthWithoutGap(i);
            var key = _view.GetPane(view.Tabs[i]).Key;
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

    /// <summary>Gets how wide a new side is: as wide as the pane was at its old side, when that had the same direction.</summary>
    private double GetEdgeLength(DockSide edge, DockDrag drag)
    {
        var isUpright = edge is DockSide.Left or DockSide.Right;
        var all = isUpright ? _area.Width : _area.Height;
        var length = DockRules.GetDefaultLength(edge);
        if (_base.Find(drag.Key) is var (_, place) && _view.Bind.Layout.Peek().SideOf(drag.Key) is { } old && (old is DockSide.Left or DockSide.Right) == isUpright)
        {
            length = isUpright ? place.Width : place.Height;
        }

        return Math.Max(1, Math.Round(Math.Min(length, all * LargestEdge)));
    }
}
