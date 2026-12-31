// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Docking;

public partial class DockView
{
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
            // It knows the panes, so nothing holds it after it has closed.
            _switcher = DockSwitcher.Open(ActiveGround ?? (Visual)this, panes, step, Go, () => _switcher = null);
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
        if (_drag is not null || !CanLift(pane) || pane.Tab is not { View: { } view } tab || view.Parent is not DockGround ground || ground.Seen.Find(pane.Key) is not var (_, place))
        {
            return;
        }

        var size = tab.Bind.Size.Peek();
        var from = new RectF64(view.ContentPart.GetPositionInWindow(), view.ContentPart.Bind.Size.Peek());
        var drag = _drag = new DockDrag(this, [pane], tab, new PointF64(size.Width / 2, size.Height / 2), from) { Ground = ground, Rows = GetRowPlaces(), WindowSize = GetWindowSize(from.Size, tab, ground, [pane]) };
        drag.Point = new PointF64(place.Center.X, place.Top + size.Height + ((place.Height - size.Height) / 2));
        var card = Lift(drag);
        var isDone = false;
        var layer = new Layer { Content = card, IsModal = true, IsDismissedOutside = true, KeepsKeys = true };
        layer.Closed += _ => End(drops: false);
        card.Place = drag.PointInWindow = ground.GetPlaceInWindow(drag.Point);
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
                    Step(new SizeF64((key == Key.Right) == ground.IsRightToLeft ? -1 : 1, 0));
                    return true;
                case Key.Up or Key.Down:
                    Step(new SizeF64(0, key == Key.Up ? -1 : 1));
                    return true;
                default:
                    return false;
            }
        };
        layer.Open(ground);
        card.Focus();
        ground.SystemWindow?.Announce(UIStrings.Of(this).MoveWithKeysHint);

        void Step(SizeF64 way)
        {
            if (ground.FindStep(drag, way) is var (point, next))
            {
                drag.Point = point;
                Preview(next);
                card.Place = drag.PointInWindow = ground.GetPlaceInWindow(point);
                ground.SystemWindow?.Announce(Describe(pane, drag.Place));
            }
        }

        void End(bool drops)
        {
            if (isDone)
            {
                return;
            }

            isDone = true;
            var next = drops ? FindDropped(drag) : null;
            layer.Close();
            card.Clear();
            if (next is not null)
            {
                Change(next);
            }

            this.End(drag);
        }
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
            { Kind: DockPlace.PlaceKind.Window } => strings.PlaceInWindow,
            { Kind: DockPlace.PlaceKind.DocumentsEdge } at => strings.GetNewGroup(at.Side),
            _ => strings.PlaceInDocuments,
        };
        return $"{pane.Bind.Title.Peek()}: {text}";

        string GetTitle(DockKey key) => Find(key)?.Bind.Title.Peek() ?? key.Name;
    }
}
