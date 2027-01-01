// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Rows or columns that were taken out of a <see cref="CellAxis"/>, with their sizes and which of them are hidden. A history keeps it, and <see cref="CellAxis.Insert(int, CellAxisPart)"/> brings them back.</summary>
public sealed class CellAxisPart
{
    private readonly CellAxisRun[] _runs;

    internal CellAxisPart(CellAxisRun[] runs, int count) => (_runs, Count) = (runs, count);

    /// <summary>Gets how many there are.</summary>
    public int Count { get; }

    internal ReadOnlySpan<CellAxisRun> Runs => _runs;
}

/// <summary>Neighboring rows or columns that are the same.</summary>
/// <param name="Count">How many there are.</param>
/// <param name="Size">The size of each, or 0 for the default one.</param>
/// <param name="Hidden">Why nobody sees them.</param>
internal readonly record struct CellAxisRun(int Count, double Size, CellHiding Hidden)
{
    public bool IsLike(in CellAxisRun other) => Size == other.Size && Hidden == other.Hidden;
}

/// <summary>Why a row or a column is hidden. One reason does not undo another.</summary>
[Flags]
internal enum CellHiding : byte
{
    None = 0,

    /// <summary>The user or the app has hidden it.</summary>
    ByHand = 1,

    /// <summary>It is in a group that is closed.</summary>
    ByOutline = 2,
}
