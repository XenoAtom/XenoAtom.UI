// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Where the user is in a <see cref="CellGrid"/>: what is selected, and how far it is scrolled. An app with several sheets keeps one for each, and brings it back with <see cref="CellGrid.SetView"/>.</summary>
/// <param name="First">The first cell in view that is not frozen.</param>
/// <param name="Ranges">The selected ranges.</param>
/// <param name="Active">The selected cell with the keyboard, or <see langword="null"/> when nothing is selected.</param>
/// <remarks>It does not follow rows and columns that come or go later. What is not there any more is left out.</remarks>
public sealed record CellViewState(CellPosition First, IReadOnlyList<CellRange> Ranges, CellPosition? Active)
{
    /// <summary>Gets how much of the <see cref="First"/> cell is scrolled away.</summary>
    public PointF64 Hidden { get; init; }
}
