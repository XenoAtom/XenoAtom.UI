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

    /// <summary>From which part on a disk is nearly full.</summary>
    public const double Full = .95;

    public static Visual CreateOverview(SystemSession session, Action<Entry> open)
    {
        // Only what works most, in its order. The rows stay when nothing has changed.
        var busiest = new Computed<Entry[]>(() =>
        {
            _ = session.Snapshot;
            return [.. session.Entries.Where(static entry => entry.Sample.Load > 0).OrderByDescending(static entry => entry.Sample.Load).ThenBy(static entry => entry.Sample.Name, StringComparer.CurrentCulture).Take(Top)];
        });
        return CreatePage("Overview", new VStack(
            new VStack(
                EntryLook.CreateReading("Processor", () => Units.GetLoad(session.Snapshot?.Load ?? double.NaN), "%", "60 s"),
                new Scope { Name = "Processor", Maximum = 100, Unit = "%", Format = "0.0", History = session.Loads, Height = 120 }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch },
            new VStack(
                EntryLook.CreateReading("Memory", () => Units.GetGibibytes(session.Snapshot?.MemoryUsed), "GiB", "60 s"),
                new Scope { Name = "Memory over time", Unit = "GiB", Format = "0.0", History = session.Memory, Height = 72 }.Maximum(() => GetGibibytes(session.Snapshot?.MemoryTotal)),
                CreateMeter("Memory", () => session.Snapshot?.MemoryUsed ?? 0, () => session.Snapshot?.MemoryTotal ?? 0)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch },
            new Group("Most at work", new ForEach<Entry, EntryKey>(() => busiest.Value, static entry => entry.Key, entry => new HStack(
                new Link().Text(() => entry.Value.Sample.Name).Click(() => open(entry.Value)).Grow(1),
                new Sparkline { Unit = "%", Minimum = 0, Width = 96 }.Name(() => $"Load of {entry.Value.Sample.Name}").History(() => entry.Value.Loads),
                new TextBlock(() => $"{Units.GetLoad(entry.Value.Sample.Load)} %") { Width = 64, TextAlign = TextAlign.End, Kind = TextKind.Numeric }) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch },
                new VStack { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch }))) { Spacing = 24, HorizontalAlignment = HorizontalAlignment.Stretch });
    }

    public static Visual CreateStorage(SystemSession session) => CreatePage("Storage", new ForEach<DiskSample, string>(
        () => session.Snapshot?.Disks ?? [],
        static disk => disk.Name,
        static disk => new VStack(
            new HStack(
                new Icon(Icons.Storage),
                new TextBlock(() => disk.Value.Name).Kind(TextKind.LabelStrong).Grow(1),
                new TextBlock(() => $"{Units.GetText(disk.Value.Total - disk.Value.Used)} free").Color(() => disk.Value.Used >= disk.Value.Total * Full ? ThemeColor.FaultInk : ThemeColor.InkSoft)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch },
            CreateMeter(null, () => disk.Value.Used, () => disk.Value.Total).Name(() => disk.Value.Name)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch },
        new VStack { Spacing = 24, HorizontalAlignment = HorizontalAlignment.Stretch }));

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
        return new DockLayout()
            .Top(new DockLayout()
                .Left(new HStack(
                    new TextBlock("Log").Kind(TextKind.Title).IsVisible(() => !isNarrow()),
                    new SegmentedControl<LogSeverity>(least, static severity => severity switch { LogSeverity.Trace => "All", LogSeverity.Warning => "Warnings", _ => "Errors" }, LogSeverity.Trace, LogSeverity.Warning, LogSeverity.Error) { Name = "Show" }) { Spacing = 16, VerticalAlignment = VerticalAlignment.Center })
                .Right(search)
                .Padding(new InsetsF64(12, 10, 12, 8)))
            .Center(log);
    }

    private static Meter CreateMeter(string? name, Func<long> getUsed, Func<long> getTotal)
        => new Meter { Name = name, Unit = "GiB", Format = "0.0" }
            .Maximum(() => GetGibibytes(getTotal()))
            .CautionFrom(() => .8 * GetGibibytes(getTotal()))
            .FaultFrom(() => Full * GetGibibytes(getTotal()))
            .Value(() => getUsed() / (double)(1L << 30));

    /// <summary>A range needs an end that is not its start.</summary>
    private static double GetGibibytes(long? bytes) => bytes is > 0 and var total ? total / (double)(1L << 30) : 1;

    private static Visual CreatePage(string title, Visual content)
        => new ScrollViewer(new VStack(new TextBlock(title).Kind(TextKind.Title), content) { Spacing = 16, Padding = new InsetsF64(20, 16), HorizontalAlignment = HorizontalAlignment.Stretch });
}
