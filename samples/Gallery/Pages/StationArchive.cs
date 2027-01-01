// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>
/// The measurements of some weather stations, one for each hour of 40 years. They stand for a slow server: nobody has all of them, and a page comes after a while.
/// </summary>
internal sealed class StationArchive
{
    private const int FirstYear = 1987;
    private const int Years = 40;

    private static readonly (string Name, double Mean, double Swing)[] s_stations =
    [
        ("Brest, harbor", 11.5, 5), ("Clermont, hill", 9.5, 9), ("Lyon, airport", 12.5, 9.5), ("Nice, coast", 16, 7.5), ("Chamonix, valley", 7, 10),
        ("Reykjavik, harbor", 4.8, 5.5), ("Oslo, park", 6.5, 11), ("Lisbon, tower", 17, 5.5), ("Vienna, garden", 11, 10.5), ("Tromsø, island", 2.9, 7.5),
    ];

    private readonly TimeProvider _time;
    private readonly CultureInfo _culture;

    private StationArchive(TimeProvider time, CultureInfo culture) => (_time, _culture) = (time, culture);

    /// <summary>Makes the tree: stations, their years, and the hours of a year, which come in pages.</summary>
    public static Visual Create()
    {
        var application = Application.Current;
        var archive = new StationArchive(application.TimeProvider, CultureInfo.InvariantCulture);
        var stations = new BindableList<Row>(s_stations.Select((station, i) => new Row(new RowKey(i, 0, -1), station.Name, archive.CreateYears(i))));
        var tree = new TreeView<Row, RowKey>(stations, static row => row.Key, static row => row.Children)
        {
            Name = "Measurements",
            RowHeight = 28,
            Height = 28 * 10,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemText = static row => row.Text,
            ItemIcon = static row => row.Key.Hour >= 0 ? null : row.Key.Year > 0 ? Icons.Calendar : Icons.Folder,
        };
        tree.Expanded.Add([new RowKey(0, 0, -1), new RowKey(0, FirstYear, -1)]);

        // The place of an hour among those of its year is known without asking for it.
        var noon = new DateTime(2003, 8, 12, 15, 0, 0);
        var hour = (int)(noon - new DateTime(noon.Year, 1, 1)).TotalHours;
        return new VStack(
            tree,
            new WrapStack(
                new Button("Open everything").Click(tree.Expanded.SetAll),
                new Button("Close everything").Click(tree.Expanded.Clear),
                new Button("A hot day in Lyon").Tooltip("August 12, 2003, 15:00").Click(async () => await tree.RevealAtAsync(
                    [new(new RowKey(2, 0, -1)), new(new RowKey(2, noon.Year, -1)), new(new RowKey(2, noon.Year, hour), hour)]))) { Spacing = 8, LineSpacing = 8 },
            new TextBlock(() => $"{tree.ItemCount.ToString("N0", archive._culture)} rows").Color(ThemeColor.InkSoft)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private BindableList<Row> CreateYears(int station) => [.. Enumerable.Range(FirstYear, Years).Select(year => new Row(new RowKey(station, year, -1), $"{year}", new PagedItems<Row>((request, token) => LoadAsync(station, year, request, token))))];

    private async Task<Page<Row>> LoadAsync(int station, int year, PageRequest request, CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(.4), _time, cancellationToken);
        var hours = DateTime.IsLeapYear(year) ? 8784 : 8760;
        return new Page<Row>([.. Enumerable.Range(request.Start, Math.Clamp(hours - request.Start, 0, request.Count)).Select(hour => Measure(station, year, hour))], hours);
    }

    private Row Measure(int station, int year, int hour)
    {
        var (_, mean, swing) = s_stations[station];
        var time = new DateTime(year, 1, 1).AddHours(hour);
        var season = -Math.Cos((time.DayOfYear - 20) * Math.Tau / 365.25);
        var day = -Math.Cos((time.Hour - 3) * Math.Tau / 24);
        var weather = (Math.Sin((hour * .021) + year) * 2.6) + (Math.Sin((hour * .0057) + (year * 3) + station) * 2.2);
        var degrees = mean + ((year - FirstYear) * .035) + (season * swing) + (day * swing * .35) + weather;
        return new Row(new RowKey(station, year, hour), string.Create(_culture, $"{time:MMMM d, HH:mm}   {degrees:0.0} °C"), TreeItems<Row>.None);
    }

    /// <summary>What is different for each row: a station, one of its years, or an hour of it.</summary>
    private readonly record struct RowKey(int Station, int Year, int Hour);

    private sealed record Row(RowKey Key, string Text, TreeItems<Row> Children);
}
