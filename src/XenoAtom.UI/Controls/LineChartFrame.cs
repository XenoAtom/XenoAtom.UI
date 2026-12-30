// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A label of an axis.</summary>
/// <param name="Value">The value.</param>
/// <param name="Place">Where its line is.</param>
/// <param name="Text">The number of its text.</param>
/// <param name="Left">The left side of the text.</param>
/// <param name="Top">The upper side of the text.</param>
internal readonly record struct ChartMark(double Value, double Place, int Text, double Left, double Top);

/// <summary>Where everything of a <see cref="LineChart"/> is. The chart makes it when it gives its parts their places, so all of them show the same points and the same part of them.</summary>
internal sealed class LineChartFrame(LineChart chart)
{
    // The largest number of labels on an axis.
    private const int MaxMarks = 32;

    // The space between two labels, the way that a label of values needs, and the space between the labels and the plot.
    private const double LabelGap = 20;
    private const double ValueStep = 44;
    private const double AxisGap = 8;
    private const double NameGap = 10;

    // Below this width, names at the ends of the lines take too much of the chart.
    private const double MinWidthForEnds = 440;

    private readonly List<ChartSpan> _spans = [];
    private readonly List<ChartMark> _limits = [];
    private readonly ChartMark[] _valueMarks = new ChartMark[MaxMarks];
    private readonly ChartMark[] _marks = new ChartMark[MaxMarks];
    private double[] _ends = [];
    private int _endCount;
    private int _valueMarkCount;
    private int _markCount;

    /// <summary>Gets where the curves are.</summary>
    public RectF64 Plot { get; private set; }

    /// <summary>Gets the first and the last place that is seen.</summary>
    public (double From, double To) Range { get; private set; }

    /// <summary>Gets the first and the last place of all points.</summary>
    public (double From, double To) Whole { get; private set; }

    /// <summary>Gets the place of the first point.</summary>
    public double First { get; private set; }

    /// <summary>Gets the place of the last point.</summary>
    public double Last { get; private set; }

    /// <summary>Gets the values at the lower and at the upper side.</summary>
    public (double From, double To) Values { get; private set; }

    /// <summary>Gets whether there is a point.</summary>
    public bool HasPoints { get; private set; }

    /// <summary>Gets the labels of the values, from below.</summary>
    public ReadOnlySpan<ChartMark> ValueMarks => _valueMarks.AsSpan(0, _valueMarkCount);

    /// <summary>Gets the labels below the plot.</summary>
    public ReadOnlySpan<ChartMark> Marks => _marks.AsSpan(0, _markCount);

    /// <summary>Gets the limits that are seen, with their texts.</summary>
    public ReadOnlySpan<ChartMark> Limits => CollectionsMarshal.AsSpan(_limits);

    /// <summary>Gets the number of the text with the unit, or -1.</summary>
    public int Unit { get; private set; }

    /// <summary>Gets the middle of each name, or nothing when they stand in rows.</summary>
    public ReadOnlySpan<double> Ends => _ends.AsSpan(0, _endCount);

    /// <summary>Gets the step of the labels below the plot.</summary>
    public int Step { get; private set; }

    /// <summary>Gets the points of a series that were there when the places were made.</summary>
    public ChartSpan GetSpan(int series) => series < _spans.Count ? _spans[series] : default;

    /// <summary>Gets the place of a point.</summary>
    public double GetX(double x) => Plot.Left + ((x - Range.From) / (Range.To - Range.From) * Plot.Width);

    /// <summary>Gets the place of a value. One far away from what is seen gets a place that can still be drawn.</summary>
    public double GetY(double value) => Plot.Bottom - (Math.Clamp((value - Values.From) / (Values.To - Values.From), -100, 100) * Plot.Height);

    /// <summary>Gets the point at a place.</summary>
    public double GetPoint(double place) => Range.From + ((place - Plot.Left) / Plot.Width * (Range.To - Range.From));

    /// <summary>Gives everything its place.</summary>
    /// <param name="context">The chart that gets its places.</param>
    /// <param name="area">The room for the plot with its axes.</param>
    /// <param name="corner">The lower side of the button at the upper right corner, where no name can stand.</param>
    public void Update(ArrangeContext context, RectF64 area, double corner)
    {
        var (texts, zone, sizes) = (chart.Texts, chart.TimeZone, context.Sizes);
        texts.Count = 0;
        var lineHeight = sizes.GetText(TextKind.Caption).LineHeight;
        ReadPoints();

        // The height first: it says how many labels the values have, and their width says how wide the plot is.
        Unit = -1;
        var top = area.Top + (lineHeight / 2);
        if (chart.ValueAxis.Unit is { Length: > 0 } unit)
        {
            Unit = texts.Add(chart, unit, TextKind.Caption);
            top = area.Top + (1.5 * lineHeight);
        }

        var bottom = Math.Max(top + 1, area.Bottom - lineHeight - 6);
        var step = ChooseValues(bottom - top);
        Span<char> text = stackalloc char[ChartAxis.MaxLength];
        Span<double> marks = stackalloc double[MaxMarks];
        _valueMarkCount = chart.ValueAxis.GetMarks(Values.From, Values.To, step, zone, marks);
        var width = 0d;
        for (var i = 0; i < _valueMarkCount; i++)
        {
            var label = texts.Add(chart, text[..chart.ValueAxis.WriteMark(marks[i], step, zone, text)], TextKind.Caption);
            width = Math.Max(width, texts[label].Width);
            _valueMarks[i] = new ChartMark(marks[i], 0, label, 0, 0);
        }

        // The names at the ends, when there is room for them.
        var left = context.Round(area.Left + width + AxisGap);
        var right = area.Right - 8;
        var name = chart.Keys.Largest;
        var hasEnds = !chart.Keys.IsCollapsed && HasRoomForEnds(area.Width, bottom - top, chart.Keys.Count, name.Height);
        if (hasEnds)
        {
            right = area.Right - Math.Min(name.Width, area.Width / 3) - NameGap;
        }

        Plot = new RectF64(left, context.Round(top), Math.Max(left + 1, context.Round(right)), context.Round(bottom));
        for (var i = 0; i < _valueMarkCount; i++)
        {
            var mark = _valueMarks[i];
            var place = context.Round(GetY(mark.Value));
            _valueMarks[i] = mark with { Place = place, Left = Plot.Left - AxisGap - texts[mark.Text].Width, Top = place - (texts[mark.Text].Height / 2) };
        }

        PlaceLimits();
        ChooseMarks(context, area, zone, text, marks);
        _endCount = 0;
        if (hasEnds)
        {
            PlaceEnds(name.Height, corner);
        }
    }

    /// <summary>Gets whether the names can stand at the ends of the lines.</summary>
    public bool HasRoomForEnds(double width, double height, int count, double nameHeight) => !chart.ShowsTable && chart.Legend switch
    {
        ChartLegend.Ends => true,
        ChartLegend.Auto => count is > 1 and <= ChartSeries.ColorCount && width >= MinWidthForEnds && count * nameHeight <= height,
        _ => false,
    };

    private void ReadPoints()
    {
        _spans.Clear();
        var (from, to) = (double.PositiveInfinity, double.NegativeInfinity);
        Span<ChartPoint> point = stackalloc ChartPoint[1];
        for (var i = 0; i < chart.Series.Count; i++)
        {
            var series = chart.Series[i];
            var span = series.IsShown ? series.Data.GetKnown() : default;
            _spans.Add(span);
            if (span.Count > 0 && series.Data.Read(new ChartSpan(span.First, span.First + 1), point) > 0)
            {
                from = Math.Min(from, point[0].X);
                to = series.Data.Read(new ChartSpan(span.End - 1, span.End), point) > 0 ? Math.Max(to, point[0].X) : to;
            }
        }

        HasPoints = to >= from;
        (First, Last) = (from, to);
        (from, to) = HasPoints ? (from, to) : (0, 1);
        var ends = chart.XAxis.Ends;
        (from, to) = (double.IsFinite(ends.Minimum) ? ends.Minimum : from, double.IsFinite(ends.Maximum) ? ends.Maximum : to);
        if (!(to > from))
        {
            // One point alone stands in the middle.
            var room = Math.Max(.5, Math.Abs(from) * 1e-9);
            (from, to) = (from - room, from + room);
        }

        Whole = (from, to);
        Range = Whole;
        if (chart.VisibleRange is { } range && range.Length > 0 && double.IsFinite(range.Length))
        {
            var end = range.IsFollowing ? to : range.End;
            Range = end - range.Length < end ? (end - range.Length, end) : Whole;
        }
    }

    /// <summary>Gets the points of a series that are seen.</summary>
    /// <param name="series">The number of the series.</param>
    /// <param name="hasNeighbors">Whether to get one more at each side, to which a line goes.</param>
    public ChartSpan GetVisible(int series, bool hasNeighbors)
    {
        var (span, data) = (GetSpan(series), chart.Series[series].Data);
        if (span.Count == 0)
        {
            return span;
        }

        var first = data.Find(span, Range.From);
        var end = data.Find(new ChartSpan(first, span.End), Math.BitIncrement(Range.To));
        return hasNeighbors ? new ChartSpan(Math.Max(span.First, first - 1), Math.Min(span.End, end + 1)) : new ChartSpan(first, end);
    }

    /// <summary>Chooses the range of the values, and the step of its labels.</summary>
    private int ChooseValues(double height)
    {
        var (axis, seen, hasArea) = (chart.ValueAxis, ValueRange.None, false);
        for (var i = 0; i < chart.Series.Count; i++)
        {
            if (GetSpan(i).Count > 0)
            {
                // Between two points that are far apart, the line goes through what is seen.
                var visible = GetVisible(i, hasNeighbors: false);
                var values = visible.Count > 0 ? chart.Series[i].Data.GetValues(visible) : ValueRange.None;
                seen = seen.Union(values.IsEmpty ? chart.Series[i].Data.GetValues(GetVisible(i, hasNeighbors: true)) : values);
                hasArea |= chart.Series[i].IsFilled;
            }
        }

        for (var i = 0; i < chart.Limits.Count; i++)
        {
            var limit = chart.Limits[i].Value;
            seen = double.IsFinite(limit) ? seen.Union(new ValueRange(limit, limit)) : seen;
        }

        var (least, most) = seen.IsEmpty ? (0, 1) : (seen.Minimum, seen.Maximum);
        if (hasArea || least < most / 2 || least == most)
        {
            // From zero on, a height can be compared with another one.
            least = Math.Min(0, least);
        }

        if (hasArea || most < 0 && most > least / 2)
        {
            most = Math.Max(0, most);
        }

        var (minimum, maximum) = (axis.Minimum, axis.Maximum);
        var (from, to) = (double.IsFinite(minimum) ? minimum : least, double.IsFinite(maximum) ? maximum : most);
        if (!(to > from))
        {
            (from, to) = double.IsFinite(maximum) && !double.IsFinite(minimum) ? (to - 1, to) : (from, from + 1);
        }

        // The range ends at labels, so there is no empty band above the last one.
        var step = axis.FindStep(to - from, Math.Clamp(height / ValueStep, 1, 8));
        var size = NumberAxis.GetSize(step);
        (from, to) = (double.IsFinite(minimum) ? from : NumberAxis.GetMultiple(Math.Floor((from / size) + 1e-9), step), double.IsFinite(maximum) ? to : NumberAxis.GetMultiple(Math.Ceiling((to / size) - 1e-9), step));
        Values = to > from && double.IsFinite(to - from) ? (from, to) : (0, 1);
        return step;
    }

    /// <summary>Puts the text of each limit above its line, or below when a line of the grid would go through it.</summary>
    private void PlaceLimits()
    {
        _limits.Clear();
        for (var i = 0; i < chart.Limits.Count; i++)
        {
            var limit = chart.Limits[i];
            var place = GetY(limit.Value);
            if (!(place >= Plot.Top - 1 && place <= Plot.Bottom + 1))
            {
                continue;
            }

            place = Math.Round(place) - .75;
            var text = chart.Texts.Add(chart, limit.Text, TextKind.Caption, Plot.Width / 2);
            var height = chart.Texts[text].Height;
            var (above, below) = (place - height - 1, place + 3);
            var isBelow = above < Plot.Top - (height / 2) || (IsCrossed(above, height) && !IsCrossed(below, height) && below + height <= Plot.Bottom);
            _limits.Add(new ChartMark(limit.Value, place, text, Plot.Left + 4, isBelow ? below : above));
        }
    }

    /// <summary>Gets whether a line of the grid goes through a text.</summary>
    private bool IsCrossed(double top, double height)
    {
        foreach (var mark in ValueMarks)
        {
            if (mark.Place > top + 2 && mark.Place < top + height - 2)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Chooses labels for the axis below the plot that do not touch each other.</summary>
    private void ChooseMarks(ArrangeContext context, RectF64 area, TimeZoneInfo zone, Span<char> text, Span<double> marks)
    {
        _markCount = 0;
        if (!HasPoints)
        {
            return;
        }

        var (texts, axis) = (chart.Texts, chart.XAxis);
        var first = texts.Count;
        for (Step = axis.FindStep(Range.To - Range.From, Math.Min(MaxMarks - 2, Plot.Width / (2 * LabelGap))); ; Step++)
        {
            texts.Count = first;
            var (count, end, fits) = (axis.GetMarks(Range.From, Range.To, Step, zone, marks), double.NegativeInfinity, true);
            for (var i = 0; i < count && fits; i++)
            {
                var label = texts.Add(chart, text[..axis.WriteMark(marks[i], Step, zone, text)], TextKind.Caption);
                var (place, width) = (context.Round(GetX(marks[i])), texts[label].Width);
                var left = Math.Clamp(place - (width / 2), area.Left, Math.Max(area.Left, area.Right - width));
                fits = left >= end + LabelGap;
                end = left + width;
                _marks[i] = new ChartMark(marks[i], place, label, left, Plot.Bottom + 6);
            }

            if (fits)
            {
                _markCount = count;
                return;
            }
        }
    }

    /// <summary>Puts each name beside the end of its line. Names that would touch each other move apart, and those of hidden series are at the lower end.</summary>
    private void PlaceEnds(double height, double corner)
    {
        var count = chart.Series.Count;
        if (_ends.Length < count)
        {
            _ends = new double[count];
        }

        _endCount = count;
        Span<int> order = stackalloc int[count];
        Span<ChartPoint> point = stackalloc ChartPoint[1];
        for (var i = 0; i < count; i++)
        {
            order[i] = i;
            _ends[i] = double.PositiveInfinity;
            var visible = GetSpan(i).Count > 0 ? GetVisible(i, hasNeighbors: false) : default;
            for (var last = visible.End - 1; last >= visible.First && last > visible.End - 16; last--)
            {
                if (chart.Series[i].Data.Read(new ChartSpan(last, last + 1), point) > 0 && !double.IsNaN(point[0].Y))
                {
                    _ends[i] = Math.Clamp(GetY(point[0].Y), Plot.Top, Plot.Bottom);
                    break;
                }
            }
        }

        // There are only a few, and those of the same height keep their order.
        for (var i = 1; i < count; i++)
        {
            for (var j = i; j > 0 && _ends[order[j]] < _ends[order[j - 1]]; j--)
            {
                (order[j], order[j - 1]) = (order[j - 1], order[j]);
            }
        }

        // Down until none touches the one above, and then up from the lower end.
        var next = corner + (height / 2);
        foreach (var i in order)
        {
            _ends[i] = Math.Max(next, double.IsFinite(_ends[i]) ? _ends[i] : Math.Max(next, Plot.Bottom));
            next = _ends[i] + height;
        }

        next = Plot.Bottom + (height / 2);
        for (var i = count - 1; i >= 0; i--)
        {
            _ends[order[i]] = Math.Min(next, _ends[order[i]]);
            next = _ends[order[i]] - height;
        }
    }
}
