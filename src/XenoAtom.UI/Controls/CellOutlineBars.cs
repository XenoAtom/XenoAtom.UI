// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What is beside the titles of a <see cref="CellGrid"/> when rows or columns are in groups: the lines and buttons of the groups, and the numbers of the levels beside the titles of the other direction.</summary>
internal sealed class CellOutlineBars
{
    private const double Width = 18;

    public CellOutlineBars(CellSource cells, CellSource? columnTitles, CellSource? rowTitles)
    {
        (Cells, ColumnTitles, RowTitles) = (cells, columnTitles, rowTitles);
        RowLines = new Lines(cells.Rows, ColumnsOfRows, cells.Rows.Outlines);
        ColumnLines = new Lines(RowsOfColumns, cells.Columns, cells.Columns.Outlines);
        RowNumbers = new Numbers(columnTitles?.Rows ?? RowsOfColumns, ColumnsOfRows, isForRows: true);
        Corner = CellTitles.ForCorner(RowsOfColumns, ColumnsOfRows);
        ColumnNumbers = new Numbers(RowsOfColumns, rowTitles?.Columns ?? ColumnsOfRows, isForRows: false);
    }

    public CellSource Cells { get; }

    public CellSource? ColumnTitles { get; }

    public CellSource? RowTitles { get; }

    /// <summary>Gets the levels of the groups of rows. There is one more, for the number that opens all.</summary>
    public CellAxis ColumnsOfRows { get; } = new(0, Width);

    /// <summary>Gets the levels of the groups of columns.</summary>
    public CellAxis RowsOfColumns { get; } = new(0, Width);

    public CellSource RowLines { get; }

    public CellSource ColumnLines { get; }

    public CellSource RowNumbers { get; }

    public CellSource ColumnNumbers { get; }

    /// <summary>Gets the empty cells where the levels of both directions meet.</summary>
    public CellSource Corner { get; }

    /// <summary>Takes the levels as they are now.</summary>
    public void Update()
    {
        Update(ColumnsOfRows, Cells.Rows.Deepest);
        Update(RowsOfColumns, Cells.Columns.Deepest);

        static void Update(CellAxis axis, int levels)
        {
            // Who shows them reads the count after this.
            using var untracked = Run.Untracked();
            var count = levels == 0 ? 0 : levels + 1;
            if (axis.Count > count)
            {
                axis.Remove(count, axis.Count - count);
            }
            else
            {
                axis.Insert(axis.Count, count - axis.Count);
            }
        }
    }

    /// <summary>The lines and the buttons.</summary>
    private sealed class Lines(CellAxis rows, CellAxis columns, CellOutlines outlines) : CellSource(rows, columns)
    {
        private readonly bool _isForRows = ReferenceEquals(rows.Outlines, outlines);

        internal override bool HasLongTexts => false;

        public override string GetText(CellPosition cell) => "";

        // The picture is made again when anything in the axis changes: a button can depend on lines far away.
        public override void Show(CellPosition cell, in CellWriter writer)
        {
            var (axis, line, level) = _isForRows ? (Rows, cell.Row, cell.Column + 1) : (Columns, cell.Column, cell.Row + 1);
            if (line < axis.Count && GetParts(axis, line, level) is not CellOutlineParts.None and var parts)
            {
                writer.Outline(parts);
            }
        }

        private CellOutlineParts GetParts(CellAxis axis, int line, int level)
        {
            if (outlines.Find(line, level) is not { } group)
            {
                return outlines.FindByButton(line, level) is not { } own ? CellOutlineParts.None
                    : !own.IsOpen ? CellOutlineParts.Open
                    : CellOutlineParts.Close | (outlines.IsButtonAfter(own) == true ? CellOutlineParts.LineBefore : CellOutlineParts.LineAfter);
            }

            var (isAfter, number) = (outlines.IsButtonAfter(group), axis.CountVisibleBefore(line));
            var isFirst = number == axis.CountVisibleBefore(group.First);
            var isLast = number + 1 == axis.CountVisibleBefore(group.First + group.Count);
            return (isFirst && isAfter != false ? CellOutlineParts.None : CellOutlineParts.LineBefore) | (isLast && isAfter != true ? CellOutlineParts.None : CellOutlineParts.LineAfter);
        }
    }

    /// <summary>The numbers that open all groups up to a level. They are in the titles next to the cells.</summary>
    private sealed class Numbers(CellAxis rows, CellAxis columns, bool isForRows) : CellSource(rows, columns)
    {
        private static readonly CellTextStyle s_style = new() { Color = ThemeColor.InkSoft, Kind = TextKind.Numeric, Align = TextAlign.Center };

        internal override bool HasLongTexts => false;

        public override string GetText(CellPosition cell)
        {
            Span<char> text = stackalloc char[2];
            return new string(text[..Write(cell, text)]);
        }

        public override void Show(CellPosition cell, in CellWriter writer)
        {
            Span<char> text = stackalloc char[2];
            writer.Text(text[..Write(cell, text)], s_style);
        }

        private int Write(CellPosition cell, Span<char> text)
        {
            var (isNextToCells, level) = isForRows ? (cell.Row == Rows.Count - 1, cell.Column) : (cell.Column == Columns.Count - 1, cell.Row);
            if (!isNextToCells)
            {
                return 0;
            }

            text[0] = (char)('1' + level);
            return 1;
        }
    }
}
