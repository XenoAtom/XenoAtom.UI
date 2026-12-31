// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Docking;

/// <summary>A pane on its way with the pointer.</summary>
/// <param name="view">The view from which it comes.</param>
/// <param name="panes">The pane, or all of a group. The first one is seen.</param>
/// <param name="tab">The tab of the first one.</param>
/// <param name="grip">Where the pointer holds the tab, from its corner.</param>
/// <param name="from">Where its content was seen, in the window.</param>
internal sealed class DockDrag(DockView view, IReadOnlyList<DockPane> panes, Tab tab, PointF64 grip, RectF64 from)
{
    public DockView View => view;

    /// <summary>Gets the pane that is seen.</summary>
    public DockPane Pane => panes[0];

    public IReadOnlyList<DockPane> Panes => panes;

    /// <summary>Gets whether a whole group goes.</summary>
    public bool IsGroup { get; init; }

    public DockKey Key => panes[0].Key;

    public Tab Tab => tab;

    public PointF64 Grip => grip;

    /// <summary>Gets where the content was seen before the drag, in the window.</summary>
    public RectF64 From => from;

    /// <summary>Gets the size of the tab, which is the gap in a row.</summary>
    public SizeF64 TabSize { get; } = tab.Bind.Size.Peek();

    /// <summary>Gets how much room it needs in a row: that of all its tabs.</summary>
    public double RowWidth { get; init; } = tab.Bind.Size.Peek().Width;

    /// <summary>Gets or sets the place at the pointer, also when the app refuses it.</summary>
    public DockPlace? Wanted { get; set; }

    /// <summary>Gets or sets where it goes when the user lets it go now, or <see langword="null"/> for back to its place.</summary>
    public DockPlace? Place { get; set; }

    /// <summary>Gets or sets the window over which the pointer is, or was last.</summary>
    public DockGround? Ground { get; set; }

    /// <summary>Gets or sets where the pointer is in the <see cref="Ground"/>, as the layout has it: from right to left it is not mirrored.</summary>
    public PointF64 Point { get; set; } = new(-1, -1);

    /// <summary>Gets or sets whether the tab is at the pointer.</summary>
    public bool IsLifted { get; set; }

    /// <summary>Gets whether a pane is on its way.</summary>
    public bool Has(DockKey key)
    {
        for (var i = 0; i < panes.Count; i++)
        {
            if (panes[i].Key == key)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the layout after it has gone to a place.</summary>
    public DockLayout GetNext(DockLayout layout, DockPlace place) => IsGroup ? layout.MoveGroup(Key, place) : layout.Move(Key, place);
}
