// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Rows or columns that were taken out of a <see cref="CellAxis"/>, with their sizes, their groups, and which of them are hidden. A history keeps it, and <see cref="CellAxis.Insert(int, CellAxisPart)"/> brings them back.</summary>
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
/// <param name="IsHidden">Whether the user or the app has hidden them. Opening a group does not show them.</param>
/// <param name="Level">In how many groups they are, one in the other.</param>
/// <param name="Closed">A bit for each of these groups that is closed, the lowest one for the outermost group.</param>
internal readonly record struct CellAxisRun(int Count, double Size, bool IsHidden = false, byte Level = 0, byte Closed = 0)
{
    public bool IsVisible => !IsHidden && Closed == 0;

    public bool IsLike(in CellAxisRun other) => Size == other.Size && IsHidden == other.IsHidden && Level == other.Level && Closed == other.Closed;
}
