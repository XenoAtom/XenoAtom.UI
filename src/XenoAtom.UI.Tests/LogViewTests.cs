// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A log: its look, how it follows its end, and what it tells about new lines.</summary>
[TestClass]
public sealed class LogViewTests
{
    internal static readonly DateTimeOffset Start = new(2026, 12, 30, 21, 47, 2, 114, TimeSpan.Zero);

    [TestMethod]
    public void LogView_KeepsTheContract()
        => ControlContract.Verify(
            static _ => new LogView(CreateSample()) { Name = "Log", Width = 500, Height = 160 },
            new ContractOptions { Change = static control => ((LogView)control).Document.Add(LogSeverity.Error, Start, "test", "One more") });

    [TestMethod]
    public void LogView_LooksLikeTimbre() => StateSheet.Capture(static () => new LogView(CreateSample()) { Name = "Log", Width = 520, Height = 200 }, new StateSheetOptions
    {
        Scale = 1,
        Densities = [Density.Regular],
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("New lines", static (app, log) =>
            {
                Get(log).IsFollowing = false;
                Get(log).ScrollPart.Offset = default;
                AddLines(Get(log).Document, 20);
            }),
            new("Found", static (_, log) =>
            {
                Get(log).SearchText = "er";
                Get(log).FindNext();
            }),
            new("Selected, and with the keyboard", static (app, log) =>
            {
                log.Focus();
                app.PressKey(Key.Up);
                app.PressKey(Key.Up);
                app.PressKey(Key.Up, KeyModifiers.Shift);
                app.PressKey(Key.Up, KeyModifiers.Shift);
            }),
            new("Wrapped", static (_, log) => Get(log).Wrapping = TextWrapping.Wrap),
            new("Narrow", static (app, log) =>
            {
                Get(log).Width = 300;
                Get(log).IsFollowing = false;
                Get(log).ScrollPart.Offset = default;
                AddLines(Get(log).Document, 20);
            }),
            new("Disabled", static (_, log) => Get(log).IsEnabled = false),
            new("From right to left", static (app, log) =>
            {
                app.Window.FlowDirection = FlowDirection.RightToLeft;
                Get(log).IsFollowing = false;
                Get(log).ScrollPart.Offset = default;
                AddLines(Get(log).Document, 1);
            }),
        ],
    }).Verify();

    private static LogView Get(TestNode node) => node.As<LogView>().Visual;

    /// <summary>The lines of the design system, and some of a program that writes colors.</summary>
    internal static LogDocument CreateSample()
    {
        var log = new LogDocument();
        log.Add(LogSeverity.Trace, Start, "network", "Scan of 11 channels");
        log.Add(LogSeverity.Info, Start, "network", "Wi-Fi: joined \"cedar\", channel 36");
        log.Add(LogSeverity.Info, Start.AddMilliseconds(246), "network", "Address 192.168.1.24 from the router, and a text that goes on and on, so that it needs more than one line");
        log.Add(LogSeverity.Warning, Start.AddMilliseconds(1398), "printing", "No printer answers on the network");
        log.Add(LogSeverity.Error, Start.AddMilliseconds(1399), "printing", "Stopped after 3 tries");
        log.Add(LogSeverity.Info, Start.AddMilliseconds(1500), "build", "\e[1mbold\e[0m \e[2mfaint\e[0m \e[4munder\e[0m \e[9mout\e[0m \e[7minverse\e[0m \e[31mred\e[32mgreen\e[33myellow\e[34mblue\e[35mpink\e[36mcyan");
        log.Add(LogSeverity.Info, Start.AddMilliseconds(1501), "build", "\e[41mred\e[0m \e[44;97mblue\e[0m \e[30;43mblack\e[0m \e[38;5;22mdark\e[38;2;255;240;200mlight\e[0m \e[90mgray\e[0m \e[37mwhite");
        log.Add(LogSeverity.Info, Start.AddMilliseconds(1906), "time", "Clock moved by 0.4 ms");
        return log;
    }

    internal static void AddLines(LogDocument log, int count, string text = "Line")
    {
        for (var i = 0; i < count; i++)
        {
            log.Add(LogSeverity.Info, Start, "test", string.Create(CultureInfo.InvariantCulture, $"{text} {i}"));
        }
    }
}
