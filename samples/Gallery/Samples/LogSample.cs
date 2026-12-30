// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The output of a build, of which somebody sees only some lines, and finds a word in them.</summary>
internal static class LogSample
{
    private static readonly DateTimeOffset s_start = new(2026, 12, 30, 21, 47, 2, TimeSpan.Zero);

    public static Visual Create()
    {
        var log = new LogDocument();
        var count = 0;
        AddLines(12);

        var least = new State<LogSeverity>(LogSeverity.Debug);
        var term = new State<string>("");
        var view = new LogView(log) { Name = "Build", Height = 200 }
            .SearchText(() => term.Value)
            .Filter(() =>
            {
                var severity = least.Value;
                return line => line.Severity >= severity;
            });

        return new VStack(
            new WrapStack(
                new TextBox { Name = "Find", Width = 120 }.Text(term),
                new Button("Next").IsEnabled(() => term.Value.Length > 0).Click(() => view.FindNext()),
                new SegmentedControl<LogSeverity>(LogSeverity.Debug, static severity => new TextBlock(severity == LogSeverity.Debug ? "All" : $"{severity}s"), LogSeverity.Debug, LogSeverity.Warning, LogSeverity.Error) { Name = "Show" }.Value(least)) { Spacing = 8, LineSpacing = 8 },
            new Plate(view),
            new HStack(
                new Button("Build again").Click(() => AddLines(1000)),
                new Button("Clear").Click(log.Clear)) { Spacing = 8 }) { Spacing = 8, MaxWidth = 400, HorizontalAlignment = HorizontalAlignment.Stretch };

        // A real app does this in the thread that reads the output of the compiler.
        void AddLines(int lines)
        {
            for (var i = 0; i < lines; i++, count++)
            {
                var time = s_start.AddMilliseconds(count * 37);
                switch (count % 12)
                {
                    case 7:
                        log.Add(LogSeverity.Warning, time, "compile", $"Panel.cs({count},17): the value is never used");
                        break;
                    case 10:
                        log.Add(LogSeverity.Error, time, "test", $"Grid_SharesItsRoom_{count}: expected 40, and it was 41");
                        break;
                    case 11:
                        log.Add(LogSeverity.Info, time, "test", "\e[32mpassed\e[0m \e[1m120\e[0m of 121");
                        break;
                    default:
                        log.Add(count % 3 == 0 ? LogSeverity.Debug : LogSeverity.Info, time, "compile", $"Panel{count}.cs");
                        break;
                }
            }
        }
    }
}
