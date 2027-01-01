// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <content>The groups of rows and columns, see <see cref="CellAxis.Outlines"/>.</content>
public partial class CellGrid
{
    /// <summary>Opens or closes a group of the active cell.</summary>
    /// <returns>Whether there was one.</returns>
    internal bool OpenActive(bool isOpen)
    {
        using var untracked = Run.Untracked();
        if (FindActiveOutline(!isOpen) is not var (axis, outline) || Selection.Active is not { } active)
        {
            return false;
        }

        var button = FindButton(axis, outline);
        Source.OpenOutline(axis, outline, isOpen);
        var isRow = ReferenceEquals(axis, Source.Rows);
        if (!isOpen && button >= 0 && axis.IsHidden(isRow ? active.Row : active.Column))
        {
            // The keys go on from the line that stands for the group, so the same keys can open it again.
            var next = isRow ? active with { Row = button } : active with { Column = button };
            Selection.Replace(new CellRange(next), next);
            Reveal(next);
        }

        return true;
    }

    /// <summary>Finds the group that the keys open or close: one in which the active cell is, or whose button is beside it. That of the rows comes first.</summary>
    /// <param name="isOpen">Whether it is open now.</param>
    internal (CellAxis Axis, CellOutline Outline)? FindActiveOutline(bool isOpen)
    {
        if (Selection.Active is not { } active)
        {
            return null;
        }

        var source = Source;
        return Find(source.Rows, active.Row) ?? Find(source.Columns, active.Column);

        (CellAxis, CellOutline)? Find(CellAxis axis, int line)
        {
            var levels = axis.Deepest;
            for (var i = 1; i <= levels && line < axis.Count; i++)
            {
                // From outside to inside when it opens, and the other way when it closes.
                var level = isOpen ? levels + 1 - i : i;
                if ((axis.Outlines.Find(line, level) ?? axis.Outlines.FindByButton(line, level)) is { } outline && outline.IsOpen == isOpen)
                {
                    return (axis, outline);
                }
            }

            return null;
        }
    }

    private void PressOutlines(CellHit hit, ref PointerEvent e)
    {
        // Nothing here can be selected, and a menu is for what is selected.
        if (e.Button != PointerButton.Left)
        {
            return;
        }

        e.IsHandled = true;
        using var untracked = Run.Untracked();
        var source = Source;
        var (axis, line, level) = hit.Area == CellArea.RowOutlines ? (source.Rows, hit.Cell.Row, hit.Cell.Column) : (source.Columns, hit.Cell.Column, hit.Cell.Row);
        if (line < 0)
        {
            source.ShowOutlineLevels(axis, level);
        }
        else if (line < axis.Count && (axis.Outlines.FindByButton(line, level + 1) ?? axis.Outlines.Find(line, level + 1)) is { } outline)
        {
            source.OpenOutline(axis, outline, !outline.IsOpen);
        }
    }

    /// <summary>Gets the line with the button of a group, or -1.</summary>
    private static int FindButton(CellAxis axis, CellOutline outline) => axis.Outlines.IsButtonAfter(outline) switch
    {
        true => axis.GetVisible(axis.CountVisibleBefore(outline.First + outline.Count)),
        false => axis.GetVisible(axis.CountVisibleBefore(outline.First) - 1),
        _ => -1,
    };

    /// <summary>Gets what is beside the titles, or <see langword="null"/> without any group.</summary>
    private CellOutlineBars? GetOutlines(in CellGridParts parts)
    {
        var (source, columnTitles, rowTitles) = (parts.Cells, parts.ColumnTitles, parts.RowTitles);
        if (source.Rows.Deepest == 0 && source.Columns.Deepest == 0)
        {
            return _outlines = null;
        }

        if (_outlines is not { } shown || !ReferenceEquals(shown.Cells, source) || !ReferenceEquals(shown.ColumnTitles, columnTitles) || !ReferenceEquals(shown.RowTitles, rowTitles))
        {
            _outlines = shown = new CellOutlineBars(source, columnTitles, rowTitles);
        }

        shown.Update();
        return shown;
    }
}
