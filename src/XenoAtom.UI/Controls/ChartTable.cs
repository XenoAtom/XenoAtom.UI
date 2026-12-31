// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The values of a <see cref="Chart"/> as rows, in the place of the picture, see <see cref="Chart.ShowsTable"/>. The chart makes it, and <see cref="Skin.GetChartTable"/> draws it. It has only the
/// rows that are seen, so a million points are no problem.
/// </summary>
public sealed partial class ChartTable : Control
{
    // More rows have no room on a display.
    private const int MaxRows = 48;

    private readonly double[] _rows = new double[MaxRows];

    // From where on rows are shown, and the row of the chart that was brought into view last.
    private double _from = double.NaN;
    private double? _seen;

    internal ChartTable(Chart chart)
    {
        Chart = chart;
        for (var i = 0; i < MaxRows; i++)
        {
            AddChild(new ChartTableRow(this, i));
        }
    }

    /// <summary>Gets the chart.</summary>
    public Chart Chart { get; }

    /// <summary>Gets the rows that are seen, from above.</summary>
    internal ReadOnlySpan<double> Rows => _rows.AsSpan(0, Count);

    /// <summary>Gets the number of rows that are seen.</summary>
    internal int Count { get; private set; }

    /// <summary>Gets a number that is another one when there are other rows, or others may have other values.</summary>
    [Bindable]
    internal partial int RowsVersion { get; private set; }

    /// <summary>Gets the texts of the cells, which are used again for the next ones.</summary>
    internal ReusableTexts Texts { get; } = new();

    [Bindable]
    private partial int ScrollVersion { get; set; }

    /// <inheritdoc/>
    internal override bool StartsPictures => true;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetChartTable(this);
    }

    /// <summary>For a renderer: finds the rows that have room, and gives them their places.</summary>
    /// <param name="context">What it arranges with.</param>
    /// <param name="top">The height of the names above the rows.</param>
    /// <param name="height">The height of a row.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="height"/> is not positive.</exception>
    public void ArrangeRows(ArrangeContext context, double top, double height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        _ = Chart.FrameVersion;
        _ = ScrollVersion;
        FindRows((int)Math.Clamp(Math.Floor((context.Bounds.Height - top) / height), 1, MaxRows));
        for (var i = 0; i < MaxRows; i++)
        {
            context.Arrange(Children[i], i < Count ? RectF64.FromSize(0, top + (i * height), context.Bounds.Width, height) : default, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        RowsVersion = Bind.RowsVersion.Peek() + 1;
    }

    /// <summary>Goes some rows up or down, without another current one.</summary>
    /// <returns>Whether other rows are seen.</returns>
    internal bool Scroll(int rows)
    {
        if (Count == 0)
        {
            return false;
        }

        // Downwards only as long as there is a row below the last one.
        var (row, moved) = (_rows[0], 0);
        for (var last = _rows[Count - 1]; moved < Math.Abs(rows); moved++)
        {
            var next = Chart.GetRow(rows > 0 ? last : row, Math.Sign(rows));
            if (double.IsNaN(next))
            {
                break;
            }

            (row, last) = rows > 0 ? (Chart.GetRow(row, 1), next) : (next, last);
        }

        if (moved == 0)
        {
            return false;
        }

        // At once: another step of the wheel can come before the next frame.
        _from = row;
        FindRows(Count);
        ScrollVersion++;
        return true;
    }

    /// <summary>Goes to another row, as an arrow does.</summary>
    internal void GoBy(int rows)
    {
        if (Count == 0)
        {
            return;
        }

        var row = Chart.CurrentRow is { } current ? current : double.NaN;
        if (double.IsNaN(row))
        {
            Chart.CurrentRow = _rows[rows > 0 ? 0 : Count - 1];
            return;
        }

        for (var i = 0; i < Math.Abs(rows); i++)
        {
            var next = Chart.GetRow(row, Math.Sign(rows));
            if (double.IsNaN(next))
            {
                break;
            }

            row = next;
        }

        Chart.CurrentRow = row;
    }

    /// <summary>Gets the row at a place, or <see langword="null"/>.</summary>
    internal double? FindRow(double y)
    {
        for (var i = 0; i < Count; i++)
        {
            var row = Children[i];
            if (y >= row.Position.Y && y < row.Position.Y + row.Size.Height)
            {
                return _rows[i];
            }
        }

        return null;
    }

    /// <summary>Gets the row of the chart to which somebody has gone, when it is seen.</summary>
    internal Visual? FindCurrent()
    {
        _ = RowsVersion;
        var index = Chart.CurrentRow is { } row ? Rows.IndexOf(row) : -1;
        return index < 0 ? null : Children[index];
    }

    private void FindRows(int count)
    {
        // Another current row comes into view, wherever somebody has scrolled before.
        var current = Chart.CurrentRow;
        if (double.IsNaN(_from))
        {
            _from = current ?? Chart.FirstSeenRow;
        }
        else if (current is { } row && current != _seen && !Rows.Contains(row))
        {
            _from = row;
            for (var i = 1; i < count && Count > 0 && row > _rows[Count - 1] && Chart.GetRow(_from, -1) is var above && !double.IsNaN(above); i++)
            {
                _from = above;
            }
        }

        _seen = current;
        Count = 0;
        for (var row = Chart.GetRow(Math.BitDecrement(_from), 1); Count < count && !double.IsNaN(row); row = Chart.GetRow(row, 1))
        {
            _rows[Count++] = row;
        }

        // Below the last row there is no empty room while others are above.
        if (Count < count)
        {
            var (row, missing) = (Count > 0 ? _rows[0] : double.PositiveInfinity, 0);
            while (Count + missing < count && Chart.GetRow(row, -1) is var above && !double.IsNaN(above))
            {
                (row, missing) = (above, missing + 1);
            }

            Count = 0;
            for (; Count < count && !double.IsNaN(row) && double.IsFinite(row); row = Chart.GetRow(row, 1))
            {
                _rows[Count++] = row;
            }
        }

        _from = Count > 0 ? _rows[0] : double.NaN;
    }
}

/// <summary>A row of a <see cref="ChartTable"/>. The table draws it, and this says what is in it.</summary>
internal sealed class ChartTableRow(ChartTable table, int index) : Visual
{
    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => default;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        _ = table.RowsVersion;
        if (index >= table.Count)
        {
            return;
        }

        var row = table.Rows[index];
        semantics.Role = Role.Row;
        semantics.Name = table.Chart.GetRowText(row);
        semantics.Position = table.Chart.GetRowPosition(row);
        semantics.Actions |= SemanticActions.Select;
        if (table.Chart.CurrentRow == row)
        {
            semantics.States |= SemanticStates.Selected;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.Select || index >= table.Count)
        {
            return base.OnAction(request);
        }

        table.Chart.CurrentRow = table.Rows[index];
        return true;
    }
}
