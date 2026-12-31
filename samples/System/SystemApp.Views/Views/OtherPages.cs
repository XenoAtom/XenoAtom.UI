// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SystemApp.Model;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace SystemApp.Views;

/// <summary>The pages beside the grid: the computer as a whole, its disks, and what has happened.</summary>
internal static class OtherPages
{
    private const int Top = 5;
    private const double GaugeWidth = 116;

    /// <summary>From which part on a disk is nearly full.</summary>
    public const double Full = .95;

    private const double NearlyFull = .8;

    public static Visual CreateOverview(SystemSession session, Action<Entry> open)
    {
        // Only what works most, in its order. The rows stay when nothing has changed.
        var busiest = new Computed<Entry[]>(() =>
        {
            _ = session.Snapshot;
            return [.. session.Entries.Where(static entry => entry.Sample.Load > 0).OrderByDescending(static entry => entry.Sample.Load).ThenBy(static entry => entry.Sample.Name, StringComparer.CurrentCulture).Take(Top)];
        });
        return CreatePage("Overview", new VStack(
            CreateReading(
                "Processor",
                new Gauge { Name = "Processor", Maximum = 100, Unit = "%", Format = "0.0" }.Value(() => session.Snapshot?.Load ?? double.NaN),
                new Scope { Name = "Processor over time", Maximum = 100, Unit = "%", Format = "0.0", History = session.Loads }),
            CreateReading(
                "Memory",
                new Gauge { Name = "Memory", Unit = "GiB", Format = "0.0" }
                    .Maximum(() => GetGibibytes(session.Snapshot?.MemoryTotal))
                    .CautionFrom(() => NearlyFull * GetGibibytes(session.Snapshot?.MemoryTotal))
                    .FaultFrom(() => Full * GetGibibytes(session.Snapshot?.MemoryTotal))
                    .Value(() => session.Snapshot is { } snapshot ? snapshot.MemoryUsed / (double)(1L << 30) : double.NaN),
                new Scope { Name = "Memory over time", Unit = "GiB", Format = "0.0", History = session.Memory }.Maximum(() => GetGibibytes(session.Snapshot?.MemoryTotal))),
            new Group("Most at work", new ForEach<Entry, EntryKey>(() => busiest.Value, static entry => entry.Key, entry => new HStack(
                new Link().Text(() => entry.Value.Sample.Name).Click(() => open(entry.Value)).Grow(1),
                new Sparkline { Unit = "%", Minimum = 0, Width = 96 }.Name(() => $"Load of {entry.Value.Sample.Name}").History(() => entry.Value.Loads),
                new TextBlock(() => $"{Units.GetLoad(entry.Value.Sample.Load)} %") { Width = 64, TextAlign = TextAlign.End, Kind = TextKind.Numeric }) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch },
                new VStack { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch }))) { Spacing = 24, HorizontalAlignment = HorizontalAlignment.Stretch });
    }

    public static Visual CreateStorage(SystemSession session) => CreatePage("Storage", new ForEach<DiskSample, string>(
        () => session.Snapshot?.Disks ?? [],
        static disk => disk.Name,
        static disk => new HStack(
            new Gauge { Kind = GaugeKind.Band, CautionFrom = NearlyFull, FaultFrom = Full, Width = GaugeWidth }.Name(() => disk.Value.Name).Value(() => disk.Value.Total > 0 ? (double)disk.Value.Used / disk.Value.Total : double.NaN),
            new VStack(
                new TextBlock(() => disk.Value.Name).Kind(TextKind.Title),
                new TextBlock(() => $"{Units.GetText(disk.Value.Total - disk.Value.Used)} free").Color(() => disk.Value.Used >= disk.Value.Total * Full ? ThemeColor.FaultInk : ThemeColor.Ink),
                new TextBlock(() => $"{Units.GetText(disk.Value.Used)} of {Units.GetText(disk.Value.Total)}").Color(ThemeColor.InkSoft)) { Spacing = 6, VerticalAlignment = VerticalAlignment.Center }.Grow(1)) { Spacing = 16, Width = 288 },
        new WrapStack { Spacing = 24, LineSpacing = 24, HorizontalAlignment = HorizontalAlignment.Stretch }));

    public static Visual CreateLog(SystemSession session, Func<bool> isNarrow)
    {
        var least = new State<LogSeverity>(LogSeverity.Trace);
        var search = new SearchBox { Name = "Find in the log", Placeholder = "Find" }.Width(() => isNarrow() ? 110 : 170);
        var log = new LogView(session.Log) { Name = "What has happened", SourceWidth = 140, VerticalAlignment = VerticalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch }
            .SearchText(() => search.Term)
            .Filter(() =>
            {
                var severity = least.Value;
                return line => line.Severity >= severity;
            });
        search.OnCommitted(_ => log.FindNext());
        return new EdgeLayout()
            .Top(new EdgeLayout()
                .Left(new HStack(
                    new TextBlock("Log").Kind(TextKind.Title).IsVisible(() => !isNarrow()),
                    new SegmentedControl<LogSeverity>(least, static severity => severity switch { LogSeverity.Trace => "All", LogSeverity.Warning => "Warnings", _ => "Errors" }, LogSeverity.Trace, LogSeverity.Warning, LogSeverity.Error) { Name = "Show" }) { Spacing = 16, VerticalAlignment = VerticalAlignment.Center })
                .Right(search)
                .Padding(new InsetsF64(12, 10, 12, 8)))
            .Center(log);
    }

    /// <summary>What a value is now, and how it was in the last minute beside it.</summary>
    private static VStack CreateReading(string name, Gauge gauge, Scope scope)
    {
        scope.Height = GaugeWidth * .8;
        return new VStack(
            new HStack(
                new TextBlock(name).Kind(TextKind.Overline).Color(ThemeColor.InkSoft).Grow(1),
                new TextBlock("60 s").Kind(TextKind.Overline).Color(ThemeColor.InkFaint)) { HorizontalAlignment = HorizontalAlignment.Stretch },
            new HStack(gauge.Width(GaugeWidth), scope.Grow(1)) { Spacing = 16, HorizontalAlignment = HorizontalAlignment.Stretch }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    /// <summary>A range needs an end that is not its start.</summary>
    private static double GetGibibytes(long? bytes) => bytes is > 0 and var total ? total / (double)(1L << 30) : 1;

    private static Visual CreatePage(string title, Visual content)
        => new ScrollViewer(new VStack(new TextBlock(title).Kind(TextKind.Title), content) { Spacing = 16, Padding = new InsetsF64(20, 16), HorizontalAlignment = HorizontalAlignment.Stretch });
}
