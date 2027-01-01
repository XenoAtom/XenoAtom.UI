// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What the arrows do while somebody writes in a cell of a <see cref="CellGrid"/>. F2 changes between both.</summary>
public enum CellEditMode
{
    /// <summary>They write the value and go to the next cell. An edit that begins with a letter begins so.</summary>
    Enter,

    /// <summary>They move the caret in the text. An edit that begins with F2, a double click or in the <see cref="CellGrid.EditBar"/> begins so.</summary>
    Edit,
}

/// <summary>How somebody begins to write in a cell of a <see cref="CellGrid"/>.</summary>
/// <param name="Mode">What the arrows do.</param>
/// <param name="Text">The text in the place of the one that was there, or <see langword="null"/> to go on with this one.</param>
public readonly record struct CellEditStart(CellEditMode Mode, string? Text)
{
    /// <summary>Initializes a new instance of the <see cref="CellEditStart"/> struct that goes on with the text that is there.</summary>
    /// <param name="mode">What the arrows do.</param>
    public CellEditStart(CellEditMode mode) : this(mode, null)
    {
    }
}
