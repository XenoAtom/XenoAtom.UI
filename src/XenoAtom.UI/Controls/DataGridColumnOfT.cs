// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>
/// A column of a <see cref="DataGrid{T, TKey}"/>. There is one for a text, a number, a check box, a lamp and for any visual. An app can derive from this one to show something else in the cells.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
public abstract class DataGridColumn<T> : DataGridColumn
{
    private Comparison<T>? _order;

    /// <summary>Initializes a new instance of the <see cref="DataGridColumn{T}"/> class.</summary>
    /// <param name="name">The <see cref="DataGridColumn.Name"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty.</exception>
    protected DataGridColumn(string name) : base(name)
    {
    }

    /// <summary>Gets what compares two items when somebody sorts by this column, or <see langword="null"/> for what is usual for the kind of the column.</summary>
    public Comparison<T>? Order
    {
        get => _order;
        init => _order = value;
    }

    private protected override bool HasOrder => _order is not null;

    private protected override bool HasFilter => true;

    /// <summary>
    /// Says what is in a cell. The grid calls it to draw the cell, and to find out how wide it is. What it reads is a dependency of the row, so a value that changes draws only its row again.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="cell">Takes what is in the cell.</param>
    protected internal abstract void Show(T item, in CellWriter cell);

    /// <summary>Gets a cell as a text, for a screen reader, for the clipboard, for the filter and to find an item by its first letters.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The text.</returns>
    protected internal abstract string GetText(T item);

    /// <summary>Gets a cell as a text for a screen reader.</summary>
    internal virtual string GetText(T item, UIStrings words) => GetText(item);

    /// <summary>Gets the second line of the cell, for a screen reader.</summary>
    internal virtual string? GetDetail(T item) => null;

    /// <summary>Gets what compares two items.</summary>
    /// <param name="language">The language of the app.</param>
    internal virtual Comparison<T>? GetOrder(CultureInfo language) => _order;

    /// <summary>Makes what has the values by which <see cref="GetOrder"/> compares.</summary>
    /// <param name="language">The language of the app.</param>
    /// <param name="isDescending">Whether the last one comes first.</param>
    /// <param name="keys">Takes them, the most important one first.</param>
    /// <returns><see langword="false"/> when only the code of the app can compare the items.</returns>
    internal virtual bool TryAddKeys(CultureInfo language, bool isDescending, List<SortKeys<T>> keys) => false;

    /// <summary>Gets what says whether an item has nothing in this column, or <see langword="null"/> when all have something. These are last in both directions.</summary>
    internal virtual Func<T, bool>? GetMissing() => null;

    /// <summary>Gets what says whether an item matches the filter of the column.</summary>
    /// <param name="filter">What somebody has written. It is not empty.</param>
    /// <param name="language">The language of the app.</param>
    /// <returns>The function, or <see langword="null"/> while all items match.</returns>
    internal virtual Func<T, bool>? GetFilter(string filter, CultureInfo language)
    {
        var compare = language.CompareInfo;
        return item => compare.IndexOf(GetText(item) ?? "", filter, FilterOptions) >= 0;
    }

    /// <summary>Makes the visual of a cell, when each has one.</summary>
    internal virtual Visual CreateVisual(State<T> item) => throw new NotSupportedException();

    /// <summary>Gets the column that says what is in the cell of an item: this one, or one of those in a <see cref="MixedColumn{T}"/>.</summary>
    internal virtual DataGridColumn<T>? Choose(T item) => this;

    /// <summary>Gets whether somebody can write in the cell of an item. Then <see cref="CreateEditor"/> makes what they write with.</summary>
    /// <param name="item">The item.</param>
    /// <returns><see langword="false"/>, unless a column says something else.</returns>
    protected internal virtual bool CanEdit(T item) => false;

    /// <summary>Makes what somebody writes with in the cell of an item.</summary>
    /// <param name="item">The item, for which <see cref="CanEdit"/> is <see langword="true"/>.</param>
    /// <returns>The editor. Each edit has a new one.</returns>
    protected internal virtual DataGridCellEditor<T> CreateEditor(T item) => throw new NotSupportedException($"{this} says that somebody can write in it, and has no editor.");

    /// <summary>Selects a part of the text when somebody begins to write. All of it is selected before.</summary>
    internal virtual void SelectForEdit(T item, Visual editor)
    {
    }

    /// <summary>Gets whether a press on the cell of an item, and Space, call <see cref="Toggle"/>.</summary>
    /// <param name="item">The item.</param>
    /// <returns><see langword="false"/>, unless a column says something else.</returns>
    protected internal virtual bool CanToggle(T item) => false;

    /// <summary>Turns what is in the cell of an item on or off, or goes on to the next of a few values.</summary>
    /// <param name="item">The item, for which <see cref="CanToggle"/> is <see langword="true"/>.</param>
    protected internal virtual void Toggle(T item)
    {
    }

    /// <summary>Reads a text that somebody pastes into the cell of an item. This writes nothing yet: the grid first reads all texts of a paste, and then writes all or none of them.</summary>
    /// <param name="item">The item.</param>
    /// <param name="text">The text.</param>
    /// <param name="words">The words of the grid, for the message.</param>
    /// <param name="error">Why the cell cannot take the text. With <see langword="null"/> the grid says that nobody can change the cell.</param>
    /// <returns>What writes the value into the item as it is then, which can be another object with the same key. It is <see langword="null"/> when the cell cannot take the text, and for a column that says nothing else.</returns>
    protected internal virtual Action<T>? ReadText(T item, string text, UIStrings words, out string? error)
    {
        error = null;
        return null;
    }

    /// <summary>Gets whether the column has a total of all items.</summary>
    internal virtual bool HasTotal => false;

    /// <summary>Makes what counts the total.</summary>
    internal virtual ColumnTotal<T> CreateTotal() => throw new NotSupportedException();
}
