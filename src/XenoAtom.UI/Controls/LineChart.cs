// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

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
/// }
/// </code>
/// <para>
/// The pointer shows the values of one moment, and so do Left and Right. Up and Down go to another series, and Home and End to the ends. A wheel, <c>+</c> and <c>-</c> or a double click
/// zoom. In a page that scrolls, the wheel needs Ctrl, or Cmd on a Mac. A drag over a part of the whole chart shows only this part, and later a drag moves what is seen. With Shift it always
/// chooses a part. <c>0</c> shows all again.
/// </para>
/// <para>
/// While the newest point is seen, the chart goes on with new points. When somebody looks at something older, it stands still.
/// </para>
/// </remarks>
public sealed partial class LineChart : Chart
{
    private const double WheelZoom = 1.25;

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
        AddChild(_plot = new LinePlot(this));
        AddChild(_cursorPart = new LineCursor(this));
        AddChild(Keys);
        _reset = new Button(new Icon(Icons.ZoomOut)) { Kind = ButtonKind.Quiet, IsTool = true }
            .Name(() => UIStrings.Of(this).ShowAll).Tooltip(() => UIStrings.Of(this).ShowAll).IsVisible(() => VisibleRange is not null);
        _reset.Clicked += (_, _) => VisibleRange = null;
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
        _frame.Update(context, area);
        FrameVersion = Bind.FrameVersion.Peek() + 1;
        context.Arrange(_plot, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(_cursorPart, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        if (_frame.Ends.Length > 0)
        {
            // Lines end at the right side in each language.
            var place = new RectF64(_frame.Plot.Right + 6, 0, area.Right, context.Bounds.Bottom);
            context.Arrange(Keys, IsRightToLeft ? RectF64.FromSize(context.Bounds.Right - place.Right, 0, place.Width, place.Height) : place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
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

    /// <summary>Zooms around a place.</summary>
    /// <param name="factor">How much larger everything becomes, or smaller with less than 1.</param>
    /// <param name="center">The place that stays where it is, in the unit of <see cref="ChartPoint.X"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="factor"/> is not positive, or an argument is not finite.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Zoom(double factor, double center)
    {
        VerifyAccess();
        ArgumentOutOfRangeException.ThrowIfNotEqual(factor > 0 && double.IsFinite(factor), true, nameof(factor));
        ArgumentOutOfRangeException.ThrowIfNotEqual(double.IsFinite(center), true, nameof(center));
        var (from, to) = _frame.Range;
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
        semantics.Role = Role.Chart;
        semantics.Value = GetText();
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

        GoBy(request.Action == SemanticActions.Increase ? 1 : -1);
        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        var chart = (LineChart)old;
        (VisibleRange, CurrentX, CurrentSeries) = (chart.VisibleRange, chart.CurrentX, chart.CurrentSeries);
        for (var i = 0; i < Series.Count && i < chart.Series.Count; i++)
        {
            Series[i].IsShown = chart.Series[i].IsShown;
        }
    }

    /// <inheritdoc/>
    internal override void OnPointerLeft()
    {
        if (_isCursorOfPointer && _drag == Drag.None)
        {
            (CurrentX, _isCursorOfPointer) = (null, false);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left || !_frame.HasPoints || !IsInPlot(e.GetPosition(this)))
        {
            return;
        }

        e.IsHandled = true;
        (_drag, _dragged) = (
            e.Kind == PointerKind.Touch ? VisibleRange is null ? Drag.Look : Drag.Move
            : VisibleRange is null || (e.Modifiers & KeyModifiers.Shift) != 0 ? Drag.Choose : Drag.Move, _frame.Range);
        Look(e.GetPosition(this).X);
        if (e.ClickCount == 2)
        {
            Zoom((e.Modifiers & KeyModifiers.Shift) != 0 ? .5 : 2, _frame.GetPoint(e.GetPosition(this).X));
            _drag = Drag.Look;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        var position = e.GetPosition(this);
        if (_drag == Drag.None)
        {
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
        var way = (e.Position.X - e.PressPosition.X) / _frame.Plot.Width * (to - from);
        if (_drag == Drag.Move)
        {
            Show(from - way, to - from);
            return;
        }

        var start = Math.Clamp(_frame.GetPoint(position.X - (e.Position.X - e.PressPosition.X)), from, to);
        var end = Math.Clamp(_frame.GetPoint(position.X), from, to);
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
        var position = e.GetPosition(this);
        if (!_frame.HasPoints || _drag != Drag.None || !IsInPlot(position))
        {
            return;
        }

        var (from, to) = _frame.Range;
        if (Math.Abs(e.Scroll.X) > Math.Abs(e.Scroll.Y))
        {
            // At the end, what is around the chart can go on.
            e.IsHandled = Show(from + (e.Scroll.X * (to - from) / 10), to - from);
        }
        else if (e.Scroll.Y != 0)
        {
            var (factor, center) = (Math.Pow(WheelZoom, -e.Scroll.Y), _frame.GetPoint(position.X));
            e.IsHandled = Show(center - ((center - from) / factor), (to - from) / factor);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (!IsFocused || !_frame.HasPoints || (e.Modifiers & ~KeyModifiers.Shift) != 0)
        {
            return;
        }

        var hasShift = e.Modifiers == KeyModifiers.Shift;
        var (from, to) = _frame.Range;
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
                Zoom(WheelZoom * WheelZoom, CurrentX is { } near && near >= from && near <= to ? near : from + (length / 2));
                break;
            case Key.Minus:
                Zoom(1 / (WheelZoom * WheelZoom), CurrentX is { } far && far >= from && far <= to ? far : from + (length / 2));
                break;
            case Key.D0 when VisibleRange is not null:
                VisibleRange = null;
                break;
            case Key.Escape when Choice is not null:
                (_drag, Choice) = (Drag.Look, null);
                break;
            case Key.Escape when CurrentX is not null:
                CurrentX = null;
                break;
            default:
                e.IsHandled = false;
                break;
        }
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
            VisibleRange = null;
        }
        else
        {
            var end = Math.Clamp(from + length, first + length, last);
            VisibleRange = new ChartRange(length, end >= last - (length * 1e-9) ? double.PositiveInfinity : end);
        }

        return VisibleRange != before;
    }

    /// <summary>Shows the values at a place of the pointer.</summary>
    private void Look(double place)
    {
        var (x, distance) = (_frame.GetPoint(Math.Clamp(place, _frame.Plot.Left, _frame.Plot.Right)), double.PositiveInfinity);
        double? nearest = null;
        for (var i = 0; i < Series.Count; i++)
        {
            if (FindPoint(i, x, out var point) >= 0 && Math.Abs(point.X - x) < distance)
            {
                (nearest, distance) = (point.X, Math.Abs(point.X - x));
            }
        }

        (CurrentX, CurrentSeries, _isCursorOfPointer) = (nearest, -1, true);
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
            GoTo(_frame.Range.To);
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
            GoTo(_frame.Range.To);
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

        (CurrentX, _isCursorOfPointer) = (point.X, false);
        var (from, to) = _frame.Range;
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

    /// <summary>Gets the values as a sentence. The series to which the keys have gone is the only one.</summary>
    private string GetText()
    {
        if (!_frame.HasPoints)
        {
            return UIStrings.Of(this).NoData;
        }

        var text = new StringBuilder();
        Span<char> buffer = stackalloc char[ChartAxis.MaxLength];
        var x = CurrentX ?? _frame.Last;
        text.Append(buffer[..XAxis.WriteValue(x, GetResolution(), TimeZone, buffer)]);
        for (var i = 0; i < Series.Count; i++)
        {
            if ((CurrentSeries >= 0 && i != CurrentSeries) || FindPoint(i, x, out var point) < 0)
            {
                continue;
            }

            text.Append(CultureInfo.CurrentCulture.TextInfo.ListSeparator).Append(' ').Append(Series[i].Name).Append(' ');
            text.Append(buffer[..WriteValue(point.Y, buffer)]);
            if (ValueAxis.Unit is { } unit && !double.IsNaN(point.Y))
            {
                text.Append(' ').Append(unit);
            }
        }

        return text.ToString();
    }

    /// <summary>Gets what a pixel to the side is.</summary>
    internal double GetResolution() => (_frame.Range.To - _frame.Range.From) / Math.Max(1, _frame.Plot.Width);

    /// <summary>Writes a value, with a dash for none.</summary>
    internal int WriteValue(double value, Span<char> text)
    {
        if (double.IsNaN(value))
        {
            text[0] = '\u2014';
            return 1;
        }

        return ValueAxis.WriteValue(value, (_frame.Values.To - _frame.Values.From) / Math.Max(1, _frame.Plot.Height), TimeZone, text);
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
    internal ChartTexts Texts { get; } = new();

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
