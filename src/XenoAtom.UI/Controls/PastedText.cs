// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What somebody pastes into one cell of a <see cref="DataGrid{T, TKey}"/>. See <see cref="DataGridColumn{T}.ReadText"/>.</summary>
/// <remarks>Numbers and dates in it are written in the culture of the app, which is <see cref="System.Globalization.CultureInfo.CurrentCulture"/> while the grid reads it.</remarks>
public readonly ref struct PastedText
{
    /// <summary>Initializes a new instance of the <see cref="PastedText"/> struct.</summary>
    /// <param name="text">The text.</param>
    /// <param name="words">The words of the grid.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public PastedText(string text, UIStrings words)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(words);
        (Text, Words) = (text, words);
    }

    /// <summary>Gets the text. It is empty for a cell for which the pasted rows are too short.</summary>
    public string Text { get; }

    /// <summary>Gets the words of the grid, for a message that says why the cell cannot take the text.</summary>
    public UIStrings Words { get; }
}
