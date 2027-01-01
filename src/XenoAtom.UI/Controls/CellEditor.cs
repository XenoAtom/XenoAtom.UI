// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What somebody writes with in a cell of a <see cref="CellGrid"/>. A <see cref="CellSource"/> makes one for each edit. For a text, use <see cref="CellTextEditor"/>.</summary>
/// <example>
/// <code>
/// sealed class DateEditor(DatePicker picker) : CellEditor(picker)
/// {
///     public override object? Value => picker.Value;
/// }
/// </code>
/// </example>
public abstract class CellEditor
{
    /// <summary>Initializes a new instance of the <see cref="CellEditor"/> class.</summary>
    /// <param name="visual">What is in the cell while somebody writes. The first control in it gets the keyboard. It can be larger than the cell.</param>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    protected CellEditor(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        Visual = visual;
    }

    /// <summary>Gets what is in the cell.</summary>
    public Visual Visual { get; }

    /// <summary>Gets the value: a text, or something else that <see cref="CellSource.Write"/> of this source understands. When it is still the one from the start, nothing is written.</summary>
    public abstract object? Value { get; }

    /// <summary>Gets what is wrong with the value, or <see langword="null"/>. With an error the edit does not end, except with Escape.</summary>
    public virtual string? Error => null;

    /// <summary>Gets whether a click on another cell, or an arrow after a letter, gives this cell to the editor instead of going there. A formula wants it where a reference can stand.</summary>
    /// <remarks>The grid asks with each click and arrow. What it gets then comes with <see cref="PointAt"/>.</remarks>
    public virtual bool TakesCells => false;

    /// <summary>Takes cells to which somebody points.</summary>
    /// <param name="source">The sheet. It can be another one than that of the edited cell.</param>
    /// <param name="range">The cells.</param>
    /// <param name="isNew">Whether these are other cells than those of the last call. Otherwise somebody has made the range larger, or has gone on with an arrow, and it takes the place of the last one.</param>
    public virtual void PointAt(CellSource source, CellRange range, bool isNew)
    {
    }
}

/// <summary>What writes in a cell of a <see cref="DataGrid{T, TKey}"/>.</summary>
/// <param name="visual">The visual that takes the place of the cell.</param>
internal abstract class CellEditor<T>(Visual visual)
{
    public Visual Visual => visual;

    /// <summary>Gets whether the app can take the value.</summary>
    public abstract bool IsValid { get; }

    /// <summary>Gives the value to the app, when it is another one than before.</summary>
    /// <param name="item">The item as it is now.</param>
    public abstract void Write(T item);
}
