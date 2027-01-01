// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>What a row of a grid knows of its place in a tree. A row of a list has none, and does not pay for it.</summary>
/// <param name="tree">The grid.</param>
internal sealed partial class DataGridTreePlace(ITree tree)
{
    /// <summary>Gets or sets how deep the item is in others.</summary>
    [Bindable]
    public partial int Level { get; set; }

    /// <summary>Gets or sets whether there is something in the item, or whether nobody knows yet.</summary>
    [Bindable]
    public partial bool HasChildren { get; set; }

    /// <summary>Gets or sets whether what is in the item has its rows below this one.</summary>
    [Bindable]
    public partial bool IsExpanded { get; set; }

    /// <summary>Gets or sets whether what is in the item is on its way.</summary>
    [Bindable]
    public partial bool IsLoading { get; set; }

    /// <summary>Gets where the arrow begins in the cell. In a narrow column the levels are nearer to each other.</summary>
    public double GetStart(double width, ThemeSizes sizes) => TreeShape.GetStart(Level, tree.DeepestLevel, width, sizes);
}
