// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>How values have changed, and against others: lines over time, or over another number.</summary>
/// <remarks>
/// <code>
/// var packages = new ChartData(capacity: 3600);
///
/// new LineChart
/// {
///     Name = "Memory",
///     XAxis = new TimeAxis(),
///     ValueAxis = { Unit = "MiB" },
///     Series = { new LineSeries("packages", packages) { IsFilled = true }, new LineSeries("display", display) },
///     Limits = { new ChartLimit("Limit", 28) },
/// };
/// </code>
/// <para>
/// The pointer shows the values of one moment, and so do Left and Right. Up and Down go to another series, and Home and End to the ends. A wheel, <c>+</c> and <c>-</c> or a double click
/// zoom. In a page that scrolls, the wheel needs Ctrl, or Cmd on a Mac. A drag over a part of the whole chart shows only this part, and later a drag moves what is seen. With Shift it always
/// chooses a part. <c>0</c> shows all again, and <c>T</c> shows the values in a table.
/// </para>
/// <para>
/// While the newest point is seen, the chart goes on with new points. When somebody looks at something older, it stands still.
/// </para>
/// </remarks>
public sealed partial class LineChart : Chart
{
    private const double WheelZoom = 1.25;
    private const int RowsForWheel = 3;

    private readonly LineChartFrame _frame;
    private readonly LinePlot _plot;
    private readonly LineCursor _cursorPart;
    private readonly Button _reset;

    // What a drag does, and the range when it began.
    private Drag _drag;
    private (double From, double To) _dragged;

    // Whether the pointer has put the cursor there. Then it goes with it.
    private bool _isCursorOfPointer;

    /// <summary>Initializes a new instance of the <see cref="LineChart"/> class.</summary>
    public LineChart()
    {
        Series = new ChartSeriesCollection<LineSeries>(this);
        _frame = new LineChartFrame(this);
        AddChild(_plot = new LinePlot(this).IsVisible(() => !ShowsTable));
        AddChild(_cursorPart = new LineCursor(this).IsVisible(() => !ShowsTable));
        AddChild(TablePart);
        AddChild(Keys);
        _reset = new Button(new Icon(Icons.ZoomOut)) { IsTool = true }
            .Name(() => UIStrings.Of(this).ShowAll).Tooltip(() => UIStrings.Of(this).ShowAll).IsVisible(() => VisibleRange is not null && !ShowsTable);
        _reset.Clicked += (_, _) => Bind.VisibleRange.TrySetValue(null);
        AddChild(_reset);
    }

    private enum Drag
    {
        None,
        Move,
        Choose,
        Look,
    }

    /// <summary>Gets the lines, in the order of the legend.</summary>
    public ChartSeriesCollection<LineSeries> Series { get; }

    /// <summary>Gets or sets the axis below the lines: a <see cref="NumberAxis"/>, or a <see cref="TimeAxis"/> for moments. By default it has numbers.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    [Bindable]
    public partial ChartAxis XAxis { get; set; } = new NumberAxis();

    /// <summary>
    /// Gets or sets the part of the points that is seen, or <see langword="null"/> for all of them. This is the default. The user changes it too. Two charts with the same <see cref="State{T}"/> show
    /// the same part.
    /// </summary>
    [Bindable]
    public partial ChartRange? VisibleRange { get; set; }

    /// <summary>
    /// Gets or sets the place whose values are shown, or <see langword="null"/>. The pointer and the arrows change it. Two charts with the same <see cref="State{T}"/> show the same moment.
    /// </summary>
    [Bindable]
    public partial double? CurrentX { get; set; }

    /// <summary>Gets the visual with the lines and the axes. A renderer gives it the room that is left.</summary>
    public Visual PlotPart => _plot;

    /// <summary>Gets the visual with what follows the pointer. It has the same place as <see cref="PlotPart"/>, and lies above it.</summary>
    public Visual CursorPart => _cursorPart;

    /// <summary>Gets the button that shows all again. It is there while only a part is seen.</summary>
    public Visual ResetPart => _reset;

    /// <summary>Gets the number of the series to which the keys have gone, or -1.</summary>
    [Bindable]
    internal partial int CurrentSeries { get; set; } = -1;

    /// <summary>Gets the part over which somebody drags, or <see langword="null"/>.</summary>
    [Bindable]
    internal partial (double From, double To)? Choice { get; set; }

    /// <summary>Gets where everything is.</summary>
    internal LineChartFrame Frame => _frame;

    /// <summary>Gets what the next frame shows. Several steps of a wheel can come before it, and each of them goes on from the one before.</summary>
    private (double From, double To) Seen => _frame.GetRange(VisibleRange);

    /// <inheritdoc/>
    /// <remarks>A finger moves what is seen to the side. Up and down it scrolls the page.</remarks>
    protected internal override DragDirections TouchDrag => DragDirections.Horizontal;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetLineChart(this);
    }

    /// <summary>For a renderer: chooses the axes, and gives the parts their places.</summary>
    /// <param name="context">What it arranges with.</param>
    /// <param name="area">The room for the lines with their axes and with the names at their ends.</param>
    public void ArrangePlot(ArrangeContext context, RectF64 area)
    {
        var reset = _reset.IsCollapsed ? 0 : context.Measure(_reset, new LayoutConstraints(area.Width, double.PositiveInfinity)).Natural.Height;
        _frame.Update(context, area, area.Top < reset ? reset : double.NegativeInfinity);
        FrameVersion = Bind.FrameVersion.Peek() + 1;
        context.Arrange(TablePart, area, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(_plot, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(_cursorPart, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        HasEnds = _frame.Ends.Length > 0;
        if (_frame.Ends.Length > 0)
        {
            // Over all of it, because the names have places of their own there.
            context.Arrange(Keys, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <summary>For a renderer: gets whether the names stand at the ends of the lines in a room, and not in rows.</summary>
    /// <param name="room">The room for the lines with their axes.</param>
    /// <returns>Whether they stand there. Then <see cref="ArrangePlot"/> gives them their places.</returns>
    public bool HasNamesAtEnds(SizeF64 room) => !Keys.IsCollapsed && _frame.HasRoomForEnds(room.Width, room.Height - 40, Keys.Count, Keys.Largest.Height);

    /// <inheritdoc/>
    internal override ReadOnlySpan<double> GetEnds()
    {
        _ = FrameVersion;
        return _frame.Ends;
    }

    /// <inheritdoc/>
    internal override double EndsLeft => _frame.Plot.Right + 6;

    /// <summary>Zooms around a place.</summary>
    /// <param name="factor">How much larger everything becomes, or smaller with less than 1.</param>
    /// <param name="center">The place that stays where it is, in the unit of <see cref="ChartPoint.X"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="factor"/> is not positive, or an argument is not finite.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ZoomBy(double factor, double center)
    {
        VerifyAccess();
        ArgumentOutOfRangeException.ThrowIfNotEqual(factor > 0 && double.IsFinite(factor), true, nameof(factor));
        ArgumentOutOfRangeException.ThrowIfNotEqual(double.IsFinite(center), true, nameof(center));
        var (from, to) = Seen;
        Show(center - ((center - from) / factor), (to - from) / factor);
    }

    /// <summary>Gets the point of a series that is the nearest to a place.</summary>
    /// <param name="series">The number of the series.</param>
    /// <param name="x">The place.</param>
    /// <param name="point">Gets the point. Its value is <see cref="double.NaN"/> in a gap.</param>
    /// <returns>Its number, or -1 when there is none.</returns>
    internal long FindPoint(int series, double x, out ChartPoint point)
    {
        point = default;
        var (span, data) = (_frame.GetSpan(series), Series[series].Data);
        if (span.Count == 0)
        {
            return -1;
        }

        var next = data.Find(span, x);
        Span<ChartPoint> points = stackalloc ChartPoint[2];
        var pair = new ChartSpan(Math.Max(span.First, next - 1), Math.Min(span.End, next + 1));
        if (data.Read(pair, points) == 0)
        {
            return -1;
        }

        var isSecond = pair.Count == 2 && points[1].X - x < x - points[0].X;
        point = points[isSecond ? 1 : 0];
        return pair.First + (isSecond ? 1 : 0);
    }

    /// <inheritdoc/>
    /// <remarks>Its value is the one of the moment that is shown, or the last one.</remarks>
    protected internal override void Describe(ref Semantics semantics)
    {
        _ = FrameVersion;
        if (DescribeTable(ref semantics))
        {
            return;
        }

        semantics.Role = Role.Chart;
        semantics.Value = _frame.HasPoints ? GetRowText(CurrentX ?? _frame.Last, CurrentSeries) : UIStrings.Of(this).NoData;
        if (_frame.HasPoints && IsEffectivelyEnabled)
        {
            semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease;
        }
    }

    /// <inheritdoc/>
    /// <remarks>To increase and to decrease go to the next point and to the one before.</remarks>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action is not (SemanticActions.Increase or SemanticActions.Decrease))
        {
            return base.OnAction(request);
        }

        var step = request.Action == SemanticActions.Increase ? 1 : -1;
        if (ShowsTable)
        {
            Table?.GoBy(step);
        }
        else
        {
            GoBy(step);
        }

        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        var chart = (LineChart)old;
        Bind.ShowsTable.TrySetValue(chart.ShowsTable);
        Bind.VisibleRange.TrySetValue(chart.VisibleRange);
        Bind.CurrentX.TrySetValue(chart.CurrentX);
        CurrentSeries = chart.CurrentSeries;
        for (var i = 0; i < Series.Count && i < chart.Series.Count; i++)
        {
            Series[i].Bind.IsShown.TrySetValue(chart.Series[i].IsShown);
        }
    }

    /// <inheritdoc/>
    internal override void OnPointerLeft()
    {
        if (_isCursorOfPointer && _drag == Drag.None)
        {
            Bind.CurrentX.TrySetValue(null);
            _isCursorOfPointer = false;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && ShowsTable && Table is { } table && table.FindRow(e.GetPosition(table).Y) is { } row)
        {
            (CurrentRow, e.IsHandled) = (row, true);
            return;
        }

        if (e.Button != PointerButton.Left || ShowsTable || !_frame.HasPoints || !IsInPlot(e.GetPosition(this)))
        {
            return;
        }

        e.IsHandled = true;
        (_drag, _dragged) = (
            e.Kind == PointerKind.Touch ? VisibleRange is null ? Drag.Look : Drag.Move
            : VisibleRange is null || (e.Modifiers & KeyModifiers.Shift) != 0 ? Drag.Choose : Drag.Move, Seen);
        Look(e.GetPosition(this).X);
        if (e.ClickCount == 2)
        {
            ZoomBy((e.Modifiers & KeyModifiers.Shift) != 0 ? .5 : 2, GetPoint(e.GetPosition(this).X));
            _drag = Drag.Look;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        var position = e.GetPosition(this);
        if (_drag == Drag.None)
        {
            if (ShowsTable)
            {
                return;
            }

            if (IsInPlot(position))
            {
                Look(position.X);
            }
            else
            {
                OnPointerLeft();
            }

            return;
        }

        e.IsHandled = true;
        if (!e.IsDragging || _drag == Drag.Look)
        {
            Look(position.X);
            return;
        }

        var (from, to) = _dragged;
        var way = (e.PositionInWindow.X - e.PressPositionInWindow.X) / _frame.Plot.Width * (to - from);
        if (_drag == Drag.Move)
        {
            Show(from - way, to - from);
            return;
        }

        var start = Math.Clamp(GetPoint(position.X - (e.PositionInWindow.X - e.PressPositionInWindow.X)), from, to);
        var end = Math.Clamp(GetPoint(position.X), from, to);
        Choice = (Math.Min(start, end), Math.Max(start, end));
        Look(position.X);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left || _drag == Drag.None)
        {
            return;
        }

        e.IsHandled = true;
        var choice = Choice;
        (_drag, Choice) = (Drag.None, null);
        if (choice is { } part && part.To > part.From)
        {
            Show(part.From, part.To - part.From);
        }

        if (!e.IsInside || e.Kind == PointerKind.Touch)
        {
            OnPointerLeft();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => (_drag, Choice) = (Drag.None, null);

    /// <inheritdoc/>
    protected internal override void OnPointerScrolled(ref PointerEvent e)
    {
        if (ShowsTable)
        {
            e.IsHandled = Table?.Scroll((int)Math.Round(e.Scroll.Y * RowsForWheel)) == true;
            return;
        }

        var position = e.GetPosition(this);
        if (!_frame.HasPoints || _drag != Drag.None || !IsInPlot(position))
        {
            return;
        }

        var (from, to) = Seen;
        if (Math.Abs(e.Scroll.X) > Math.Abs(e.Scroll.Y))
        {
            // At the end, what is around the chart can go on.
            e.IsHandled = Show(from + (e.Scroll.X * (to - from) / 10), to - from);
        }
        else if (e.Scroll.Y != 0)
        {
            var (factor, center) = (Math.Pow(WheelZoom, -e.Scroll.Y), GetPoint(position.X));
            e.IsHandled = Show(center - ((center - from) / factor), (to - from) / factor);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (!IsFocused || !_frame.HasPoints || (e.Modifiers & ~KeyModifiers.Shift) != 0 || UseTableKey(ref e))
        {
            return;
        }

        var hasShift = e.Modifiers == KeyModifiers.Shift;
        var (from, to) = Seen;
        var length = to - from;
        e.IsHandled = true;
        switch (e.Key)
        {
            case Key.Left when hasShift:
                Show(from - (length / 10), length);
                break;
            case Key.Right when hasShift:
                Show(from + (length / 10), length);
                break;
            case Key.Left:
                GoBy(-1);
                break;
            case Key.Right:
                GoBy(1);
                break;
            case Key.PageUp:
                GoTo((CurrentX ?? to) - (length / 10));
                break;
            case Key.PageDown:
                GoTo((CurrentX ?? to) + (length / 10));
                break;
            case Key.Home:
                GoTo(_frame.Whole.From);
                break;
            case Key.End:
                GoTo(_frame.Whole.To);
                break;
            case Key.Up:
            case Key.Down:
                GoToSeries(e.Key == Key.Up ? -1 : 1);
                break;
            case Key.Plus or Key.Equal:
                ZoomBy(WheelZoom * WheelZoom, CurrentX is { } near && near >= from && near <= to ? near : from + (length / 2));
                break;
            case Key.Minus:
                ZoomBy(1 / (WheelZoom * WheelZoom), CurrentX is { } far && far >= from && far <= to ? far : from + (length / 2));
                break;
            case Key.D0 when VisibleRange is not null:
                Bind.VisibleRange.TrySetValue(null);
                break;
            case Key.Escape when Choice is not null:
                (_drag, Choice) = (Drag.Look, null);
                break;
            case Key.Escape when CurrentX is not null:
                Bind.CurrentX.TrySetValue(null);
                break;
            default:
                e.IsHandled = false;
                break;
        }
    }

    /// <summary>Gets the point at a place of the pointer, in what the next frame shows.</summary>
    private double GetPoint(double place)
    {
        var (from, to) = Seen;
        return from + ((place - _frame.Plot.Left) / _frame.Plot.Width * (to - from));
    }

    private bool IsInPlot(PointF64 position) => _frame.Plot.Inflate(4).Contains(position);

    /// <summary>Shows a part, as much of it as there is.</summary>
    /// <returns>Whether another part is seen now.</returns>
    private bool Show(double from, double length)
    {
        var (first, last) = _frame.Whole;
        var before = VisibleRange;

        // A double has no more places than this between two numbers of the size of a date.
        length = Math.Max(length, Math.Max((last - first) * 1e-9, Math.Max(Math.Abs(first), Math.Abs(last)) * 1e-12));
        if (length >= (last - first) * (1 - 1e-9))
        {
            Bind.VisibleRange.TrySetValue(null);
        }
        else
        {
            var end = Math.Clamp(from + length, first + length, last);
            Bind.VisibleRange.TrySetValue(new ChartRange(length, end >= last - (length * 1e-9) ? double.PositiveInfinity : end));
        }

        return VisibleRange != before;
    }

    /// <summary>Shows the values at a place of the pointer.</summary>
    private void Look(double place)
    {
        var (x, distance) = (GetPoint(Math.Clamp(place, _frame.Plot.Left, _frame.Plot.Right)), double.PositiveInfinity);
        double? nearest = null;
        for (var i = 0; i < Series.Count; i++)
        {
            if (FindPoint(i, x, out var point) >= 0 && Math.Abs(point.X - x) < distance)
            {
                (nearest, distance) = (point.X, Math.Abs(point.X - x));
            }
        }

        Bind.CurrentX.TrySetValue(nearest);
        (CurrentSeries, _isCursorOfPointer) = (-1, true);
    }

    /// <summary>Goes to the next point of the series of the keys, over all with the same place.</summary>
    private void GoBy(int step)
    {
        var series = FindSeries();
        if (series < 0)
        {
            return;
        }

        if (CurrentX is not { } x)
        {
            GoTo(Seen.To);
            return;
        }

        var (span, data) = (_frame.GetSpan(series), Series[series].Data);
        var next = step > 0 ? data.Find(span, Math.BitIncrement(x)) : data.Find(span, x) - 1;
        Span<ChartPoint> point = stackalloc ChartPoint[1];
        if (next >= span.First && next < span.End && data.Read(new ChartSpan(next, next + 1), point) > 0)
        {
            GoTo(point[0].X);
        }
    }

    private void GoToSeries(int step)
    {
        var current = FindSeries();
        for (var i = CurrentSeries < 0 ? current : current + step; i >= 0 && i < Series.Count; i += step)
        {
            if (_frame.GetSpan(i).Count > 0)
            {
                CurrentSeries = i;
                break;
            }
        }

        if (CurrentX is null)
        {
            GoTo(Seen.To);
        }
    }

    /// <summary>Goes to the nearest point of the series of the keys, and brings it into view.</summary>
    private void GoTo(double x)
    {
        var series = FindSeries();
        if (series < 0 || FindPoint(series, x, out var point) < 0)
        {
            return;
        }

        Bind.CurrentX.TrySetValue(point.X);
        _isCursorOfPointer = false;
        var (from, to) = Seen;
        if (point.X < from || point.X > to)
        {
            Show(point.X < from ? point.X - ((to - from) / 10) : point.X - ((to - from) * .9), to - from);
        }
    }

    /// <summary>Gets the series of the keys, or the first one that is shown.</summary>
    private int FindSeries()
    {
        if (CurrentSeries >= 0 && _frame.GetSpan(CurrentSeries).Count > 0)
        {
            return CurrentSeries;
        }

        for (var i = 0; i < Series.Count; i++)
        {
            if (_frame.GetSpan(i).Count > 0)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Gets what a pixel to the side is.</summary>
    internal double GetResolution() => (_frame.Range.To - _frame.Range.From) / Math.Max(1, _frame.Plot.Width);

    /// <inheritdoc/>
    internal override double GetValueResolution() => (_frame.Values.To - _frame.Values.From) / Math.Max(1, _frame.Plot.Height);

    /// <inheritdoc/>
    internal override int SeriesCount => Series.Count;

    /// <inheritdoc/>
    internal override double? CurrentRow
    {
        get => CurrentX;
        set
        {
            Bind.CurrentX.TrySetValue(value);
            _isCursorOfPointer = false;
        }
    }

    /// <inheritdoc/>
    internal override double FirstSeenRow => _frame.Range.From;

    /// <inheritdoc/>
    internal override (double From, double To) RowRange => _frame.HasPoints ? (_frame.First, _frame.Last) : (0, 0);

    /// <inheritdoc/>
    internal override ChartSeries GetSeries(int index) => Series[index];

    /// <inheritdoc/>
    internal override double GetRow(double from, int step)
    {
        var row = double.NaN;
        Span<ChartPoint> point = stackalloc ChartPoint[1];
        for (var i = 0; i < Series.Count; i++)
        {
            var (span, data) = (_frame.GetSpan(i), Series[i].Data);
            var next = step > 0 ? data.Find(span, Math.BitIncrement(from)) : data.Find(span, from) - 1;
            if (next >= span.First && next < span.End && data.Read(new ChartSpan(next, next + 1), point) > 0)
            {
                row = step > 0 ? double.MinNumber(row, point[0].X) : double.MaxNumber(row, point[0].X);
            }
        }

        return row;
    }

    /// <inheritdoc/>
    internal override SemanticPosition? GetRowPosition(double row)
    {
        SemanticPosition? position = null;
        for (var i = 0; i < Series.Count; i++)
        {
            var span = _frame.GetSpan(i);
            if (span.Count == 0)
            {
                continue;
            }

            // Series that were measured at other places have other rows.
            var here = new SemanticPosition((int)(Series[i].Data.Find(span, row) - span.First), span.Count);
            if (position is { } other && other != here)
            {
                return null;
            }

            position = here;
        }

        return position;
    }

    /// <inheritdoc/>
    internal override ReadOnlySpan<char> GetRowName(double row, double distance, Span<char> buffer)
        => buffer[..XAxis.WriteValue(row, distance > 0 ? Math.Min(distance, GetResolution()) : GetResolution(), TimeZone, buffer)];

    /// <inheritdoc/>
    internal override bool TryGetValue(int series, double row, out double value)
    {
        var isHere = FindPoint(series, row, out var point) >= 0 && (point.X.Equals(row) || !ShowsTable);
        value = point.Y;
        return isHere;
    }
}

/// <summary>The lines and the axes of a <see cref="LineChart"/>. The chart makes it, and <see cref="Skin.GetLinePlot"/> draws it.</summary>
public sealed partial class LinePlot : Control
{
    internal LinePlot(LineChart chart) => Chart = chart;

    /// <summary>Gets the chart.</summary>
    public LineChart Chart { get; }

    /// <inheritdoc/>
    /// <remarks>So a move of the pointer never draws a line again.</remarks>
    internal override bool StartsPictures => true;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetLinePlot(this);
    }
}

/// <summary>What follows the pointer in a <see cref="LineChart"/>: a line, a mark on each curve and the values. The chart makes it, and <see cref="Skin.GetLineCursor"/> draws it.</summary>
public sealed partial class LineCursor : Control
{
    internal LineCursor(LineChart chart) => Chart = chart;

    /// <summary>Gets the chart.</summary>
    public LineChart Chart { get; }

    /// <summary>Gets the texts of the values, which are used again for the next ones.</summary>
    internal ReusableTexts Texts { get; } = new();

    /// <inheritdoc/>
    internal override bool StartsPictures => true;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetLineCursor(this);
    }
}
