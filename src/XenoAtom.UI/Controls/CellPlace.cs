// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A range that follows its rows and columns: when some are inserted before it or removed, it is still at the same cells.</summary>
internal sealed class CellPlace : ICellAxisFollower
{
    private CellRange _range;
    private bool _isUntouched = true;
    private long _rowChanges = -1;
    private long _columnChanges = -1;

    public CellPlace(CellSource source, CellRange range)
    {
        (Source, _range) = (source, range);
        using var untracked = Run.Untracked();
        source.Rows.TryGetChanges(ref _rowChanges, out _);
        source.Columns.TryGetChanges(ref _columnChanges, out _);
        source.Rows.AddFollower(this);
        source.Columns.AddFollower(this);
    }

    public CellSource Source { get; }

    /// <summary>Gets whether no row and no column has come, gone or moved.</summary>
    public bool IsUntouched
    {
        get
        {
            Follow();
            return _isUntouched;
        }
    }

    /// <summary>Gets where the cells are now, or an empty range when all have gone. Rows and columns that were moved out of it no longer belong to it.</summary>
    public CellRange Range
    {
        get
        {
            Follow();
            return _range;
        }
    }

    public void Follow()
    {
        Follow(Source.Rows, ref _rowChanges, isRows: true);
        Follow(Source.Columns, ref _columnChanges, isRows: false);
    }

    private void Follow(CellAxis axis, ref long position, bool isRows)
    {
        _ = axis.TryGetChanges(ref position, out var changes);
        foreach (ref readonly var change in changes)
        {
            if (change.Kind != CellAxisChangeKind.Size)
            {
                _isUntouched = false;
                _range = change.Map(_range, isRows);
            }
        }
    }
}
