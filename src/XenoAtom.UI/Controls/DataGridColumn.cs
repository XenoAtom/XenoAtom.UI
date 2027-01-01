// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

/// <summary>What the columns of all grids have in common. See <see cref="DataGridColumn{T}"/>.</summary>
public abstract partial class DataGridColumn
{
    // As when somebody finds an item by its letters.
    private protected const CompareOptions FilterOptions = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;

    private protected DataGridColumn(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        Name = name;
    }

    /// <summary>Gets the name by which the app knows the column, for example to keep its width. It does not change with the language.</summary>
    public string Name { get; }

    /// <summary>Gets or sets what stands above the column, or <see langword="null"/> for the <see cref="Name"/>.</summary>
    [Bindable]
    public partial string? Title { get; set; }

    /// <summary>
    /// Gets or sets a title for this column and those beside it, or <see langword="null"/>. Columns beside each other with the same one have it once, above their own titles. When somebody brings
    /// another column between them, each part has it.
    /// </summary>
    [Bindable]
    public partial string? Group { get; set; }

    /// <summary>
    /// Gets or sets what writes the text below the column when the grid shows its footer, or <see langword="null"/>. It runs again when what it reads changes. It goes before the
    /// <see cref="NumberColumn{T, TValue}.Summary"/>.
    /// </summary>
    [Bindable]
    public partial Func<string>? Footer { get; set; }

    /// <summary>
    /// Gets or sets how wide the column is. By default <see cref="Track.Auto"/>: as wide as the widest of the first cells, and never less than its title. It grows when a value in view changes or
    /// an item comes, and not when somebody scrolls to a wider one. A <see cref="Track.Share"/> takes what the others leave. When the user changes the width, it becomes <see cref="Track.Fixed"/>.
    /// They cannot change one that follows a function.
    /// </summary>
    [Bindable]
    public partial Track Width { get; set; }

    /// <summary>Gets or sets whether the column is there.</summary>
    [Bindable, DefaultValue(true)]
    public partial bool IsVisible { get; set; } = true;

    /// <summary>
    /// Gets or sets which columns go when there is no room for all: first the one with the highest number. By default 0, for one that always stays. When these need more room, the grid scrolls to
    /// the side.
    /// </summary>
    [Bindable]
    public partial int Priority { get; set; }

    /// <summary>Gets or sets where the cells and the title stand, or <see langword="null"/> for what is usual for the kind of the column: a number stands at the end.</summary>
    [Bindable]
    public partial TextAlign? Align { get; set; }

    /// <summary>Gets or sets whether a click on the title sorts the items.</summary>
    [Bindable, DefaultValue(true)]
    public partial bool CanSort { get; set; } = true;

    /// <summary>Gets or sets whether the user can change the width.</summary>
    [Bindable, DefaultValue(true)]
    public partial bool CanResize { get; set; } = true;

    /// <summary>Gets whether a person can change the width now. They cannot while it follows a function of the app.</summary>
    internal bool IsResizable => CanResize && Bind.Width.CanWrite;

    /// <summary>Gets or sets whether the user can bring the column to another place.</summary>
    [Bindable, DefaultValue(true)]
    public partial bool CanMove { get; set; } = true;

    /// <summary>Gets or sets whether the column has a field when the grid shows its filters. A <see cref="CheckColumn{T}"/> and a <see cref="VisualColumn{T}"/> never have one.</summary>
    [Bindable, DefaultValue(true)]
    public partial bool CanFilter { get; set; } = true;

    /// <summary>Gets or sets what somebody looks for in the column. The grid shows only the items that match in all columns. A column that cannot filter has no use for it.</summary>
    [Bindable, DefaultValue("")]
    public partial string Filter { get; set; } = "";

    /// <summary>Gets what stands above the column.</summary>
    internal string ShownTitle => Title ?? Name;

    /// <summary>Gets where the cells stand.</summary>
    internal TextAlign ShownAlign => Align ?? DefaultAlign;

    /// <summary>Gets whether a click on the title does something.</summary>
    internal bool IsSortable => CanSort && HasOrder;

    /// <summary>Gets whether the column can have a field for a filter.</summary>
    internal bool IsFilterable => CanFilter && HasFilter;

    /// <summary>Gets or sets the width of the widest cell or title that was seen.</summary>
    [Bindable]
    internal partial double ContentWidth { get; set; }

    /// <summary>Gets or sets the same before the next frame knows it.</summary>
    internal double Widest { get; set; }

    /// <summary>Gets or sets in which frame the cells have first told how wide they are, from 1 on, or 0. In this frame all cells in view count, and after it those do not that somebody only scrolls into view.</summary>
    internal long ToldIn { get; set; }

    /// <summary>Gets or sets where the column was the last time that somebody looked for it, see <see cref="ColumnPlaces.IndexOf"/>.</summary>
    internal int LastIndex { get; set; }

    /// <summary>Gets the text after each number, which all rows share.</summary>
    internal Text.TextLines? UnitLines { get; set; }

    private protected virtual TextAlign DefaultAlign => TextAlign.Start;

    private protected abstract bool HasOrder { get; }

    private protected abstract bool HasFilter { get; }

    /// <summary>
    /// Reads what the cells and the footer show beside the values. The grid does this for all columns in one place, and a change of it draws them again. So no cell depends on it: each one that comes
    /// into view would need room for that.
    /// </summary>
    internal virtual void FollowLook() => _ = Footer;

    /// <summary>Gets whether each cell is a visual of its own.</summary>
    internal virtual bool HasVisuals => false;

    /// <inheritdoc/>
    public override string ToString() => $"{GetType().Name.Split('`')[0]} \"{Name}\"";
}
