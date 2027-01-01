// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>
/// What can be done with a visual without a pointer and without a key. A screen reader, a test and an agent see which ones a visual has, and ask it for one of them.
/// </summary>
[Flags]
public enum SemanticActions
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Give it the keyboard.</summary>
    Focus = 1 << 0,

    /// <summary>Press it.</summary>
    Press = 1 << 1,

    /// <summary>Turn it on or off.</summary>
    Toggle = 1 << 2,

    /// <summary>Give it a value. This action and <see cref="GoToItem"/> take one.</summary>
    SetValue = 1 << 3,

    /// <summary>Make its value larger by one step.</summary>
    Increase = 1 << 4,

    /// <summary>Make its value smaller by one step.</summary>
    Decrease = 1 << 5,

    /// <summary>Show what is in it.</summary>
    Expand = 1 << 6,

    /// <summary>Hide what is in it.</summary>
    Collapse = 1 << 7,

    /// <summary>Choose it.</summary>
    Select = 1 << 8,

    /// <summary>Scroll what is around it, until it can be seen.</summary>
    ScrollIntoView = 1 << 9,

    /// <summary>Show its menu.</summary>
    ShowMenu = 1 << 10,

    /// <summary>Close it without an answer.</summary>
    Dismiss = 1 << 11,

    /// <summary>Go to an item of a list, also to one that has no visual now. The value is its index, or in a <see cref="Controls.CellGrid"/> the row, or the row and the column of a cell with a comma between them. The item is the current one then, and can be seen.</summary>
    GoToItem = 1 << 12,
}
