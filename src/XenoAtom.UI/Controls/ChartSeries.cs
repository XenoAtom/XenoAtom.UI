// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

/// <summary>What the series of all charts have in common: a <see cref="LineSeries"/> or a <see cref="BarSeries{T}"/>.</summary>
public abstract partial class ChartSeries
{
    /// <summary>The number of colors for series.</summary>
    internal const int ColorCount = 6;

    private protected ChartSeries(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        Name = name;
    }

    /// <summary>Gets or sets the name, which the legend and a screen reader have.</summary>
    [Bindable]
    public partial string Name { get; set; }

    /// <summary>Gets or sets whether it is there. A press on its name in the legend changes it.</summary>
    [Bindable, DefaultValue(true)]
    public partial bool IsShown { get; set; } = true;

    /// <summary>
    /// Gets or sets its color. By default <see cref="ThemeColor.Inherited"/>: it gets one of the six colors for charts, the first that no other series of the chart has, and keeps it. They differ also for
    /// people who see fewer colors. Set one of them, such as <see cref="ThemeColor.Chart2"/>, when the same thing is in two charts.
    /// </summary>
    [Bindable]
    public partial ThemeColor Color { get; set; }

    /// <summary>Gets the color that it has in the chart.</summary>
    public ThemeColor ShownColor => !Color.IsInherited ? Color : (Slot % ColorCount) switch
    {
        1 => ThemeColor.Chart2,
        2 => ThemeColor.Chart3,
        3 => ThemeColor.Chart4,
        4 => ThemeColor.Chart5,
        5 => ThemeColor.Chart6,
        _ => ThemeColor.Chart1,
    };

    /// <summary>Gets or sets the number of its color and of its sign. It belongs to the series as long as it is in the chart.</summary>
    internal int Slot { get; set; }

    /// <summary>Gets whether it is shown as bars. Then its sign is a small bar.</summary>
    internal virtual bool IsOfBars => false;

    /// <summary>Gets or sets the chart in which it is.</summary>
    internal Chart? Chart { get; set; }

    /// <inheritdoc/>
    public override string ToString() => $"{GetType().Name} \"{Bind.Name.Peek()}\"";
}

/// <summary>The series of a chart, in the order of its legend. An app adds and removes them also while the chart is shown.</summary>
/// <typeparam name="TSeries">The kind of the series.</typeparam>
public sealed class ChartSeriesCollection<TSeries> : IReadOnlyList<TSeries>
    where TSeries : ChartSeries
{
    private readonly Chart _chart;
    private readonly BindableList<TSeries> _series = [];

    internal ChartSeriesCollection(Chart chart) => _chart = chart;

    /// <inheritdoc/>
    public int Count => _series.Count;

    /// <inheritdoc/>
    public TSeries this[int index] => _series[index];

    /// <summary>Adds a series behind the others.</summary>
    /// <param name="series">The series.</param>
    /// <exception cref="ArgumentNullException"><paramref name="series"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The series is in a chart already.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Add(TSeries series)
    {
        ArgumentNullException.ThrowIfNull(series);
        if (series.Chart is not null)
        {
            throw new ArgumentException($"{series} is in a chart already.", nameof(series));
        }

        // The first color that is free: the others keep theirs.
        var slot = 0;
        for (var i = 0; i < _series.Count; i++)
        {
            if (_series[i].Slot == slot)
            {
                (slot, i) = (slot + 1, -1);
            }
        }

        _series.Add(series);
        (series.Slot, series.Chart) = (slot, _chart);
        _chart.AddKey(series);
    }

    /// <summary>Removes a series. The others keep their colors.</summary>
    /// <param name="series">The series.</param>
    /// <returns>Whether it was here.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Remove(TSeries series)
    {
        if (!_series.Remove(series))
        {
            return false;
        }

        series.Chart = null;
        _chart.RemoveKey(series);
        return true;
    }

    /// <summary>Gets the place of a series among the others.</summary>
    /// <param name="series">The series.</param>
    /// <returns>Its number, or -1 when it is not here.</returns>
    public int IndexOf(TSeries series) => _series.IndexOf(series);

    /// <inheritdoc/>
    public IEnumerator<TSeries> GetEnumerator() => ((IEnumerable<TSeries>)_series).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
