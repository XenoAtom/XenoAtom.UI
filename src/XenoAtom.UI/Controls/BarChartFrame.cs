// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A side of a bar.</summary>
internal enum BarSide
{
    Left,
    Top,
    Right,
    Bottom,
}

/// <summary>Where a bar is.</summary>
/// <param name="Place">Its place.</param>
/// <param name="End">The side at which its value is.</param>
/// <param name="IsLast">Whether its value is seen there, and no other bar goes on.</param>
internal readonly record struct BarPlace(RectF64 Place, BarSide End, bool IsLast);

/// <summary>
/// Where everything of a <see cref="BarChart"/> is. The chart makes it when it gives its parts their places. It also has the values, so the functions of the app are asked once for each change.
/// </summary>
internal sealed class BarChartFrame(BarChart chart)
{
    private const int MaxMarks = 32;

    // The largest number of names that are all measured. Of more, only the longest one is.
    private const int MaxMeasured = 64;

    private const double MaxThickness = 24;
    private const double BarGap = 2;
    private const double GroupGap = 8;
    private const double LabelGap = 20;
    private const double TextGap = 6;
    private const double ValueStep = 44;
    private const double AxisGap = 8;

    // For the thin bar that says which part of the items is seen.
    private const double BarRoom = 8;

    // With less room for the bars beside their values, there is an axis.
    private const double MinBars = 40;

    // Below this width, a part of a name says nothing.
    private const double MinTrimmed = 56;

    private readonly List<ChartMark> _names = [];
    private readonly List<ChartMark> _labels = [];
    private readonly List<ChartMark> _limits = [];
    private readonly ChartMark[] _marks = new ChartMark[MaxMarks];
    private double[] _values = [];
    private int[] _order = [];
    private int _markCount;
    private int _seriesCount;
    private int _shown;
    private double _width;
    private double _thickness;
    private double _gap;

    // The lower side of the names below columns.
    private double _bottom;
    private bool _isMirrored;
    private bool _isHorizontal;
    private (double Least, double Most) _found;

    /// <summary>Gets where the bars are, with the room for the values at their ends.</summary>
    public RectF64 Plot { get; private set; }

    /// <summary>Gets where the lowest and the highest value of the axis are: a part of <see cref="Plot"/>.</summary>
    public RectF64 Inner { get; private set; }

    /// <summary>Gets the values at the ends of <see cref="Inner"/>.</summary>
    public (double From, double To) Values { get; private set; }

    /// <summary>Gets what a pixel is.</summary>
    public double Resolution { get; private set; } = 1;

    /// <summary>Gets the number of items.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the item with the largest sum.</summary>
    public int Largest { get; private set; }

    /// <summary>Gets the room of an item.</summary>
    public double Band { get; private set; } = 1;

    /// <summary>Gets the number of items that have room, with a part of the last one.</summary>
    public double Seen { get; private set; }

    /// <summary>Gets the item with which the chart begins.</summary>
    public double Scroll { get; private set; }

    /// <summary>Gets the last item with which it can begin.</summary>
    public double MaxScroll => Math.Max(0, Count - Seen);

    /// <summary>Gets whether not all items have room.</summary>
    public bool CanScroll => MaxScroll > 0;

    /// <summary>Gets the first item of which something is seen.</summary>
    public int First => (int)Scroll;

    /// <summary>Gets the item after the last one of which something is seen.</summary>
    public int End => Math.Min(Count, (int)Math.Ceiling(Scroll + Seen - 1e-6));

    /// <summary>Gets the first item that is seen as a whole.</summary>
    public int FirstWhole => Math.Min(Count - 1, (int)Math.Ceiling(Scroll - 1e-6));

    /// <summary>Gets the last item that is seen as a whole.</summary>
    public int LastWhole => Math.Max(0, Math.Min(Count, (int)Math.Floor(Scroll + Seen + 1e-6)) - 1);

    /// <summary>Gets whether the values stand at the ends of the bars, and there is no axis.</summary>
    public bool HasLabels { get; private set; }

    /// <summary>Gets whether each item that is seen has its whole name, and each bar its value. Then nothing is left to tell at the pointer.</summary>
    public bool TellsAll { get; private set; }

    /// <summary>Gets the names of the items. The value of one is its number.</summary>
    public ReadOnlySpan<ChartMark> Names => CollectionsMarshal.AsSpan(_names);

    /// <summary>Gets the values at the ends of the bars.</summary>
    public ReadOnlySpan<ChartMark> Labels => CollectionsMarshal.AsSpan(_labels);

    /// <summary>Gets the labels of the axis.</summary>
    public ReadOnlySpan<ChartMark> Marks => _marks.AsSpan(0, _markCount);

    /// <summary>Gets the limits that are seen, with their texts.</summary>
    public ReadOnlySpan<ChartMark> Limits => CollectionsMarshal.AsSpan(_limits);

    /// <summary>Gets the text with the unit and its place, or a text of -1. Bars to the side have it at the last label.</summary>
    public ChartMark Unit { get; private set; }

    /// <summary>Gets the value of an item as it was when the places were made.</summary>
    public double GetValue(int item, int series) => (item * _seriesCount) + series is var index && series < _seriesCount && index < _values.Length ? _values[index] : double.NaN;

    /// <summary>Gives everything its place.</summary>
    public void Update(ArrangeContext context, RectF64 area)
    {
        (_width, _isMirrored, _isHorizontal) = (context.Bounds.Width, chart.IsRightToLeft, chart.IsHorizontal);
        chart.Texts.Count = 0;
        _names.Clear();
        _labels.Clear();
        _limits.Clear();
        (_markCount, Unit) = (0, new ChartMark(0, 0, -1, 0, 0));
        ReadItems();
        if (_isHorizontal)
        {
            PlaceRows(context, area);
        }
        else
        {
            PlaceColumns(context, area);
        }
    }

    /// <summary>Gets the place of a value along the axis: from the left, or from above.</summary>
    public double GetPlace(double value)
    {
        var part = (value - Values.From) / (Values.To - Values.From);
        return !_isHorizontal ? Inner.Bottom - (part * Inner.Height) : _isMirrored ? Inner.Right - (part * Inner.Width) : Inner.Left + (part * Inner.Width);
    }

    /// <summary>Gets the room of an item over the whole height of the bars, or over their whole width with the names.</summary>
    public RectF64 GetBand(int item)
    {
        var start = (item - Scroll) * Band;
        return _isHorizontal
            ? RectF64.FromSize(0, Plot.Top + start, _width, Band)
            : RectF64.FromSize(_isMirrored ? Plot.Right - start - Band : Plot.Left + start, Plot.Top, Band, Plot.Height);
    }

    /// <summary>Gets the item at a place, or -1.</summary>
    public int FindItem(PointF64 place)
    {
        var isInside = _isHorizontal ? place.X >= 0 && place.X <= _width && place.Y >= Plot.Top && place.Y < Plot.Bottom : place.X >= Plot.Left && place.X < Plot.Right && place.Y >= Plot.Top && place.Y <= _bottom;
        var item = (int)Math.Floor(Scroll + ((_isHorizontal ? place.Y - Plot.Top : _isMirrored ? Plot.Right - place.X : place.X - Plot.Left) / Band));
        return isInside && item >= 0 && item < Count ? item : -1;
    }

    /// <summary>Gets the series of the bar at a place, or -1.</summary>
    public int FindSeries(int item, PointF64 place)
    {
        for (var i = 0; i < _seriesCount && _shown > 1; i++)
        {
            if (TryGetBar(item, i, out var bar))
            {
                // Beside a short bar, its place in the group says which one is meant.
                var room = bar.Place.Inflate(BarGap / 2);
                if (_isHorizontal ? place.Y >= room.Top && place.Y < room.Bottom && (!chart.IsStacked || (place.X >= room.Left && place.X < room.Right))
                    : place.X >= room.Left && place.X < room.Right && (!chart.IsStacked || (place.Y >= room.Top && place.Y < room.Bottom)))
                {
                    return i;
                }
            }
        }

        return -1;
    }

    /// <summary>Gets the place of a bar.</summary>
    /// <returns>Whether there is one. No value and a value of zero have none, and nothing is seen of one beyond the axis.</returns>
    public bool TryGetBar(int item, int series, out BarPlace bar)
    {
        bar = default;
        var value = GetValue(item, series);
        if (series >= _seriesCount || _order[series] < 0 || !double.IsFinite(value) || value == 0)
        {
            return false;
        }

        // Those that go up and those that go down are two stacks.
        var (from, isLast) = (0d, true);
        for (var i = 0; chart.IsStacked && i < _seriesCount; i++)
        {
            if (i != series && _order[i] >= 0 && GetValue(item, i) is var other && double.IsFinite(other) && other != 0 && other < 0 == value < 0)
            {
                from += i < series ? other : 0;
                isLast &= i < series;
            }
        }

        var to = from + value;
        if (Math.Max(from, to) <= Values.From || Math.Min(from, to) >= Values.To)
        {
            // All of it is beyond the axis.
            return false;
        }

        var (start, end) = (GetPlace(Math.Clamp(from, Values.From, Values.To)), GetPlace(Math.Clamp(to, Values.From, Values.To)));
        (start, end) = (Round(start), Round(end));
        var way = Math.Sign(GetPlace(to) - GetPlace(from));
        if (from != 0 && Math.Abs(end - start) > 2 * BarGap)
        {
            start += way * BarGap;
        }

        // What is not nothing can be seen.
        end = Math.Abs(end - start) < 1 ? start + way : end;
        var band = GetBand(item);
        var group = chart.IsStacked ? _thickness : (_shown * _thickness) + ((_shown - 1) * _gap);
        var across = (chart.IsStacked ? 0 : _order[series] * (_thickness + _gap)) - (group / 2);
        if (_isHorizontal)
        {
            var top = Round(band.Center.Y + across);
            bar = new BarPlace(new RectF64(Math.Min(start, end), top, Math.Max(start, end), top + _thickness), way > 0 ? BarSide.Right : BarSide.Left, isLast && to >= Values.From && to <= Values.To);
        }
        else
        {
            var left = Round(_isMirrored ? band.Center.X - across - _thickness : band.Center.X + across);
            bar = new BarPlace(new RectF64(left, Math.Min(start, end), left + _thickness, Math.Max(start, end)), way > 0 ? BarSide.Bottom : BarSide.Top, isLast && to >= Values.From && to <= Values.To);
        }

        return true;
    }

    private double Round(double value) => Visual.Round(value, chart.SystemWindow!.Scale);

    /// <summary>Asks the app for all values, and finds the least and the most of them.</summary>
    private void ReadItems()
    {
        (Count, _seriesCount, _shown) = (chart.ItemCount, chart.SeriesCount, 0);
        if (_order.Length < _seriesCount)
        {
            _order = new int[_seriesCount];
        }

        for (var i = 0; i < _seriesCount; i++)
        {
            _order[i] = chart.GetSeries(i).IsShown ? _shown++ : -1;
        }

        if (_values.Length < Count * _seriesCount)
        {
            _values = new double[Math.Max(Count * _seriesCount, 2 * _values.Length)];
        }

        var (least, most, largest) = (0d, 0d, double.NegativeInfinity);
        Largest = 0;
        for (var i = 0; i < Count; i++)
        {
            var (below, above, sum, hasValue) = (0d, 0d, 0d, false);
            for (var j = 0; j < _seriesCount; j++)
            {
                var value = _order[j] >= 0 && chart.AskValue(i, j) is var asked && double.IsFinite(asked) ? asked : double.NaN;
                _values[(i * _seriesCount) + j] = value;
                if (!double.IsNaN(value))
                {
                    (sum, hasValue) = (sum + value, true);
                    below = value < 0 ? chart.IsStacked ? below + value : Math.Min(below, value) : below;
                    above = value > 0 ? chart.IsStacked ? above + value : Math.Max(above, value) : above;
                }
            }

            (least, most) = (Math.Min(least, below), Math.Max(most, above));
            if (hasValue && sum > largest)
            {
                (Largest, largest) = (i, sum);
            }
        }

        _found = (least, most);
    }

    /// <summary>Gets what the axis shows at least. Zero is always there.</summary>
    private (double From, double To) GetLeastRange()
    {
        var (from, to) = _found;
        for (var i = 0; i < chart.Limits.Count; i++)
        {
            var limit = chart.Limits[i].Value;
            (from, to) = double.IsFinite(limit) ? (Math.Min(from, limit), Math.Max(to, limit)) : (from, to);
        }

        var (minimum, maximum) = (chart.ValueAxis.Minimum, chart.ValueAxis.Maximum);
        (from, to) = (double.IsFinite(minimum) ? Math.Min(0, minimum) : from, double.IsFinite(maximum) ? Math.Max(0, maximum) : to);
        return to > from && double.IsFinite(to - from) ? (from, to) : (0, 1);
    }

    /// <summary>Chooses the axis with round numbers at its ends.</summary>
    private int ChooseAxis(double length, double labelRoom)
    {
        var (from, to) = GetLeastRange();
        var axis = chart.ValueAxis;
        var step = axis.FindStep(to - from, Math.Clamp(length / labelRoom, 1, 8));
        Values = axis.Extend((from, to), step);
        return step;
    }

    /// <summary>Chooses how many items are seen, and how thick their bars are.</summary>
    /// <param name="length">The room for all items.</param>
    /// <param name="least">The least room of an item.</param>
    /// <param name="part">How much of it the bars get.</param>
    /// <param name="mayBeThin">Whether a value beside each bar does not need all of the room.</param>
    private void ChooseBands(double length, double least, double part, bool mayBeThin = true)
    {
        var count = Math.Max(1, Count);
        Band = Math.Max(length / count, Math.Min(least, Math.Max(1, length)));
        Seen = Math.Min(count, length / Band);
        Scroll = Math.Clamp(chart.Scroll, 0, MaxScroll);
        var bars = chart.IsStacked ? 1 : Math.Max(1, _shown);
        var room = mayBeThin ? Band * part : Band - GroupGap;
        _gap = room > bars * 6 ? BarGap : 1;
        _thickness = Math.Clamp(Math.Floor((room - ((bars - 1) * _gap)) / bars), 1, MaxThickness);
    }

    private int BarsOfItem => chart.IsStacked ? 1 : Math.Max(1, _shown);

    private double Flip(double left, double width) => _isMirrored ? _width - left - width : left;

    private RectF64 Flip(RectF64 place) => _isMirrored ? new RectF64(_width - place.Right, place.Top, _width - place.Left, place.Bottom) : place;

    /// <summary>Adds the names from the first item on, as long as each is measured, and gets the width of the widest one.</summary>
    /// <returns>The width. The text of an item has its number then, when there are few enough items.</returns>
    private double MeasureNames(double maxWidth)
    {
        var (texts, widest) = (chart.Texts, 0d);
        if (Count <= MaxMeasured)
        {
            for (var i = 0; i < Count; i++)
            {
                widest = Math.Max(widest, texts[texts.Add(chart, chart.GetName(i), TextKind.BodySmall, maxWidth)].Width);
            }

            return widest;
        }

        var (longest, length) = (0, -1);
        for (var i = 0; i < Count; i++)
        {
            (longest, length) = chart.GetName(i).Length is var here && here > length ? (i, here) : (longest, length);
        }

        widest = texts[texts.Add(chart, chart.GetName(longest), TextKind.BodySmall, maxWidth)].Width;
        texts.Count = 0;
        return widest;
    }

    /// <summary>Gets the width of the widest value at a bar.</summary>
    private double MeasureLabels(TextKind kind)
    {
        // Its digits all have the same width, so the longest one is the widest one.
        Span<char> text = stackalloc char[ChartAxis.MaxLength];
        Span<char> longest = stackalloc char[ChartAxis.MaxLength];
        var length = 0;
        for (var i = 0; i < Count; i++)
        {
            for (var j = 0; j < (chart.IsStacked ? 2 : _seriesCount); j++)
            {
                if (TryGetLabel(i, j, out var value, out _) && chart.WriteValue(value, text, hasUnit: _isHorizontal) is var here && here > length)
                {
                    text[..here].CopyTo(longest);
                    length = here;
                }
            }
        }

        if (length == 0)
        {
            return 0;
        }

        var (texts, count) = (chart.Texts, chart.Texts.Count);
        var width = texts[texts.Add(chart, longest[..length], kind)].Width;
        texts.Count = count;
        return width;
    }

    /// <summary>Gets a value that stands at a bar: of one bar, or the sum of those that go up (0) or down (1).</summary>
    private bool TryGetLabel(int item, int index, out double value, out int series)
    {
        (value, series) = (0, index);
        if (!chart.IsStacked)
        {
            value = GetValue(item, index);
            return _order[index] >= 0;
        }

        series = -1;
        var hasValue = false;
        for (var i = 0; i < _seriesCount; i++)
        {
            var part = GetValue(item, i);
            hasValue |= !double.IsNaN(part);
            if (double.IsFinite(part) && part != 0 && part < 0 == (index == 1))
            {
                (value, series) = (value + part, i);
            }
        }

        // Without any bar there is still a zero or a dash.
        value = hasValue ? value : double.NaN;
        return series >= 0 || (index == 0 && !TryGetLabelBelow(item));
    }

    private bool TryGetLabelBelow(int item)
    {
        for (var i = 0; i < _seriesCount; i++)
        {
            if (GetValue(item, i) < 0)
            {
                return true;
            }
        }

        return false;
    }

    private void PlaceRows(ArrangeContext context, RectF64 area)
    {
        var (texts, sizes) = (chart.Texts, context.Sizes);
        var (caption, line, number) = (sizes.GetText(TextKind.Caption).LineHeight, sizes.GetText(TextKind.BodySmall).LineHeight, sizes.GetText(TextKind.Numeric).LineHeight);
        var names = MeasureNames(area.Width * .4);
        var hasTexts = Count <= MaxMeasured;
        var left = context.Round(area.Left + (names > 0 ? names + (1.5 * AxisGap) : 0));

        HasLabels = chart.Values == BarValues.Bars || (chart.Values == BarValues.Auto && _shown <= 1);
        var longest = 0d;
        if (HasLabels)
        {
            Values = GetLeastRange();
            Resolution = (Values.To - Values.From) / Math.Max(1, area.Right - left);
            longest = MeasureLabels(TextKind.Numeric) + TextGap;
            HasLabels = area.Right - left - (longest * (Values.From < 0 ? 2 : 1)) >= MinBars;
        }

        var least = Math.Max(line + 4, (BarsOfItem * (HasLabels && BarsOfItem > 1 ? number - 2 : 6)) + GroupGap);
        var (end, start) = (area.Right - (Count * least > area.Height ? BarRoom : 0), left);
        var right = Math.Max(left + 1, end);
        var step = -1;
        if (HasLabels)
        {
            start = Values.From < 0 ? left + longest : left;
            right = Math.Max(start + 1, right - (Values.To > 0 ? longest : 0));
        }
        else
        {
            right = Math.Max(left + 1, right - AxisGap);
            step = ChooseAxis(right - left, 2 * ValueStep);
            Resolution = (Values.To - Values.From) / (right - left);
        }

        Inner = Flip(new RectF64(start, 0, context.Round(right), 1));
        var top = area.Top + PlaceLimitsAbove(area.Top, caption);
        var bottom = Math.Max(top + 1, HasLabels ? area.Bottom : area.Bottom - caption - TextGap);
        Inner = new RectF64(Inner.Left, context.Round(top), Inner.Right, context.Round(bottom));
        Plot = Flip(new RectF64(left, Inner.Top, Math.Max(left + 1, end), Inner.Bottom));
        ChooseBands(Plot.Height, least, BarsOfItem > 1 ? .72 : .46, mayBeThin: !HasLabels || BarsOfItem == 1);

        TellsAll = HasLabels && BarsOfItem == _shown;
        for (var i = First; i < End; i++)
        {
            var band = GetBand(i);
            var text = hasTexts ? i : texts.Add(chart, chart.GetName(i), TextKind.BodySmall, names + 1);
            _names.Add(new ChartMark(i, band.Center.Y, text, Flip(area.Left, texts[text].Width), Math.Round(band.Center.Y - (texts[text].Height / 2))));
        }

        if (HasLabels)
        {
            PlaceLabels();
        }
        else
        {
            PlaceMarksBelow(context, area, step);
        }
    }

    private void PlaceColumns(ArrangeContext context, RectF64 area)
    {
        var (texts, sizes) = (chart.Texts, context.Sizes);
        var (caption, line) = (sizes.GetText(TextKind.Caption).LineHeight, sizes.GetText(TextKind.BodySmall).LineHeight);
        var names = MeasureNames(double.PositiveInfinity);
        var hasTexts = Count <= MaxMeasured;
        var (least, part) = ((BarsOfItem * 4) + 3, BarsOfItem > 1 ? .76 : .62);
        _bottom = area.Bottom - (Count * least > area.Width ? BarRoom : 0);
        var bottom = Math.Max(area.Top + 1, _bottom - line - TextGap);

        // First with the values at the bars, because this says whether they have room there.
        HasLabels = chart.Values == BarValues.Bars || (chart.Values == BarValues.Auto && _shown <= 1);
        var step = -1;
        if (HasLabels)
        {
            Values = GetLeastRange();
            Resolution = (Values.To - Values.From) / Math.Max(1, bottom - area.Top);
            ChooseBands(area.Width, least, part);
            HasLabels = MeasureLabels(TextKind.Caption) <= (BarsOfItem == 1 ? Band - 4 : _thickness + _gap);
        }

        var (left, top) = (area.Left, area.Top);
        if (HasLabels)
        {
            // The room above is for the values. The unit stands once, because columns are narrow.
            top = area.Top + 2 + (PlaceUnit(area) ? caption : 0) + (Values.To > 0 ? caption : 0);
            Inner = new RectF64(area.Left, context.Round(top), area.Right, context.Round(Math.Max(top + 1, Values.From < 0 ? bottom - caption - 2 : bottom)));
            Plot = new RectF64(area.Left, Math.Min(Inner.Top, area.Top + (Unit.Text < 0 ? 0 : caption)), area.Right, context.Round(bottom));
        }
        else
        {
            top += PlaceUnit(area) ? 1.5 * caption : caption / 2;
            bottom = Math.Max(top + 1, bottom);
            step = ChooseAxis(bottom - top, ValueStep);
            Resolution = (Values.To - Values.From) / (bottom - top);
            left = AddMarks(step, withUnit: false) + AxisGap + area.Left;
            left = context.Round(Math.Min(left, area.Right - 1));
            Inner = Plot = Flip(new RectF64(left, context.Round(top), area.Right, context.Round(bottom)));
            for (var i = 0; i < _markCount; i++)
            {
                var mark = _marks[i];
                var (place, width) = (context.Round(GetPlace(mark.Value)), texts[mark.Text].Width);
                _marks[i] = mark with { Place = place, Left = Flip(left - AxisGap - width, width), Top = place - (texts[mark.Text].Height / 2) };
            }
        }

        ChooseBands(Plot.Width, least, part);

        // All names, or a part of each, or each second, third … one.
        var room = Band - 4;
        var isTrimmed = names > room && Band >= MinTrimmed;
        var each = names <= room || isTrimmed ? 1 : Math.Max(1, (int)Math.Ceiling((names + (2 * AxisGap)) / Band));
        TellsAll = HasLabels && BarsOfItem == _shown && names <= room;
        for (var i = First; i < End; i++)
        {
            if (i % each != 0)
            {
                continue;
            }

            var center = GetBand(i).Center.X;
            var text = hasTexts && !isTrimmed ? i : texts.Add(chart, chart.GetName(i), TextKind.BodySmall, isTrimmed ? room : double.PositiveInfinity);
            var width = texts[text].Width;

            // A name that is wider than its bars stays inside.
            _names.Add(new ChartMark(i, center, text, each == 1 ? center - (width / 2) : Math.Clamp(center - (width / 2), 0, Math.Max(0, _width - width)), Plot.Bottom + TextGap));
        }

        if (HasLabels)
        {
            PlaceLabels();
        }

        PlaceLimitsBeside();
    }

    /// <summary>Puts the unit into the first corner, when there is one.</summary>
    private bool PlaceUnit(RectF64 area)
    {
        if (chart.ValueAxis.Unit is not { Length: > 0 } unit)
        {
            return false;
        }

        var text = chart.Texts.Add(chart, unit, TextKind.Caption);
        Unit = new ChartMark(0, 0, text, Flip(area.Left, chart.Texts[text].Width), area.Top);
        return true;
    }

    /// <summary>Puts the values at the ends of the bars that are seen.</summary>
    private void PlaceLabels()
    {
        var (texts, kind) = (chart.Texts, _isHorizontal ? TextKind.Numeric : TextKind.Caption);
        Span<char> text = stackalloc char[ChartAxis.MaxLength];
        for (var i = First; i < End; i++)
        {
            for (var j = 0; j < (chart.IsStacked ? 2 : _seriesCount); j++)
            {
                if (!TryGetLabel(i, j, out var value, out var series))
                {
                    continue;
                }

                var label = texts.Add(chart, text[..chart.WriteValue(value, text, hasUnit: _isHorizontal)], kind);
                var (width, tall) = (texts[label].Width, texts[label].Height);
                // Without a bar, it stands where one would begin.
                var band = GetBand(i);
                var zero = GetPlace(Math.Clamp(0, Values.From, Values.To));
                var bar = series >= 0 && TryGetBar(i, series, out var found) ? found : GetEmptyBar(band, zero, series);
                var (left, top) = bar.End switch
                {
                    BarSide.Left => (bar.Place.Left - TextGap - width, bar.Place.Center.Y - (tall / 2)),
                    BarSide.Right => (bar.Place.Right + TextGap, bar.Place.Center.Y - (tall / 2)),
                    BarSide.Top => (bar.Place.Center.X - (width / 2), bar.Place.Top - tall - 1),
                    _ => (bar.Place.Center.X - (width / 2), bar.Place.Bottom + 1),
                };
                _labels.Add(new ChartMark(value, 0, label, left, Math.Round(top)));
            }
        }
    }

    /// <summary>Gets where a bar of length zero is. Where no value goes up, only the side of the others has room.</summary>
    private BarPlace GetEmptyBar(RectF64 band, double zero, int series)
    {
        var across = BarsOfItem == 1 || series < 0 ? 0 : ((_order[series] - ((_shown - 1) / 2d)) * (_thickness + _gap));
        var isBelow = Values.To <= 0;
        return _isHorizontal
            ? new BarPlace(new RectF64(zero, band.Center.Y + across, zero, band.Center.Y + across), _isMirrored != isBelow ? BarSide.Left : BarSide.Right, true)
            : new BarPlace(new RectF64(band.Center.X + (_isMirrored ? -across : across), zero, band.Center.X + (_isMirrored ? -across : across), zero), isBelow ? BarSide.Bottom : BarSide.Top, true);
    }

    /// <summary>Adds the labels of the axis, without their places.</summary>
    /// <returns>The width of the widest one.</returns>
    private double AddMarks(int step, bool withUnit)
    {
        Span<char> text = stackalloc char[ChartAxis.MaxLength];
        Span<double> marks = stackalloc double[MaxMarks];
        var (texts, axis, widest) = (chart.Texts, chart.ValueAxis, 0d);
        _markCount = axis.GetMarks(Values.From, Values.To, step, chart.TimeZone, marks);
        for (var i = 0; i < _markCount; i++)
        {
            var length = axis.WriteMark(marks[i], step, chart.TimeZone, text);
            if (withUnit && i == _markCount - 1 && axis.Unit is { Length: > 0 } unit && length + 1 + unit.Length <= text.Length)
            {
                text[length++] = '\u00a0';
                unit.CopyTo(text[length..]);
                length += unit.Length;
            }

            var label = texts.Add(chart, text[..length], TextKind.Caption);
            widest = Math.Max(widest, texts[label].Width);
            _marks[i] = new ChartMark(marks[i], 0, label, 0, 0);
        }

        return widest;
    }

    /// <summary>Puts the labels of the axis below bars that go to the side. The step grows until they do not touch each other.</summary>
    private void PlaceMarksBelow(ArrangeContext context, RectF64 area, int step)
    {
        var (texts, first) = (chart.Texts, chart.Texts.Count);
        for (; ; step++)
        {
            texts.Count = first;
            _ = AddMarks(step, withUnit: true);
            var fits = true;
            var end = double.NegativeInfinity;
            for (var i = 0; i < _markCount; i++)
            {
                // From right to left the last one is at the left.
                var index = _isMirrored ? _markCount - 1 - i : i;
                var (place, width) = (context.Round(GetPlace(_marks[index].Value)), texts[_marks[index].Text].Width);
                var left = Math.Clamp(place - (width / 2), area.Left, Math.Max(area.Left, area.Right - width));
                fits &= left >= end + LabelGap;
                end = left + width;
                _marks[index] = _marks[index] with { Place = place, Left = left, Top = Plot.Bottom + TextGap };
            }

            if (fits)
            {
                return;
            }
        }
    }

    /// <summary>Puts the texts of limits above bars that go to the side. Two that would touch each other are in two rows.</summary>
    /// <returns>The height of the rows.</returns>
    private double PlaceLimitsAbove(double top, double height)
    {
        var rows = 0;
        for (var i = 0; i < chart.Limits.Count; i++)
        {
            var limit = chart.Limits[i];
            if (!(limit.Value >= Values.From && limit.Value <= Values.To))
            {
                continue;
            }

            var place = Math.Round(GetPlace(limit.Value)) - .75;
            var text = chart.Texts.Add(chart, limit.Text, TextKind.Caption, _width / 2);
            var width = chart.Texts[text].Width;
            var left = Math.Clamp(place - (width / 2), 0, Math.Max(0, _width - width));
            var row = 0;
            for (var j = 0; j < _limits.Count; j++)
            {
                var other = _limits[j];
                if (other.Top == top + (row * height) && left < other.Left + chart.Texts[other.Text].Width + AxisGap && other.Left < left + width + AxisGap)
                {
                    (row, j) = (row + 1, -1);
                }
            }

            _limits.Add(new ChartMark(limit.Value, place, text, left, top + (row * height)));
            rows = Math.Max(rows, row + 1);
        }

        return rows == 0 ? 0 : (rows * height) + 2;
    }

    /// <summary>Puts the text of each limit beside its line, where no bar and no value is behind it.</summary>
    private void PlaceLimitsBeside()
    {
        for (var i = 0; i < chart.Limits.Count; i++)
        {
            var limit = chart.Limits[i];
            if (!(limit.Value >= Values.From && limit.Value <= Values.To))
            {
                continue;
            }

            var place = Math.Round(GetPlace(limit.Value)) - .75;
            var text = chart.Texts.Add(chart, limit.Text, TextKind.Caption, Plot.Width / 2);
            var (width, height) = (chart.Texts[text].Width, chart.Texts[text].Height);
            var corner = FindPlaceOfLimit(place, width, height);
            _limits.Add(new ChartMark(limit.Value, place, text, corner.X, corner.Y));
        }
    }

    /// <summary>Finds a place for the text of a limit: above its line or below it, and without a line of the grid through it when there is such a place.</summary>
    private PointF64 FindPlaceOfLimit(double line, double width, double height)
    {
        PointF64? covered = null;
        foreach (var top in (ReadOnlySpan<double>)[line - height - 1, line + 3])
        {
            if (top < 0 || top + height > Inner.Bottom)
            {
                continue;
            }

            var isCrossed = false;
            foreach (var mark in Marks)
            {
                isCrossed |= mark.Place > top + 2 && mark.Place < top + height - 2;
            }

            for (var item = First; item <= End; item++)
            {
                var band = GetBand(item);
                var left = item == First ? _isMirrored ? Plot.Right - 4 - width : Plot.Left + 4 : _isMirrored ? band.Right - width : band.Left;
                if (left >= Plot.Left && left + width <= Plot.Right && !IsCovered(RectF64.FromSize(left, top, width, height)))
                {
                    if (!isCrossed)
                    {
                        return new PointF64(left, top);
                    }

                    covered ??= new PointF64(left, top);
                }
            }
        }

        return covered ?? new PointF64(_isMirrored ? Plot.Right - 4 - width : Plot.Left + 4, line - height - 1 < 0 ? line + 3 : line - height - 1);
    }

    /// <summary>Gets whether a bar or its value is behind a place.</summary>
    private bool IsCovered(RectF64 place)
    {
        foreach (var label in Labels)
        {
            if (label.Left < place.Right && label.Left + chart.Texts[label.Text].Width > place.Left && label.Top < place.Bottom && label.Top + chart.Texts[label.Text].Height > place.Top)
            {
                return true;
            }
        }

        for (var item = First; item < End; item++)
        {
            for (var series = 0; series < _seriesCount; series++)
            {
                if (TryGetBar(item, series, out var bar) && bar.Place.Left < place.Right && bar.Place.Right > place.Left && bar.Place.Top < place.Bottom && bar.Place.Bottom > place.Top)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
