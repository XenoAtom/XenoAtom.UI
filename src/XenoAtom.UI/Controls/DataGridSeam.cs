// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The end of a title, which the hand takes to make the column wider or narrower. A double click makes it as wide as its content.</summary>
internal sealed partial class DataGridSeam : Visual
{
    /// <summary>How wide it is. Most of it is before the end of the column, because the next title begins there.</summary>
    public const double Thickness = 8;

    private readonly DataGridHeader _header;

    // Where the hand has taken it, the width there, and the widths before the first move.
    private double _hand;
    private double _width;
    private (DataGridColumn Column, Track Width)[]? _before;

    public DataGridSeam(DataGridHeader header, DataGridColumn column)
    {
        (_header, Column) = (header, column);
        Cursor = CursorShape.ResizeHorizontal;
    }

    /// <summary>Gets or sets the column before it.</summary>
    public DataGridColumn Column { get; set; }

    [Bindable]
    private partial bool IsHeld { get; set; }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override DragDirections TouchDrag => DragDirections.Horizontal;

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        var isUsed = IsHeld || IsHovered;
        if (isUsed || _header.IsHovered)
        {
            var (bounds, line) = (context.Bounds, isUsed ? 2 : 1);
            var x = IsRightToLeft ? 0 : bounds.Width - line;
            context.Fill(isUsed ? RectF64.FromSize(x, 0, line, bounds.Height) : RectF64.FromSize(x, bounds.Height / 4, line, bounds.Height / 2), isUsed ? ThemeColor.Accent : ThemeColor.LineStrong);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left || _header.Columns.Bind.Places.Peek() is not { } places || places.IndexOf(Column) is not (>= 0 and var index))
        {
            return;
        }

        e.IsHandled = true;
        if (e.ClickCount == 2)
        {
            if (Column.IsResizable)
            {
                _header.Columns.Fit(Column);
            }

            return;
        }

        (IsHeld, _hand, _width, _before) = (true, e.PositionInWindow.X, places.Items[index].Width, null);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (!IsHeld)
        {
            return;
        }

        e.IsHandled = true;
        if (_before is null && e.PositionInWindow.X == _hand)
        {
            return;
        }

        if (_before is null)
        {
            var columns = _header.Columns.Set.Columns;
            _before = new (DataGridColumn, Track)[columns.Length];
            for (var i = 0; i < columns.Length; i++)
            {
                _before[i] = (columns[i], columns[i].Bind.Width.Peek());
            }
        }

        var way = e.PositionInWindow.X - _hand;
        _header.Columns.Resize(Column, _width + (IsRightToLeft ? -way : way));
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (IsHeld && e.Button == PointerButton.Left)
        {
            (e.IsHandled, IsHeld, _before) = (true, false, null);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        if (IsHeld)
        {
            foreach (var (column, width) in _before ?? [])
            {
                column.Bind.Width.TrySetValue(width);
            }

            (IsHeld, _before) = (false, null);
        }
    }
}
