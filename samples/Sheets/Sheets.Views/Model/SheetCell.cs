// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Sheets.Model;

/// <summary>What the calculation knows of a cell.</summary>
internal enum CellWork : byte
{
    /// <summary>Its value is right.</summary>
    Done,

    /// <summary>It has to be calculated.</summary>
    Waits,

    /// <summary>It waits for cells that it reads.</summary>
    Runs,
}

/// <summary>A cell that has something in it, or a look of its own. All others have no object.</summary>
internal sealed class SheetCell
{
    /// <summary>What is shown: what somebody has written, or the result of the formula.</summary>
    public CellValue Value;

    /// <summary>The formula, or <see langword="null"/>.</summary>
    public Formula? Formula;

    /// <summary>Its own look, or <see langword="null"/> for the one of its row or column.</summary>
    public CellLook? Look;

    public CellWork Work;

    /// <summary>Gets whether somebody has written something.</summary>
    public bool IsFilled => Formula is not null || !Value.IsEmpty;
}

/// <summary>What a cell is made of, as a step of the history keeps it.</summary>
/// <param name="Value">What somebody has written. It is empty for a formula.</param>
/// <param name="Formula">The formula, or <see langword="null"/>.</param>
/// <param name="Look">Its own look, or <see langword="null"/>.</param>
public readonly record struct CellContent(CellValue Value, Formula? Formula, CellLook? Look)
{
    /// <summary>Gets whether there is nothing.</summary>
    public bool IsEmpty => Value.IsEmpty && Formula is null;
}
