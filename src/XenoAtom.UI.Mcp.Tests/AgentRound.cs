// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>
/// An app, and the gestures of an agent in it, one of each kind. The same list runs without a window in a test and with a real window in <c>XenoAtom.UI.Sdl.Checks</c>, and what the app has
/// afterwards is the same.
/// </summary>
internal static class AgentRound
{
    /// <summary>What each gesture is, in the order in which they run.</summary>
    private static readonly (string What, InputStep[] Steps)[] s_gestures =
    [
        ("Write a name", [Click("#name"), new(InputStepKind.Text, Text: "Ada")]),
        ("Select lines of a log with the mouse, copy and paste them",
        [
            new(InputStepKind.Press, "#log", 60, 12), new(InputStepKind.Move, "#log", 90, 30), new(InputStepKind.Move, "#log", 120, 50), new(InputStepKind.Release),
            new(InputStepKind.Key, Key: "C", Modifiers: "Control"), Click("#lines"), new(InputStepKind.Key, Key: "V", Modifiers: "Control"),
        ]),
        ("Select text over two paragraphs, copy and paste it",
        [
            new(InputStepKind.Move, "#first", Index: 4), new(InputStepKind.Press), new(InputStepKind.Move, "#second", Index: 6), new(InputStepKind.Release),
            new(InputStepKind.Key, Key: "C", Modifiers: "Control"), Click("#text"), new(InputStepKind.Key, Key: "V", Modifiers: "Control"),
        ]),
        ("Choose from a menu in a menu", [Click("#file"), new(InputStepKind.Move, "#export"), new(InputStepKind.Wait, Seconds: .5), new(InputStepKind.Move, "#plain"), Click("#pdf")]),
        ("Select rows with Shift", [Click("Bach"), new(InputStepKind.KeyDown, Key: "Shift"), Click("Dufay"), new(InputStepKind.KeyUp, Key: "Shift")]),
        ("Drag these rows to the other list", [new(InputStepKind.Press, "Cage"), new(InputStepKind.Move, "#chosen", 60, 80), new(InputStepKind.Move, "#chosen", 60, 90), new(InputStepKind.Release)]),
        ("Begin a drag, and cancel it", [new(InputStepKind.Press, "Ades"), new(InputStepKind.Move, "#chosen", 60, 80), new(InputStepKind.Key, Key: "Escape"), new(InputStepKind.Release)]),
        ("Select rows with a rectangle", [new(InputStepKind.Press, "#all", 200, 125), new(InputStepKind.Move, "#all", 120, 80), new(InputStepKind.Move, "#all", 60, 55), new(InputStepKind.Release)]),
        ("Move a tab to the end", [new(InputStepKind.Press, "#one"), new(InputStepKind.Move, "#two"), new(InputStepKind.Move, "#three"), new(InputStepKind.Release)]),
        ("Scroll", [new(InputStepKind.Wheel, "#log", DeltaY: 3)]),
        ("Click twice", [new(InputStepKind.Click, "#count", Count: 2)]),
        ("Go away", [new(InputStepKind.Move, "#rest")]),
    ];

    public static Window CreateWindow()
    {
        var (name, lines, text, chosen) = (new State<string>(""), new State<string>(""), new State<string>(""), new State<string>("nothing"));
        var clicks = new State<int>(0);
        var log = new LogDocument();
        for (var i = 0; i < 40; i++)
        {
            log.Add(string.Create(CultureInfo.InvariantCulture, $"Line {i}"));
        }

        var all = new BindableList<string>(["Ades", "Bach", "Cage", "Dufay", "Elgar", "Franck"]);
        var some = new BindableList<string>(["Zappa"]);
        return new Window("Round")
        {
            Width = 760,
            Height = 520,

            // The frame of the system is not in the tree.
            FrameKind = Hosting.WindowFrameKind.System,
            Content = new EdgeLayout()
                .Top(new MenuBar(new MenuBarItem("File", new MenuItem("Save", () => chosen.Value = "Save"), new MenuItem("Export", new MenuItem("As text", () => chosen.Value = "As text").Id("plain"), new MenuItem("As PDF", () => chosen.Value = "As PDF").Id("pdf")).Id("export")).Id("file"))
                {
                    UsesSystemMenu = false,
                })
                .Bottom(new TextBlock(() => $"Chosen: {chosen.Value}. Clicks: {clicks.Value}.").Id("rest"))
                .Center(new Splitter(
                    new VStack(
                        new TextBox().Text(name).Name("Name").Id("name"),
                        new LogView(log) { Name = "Log", ShowsTime = false, IsFollowing = false, Height = 120, HorizontalAlignment = HorizontalAlignment.Stretch }.Id("log"),
                        new TextBox().Text(lines).Name("Lines").Id("lines"),
                        new TextSelectionArea(new VStack(new TextBlock("One line of a text").Id("first"), new TextBlock("and another one").Id("second")).Spacing(6)),
                        new TextBox().Text(text).Name("Text").Id("text"),
                        new Button("Count").Id("count").Click(() => clicks.Value++)).Spacing(10).Padding(12),
                    new VStack(
                        new TabView(new Tab("One", new TextBlock("First")).Id("one"), new Tab("Two", new TextBlock("Second")).Id("two"), new Tab("Three", new TextBlock("Third")).Id("three")) { Height = 90 },
                        CreateList("All", all).Id("all"),
                        CreateList("Chosen", some).Id("chosen")).Spacing(10).Padding(12)).Id("split")),
        };
    }

    /// <summary>Does all gestures, and tells what the app has afterwards.</summary>
    /// <param name="app">The endpoint of the app.</param>
    /// <param name="pace">How fast the agent is.</param>
    /// <param name="commandKey">The key for copying and pasting in this app. With the windows of a Mac it is "System".</param>
    public static async Task<string> PlayAsync(IInspectedApp app, string pace, string commandKey = "Control")
    {
        await app.IntroduceAsync(new AgentRequest("Claude"));
        var text = new StringBuilder();
        foreach (var (what, steps) in s_gestures)
        {
            // A row has no id, so the agent looks for its number in the tree.
            var nodes = (await app.GetTreeAsync(new TreeQuery())).Nodes;
            InputStep[] found = [.. steps.Select(step => step.Modifiers is not null ? step with { Modifiers = commandKey } : step.Node is [not '#', ..] row ? step with { Node = nodes.First(node => node.Role == nameof(Role.ListItem) && node.Name == row).Node } : step)];
            var result = await app.InputAsync(new InputRequest(InputKind.Steps, Steps: found, Pace: pace));
            text.Append(what).Append(": ").AppendLine(result is { IsDone: true, Note: null } ? "done" : $"not done, {result.Note}").Append(await DescribeAsync(app));
        }

        // The seam has no id.
        var tree = await app.GetTreeAsync(new TreeQuery());
        var seam = tree.Nodes.First(static node => node.Role == nameof(Role.Splitter));
        await app.InputAsync(new InputRequest(InputKind.Drag, seam.Node, ToX: 460, ToY: 200, Pace: pace));
        await app.InputAsync(new InputRequest(InputKind.Hover, "#rest", Pace: pace));
        return text.AppendLine("Move a seam: done").Append(await DescribeAsync(app)).ToString();
    }

    /// <summary>
    /// Tells each node that can be seen, with its value and its place. A place in units is a whole one, because the pixels of a display round it. A list also has rows beside those that are seen,
    /// and which ones depends on the frames before.
    /// </summary>
    private static async Task<string> DescribeAsync(IInspectedApp app)
    {
        var text = new StringBuilder();
        foreach (var node in (await app.GetTreeAsync(new TreeQuery(HasSemantics: true))).Nodes.Where(static node => node.Semantics?.IsVisible == true))
        {
            text.Append(CultureInfo.InvariantCulture, $"  {node.Role} \"{node.Name}\"{(node.Value is { Length: > 0 } value ? $" = \"{value}\"" : "")}");
            text.Append(CultureInfo.InvariantCulture, $" {node.Semantics?.States} at {node.Bounds.X:0},{node.Bounds.Y:0} {node.Bounds.Width:0}x{node.Bounds.Height:0}").AppendLine();
        }

        return text.ToString();
    }

    private static InputStep Click(string node) => new(InputStepKind.Click, node);

    private static ListView<string, string> CreateList(string name, BindableList<string> items) => new ListView<string, string>(items, static item => item)
    {
        ItemContent = static (item, _) => new TextBlock(() => item.Value),
        Name = name,
        SelectionMode = SelectionMode.Several,
        Height = 130,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    }
        .CanMoveItems()
        .DragItems(moved => new DragData(new Rows(moved, items), string.Join('\n', moved))
        {
            Allowed = DropEffect.Move,
            Ended = effect =>
            {
                foreach (var item in effect == DropEffect.Move ? moved : [])
                {
                    items.Remove(item);
                }
            },
        })
        .DropBetweenItems((DropEvent e, int index, Rows rows) =>
        {
            if (ReferenceEquals(rows.From, items))
            {
                e.Effect = DropEffect.None;
                return;
            }

            for (var i = 0; i < rows.Items.Count; i++)
            {
                items.Insert(index + i, rows.Items[i]);
            }
        });

    private sealed record Rows(IReadOnlyList<string> Items, BindableList<string> From);
}
