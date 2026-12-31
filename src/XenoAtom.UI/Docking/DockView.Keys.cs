// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Docking;

public partial class DockView
{
    // From the edge of the area to the place that means it.
    private const double AtEdge = 2;

    private DockSwitcher? _switcher;

    /// <summary>Shows the panes in the order in which they were used, and goes to one of them when Ctrl goes up.</summary>
    private void Switch(int step)
    {
        if (_switcher is { IsOpen: true } open)
        {
            open.Step(step);
            return;
        }

        var layout = Bind.Layout.Peek();
        var panes = new List<DockPane>();
        foreach (var key in layout.Recent)
        {
            Add(key);
        }

        foreach (var pane in Panes)
        {
            Add(pane.Key);
        }

        if (panes.Count > 1)
        {
            _switcher = DockSwitcher.Open(this, panes, step, Go);
        }

        void Add(DockKey key)
        {
            if (panes.Count < DockSwitcher.MostRows && layout.Find(key) is { IsClosed: false } && Find(key) is { } pane && !panes.Contains(pane))
            {
                panes.Add(pane);
            }
        }
    }

    /// <summary>Goes to a pane wherever it is. A folded tool comes above the others and stays folded.</summary>
    private void Go(DockPane pane)
    {
        var (layout, key) = (Bind.Layout.Peek(), pane.Key);
        if (layout.GroupOf(key) is not { } group || !CanChange)
        {
            return;
        }

        if (layout.Maximized is { } large && group.IndexOf(large) < 0)
        {
            layout = layout.Maximize(null);
        }

        Layout = layout.Activate(key);
        Peeked = group.IsFolded ? key : (DockKey?)null;
        FocusLater(key);
    }

    /// <summary>The arrows take a pane from place to place, with the same preview as the pointer. Enter leaves it there, and Escape brings it back.</summary>
    private void MoveWithKeys(DockPane pane)
    {
        if (_drag is not null || !CanLift(pane) || pane.Tab is not { View: { } view } tab || _shown.Find(pane.Key) is not var (_, place))
        {
            return;
        }

        var size = tab.Bind.Size.Peek();
        var drag = _drag = new DockDrag(this, [pane], tab, new PointF64(size.Width / 2, size.Height / 2), new RectF64(view.ContentPart.GetPositionInWindow(), view.ContentPart.Bind.Size.Peek()));
        drag.Point = new PointF64(place.Center.X, place.Top + size.Height + ((place.Height - size.Height) / 2));
        var card = Lift(drag);
        var isDone = false;
        var layer = new Layer { Content = card, IsModal = true, IsDismissedOutside = true, KeepsKeys = true };
        layer.Closed += _ => End(drops: false);
        card.Place = GetPlaceInWindow(drag.Point);
        card.KeyPressed = key =>
        {
            switch (key)
            {
                case Key.Enter:
                    End(drops: true);
                    return true;
                case Key.Escape:
                    End(drops: false);
                    return true;
                case Key.Left or Key.Right:
                    Step(new SizeF64((key == Key.Right) == IsRightToLeft ? -1 : 1, 0));
                    return true;
                case Key.Up or Key.Down:
                    Step(new SizeF64(0, key == Key.Up ? -1 : 1));
                    return true;
                default:
                    return false;
            }
        };
        layer.Open(this);
        card.Focus();
        SystemWindow?.Announce(UIStrings.Of(this).MoveWithKeysHint);

        void Step(SizeF64 way)
        {
            if (FindStep(drag, way) is var (point, next))
            {
                drag.Point = point;
                Preview(next);
                card.Place = GetPlaceInWindow(point);
                SystemWindow?.Announce(Describe(pane, drag.Place));
            }
        }

        void End(bool drops)
        {
            if (isDone)
            {
                return;
            }

            isDone = true;
            var next = drops && drag.Place is not null ? Bind.Previewed.Peek() : null;
            layer.Close();
            card.Clear();
            if (next is not null)
            {
                Change(next);
            }

            this.End(drag);
        }
    }

    /// <summary>Finds the nearest other place on a way.</summary>
    private (PointF64 Point, DockPlace? Place)? FindStep(DockDrag drag, SizeF64 way)
    {
        var (best, least) = (default((PointF64, DockPlace?)?), double.PositiveInfinity);
        foreach (var (group, bounds) in _base.Groups)
        {
            var content = new RectF64(bounds.Left, bounds.Top + drag.TabSize.Height, bounds.Right, bounds.Bottom);
            Try(content.Center);
            if (CanJoin(drag, group))
            {
                TrySides(content, Math.Min(content.Width, content.Height) * SidePart / 2);
            }
        }

        TrySides(drag.Pane.IsDocument ? _base.Documents : _area, AtEdge);
        return best;

        void TrySides(RectF64 area, double inset)
        {
            Try(new PointF64(area.Left + inset, area.Center.Y));
            Try(new PointF64(area.Right - inset, area.Center.Y));
            Try(new PointF64(area.Center.X, area.Top + inset));
            Try(new PointF64(area.Center.X, area.Bottom - inset));
        }

        void Try(PointF64 point)
        {
            var (x, y) = (point.X - drag.Point.X, point.Y - drag.Point.Y);
            var (along, across) = way.Width != 0 ? (x * way.Width, Math.Abs(y)) : (y * way.Height, Math.Abs(x));
            var distance = along + (2 * across);
            if (along > 1 && distance < least && Hit(drag, point) is var next && next != drag.Wanted && (next is null || IsRight(drag, next.Value)))
            {
                (best, least) = ((point, next), distance);
            }
        }
    }

    private PointF64 GetPlaceInWindow(PointF64 point)
    {
        var origin = GetPositionInWindow();
        return new PointF64(origin.X + (IsRightToLeft ? _size.Width - point.X : point.X), origin.Y + point.Y);
    }

    /// <summary>Says in words where a pane goes.</summary>
    private string Describe(DockPane pane, DockPlace? place)
    {
        var strings = UIStrings.Of(this);
        var text = place switch
        {
            null => strings.PlaceBefore,
            { Kind: DockPlace.PlaceKind.Beside } at => strings.GetPlaceBeside(at.Side).Replace("{0}", GetTitle(at.Key), StringComparison.Ordinal),
            { Kind: DockPlace.PlaceKind.Group or DockPlace.PlaceKind.Before } at => strings.PlaceWith.Replace("{0}", GetTitle(at.Key), StringComparison.Ordinal),
            { Kind: DockPlace.PlaceKind.Edge or DockPlace.PlaceKind.Tools } at => strings.GetWindowSide(at.Side),
            { Kind: DockPlace.PlaceKind.DocumentsEdge } at => strings.GetNewGroup(at.Side),
            _ => strings.PlaceInDocuments,
        };
        return $"{pane.Bind.Title.Peek()}: {text}";

        string GetTitle(DockKey key) => Find(key)?.Bind.Title.Peek() ?? key.Name;
    }
}
