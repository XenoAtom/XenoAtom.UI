// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace SystemApp.Tests;

/// <summary>Each command does the same, wherever somebody finds it.</summary>
[TestClass]
public class CommandTests
{
    /// <summary>The commands of the app, with what is there after each one.</summary>
    private static readonly (string Menu, string Name, string Then)[] s_commands =
    [
        ("Process", "Open in a window", "Window \"melody.audio\""),
        ("Process", "Start", "Text \"Starting\""),
        ("Process", "End…", "Text \"It is asked to end, and can save its work before.\""),
        ("Process", "End at once…", "Text \"What it has not saved is lost.\""),
        ("View", "Overview", "Text \"Most at work\""),
        ("View", "Services", "SearchBox \"Filter\""),
        ("View", "Storage", "Text \"Archive\""),
        ("View", "Log", "SearchBox \"Find in the log\""),
        ("View", "Filter", "SearchBox \"Filter\" = \"\" (Focused)"),
    ];

    [TestMethod]
    [DataRow("menu")]
    [DataRow("key")]
    [DataRow("palette")]
    [DataRow("context menu")]
    [DataRow("button")]
    public void EachCommand_DoesTheSame(string way)
    {
        foreach (var (menu, name, then) in s_commands)
        {
            using var bench = new SystemBench();
            var command = bench.App.Window.Commands.Single(command => command.Text == name);
            if ((way == "key" && command.Gesture.IsEmpty) || (menu == "View" && way is "button" or "context menu"))
            {
                continue;
            }

            // Only one that has stopped can start.
            var service = bench.Row(name == "Start" ? "melody.bluetooth" : "melody.audio");
            service.Click();
            switch (way)
            {
                case "menu":
                    bench.App.Find(Role.MenuItem, menu).Click();
                    bench.App.Find(Role.MenuItem, name).Click();
                    break;
                case "key":
                    bench.App.PressKey(command.Gesture.First.Key, command.Gesture.First.GetModifiers(bench.App.Application.KeyboardStyle));
                    break;
                case "palette":
                    bench.App.PressKey(Key.K, KeyModifiers.Control);
                    bench.App.Type(name);
                    bench.App.PressKey(Key.Enter);
                    break;
                case "context menu":
                    service.RightClick();
                    bench.App.Find(Role.MenuItem, name).Click();
                    break;
                default:
                    bench.App.FindAll(Role.Button, name).First().Click();
                    break;
            }

            bench.App.FinishMotion();
            bench.Pass(1);
            var tree = string.Concat(bench.App.Application.Windows.Select(window => bench.App.FindWindow(window.Title).GetTree()));
            Assert.Contains(then, tree, $"{name} from {way}");
        }
    }

    [TestMethod]
    public void TheTable_HasAllCommands()
    {
        using var bench = new SystemBench();
        Assert.AreSequenceEqual(
            s_commands.Select(static command => command.Name).Append("Search or run a command").Order(StringComparer.Ordinal),
            bench.App.Window.Commands.Select(static command => command.Text).Order(StringComparer.Ordinal));
    }
}
