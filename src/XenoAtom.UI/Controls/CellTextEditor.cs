// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Writes a text in a cell of a <see cref="CellGrid"/>. It grows with its text over the cells beside it, and Alt+Enter begins a new line.</summary>
/// <remarks>
/// Derive from it for a text with rules, such as a formula. The <see cref="Field"/> can have colors and completions, as each <see cref="DocumentEditor"/>. While the grid has an
/// <see cref="CellGrid.EditBar"/>, both show the same text, and <see cref="ActiveField"/> is the one with the caret.
/// </remarks>
/// <example>
/// <code>
/// sealed class UpperCaseEditor(string text) : CellTextEditor(text)
/// {
///     public override object? Value => Text.ToUpperInvariant();
/// }
/// </code>
/// </example>
public class CellTextEditor : CellEditor
{
    /// <summary>Initializes a new instance of the <see cref="CellTextEditor"/> class.</summary>
    /// <param name="text">The text at the start. The caret is behind it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public CellTextEditor(string text) : base(new TextArea { Text = text ?? throw new ArgumentNullException(nameof(text)), MinRows = 1, MaxRows = 12, IsInCell = true })
        => Field.SelectRange(text.Length, text.Length);

    /// <summary>Gets the field in the cell.</summary>
    public TextArea Field => (TextArea)Visual;

    /// <summary>Gets the field in which somebody writes: the one in the cell, or the <see cref="CellGrid.EditBar"/> while this one has the keyboard.</summary>
    public TextArea ActiveField => Bar is { IsFocused: true } bar ? bar : Field;

    /// <summary>Gets or sets the text.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public string Text
    {
        get => Field.Text;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Field.Text = value;
        }
    }

    /// <inheritdoc/>
    public override object? Value => Text;

    /// <inheritdoc/>
    public override string? Error => Field.Error;

    /// <summary>Gets or sets the field above the sheet that shows the same text.</summary>
    internal TextArea? Bar { get; set; }

    /// <summary>Gets or sets whether an input method has had a text in work here.</summary>
    internal bool IsComposed { get; set; }

    /// <summary>Gets whether nobody has changed the text.</summary>
    internal bool HasNoStep => Field is { Document: { CanUndo: false, CanRedo: false } };

    /// <summary>Writes something in the place of a part of the text, and puts the caret behind it. It is a step that Ctrl+Z takes back.</summary>
    /// <param name="start">The first character.</param>
    /// <param name="length">The number of characters.</param>
    /// <param name="text">The text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The part is not in the text.</exception>
    public void Replace(int start, int length, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, Text.Length - start);
        var field = ActiveField;
        field.Edit([new TextEdit(start, length, text)]);
        field.SelectRange(start + text.Length, start + text.Length);
    }
}
