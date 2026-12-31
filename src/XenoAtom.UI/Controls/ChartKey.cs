// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The name of a series of a <see cref="Chart"/>, with its color and its sign. A press switches the series. The chart makes it, and <see cref="Skin.GetChartKey"/> draws it.</summary>
public sealed partial class ChartKey : Toggleable
{
    internal ChartKey(ChartSeries series)
    {
        Series = series;
        Content = new TextBlock(() => series.Name) { Kind = TextKind.BodySmall, MaxLines = 1, Trimming = TextTrimming.End };
        this.IsOn(series.Bind.IsShown);
    }

    /// <summary>Gets the series.</summary>
    public ChartSeries Series { get; }

    /// <inheritdoc/>
    /// <remarks>It stands in a row, where a pointer that moves would leave a trail.</remarks>
    protected override int FadingStates => IsOn ? 4 : 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetChartKey(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.ToggleButton;
        semantics.Name = Series.Name;
    }
}

/// <summary>The names of all series of a chart: in rows, or each beside the end of its line. Tab goes to one of them, and the arrows to the others.</summary>
internal sealed class ChartKeys : Visual
{
    private const double Spacing = 4;

    private readonly Chart _chart;

    public ChartKeys(Chart chart)
    {
        _chart = chart;
        FocusScope = FocusScope.Group;

        // Lines end at the right side in each language, and the names beside them.
        this.FlowDirection(() => chart.HasEnds ? XenoAtom.UI.FlowDirection.LeftToRight : XenoAtom.UI.FlowDirection.Inherited);
        this.IsVisible(() => chart.Legend != ChartLegend.None && (chart.Legend != ChartLegend.Auto || Count > 1));
    }

    /// <summary>Gets the number of series.</summary>
    public int Count => Children.Length;

    /// <summary>Gets the names.</summary>
    public ReadOnlySpan<Visual> Items => Children;

    /// <summary>Gets the size of the largest name, after the names were measured. It is the same for each width of the chart: a layout can measure it for one that it does not get.</summary>
    public SizeF64 Largest { get; private set; }

    public void Add(ChartKey key) => AddChild(key);

    public void Remove(ChartSeries series)
    {
        foreach (var child in Children)
        {
            if (child is ChartKey key && key.Series == series)
            {
                RemoveChild(key);
                return;
            }
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var (room, x, y, width, line) = (context.Constraints.MaxWidth, 0d, 0d, 0d, 0d);
        Largest = default;
        foreach (var child in Children)
        {
            var size = context.Measure(child, LayoutConstraints.Unbounded).Natural;
            Largest = SizeF64.Max(Largest, size);
            size = new SizeF64(Math.Min(size.Width, room), size.Height);
            if (x > 0 && !context.Fits(x + size.Width, room))
            {
                (x, y, line) = (0, y + line, 0);
            }

            (width, line) = (Math.Max(width, x + size.Width), Math.Max(line, size.Height));
            x += size.Width + Spacing;
        }

        return new SizeHints(new SizeF64(width, y + line)) { ShrinkX = 1 };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var (room, x, y, line) = (context.Bounds.Width, 0d, 0d, 0d);
        var ends = _chart.GetEnds();
        var left = ends.Length > 0 ? _chart.EndsLeft : 0;
        for (var i = 0; i < Children.Length; i++)
        {
            var child = Children[i];
            var size = context.Measure(child, LayoutConstraints.Unbounded).Natural;
            size = new SizeF64(Math.Min(size.Width, i < ends.Length ? room - left : room), size.Height);
            if (i < ends.Length)
            {
                context.Arrange(child, RectF64.FromSize(left, context.Round(ends[i] - (size.Height / 2)), size.Width, size.Height));
                continue;
            }

            if (x > 0 && !context.Fits(x + size.Width, room))
            {
                (x, y, line) = (0, y + line, 0);
            }

            context.Arrange(child, RectF64.FromSize(x, y, size.Width, size.Height));
            (x, line) = (x + size.Width + Spacing, Math.Max(line, size.Height));
        }
    }
}
