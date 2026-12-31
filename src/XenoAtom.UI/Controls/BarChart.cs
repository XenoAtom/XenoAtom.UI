// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>What a <see cref="BarChart{T}"/> has that does not depend on the type of its items.</summary>
public abstract partial class BarChart : Chart
{
    private const int RowsForWheel = 3;

    private readonly BarChartFrame _frame;
    private readonly BarPlot _plot;
    private readonly BarCursor _cursorPart;

    // Whether a press looks at the bars or moves them, and what was seen first when it began.
    private bool _isPressed;
    private double _pressedScroll;

    // Whether the pointer has chosen the item. Then it goes with it.
    private bool _isCurrentOfPointer;

    private protected BarChart()
    {
        _frame = new BarChartFrame(this);
        AddChild(_plot = new BarPlot(this).IsVisible(() => !ShowsTable));
        AddChild(_cursorPart = new BarCursor(this).IsVisible(() => !ShowsTable));
        AddChild(TablePart);
        AddChild(Keys);
    }

    /// <summary>Gets or sets whether the bars go to the side, each below the other. This is the right way for long names, and for more than about ten items.</summary>
    [Bindable]
    public partial bool IsHorizontal { get; set; }

    /// <summary>Gets or sets whether the bars of an item stand on each other, so that their sum can be seen. Otherwise they stand side by side.</summary>
    [Bindable]
    public partial bool IsStacked { get; set; }

    /// <summary>Gets or sets where the values stand.</summary>
    [Bindable]
    public partial BarValues Values { get; set; }

    /// <summary>Gets or sets whether each series has a pattern beside its color. In a high contrast it always has one.</summary>
    [Bindable]
    public partial bool HasPatterns { get; set; }

    /// <summary>Gets or sets the number of the item whose values are shown, or <see langword="null"/>. The pointer and the arrows change it.</summary>
    [Bindable]
    public partial int? CurrentIndex { get; set; }

    /// <summary>Gets the number of items.</summary>
    public abstract int ItemCount { get; }

    /// <summary>Gets the visual with the bars, their names and the axis. A renderer gives it the room that is left.</summary>
    public Visual PlotPart => _plot;

    /// <summary>Gets the visual with what follows the pointer. It has the same place as <see cref="PlotPart"/>, and lies above it.</summary>
    public Visual CursorPart => _cursorPart;

    /// <summary>Gets the number of the series to which the keys or the pointer have gone, or -1.</summary>
    [Bindable]
    internal partial int CurrentSeries { get; set; } = -1;

    /// <summary>Gets or sets the item with which the chart begins, when not all have room. A part of an item is above it.</summary>
    [Bindable]
    internal partial double Scroll { get; set; }

    /// <summary>Gets where everything is.</summary>
    internal BarChartFrame Frame => _frame;

    /// <summary>Gets the item with which the next frame begins. Several steps of a wheel can come before it, and each of them goes on from the one before.</summary>
    private double WantedScroll => Math.Clamp(Scroll, 0, _frame.MaxScroll);

    /// <summary>Gets the current item when it is there.</summary>
    internal int Current => CurrentIndex is { } index && index >= 0 && index < _frame.Count ? index : -1;

    /// <summary>Gets the name of an item.</summary>
    internal abstract string GetName(int item);

    /// <summary>Asks the app for a value.</summary>
    internal abstract double AskValue(int item, int series);

    /// <inheritdoc/>
    /// <remarks>A finger moves the bars when not all of them have room, and the page otherwise.</remarks>
    protected internal override DragDirections TouchDrag => ShowsTable || !_frame.CanScroll ? DragDirections.None : IsHorizontal ? DragDirections.Vertical : DragDirections.Horizontal;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetBarChart(this);
    }

    /// <summary>For a renderer: chooses the axis, and gives the parts their places.</summary>
    /// <param name="context">What it arranges with.</param>
    /// <param name="area">The room for the bars with their names and the axis.</param>
    public void ArrangePlot(ArrangeContext context, RectF64 area)
    {
        _frame.Update(context, area);
        FrameVersion = Bind.FrameVersion.Peek() + 1;
        context.Arrange(TablePart, area, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(_plot, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(_cursorPart, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    internal override ReadOnlySpan<double> GetEnds() => default;

    /// <inheritdoc/>
    /// <remarks>Its value is the item that somebody looks at, or the largest one.</remarks>
    protected internal override void Describe(ref Semantics semantics)
    {
        _ = FrameVersion;
        if (DescribeTable(ref semantics))
        {
            return;
        }

        semantics.Role = Role.Chart;
        semantics.Value = _frame.Count == 0 ? UIStrings.Of(this).NoData : GetRowText(Current >= 0 ? Current : _frame.Largest, CurrentSeries);
        if (_frame.Count > 0 && IsEffectivelyEnabled)
        {
            semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease;
        }
    }

    /// <inheritdoc/>
    /// <remarks>To increase and to decrease go to the next item and to the one before.</remarks>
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
        var chart = (BarChart)old;
        Bind.ShowsTable.TrySetValue(chart.ShowsTable);
        Bind.CurrentIndex.TrySetValue(chart.CurrentIndex);
        (CurrentSeries, Scroll) = (chart.CurrentSeries, chart.Scroll);
        for (var i = 0; i < SeriesCount && i < chart.SeriesCount; i++)
        {
            GetSeries(i).Bind.IsShown.TrySetValue(chart.GetSeries(i).IsShown);
        }
    }

    /// <inheritdoc/>
    internal override void OnPointerLeft()
    {
        if (_isCurrentOfPointer && !_isPressed)
        {
            Bind.CurrentIndex.TrySetValue(null);
            (CurrentSeries, _isCurrentOfPointer) = (-1, false);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left)
        {
            return;
        }

        if (ShowsTable)
        {
            if (Table is { } table && table.FindRow(e.GetPosition(table).Y) is { } row)
            {
                (CurrentRow, e.IsHandled) = (row, true);
            }

            return;
        }

        if (_frame.FindItem(e.GetPosition(this)) >= 0)
        {
            (_isPressed, _pressedScroll, e.IsHandled) = (true, WantedScroll, true);
            Look(e.GetPosition(this));
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (ShowsTable)
        {
            return;
        }

        if (_isPressed)
        {
            e.IsHandled = true;
            if (e.IsDragging && _frame.CanScroll)
            {
                var way = IsHorizontal ? e.PositionInWindow.Y - e.PressPositionInWindow.Y : (e.PositionInWindow.X - e.PressPositionInWindow.X) * (IsRightToLeft ? -1 : 1);
                ScrollTo(_pressedScroll - (way / _frame.Band));
                return;
            }
        }

        Look(e.GetPosition(this));
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left || !_isPressed)
        {
            return;
        }

        (_isPressed, e.IsHandled) = (false, true);
        if (!e.IsInside || e.Kind == PointerKind.Touch)
        {
            OnPointerLeft();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        _isPressed = false;
        OnPointerLeft();
    }

    /// <inheritdoc/>
    /// <remarks>A wheel moves the bars when not all of them have room. At the end, what is around the chart can go on.</remarks>
    protected internal override void OnPointerScrolled(ref PointerEvent e)
    {
        if (ShowsTable)
        {
            e.IsHandled = Table?.Scroll((int)Math.Round(e.Scroll.Y * RowsForWheel)) == true;
            return;
        }

        var way = !IsHorizontal && Math.Abs(e.Scroll.X) > Math.Abs(e.Scroll.Y) ? e.Scroll.X * (IsRightToLeft ? -1 : 1) : e.Scroll.Y;
        if (way != 0 && !_isPressed && _frame.CanScroll)
        {
            // Another item is below the pointer then, and the next move of it says which.
            e.IsHandled = ScrollTo(WantedScroll + (way * RowsForWheel));
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (!IsFocused || _frame.Count == 0 || e.Modifiers != KeyModifiers.None || UseTableKey(ref e))
        {
            return;
        }

        // The arrows along the items go to the next one, and the others to another series.
        var (item, series) = IsHorizontal
            ? (e.Key switch { Key.Up => -1, Key.Down => 1, _ => 0 }, e.Key switch { Key.Left => -1, Key.Right => 1, _ => 0 })
            : (e.Key switch { Key.Left => -1, Key.Right => 1, _ => 0 }, e.Key switch { Key.Up => -1, Key.Down => 1, _ => 0 });
        if (IsRightToLeft)
        {
            (item, series) = IsHorizontal ? (item, -series) : (-item, series);
        }

        e.IsHandled = true;
        switch (e.Key)
        {
            case Key.Left or Key.Right or Key.Up or Key.Down:
                if (item != 0)
                {
                    GoBy(item);
                }
                else
                {
                    GoToSeries(series);
                }

                break;
            case Key.PageUp:
                GoBy(-Math.Max(1, _frame.End - _frame.First - 1));
                break;
            case Key.PageDown:
                GoBy(Math.Max(1, _frame.End - _frame.First - 1));
                break;
            case Key.Home:
                GoTo(0);
                break;
            case Key.End:
                GoTo(_frame.Count - 1);
                break;
            case Key.Escape when CurrentIndex is not null:
                Bind.CurrentIndex.TrySetValue(null);
                CurrentSeries = -1;
                break;
            default:
                e.IsHandled = false;
                break;
        }
    }

    /// <summary>Shows the values of the item at a place.</summary>
    private void Look(PointF64 place)
    {
        var item = _frame.FindItem(place);
        if (item >= 0)
        {
            Bind.CurrentIndex.TrySetValue(item);
            (CurrentSeries, _isCurrentOfPointer) = (_frame.FindSeries(item, place), true);
        }
        else if (_isCurrentOfPointer)
        {
            Bind.CurrentIndex.TrySetValue(null);
            (CurrentSeries, _isCurrentOfPointer) = (-1, false);
        }
    }

    /// <summary>Goes some items further. The first step goes to the first one that is seen, or to the last one.</summary>
    private void GoBy(int step)
    {
        if (_frame.Count > 0)
        {
            GoTo(Current >= 0 ? Current + step : step > 0 ? _frame.FirstWhole : _frame.LastWhole);
        }
    }

    private void GoTo(int item)
    {
        item = Math.Clamp(item, 0, _frame.Count - 1);
        Bind.CurrentIndex.TrySetValue(item);
        _isCurrentOfPointer = false;

        // Its beginning, when not even one has room.
        ScrollTo(Math.Clamp(WantedScroll, item + 1 - Math.Max(1, _frame.Seen), item));
    }

    private void GoToSeries(int step)
    {
        if (Current < 0)
        {
            GoTo(_frame.FirstWhole);
        }

        for (var i = CurrentSeries < 0 && step < 0 ? SeriesCount - 1 : CurrentSeries + step; i >= 0 && i < SeriesCount; i += step)
        {
            if (GetSeries(i).IsShown)
            {
                CurrentSeries = i;
                break;
            }
        }
    }

    /// <summary>Begins with another item.</summary>
    /// <returns>Whether other bars are seen.</returns>
    private bool ScrollTo(double item)
    {
        var before = WantedScroll;
        Scroll = Math.Clamp(item, 0, _frame.MaxScroll);
        return Scroll != before;
    }

    /// <inheritdoc/>
    internal override double GetValueResolution() => _frame.Resolution;

    /// <inheritdoc/>
    internal override double? CurrentRow
    {
        get => Current >= 0 ? Current : null;
        set
        {
            Bind.CurrentIndex.TrySetValue(value is { } row ? (int)row : null);
            _isCurrentOfPointer = false;
        }
    }

    /// <inheritdoc/>
    internal override double FirstSeenRow => _frame.FirstWhole;

    /// <inheritdoc/>
    internal override (double From, double To) RowRange => (0, Math.Max(0, _frame.Count - 1));

    /// <inheritdoc/>
    internal override double GetRow(double from, int step)
    {
        var row = step > 0 ? Math.Max(0, Math.Floor(from) + 1) : Math.Min(_frame.Count - 1, Math.Ceiling(from) - 1);
        return row >= 0 && row < _frame.Count ? row : double.NaN;
    }

    /// <inheritdoc/>
    internal override SemanticPosition? GetRowPosition(double row) => _frame.Count == 0 ? null : new SemanticPosition((int)row, _frame.Count);

    /// <inheritdoc/>
    internal override ReadOnlySpan<char> GetRowName(double row, double distance, Span<char> buffer) => row < _frame.Count ? GetName((int)row) : default;

    /// <inheritdoc/>
    internal override bool TryGetValue(int series, double row, out double value)
    {
        value = double.NaN;
        if (!GetSeries(series).IsShown || row >= _frame.Count)
        {
            return false;
        }

        value = _frame.GetValue((int)row, series);
        return true;
    }
}

/// <summary>Amounts side by side: which one is the largest, and how much larger. One bar for each item, or several.</summary>
/// <typeparam name="T">The type of an item.</typeparam>
/// <remarks>
/// <code>
/// new BarChart&lt;Service&gt;(services, static service => service.Name)
/// {
///     Name = "Memory",
///     ValueAxis = { Unit = "MiB" },
///     Series = { new BarSeries&lt;Service&gt;("Memory", static service => service.Memory) },
///     IsHorizontal = true,
/// }
/// </code>
/// <para>
/// Bars always begin at zero, because their lengths are compared. When not all items have room, a wheel, a drag and the arrows move the bars. The pointer and the arrows show the values of an item,
/// and <c>T</c> shows all of them in a table.
/// </para>
/// </remarks>
public sealed class BarChart<T> : BarChart
{
    private readonly Func<T, string> _getName;

    /// <summary>Initializes a new instance of the <see cref="BarChart{T}"/> class.</summary>
    /// <param name="items">The items, in the order of the bars.</param>
    /// <param name="getName">Gets the name of an item.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public BarChart(BindableList<T> items, Func<T, string> getName)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(getName);
        (Items, _getName) = (items, getName);
        Series = new ChartSeriesCollection<BarSeries<T>>(this);
    }

    /// <summary>Gets the items.</summary>
    public BindableList<T> Items { get; }

    /// <summary>Gets the series, in the order of the legend.</summary>
    public ChartSeriesCollection<BarSeries<T>> Series { get; }

    /// <inheritdoc/>
    public override int ItemCount => Items.Count;

    /// <inheritdoc/>
    internal override int SeriesCount => Series.Count;

    /// <inheritdoc/>
    internal override ChartSeries GetSeries(int index) => Series[index];

    /// <inheritdoc/>
    internal override string GetName(int item) => _getName(Items[item]) ?? "";

    /// <inheritdoc/>
    internal override double AskValue(int item, int series) => Series[series].Value(Items[item]);
}

/// <summary>The bars, their names and the axis of a <see cref="BarChart"/>. The chart makes it, and <see cref="Skin.GetBarPlot"/> draws it.</summary>
public sealed partial class BarPlot : Control
{
    internal BarPlot(BarChart chart) => Chart = chart;

    /// <summary>Gets the chart.</summary>
    public BarChart Chart { get; }

    /// <inheritdoc/>
    /// <remarks>So a move of the pointer never draws the bars again.</remarks>
    internal override bool StartsPictures => true;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetBarPlot(this);
    }
}

/// <summary>What follows the pointer in a <see cref="BarChart"/>: a veil over an item, and its values. The chart makes it, and <see cref="Skin.GetBarCursor"/> draws it.</summary>
public sealed partial class BarCursor : Control
{
    internal BarCursor(BarChart chart) => Chart = chart;

    /// <summary>Gets the chart.</summary>
    public BarChart Chart { get; }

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
        return skin.GetBarCursor(this);
    }
}
