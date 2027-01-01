// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>A chart that lies on a sheet. It always shows what its cells have now.</summary>
public sealed class SheetChart
{
    private readonly State<(CellRange Data, CellRange Place)> _ranges;

    internal SheetChart(CellRange data, CellRange place) => _ranges = new State<(CellRange, CellRange)>((data, place));

    /// <summary>Gets the cells with its numbers.</summary>
    public CellRange Data => _ranges.Value.Data;

    /// <summary>Gets the cells below it.</summary>
    public CellRange Place => _ranges.Value.Place;

    internal (CellRange Data, CellRange Place) Ranges
    {
        get => _ranges.Value;
        set => _ranges.Value = value;
    }
}
