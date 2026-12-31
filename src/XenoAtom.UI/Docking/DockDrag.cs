// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Docking;

/// <summary>A pane on its way with the pointer.</summary>
/// <param name="view">The view from which it comes.</param>
/// <param name="pane">The pane.</param>
/// <param name="tab">Its tab.</param>
/// <param name="grip">Where the pointer holds the tab, from its corner.</param>
/// <param name="from">Where its content was seen, in the window.</param>
internal sealed class DockDrag(DockView view, DockPane pane, Tab tab, PointF64 grip, RectF64 from)
{
    public DockView View => view;

    public DockPane Pane => pane;

    public DockKey Key => pane.Key;

    public Tab Tab => tab;

    public PointF64 Grip => grip;

    /// <summary>Gets where the content was seen before the drag, in the window.</summary>
    public RectF64 From => from;

    /// <summary>Gets the size of the tab, which is the gap in a row.</summary>
    public SizeF64 TabSize { get; } = tab.Bind.Size.Peek();

    /// <summary>Gets or sets where it goes when the user lets it go now, or <see langword="null"/> for back to its place.</summary>
    public DockPlace? Place { get; set; }

    /// <summary>Gets or sets where the pointer is in the view, as the layout has it: from right to left it is not mirrored.</summary>
    public PointF64 Point { get; set; } = new(-1, -1);

    /// <summary>Gets or sets whether the tab is at the pointer.</summary>
    public bool IsLifted { get; set; }
}
