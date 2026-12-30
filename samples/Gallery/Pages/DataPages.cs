// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>What shows many items.</summary>
internal static class DataPages
{
    private const string Group = "Data";
    private const string Doc = "doc/lists.md";

    public static GalleryPage[] All { get; } =
    [
        new("List", Group, Icons.List, "Items from top to bottom, each one in a row with any content. A million of them cost no more than a few.")
        {
            Stage = static () =>
            {
                var list = CreateNumbers(100_000);
                (list.Width, list.Height) = (280, 200);
                return new Stage(
                    list,
                    Knob.Choice("SelectionMode", list.Bind.SelectionMode),
                    Knob.Number("RowHeight", list.Bind.RowHeight, 20, 80),
                    Knob.Value("CurrentIndex", () => $"{list.CurrentIndex}"),
                    Knob.Switch("IsEnabled", list.Bind.IsEnabled));
            },
            Examples =
            [
                new("Rows of different heights", "A row is as high as its content. The list measures only the rows that it shows.", static () => new ListView<int, int>(
                    new BindableList<int>(Enumerable.Range(1, 1000)),
                    static number => number,
                    static number => new VStack(
                        new TextBlock(() => $"Note {number.Value}"),
                        new TextBlock(() => string.Join(' ', Enumerable.Repeat("and more to say", 1 + (number.Value * 7 % 5)))).Color(ThemeColor.InkSoft)))
                    { Name = "Notes", Width = 280, Height = 180, ItemText = static number => $"Note {number}" }),
                new("Nothing there", "It says what is missing, and what to do about it.", static () => new ListView<string, string>(new BindableList<string>(), static text => text, static text => new TextBlock(() => text.Value))
                {
                    Name = "Projects",
                    Width = 280,
                    Height = 120,
                    EmptyContent = static () => new VStack(new TextBlock("No projects yet").Color(ThemeColor.InkSoft), new Button("New project")) { Spacing = 8 },
                }),
            ],
            Sample = ("ListSample.cs", ListSample.Create),
            Keys =
            [
                ("Up, Down, Page Up, Page Down, Home, End", "Go to a row"),
                ("Letters", "Go to the next row that begins with them"),
                ("Space", "Selects the row"),
                ("Shift, Ctrl or ⌘ with these", "Select more than one"),
                ("Enter", "Opens the row, when it can be opened"),
            ],
            Doc = Doc,
        },
        new("Log", Group, Icons.File, "The lines of a program that goes on. It shows the newest one until somebody scrolls away, and takes 100,000 lines each second from any thread.")
        {
            Stage = static () =>
            {
                var log = CreateLog();
                (log.Width, log.Height) = (500, 200);
                return new Stage(
                    log,
                    Knob.Switch("IsFollowing", log.Bind.IsFollowing),
                    Knob.Choice("Wrapping", log.Bind.Wrapping),
                    Knob.Text("SearchText", log.Bind.SearchText!),
                    Knob.Switch("MatchesCase", log.Bind.MatchesCase),
                    Knob.Switch("ShowsTime", log.Bind.ShowsTime),
                    Knob.Number("SourceWidth", log.Bind.SourceWidth, 20, 200),
                    Knob.Switch("IsEnabled", log.Bind.IsEnabled));
            },
            Examples =
            [
                new("New lines", "Who reads older lines stays there. The bar says how many are new, and goes to the end.", static () =>
                {
                    var log = CreateLog();
                    (log.Width, log.Height, log.IsFollowing) = (400, 160, false);
                    return log;
                }),
                new("The colors of a program", "It can write colors and bold letters as in a terminal. All other sequences do nothing.", static () =>
                {
                    var log = new LogDocument();
                    log.Add("\e[1mxenoatom\e[0m on \e[35mmain\e[0m \e[33m2 changed\e[0m");
                    log.Add("\e[32m+ Add the log\e[0m");
                    log.Add("\e[31m- Remove the old one\e[0m");
                    log.Add("\e[30;42m PASS \e[0m 121 tests \e[2min 1.4 s\e[0m");
                    return new LogView(log) { Name = "Output", ShowsTime = false, Width = 400, Height = 100 };
                }),
            ],
            Sample = ("LogSample.cs", LogSample.Create),
            Keys =
            [
                ("Up, Down, Page Up, Page Down, Home", "Go to a line, and stay there"),
                ("End", "Goes to the newest line and follows it"),
                ("Shift with these, or with Left and Right", "Selects text"),
                ("Ctrl+C or ⌘C", "Copies it"),
                ("F3, on a Mac also ⌘G", "Goes to the next match, and with Shift to the one before"),
            ],
            Doc = "doc/logs.md",
        },
    ];

    private static LogView CreateLog()
    {
        var log = new LogDocument();
        var start = new DateTimeOffset(2026, 12, 30, 21, 47, 2, 114, TimeSpan.Zero);
        for (var i = 0; i < 4; i++)
        {
            var time = start.AddSeconds(4 * i);
            log.Add(LogSeverity.Debug, time, "network", "Scan of 11 channels");
            log.Add(LogSeverity.Info, time.AddMilliseconds(246), "network", "Wi-Fi: joined \"cedar\", channel 36");
            log.Add(LogSeverity.Info, time.AddMilliseconds(893), "packages", $"Update 1.8.{i}: all of the 64 files are copied and checked, and none of them has changed since");
            log.Add(LogSeverity.Warning, time.AddMilliseconds(1398), "printing", "No printer answers on the network");
            log.Add(LogSeverity.Error, time.AddMilliseconds(1399), "printing", "Stopped after 3 tries");
        }

        return new LogView(log) { Name = "Messages" };
    }

    private static ListView<int, int> CreateNumbers(int count) => new(
        new BindableList<int>(Enumerable.Range(1, count)),
        static number => number,
        static number => new TextBlock(() => $"{number.Value:N0}"))
    {
        Name = "Numbers",
        RowHeight = 28,
        ItemText = static number => number.ToString(CultureInfo.InvariantCulture),
    };
}
