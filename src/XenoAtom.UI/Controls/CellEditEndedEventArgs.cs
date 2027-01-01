// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>Says that nobody writes in a cell of a <see cref="CellGrid"/> any more. See <see cref="CellGrid.EditEnded"/>.</summary>
/// <param name="cell">The cell, or <see langword="null"/> when its row or column has gone meanwhile.</param>
/// <param name="isKept">Whether the cell was left with what was written.</param>
public sealed class CellEditEndedEventArgs(CellAddress? cell, bool isKept) : RoutedEventArgs
{
    /// <summary>Gets the cell, or <see langword="null"/> when its row or column has gone meanwhile.</summary>
    public CellAddress? Cell { get; } = cell;

    /// <summary>Gets whether the cell was left with what was written, and not with Escape.</summary>
    public bool IsKept { get; } = isKept;
}
