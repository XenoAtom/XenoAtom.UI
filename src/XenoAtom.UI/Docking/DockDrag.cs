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
    // Of a window of its own.
    internal const double LeastWidth = 320;
    internal const double LeastHeight = 240;

    public DockView View => view;

    /// <summary>Gets the pane that is seen.</summary>
    public DockPane Pane => panes[0];

    public IReadOnlyList<DockPane> Panes => panes;

    /// <summary>Gets whether a document is among them, which stays among the documents.</summary>
    public bool HasDocument { get; } = panes.Any(static pane => pane.IsDocument);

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

    /// <summary>
    /// Gets how each row of tabs was before the drag, by the number of its group. The place of the pointer is looked up with this, and not with the rows that are seen: these get wider and
    /// narrower with what the drag shows. A row or a tab that the app adds during the drag counts as it was when it came.
    /// </summary>
    public required Dictionary<int, DockRowPlace> Rows { get; init; }

    /// <summary>Gets or sets the group that was folded, and was above the others when its tab was lifted.</summary>
    public int? PeekedGroup { get; set; }

    /// <summary>Gets or sets the layout from which the preview was made.</summary>
    public DockLayout? Layout { get; set; }

    /// <summary>Gets or sets whether what is dragged could go anywhere at that time.</summary>
    public bool CanGo { get; set; }

    /// <summary>Gets or sets the place at the pointer, also when the app refuses it.</summary>
    public DockPlace? Wanted { get; set; }

    /// <summary>Gets or sets where it goes when the user lets it go now, or <see langword="null"/> for back to its place.</summary>
    public DockPlace? Place { get; set; }

    /// <summary>Gets or sets the window over which the pointer is, or was last.</summary>
    public DockGround? Ground { get; set; }

    /// <summary>Gets or sets where the pointer is in the <see cref="Ground"/>, as the layout has it: from right to left it is not mirrored.</summary>
    public PointF64 Point { get; set; } = new(-1, -1);

    /// <summary>Gets or sets where the pointer is in the window with the <see cref="Ground"/>.</summary>
    public PointF64 PointInWindow { get; set; }

    /// <summary>Gets the window in which the button went down. It hears the pointer until the end.</summary>
    public Window? Source { get; } = tab.SystemWindow;

    /// <summary>
    /// Gets the window of the layout from which it comes, or <see langword="null"/> for the main one and for one that floats in it. It stays open until the end, because it hears the pointer.
    /// </summary>
    public string? SourceId { get; } = tab.View?.Parent is DockGround { IsInside: false } ground ? ground.WindowId : null;

    /// <summary>Gets whether what is dragged is alone in the <see cref="SourceId"/>.</summary>
    public bool IsAlone { get; init; }

    /// <summary>Gets whether windows go with the pointer. Otherwise one opens at the drop, where the window system wants it.</summary>
    public bool HoldsWindows { get; init; }

    /// <summary>Gets the window that goes with the pointer because it has nothing else, or <see langword="null"/>.</summary>
    public string? HomeWindow => IsAlone && HoldsWindows ? SourceId : null;

    /// <summary>Gets how large a window of its own is.</summary>
    public required SizeF64 WindowSize { get; init; }

    /// <summary>Gets or sets whether the pointer is outside of all windows.</summary>
    public bool IsOutside { get; set; }

    /// <summary>Gets or sets whether the user has let a window go.</summary>
    public bool IsDropped { get; set; }

    /// <summary>Gets or sets whether the pane was at the pointer once.</summary>
    public bool HasLeft { get; set; }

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

/// <summary>A row of tabs as it was before a drag.</summary>
/// <param name="Left">Where the tabs begin in their group.</param>
/// <param name="Rest">How much wider the group is than the row.</param>
/// <param name="Tabs">How wide each tab was that was seen.</param>
internal sealed record DockRowPlace(double Left, double Rest, Dictionary<Visual, double> Tabs);
