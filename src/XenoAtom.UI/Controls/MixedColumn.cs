// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>A column in which each item has the cell of another column: a number in one row and a check box in the next one, as in a list of settings.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <example>
/// <code>
/// var number = new NumberColumn&lt;Setting, double&gt;("Number", static s => s.Number) { Write = static (s, value) => s.Number = value };
/// var check = new CheckColumn&lt;Setting&gt;("Check", static s => s.IsOn) { Write = static (s, isOn) => s.IsOn = isOn };
/// var value = new MixedColumn&lt;Setting&gt;("Value", s => s.Kind switch { Kind.Number => number, Kind.Check => check, _ => null });
/// </code>
/// </example>
/// <remarks>
/// <para>The other columns are not in the grid. They say what is in the cell, where it stands, and how somebody changes it. The title, the width and all else of a column is that of this one.</para>
/// <para>Items of different kinds have no order of their own: set <see cref="DataGridColumn{T}.Order"/> when somebody should sort by this column.</para>
/// </remarks>
public sealed class MixedColumn<T> : DataGridColumn<T>
{
    // More columns than that are not the few that it should choose from.
    private const int MostKnown = 32;

    private readonly Func<T, DataGridColumn<T>?> _choose;
    private readonly List<DataGridColumn<T>> _known = [];

    /// <summary>Initializes a new instance of the <see cref="MixedColumn{T}"/> class.</summary>
    /// <param name="name">The name, which is also the title.</param>
    /// <param name="choose">Gets the column whose cell an item has, or <see langword="null"/> for an empty one. It returns the same few columns again and again, and no <see cref="VisualColumn{T}"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="choose"/> is <see langword="null"/>.</exception>
    public MixedColumn(string name, Func<T, DataGridColumn<T>?> choose) : base(name)
    {
        ArgumentNullException.ThrowIfNull(choose);
        _choose = choose;
    }

    /// <inheritdoc/>
    internal override DataGridColumn<T>? Choose(T item)
    {
        var column = _choose(item) switch
        {
            null => null,
            { HasVisuals: true } other => throw new InvalidOperationException($"{this} cannot have the cells of {other}, which are visuals."),
            var other => other.Choose(item),
        };
        if (column is not null && !_known.Contains(column) && _known.Count < MostKnown)
        {
            _known.Add(column);
        }

        return column;
    }

    /// <inheritdoc/>
    internal override Func<T, bool>? GetFilter(string filter, CultureInfo language)
    {
        // The texts that it looks at can become other ones with the format of a column.
        foreach (var column in _known)
        {
            column.FollowLook();
        }

        return base.GetFilter(filter, language);
    }

    /// <inheritdoc/>
    protected internal override void Show(T item, in CellWriter cell) => Choose(item)?.Show(item, cell);

    /// <inheritdoc/>
    protected internal override string GetText(T item) => Choose(item)?.GetText(item) ?? "";

    /// <inheritdoc/>
    internal override string GetText(T item, UIStrings words) => Choose(item)?.GetText(item, words) ?? "";

    /// <inheritdoc/>
    internal override string? GetDetail(T item) => Choose(item)?.GetDetail(item);

    /// <inheritdoc/>
    protected internal override bool CanEdit(T item) => Choose(item)?.CanEdit(item) == true;

    /// <inheritdoc/>
    protected internal override DataGridCellEditor<T> CreateEditor(T item)
    {
        var column = Choose(item) ?? throw new InvalidOperationException($"{this} has no cell for {item}.");
        return new MixedEditor(this, column, column.CreateEditor(item));
    }

    /// <inheritdoc/>
    internal override void SelectForEdit(T item, Visual editor) => Choose(item)?.SelectForEdit(item, editor);

    /// <inheritdoc/>
    protected internal override bool CanToggle(T item) => Choose(item)?.CanToggle(item) == true;

    /// <inheritdoc/>
    protected internal override void Toggle(T item) => Choose(item)?.Toggle(item);

    /// <inheritdoc/>
    protected internal override Action<T>? ReadText(T item, in PastedText text, out string? error)
    {
        error = null;
        if (Choose(item) is not { } column || column.ReadText(item, text, out error) is not { } write)
        {
            return null;
        }

        return current =>
        {
            if (ReferenceEquals(Choose(current), column))
            {
                write(current);
            }
        };
    }

    private sealed class MixedEditor(MixedColumn<T> owner, DataGridColumn<T> column, DataGridCellEditor<T> editor) : DataGridCellEditor<T>(editor.Visual)
    {
        /// <inheritdoc/>
        public override string? Error => editor.Error;

        /// <inheritdoc/>
        public override void Write(T item)
        {
            // An item that has another kind meanwhile cannot take a value of the old one.
            if (ReferenceEquals(owner.Choose(item), column))
            {
                editor.Write(item);
            }
        }
    }
}
