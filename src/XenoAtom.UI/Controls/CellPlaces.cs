// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Selected ranges that someone needs later. They follow their rows and columns as a selection does: a row that is moved between them does not belong to them, and one that is moved away still does.</summary>
internal sealed class CellPlaces : ICellAxisFollower
{
    private readonly CellSource _source;
    private readonly List<CellRange> _ranges;
    private long _rowChanges = -1;
    private long _columnChanges = -1;

    public CellPlaces(CellSource source, IEnumerable<CellRange> ranges)
    {
        (_source, _ranges) = (source, [.. ranges]);
        using var untracked = Run.Untracked();
        source.Rows.TryGetChanges(ref _rowChanges, out _);
        source.Columns.TryGetChanges(ref _columnChanges, out _);
        source.Rows.AddFollower(this);
        source.Columns.AddFollower(this);
    }

    /// <summary>Gets where they are now. Those whose rows or columns have all gone are left out.</summary>
    public IReadOnlyList<CellRange> Ranges
    {
        get
        {
            Follow();
            return _ranges;
        }
    }

    public void Follow()
    {
        Follow(_source.Rows, ref _rowChanges, isRows: true);
        Follow(_source.Columns, ref _columnChanges, isRows: false);
    }

    private void Follow(CellAxis axis, ref long position, bool isRows)
    {
        _ = axis.TryGetChanges(ref position, out var changes);
        foreach (ref readonly var change in changes)
        {
            if (change.Kind != CellAxisChangeKind.Size)
            {
                CellSelection.Map(_ranges, change, isRows, out _);
            }
        }
    }
}
