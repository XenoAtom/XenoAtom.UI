// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What a field asks that shows the text of a cell in a grid, see <see cref="CellGrid.EditBar"/>.</summary>
internal interface IEditBarOwner
{
    /// <summary>Gets whether an edit begins when the field gets the keyboard.</summary>
    bool CanWrite { get; }

    /// <summary>Gets the text of the active cell.</summary>
    string GetText();

    /// <summary>The field has the keyboard.</summary>
    void OnBarFocused();

    /// <summary>Takes a key before the field.</summary>
    void OnBarKey(ref KeyEvent e);

    /// <summary>Writes a text without the keyboard, for an agent or a screen reader.</summary>
    bool SetText(string text);
}
