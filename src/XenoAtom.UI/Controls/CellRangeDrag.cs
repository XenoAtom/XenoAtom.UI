// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>Follows the pointer while somebody draws a range of cells in a <see cref="DataGrid{T, TKey}"/>, and scrolls near the edges.</summary>
/// <param name="grid">The grid.</param>
/// <param name="columns">Its columns.</param>
/// <param name="extend">Selects up to the cell in a row and a column.</param>
internal sealed class CellRangeDrag(ItemsView grid, GridColumns columns, Action<int, DataGridColumn> extend)
{
    private UITimer? _pull;
    private PointF64 _pointer;

    // Whether the pressed column is one of those that are scrolled. Then the hand does not go over to those that stay before all others are in view.
    private bool _isScrolled;

    // A press near an edge does not scroll before the pointer was away from it.
    private (bool Across, bool Down) _canPull;

    /// <summary>Gets whether the button is down.</summary>
    public bool IsPressed { get; private set; }

    public void Press(DataGridColumn column, in PointerEvent e)
    {
        End();
        (IsPressed, _pointer, _canPull) = (true, e.PositionInWindow, default);
        _isScrolled = columns.Bind.Places.Peek() is { } places && places.IndexOf(column) is >= 0 and var index && places.GetPart(index) == ColumnPart.Scrolled;
        _ = GetPull();
    }

    public void MoveTo(PointF64 pointer)
    {
        _pointer = pointer;
        Extend();
        if (!IsPressed || GetPull() == default)
        {
            _pull?.Stop();
        }
        else if (_pull is not { IsRunning: true })
        {
            (_pull ??= new UITimer(EdgeScroll.Interval, Pull) { IsRepeating = true }).Start();
        }
    }

    public void End()
    {
        IsPressed = false;
        _pull?.Stop();
    }

    private void Extend()
    {
        if (FindCell() is var (row, column))
        {
            extend(row, column);
        }
    }

    /// <summary>Finds the cell that is nearest to the pointer.</summary>
    private (int Row, DataGridColumn Column)? FindCell()
    {
        if (columns.Bind.Places.Peek() is not { Items.Length: > 0 } places || GetRoom() is not var (x, width) || grid.Bind.RowCount.Peek() == 0)
        {
            return null;
        }

        var (viewer, rows, seen) = (grid.ScrollPart, grid.Rows, GetSeen());
        var y = Math.Clamp(viewer.ToLayout(_pointer).Y - rows.GetPositionInWindow().Y, seen.Y, Math.Max(seen.Y, seen.Y + viewer.Bind.Viewport.Peek().Height - 1));
        var (start, end) = GetEdges(places, width);
        x = Math.Clamp(x, start, Math.Max(start, end - 1));
        var place = x < places.FrozenWidth ? x : places.EndWidth > 0 && x >= places.EndLeft ? x + places.ScrolledRight - places.EndLeft : x + seen.X;
        var column = places.Items[^1].Column;
        foreach (var item in places.Items)
        {
            if (place < item.Right)
            {
                column = item.Column;
                break;
            }
        }

        return (Math.Clamp(rows.FindIndex(y), 0, grid.Bind.RowCount.Peek() - 1), column);
    }

    /// <summary>Gets where the pointer is in a row, and how wide the rows are.</summary>
    private (double X, double Width)? GetRoom()
    {
        foreach (var row in grid.Rows.Rows)
        {
            if (row is DataGridRow)
            {
                var (x, width) = (grid.ScrollPart.ToLayout(_pointer).X - row.GetPositionInWindow().X, row.Bind.Size.Peek().Width);
                return (grid.Bind.IsRightToLeft.Peek() ? width - x : x, width);
            }
        }

        return null;
    }

    private PointF64 GetSeen() => grid.ScrollPart.Scroller?.GetOffsetOnWay() ?? grid.ScrollPart.Bind.Offset.Peek();

    /// <summary>Gets between which places the hand finds cells. Over the columns that stay it means the scrolled ones beside them, as long as there are some that nobody sees.</summary>
    private (double Start, double End) GetEdges(ColumnPlaces places, double width)
    {
        var (offset, max) = (grid.ScrollPart.Bind.Offset.Peek().X, grid.ScrollPart.PeekMaxOffset().X);
        var hasEnd = places.EndWidth > 0;
        return (_isScrolled && offset > 0 ? places.FrozenWidth : 0, _isScrolled && hasEnd && offset < max ? places.EndLeft : width);
    }

    private (double Across, double Down) GetPull()
    {
        if (columns.Bind.Places.Peek() is not { } places || GetRoom() is not var (x, width))
        {
            return default;
        }

        var viewer = grid.ScrollPart;
        var (offset, max, viewport) = (viewer.Bind.Offset.Peek(), viewer.PeekMaxOffset(), viewer.Bind.Viewport.Peek());
        var y = viewer.ToLayout(_pointer).Y - viewer.GetPositionInWindow().Y;
        return (
            Find(x, places.FrozenWidth, places.EndWidth > 0 ? places.EndLeft : width, offset.X, max.X, _isScrolled, ref _canPull.Across),
            Find(y, viewport.Top, viewport.Bottom, offset.Y, max.Y, canGoBack: true, ref _canPull.Down));

        static double Find(double place, double start, double end, double offset, double max, bool canGoBack, ref bool canPull)
        {
            var speed = EdgeScroll.GetSpeed(place, start, end);
            canPull |= speed == 0 || place < start || place > end;
            return canPull && (canGoBack || speed > 0) && EdgeScroll.CanScroll(speed, offset, max) ? speed : 0;
        }
    }

    private void Pull()
    {
        var (across, down) = GetPull();
        if (!IsPressed || grid.SystemWindow is null || (across == 0 && down == 0))
        {
            _pull!.Stop();
            return;
        }

        var seconds = EdgeScroll.Interval.TotalSeconds;
        grid.ScrollPart.ScrollBy(across * seconds, down * seconds, Motion.None);
        Extend();
    }
}
