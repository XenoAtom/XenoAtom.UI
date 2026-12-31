// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Docking;

public partial class DockView
{
    // A folded tool covers this much of the area at most.
    private const double LargestPeek = .8;

    private readonly Dictionary<DockPane, DockStripItem> _icons = [];
    private readonly DockStrip _left;
    private readonly DockStrip _right;
    private readonly SplitterHandle _peekHandle;
    private readonly DockSeamPlace _peekSeam;

    // The folded group that is above the others now, and whether it has just come.
    private TabView? _peekView;
    private bool _peekComes;

    /// <summary>Gets or sets which tools have an icon in the strips at the left and at the right edge. Those at the bottom are at the lower end of the left one. By default those that are folded.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial DockStripMode Strips { get; set; }

    // The folded pane that is above the others.
    [Bindable(Kind = PropertyKind.Content)]
    private partial DockKey? Peeked { get; set; }

    /// <summary>Somebody has pressed the icon of a tool.</summary>
    internal void UseStrip(DockStripItem item)
    {
        var (layout, key) = (Bind.Layout.Peek(), item.Pane.Key);
        if (layout.GroupOf(key) is not { } group || !CanChange)
        {
            return;
        }

        if (Bind.Strips.Peek() == DockStripMode.Folded)
        {
            if (Bind.Peeked.Peek() == key)
            {
                ClosePeek();
            }
            else
            {
                Layout = layout.Activate(key);
                Peeked = key;
                FocusLater(key);
            }
        }
        else if (!group.IsFolded && group.Selected == key)
        {
            Layout = layout.Fold(key, true);
            FocusBack();
        }
        else
        {
            Layout = layout.Show(key);
            FocusLater(key);
        }
    }

    /// <summary>The folded tool goes, and the keyboard goes to what is seen.</summary>
    private void ClosePeek()
    {
        Peeked = null;
        FocusBack();
    }

    /// <summary>Gives the keyboard to the pane that had it last and is seen in the next frame.</summary>
    private void FocusBack()
    {
        _focusNext = null;
        _focusesBack = true;
        Version++;
    }

    /// <summary>Finds the icons of both strips.</summary>
    private void UpdateStrips(DockLayout layout, DockStripMode mode, DockKey? peeked, List<Visual> children)
    {
        var (upper, lower, right) = (new List<DockStripItem>(), new List<DockStripItem>(), new List<DockStripItem>());
        Add(DockSide.Left, upper);
        Add(DockSide.Top, upper);
        Add(DockSide.Bottom, lower);
        Add(DockSide.Right, right);

        // An icon that goes to the other edge leaves its strip first.
        _right.Remove(upper);
        _right.Remove(lower);
        _left.Show(upper, lower);
        _right.Show(right, []);
        if (upper.Count + lower.Count > 0)
        {
            children.Add(_left);
        }

        if (right.Count > 0)
        {
            children.Add(_right);
        }

        void Add(DockSide side, List<DockStripItem> icons)
        {
            if (layout[side] is not { } tools)
            {
                return;
            }

            foreach (var group in DockLayout.GroupsOf(tools.Content))
            {
                foreach (var item in group.Items)
                {
                    if (item.IsClosed || (!group.IsFolded && mode == DockStripMode.Folded) || Find(item.Key) is not { } pane)
                    {
                        continue;
                    }

                    if (!_icons.TryGetValue(pane, out var icon))
                    {
                        _icons.Add(pane, icon = new DockStripItem(this, pane));
                    }

                    icon.IsOpen = group.IsFolded ? peeked == item.Key : group.Selected == item.Key;
                    icons.Add(icon);
                }
            }
        }
    }

    /// <summary>Gives the folded group its place above the others, at its own edge.</summary>
    private void ArrangePeek(ArrangeContext context, DockLayout layout)
    {
        if (_peekView is not { } view || Bind.Peeked.Peek() is not { } key || layout.SideOf(key) is not { } side || layout.GroupOf(key) is not { } group)
        {
            _peekSeam.Set(null);
            return;
        }

        var isUpright = side is DockSide.Left or DockSide.Right;
        var (all, min, seam) = (isUpright ? _area.Width : _area.Height, ((IDockRoom)this).GetMinSize(group), context.Round(TimbreSplitterHandle.Seam));
        var least = Math.Min(all, isUpright ? min.Width : min.Height);
        var max = Math.Max(least, all * LargestPeek);
        var length = context.Round(Math.Clamp(layout[side]!.Length, least, max));
        var place = side switch
        {
            DockSide.Left => new RectF64(_area.Left, _area.Top, _area.Left + length, _area.Bottom),
            DockSide.Right => new RectF64(_area.Right - length, _area.Top, _area.Right, _area.Bottom),
            DockSide.Top => new RectF64(_area.Left, _area.Top, _area.Right, _area.Top + length),
            _ => new RectF64(_area.Left, _area.Bottom - length, _area.Right, _area.Bottom),
        };
        if (_peekComes)
        {
            // It comes out from its edge.
            _peekComes = false;
            var way = isUpright ? new SizeF64(side == DockSide.Left ? -length : length, 0) : new SizeF64(0, side == DockSide.Top ? -length : length);
            var (from, origin) = (place.Offset(way), GetPositionInWindow());
            from = IsRightToLeft ? RectF64.FromSize(_size.Width - from.Right, from.Top, from.Width, from.Height) : from;
            view.GetEffects().Flight = new VisualFlight(from.Offset(new SizeF64(origin.X, origin.Y)), 1, ControlMotions.Room);
        }

        context.Arrange(view, place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        var line = side switch
        {
            DockSide.Left => new RectF64(place.Right - seam, place.Top, place.Right, place.Bottom),
            DockSide.Right => new RectF64(place.Left, place.Top, place.Left + seam, place.Bottom),
            DockSide.Top => new RectF64(place.Left, place.Bottom - seam, place.Right, place.Bottom),
            _ => new RectF64(place.Left, place.Top, place.Right, place.Top + seam),
        };
        _peekSeam.Set(new DockSeam(null, (int)side, -1, line, isUpright, length, least, max, max));
        ArrangeHandle(context, _peekHandle, line, isUpright);
    }

    /// <summary>Gets the surface of a group: a plate that grows and shrinks with it, or a sheet above the others for a folded one.</summary>
    private static VisualFrame? GetFrame(TabView view)
    {
        if (view.Scope is not { } scope)
        {
            return null;
        }

        var frame = new SceneFrame { Theme = scope.Theme, Radius = scope.Sizes.PlateRadius };
        return new VisualFrame
        {
            Surface = view.IsAbove
                ? frame with { Color = ThemeColor.Chassis, Shadow = scope.Theme.FloatShadow }
                : frame with { Top = Math.Max(0, view.TabsPart.Size.Height - TimbreTabView.Overlap) },
        };
    }
}
