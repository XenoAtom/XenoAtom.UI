// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Docking;

public partial class DockView
{
    private readonly Dictionary<DockPane, DockStripItem> _icons = [];
    private readonly DockStrip _left;
    private readonly DockStrip _right;

    /// <summary>Gets or sets which tools have an icon in the strips at the left and at the right edge. Those at the bottom are at the lower end of the left one. By default those that are folded.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial DockStripMode Strips { get; set; }

    // The folded pane that is above the others.
    [Bindable(Kind = PropertyKind.Content)]
    private partial DockKey? Peeked { get; set; }

    // At which edges there is a strip: in the layout, and in what a drag shows.
    [Bindable(Kind = PropertyKind.Content)]
    private partial (bool Left, bool Right) LayoutStrips { get; set; }

    [Bindable(Kind = PropertyKind.Content)]
    private partial (bool Left, bool Right) ShownStrips { get; set; }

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
        else if (!group.IsFolded && group.Selected == key && !layout.IsCovered(key))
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
        FieldHelper.Clear(ref _focusNext);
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

        ShownStrips = (upper.Count + lower.Count > 0, right.Count > 0);

        void Add(DockSide side, List<DockStripItem> icons)
        {
            foreach (var (group, pane) in GetIconPanes(layout, mode, side))
            {
                if (!_icons.TryGetValue(pane, out var icon))
                {
                    _icons.Add(pane, icon = new DockStripItem(this, pane));
                }

                icon.IsOpen = group.IsFolded ? peeked == pane.Key : group.Selected == pane.Key && !layout.IsCovered(pane.Key);
                icons.Add(icon);
            }
        }
    }

    private bool HasIcons(DockLayout layout, DockStripMode mode, DockSide side) => GetIconPanes(layout, mode, side).Any();

    /// <summary>Finds the tools of a side that have an icon.</summary>
    private IEnumerable<(DockGroup Group, DockPane Pane)> GetIconPanes(DockLayout layout, DockStripMode mode, DockSide side)
    {
        if (layout[side] is not { } tools)
        {
            yield break;
        }

        foreach (var group in DockLayout.GroupsOf(tools.Content))
        {
            foreach (var item in group.Items)
            {
                if (!item.IsClosed && (group.IsFolded || mode == DockStripMode.Always) && Find(item.Key) is { } pane)
                {
                    yield return (group, pane);
                }
            }
        }
    }
}
