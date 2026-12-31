// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using SystemApp.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace SystemApp.Views;

/// <summary>All about one process or service.</summary>
internal static class EntryDetails
{
    /// <summary>Creates the page.</summary>
    /// <param name="entry">The process or the service.</param>
    /// <param name="actor">What can be done with it.</param>
    /// <param name="hasLog">Whether its lines are there. A log has one view at a time.</param>
    public static Visual Create(Entry entry, EntryActor actor, bool hasLog)
    {
        var top = new VStack(
            new HStack(
                new Lamp().State(() => entry.Ended is null ? EntryLook.GetLamp(entry.Sample.State) : LampState.Off),
                new TextBlock(() => entry.Sample.Name).Kind(TextKind.Title).Trimming(TextTrimming.End)) { Spacing = 8 },
            new TextBlock(() => entry.Sample.Summary ?? "").Color(ThemeColor.InkSoft).IsVisible(() => entry.Sample.Summary is not null),
            new TextBlock(() => entry.Ended is { } ended ? $"It ended at {ended.ToString("T", CultureInfo.CurrentCulture)}. These were its last values." : "").Color(ThemeColor.CautionInk).IsVisible(() => entry.Ended is not null),
            new Rule(),
            EntryLook.CreateReading("Load", () => Units.GetLoad(entry.Sample.Load), "%", "60 s"),
            new Scope { Name = "Load", Unit = "%", Format = "0.0", History = entry.Loads, Height = 72 }.Maximum(() => GetTop(entry.Loads)),
            EntryLook.CreateLine("State", () => entry.Ended is null ? EntryLook.GetState(entry.Sample.State) : "Ended"),
            EntryLook.CreateLine("Memory", () => entry.Sample.Run is null && entry.Sample.Memory == 0 ? Units.Nothing : Units.GetText(entry.Sample.Memory)),
            EntryLook.CreateLine("Runs for", () => entry.UpFor),
            EntryLook.CreateLine("Started", () => entry.Sample.Run is { } run ? run.Started.ToString("g", CultureInfo.CurrentCulture) : Units.Nothing),
            EntryLook.CreateLine("Process", () => (entry.Sample.Run?.Id ?? entry.Key.Run.Id) is > 0 and var id ? id.ToString(CultureInfo.InvariantCulture) : Units.Nothing)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
        var keys = new WrapStack(new Button(actor.Start).IsVisible(() => entry.Can(EntryActions.Start)), new Button(actor.Stop), new Button(actor.ForceStop) { Kind = ButtonKind.Danger }) { Spacing = 8, LineSpacing = 8, Padding = new InsetsF64(0, 12, 0, 0) };
        if (actor.Open is { } open)
        {
            keys.Add(new Button(open));
        }

        return hasLog
            ? new EdgeLayout().Top(top).Bottom(keys).Center(new Group("Log", new LogView(entry.Log) { Name = $"Log of {entry.Peek().Name}", MinHeight = 60, VerticalAlignment = VerticalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch }) { Margin = new InsetsF64(0, 12, 0, 0) })
            : new EdgeLayout().Bottom(keys).Center(new ScrollViewer(top));
    }

    /// <summary>Gets the top of a curve. Most need little, so it begins at 25 %, and doubles as long as a value of the last minute is above it.</summary>
    private static double GetTop(LiveHistory loads)
    {
        Span<HistoryPoint> points = stackalloc HistoryPoint[64];
        var top = 25d;
        foreach (var point in points[..loads.CopyTo(points)])
        {
            while (point.Value > top)
            {
                top *= 2;
            }
        }

        return top;
    }
}
