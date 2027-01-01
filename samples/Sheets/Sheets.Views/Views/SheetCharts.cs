// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Sheets.Views;

/// <summary>Makes the controls for charts.</summary>
internal static class SheetCharts
{
    /// <summary>Makes lines for many points, and bars for a few.</summary>
    /// <param name="chart">The numbers.</param>
    /// <param name="name">What a screen reader says.</param>
    /// <param name="height">How high it is. Without one it fills its room.</param>
    public static Visual? Create(SelectionChart? chart, string name, double height = double.NaN)
    {
        if (chart is null)
        {
            return null;
        }

        Chart control = chart.IsLine ? CreateLines(chart) : CreateBars(chart);
        (control.Name, control.Height) = (name, height);
        (control.ValueAxis.Unit, control.ValueAxis.Format) = (chart.Symbol, chart.IsPercent ? "0 %" : null);
        control.HorizontalAlignment = HorizontalAlignment.Stretch;
        control.VerticalAlignment = double.IsNaN(height) ? VerticalAlignment.Stretch : VerticalAlignment.Top;
        return control;
    }

    private static LineChart CreateLines(SelectionChart chart)
    {
        var lines = new LineChart { XAxis = chart.IsTime ? new TimeAxis() : new NumberAxis() };
        for (var i = 0; i < chart.Series.Length; i++)
        {
            var (name, values) = chart.Series[i];
            var data = new ChartData();
            for (var at = 0; at < values.Length; at++)
            {
                _ = chart.IsTime ? data.Add(new DateTimeOffset(chart.Names[at].Date!.Value.ToDateTime(default), TimeSpan.Zero), values[at]) : data.Add(at + 1, values[at]);
            }

            lines.Series.Add(new LineSeries(name, data) { Color = SheetHues.GetReference(i), IsFilled = chart.Series.Length == 1 });
        }

        return lines;
    }

    private static BarChart<int> CreateBars(SelectionChart chart)
    {
        var bars = new BarChart<int>(new BindableList<int>(Enumerable.Range(0, chart.Names.Length)), at => chart.Names[at].Text);
        for (var i = 0; i < chart.Series.Length; i++)
        {
            var (name, values) = chart.Series[i];
            bars.Series.Add(new BarSeries<int>(name, at => values[at]) { Color = SheetHues.GetReference(i) });
        }

        return bars;
    }
}
