// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What somebody writes with in a cell of a <see cref="DataGrid{T, TKey}"/>. A column makes one for each edit, see <see cref="DataGridColumn{T}.CreateEditor"/>.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <example>
/// <code>
/// sealed class RatingEditor(Slider slider) : DataGridCellEditor&lt;Song&gt;(slider)
/// {
///     public override void Write(Song song) => song.Rating = (int)slider.Value;
/// }
/// </code>
/// </example>
/// <remarks>The columns of this library have one already. An <c>Editor</c> of them, such as <see cref="TextColumn{T}.Editor"/>, puts another control into it.</remarks>
public abstract class DataGridCellEditor<T>
{
    /// <summary>Initializes a new instance of the <see cref="DataGridCellEditor{T}"/> class.</summary>
    /// <param name="visual">What is in the cell while somebody writes. The first control in it gets the keyboard.</param>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    protected DataGridCellEditor(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        Visual = visual;
    }

    /// <summary>Gets what is in the cell.</summary>
    public Visual Visual { get; }

    /// <summary>Gets what is wrong with the value, or <see langword="null"/>. With an error the edit does not end, except with Escape or when the keyboard goes elsewhere: then nothing is written.</summary>
    public virtual string? Error => null;

    /// <summary>Gives the value to the app. Do nothing when somebody has changed nothing.</summary>
    /// <param name="item">The item as it is now. It can be another object than at the start of the edit, with the same key.</param>
    public abstract void Write(T item);
}
