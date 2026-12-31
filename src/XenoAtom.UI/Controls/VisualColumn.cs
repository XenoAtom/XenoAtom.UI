// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A column with any visual in each cell, such as a button. A visual costs more than a text that the grid draws, so use it where it needs to be one.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <example>
/// <code>
/// new VisualColumn&lt;Service&gt;("Actions", static s => new Button("Restart").Click(() => Restart(s.Value)), static s => "")
/// </code>
/// </example>
/// <remarks>As in a <see cref="ListView{T, TKey}"/>, the visual gets another item when its row is scrolled away. So read the item in functions.</remarks>
public sealed class VisualColumn<T> : DataGridColumn<T>
{
    private readonly Func<State<T>, Visual> _create;
    private readonly Func<T, string?> _getText;

    /// <summary>Initializes a new instance of the <see cref="VisualColumn{T}"/> class.</summary>
    /// <param name="name">The name, which is also the title.</param>
    /// <param name="create">Makes the visual of a cell.</param>
    /// <param name="getText">Gets the cell as a text, for the clipboard. It can be empty.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException">A function is <see langword="null"/>.</exception>
    public VisualColumn(string name, Func<State<T>, Visual> create, Func<T, string?> getText) : base(name)
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(getText);
        (_create, _getText) = (create, getText);
    }

    /// <inheritdoc/>
    internal override bool HasVisuals => true;

    private protected override bool HasFilter => false;

    /// <inheritdoc/>
    protected internal override void Show(T item, in DataGridCell cell)
    {
    }

    /// <inheritdoc/>
    protected internal override string GetText(T item) => _getText(item) ?? "";

    /// <inheritdoc/>
    internal override Visual CreateVisual(State<T> item) => _create(item) ?? throw new InvalidOperationException($"{this} has got no visual for {item.Value}.");
}
