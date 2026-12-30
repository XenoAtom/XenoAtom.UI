// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What an agent gets to know about frames and places when something is unusual.</summary>
[TestClass]
public sealed class ExplainEdgeTests
{
    /// <summary>The value was read before, so the log tells its change, and nothing is drawn because of it.</summary>
    [TestMethod]
    public void AChangeWithoutAFrameIsExplained()
    {
        var count = new State<int>(0) { Name = "count" };
        using var scope = new ToolScope(() => new Window("Test") { Content = new Button("Go") });
        scope.App.Run(() =>
        {
            for (var i = 1; i < 5; i++)
            {
                _ = count.Value;
                count.Value = i;
            }
        });
        Assert.Contains("In the last", scope.Call("ui_explain", """{ "lines": 1 }"""));
    }

    [TestMethod]
    public void AWindowTellsItsOwnChanges()
    {
        var (one, two) = (new State<int>(0) { Name = "one" }, new State<int>(0) { Name = "two" });
        using var scope = new ToolScope(() => new Window("First") { Width = 200, Height = 100, Content = new TextBlock(() => $"One {one.Value}") });
        scope.App.Run(() => scope.App.Application.Show(new Window("Second") { Width = 200, Height = 100, Content = new TextBlock(() => $"Two {two.Value}") }));
        scope.App.Run(() => one.Value++);
        for (var i = 0; i < 5; i++)
        {
            scope.App.Run(() => two.Value++);
        }

        var text = scope.Call("ui_explain", $$"""{ "node": "{{scope.App.FindWindow("First").GetTarget()}}", "lines": 6 }""");
        Assert.Contains("\"one\"", text);
        Assert.DoesNotContain("\"two\"", text);
    }

    /// <summary>What happens in another window does not take the frames away that somebody asks about.</summary>
    [TestMethod]
    public void TheTimeToLookBackIsThatOfTheWindow()
    {
        using var scope = new ToolScope(() => new Window("First") { Width = 200, Height = 100, Content = new Button("Go").Id("go") });
        scope.App.Run(() => scope.App.Application.Show(new Window("Second") { Width = 200, Height = 100, Content = new Button("Other").Id("other") }));
        scope.App.Find("go").Hover();
        scope.App.Advance(TimeSpan.FromSeconds(30));
        scope.App.Find("other").Press();
        Assert.Contains("In the last 40 seconds", scope.Call("ui_explain", $$"""{ "node": "{{scope.App.FindWindow("First").GetTarget()}}" }"""));
        Assert.Contains("In the last 10 seconds", scope.Call("ui_explain", $$"""{ "node": "{{scope.App.FindWindow("Second").GetTarget()}}" }"""));
    }

    [TestMethod]
    public void WhatTheLogDoesNotKeepIsSaid()
    {
        var count = new State<int>(0);
        using var scope = new ToolScope(() => new Window("Test") { Width = 200, Height = 100, Content = new TextBlock(() => $"{count.Value}") });
        scope.App.Run(() => count.Value++);
        Assert.DoesNotContain("older ones", scope.Call("ui_explain", "{}"));
        for (var i = 0; i < 1010; i++)
        {
            scope.App.Run(() => count.Value++);
        }

        Assert.Contains("The log keeps the newest 1000 of them, and older ones are missing here", scope.Call("ui_explain", "{}"));
    }

    [TestMethod]
    public void ANameWithLinesIsNoFrame()
    {
        var count = new State<int>(0) { Name = "odd\n\nname" };
        using var scope = new ToolScope(() => new Window("Test")
        {
            Width = 200,
            Height = 100,
            Content = new VStack(new TextBlock(() => $"{count.Value}") { Id = "two\nlines" }, CreateBound(count)),
        });
        for (var i = 0; i < 6; i++)
        {
            scope.App.Run(() => count.Value++);
        }

        var lines = scope.Call("ui_explain", """{ "lines": 8 }""").Split('\n');
        Assert.IsTrue(lines.Any(static line => line.Contains("two lines", StringComparison.Ordinal)), string.Join('\n', lines));
        Assert.IsFalse(lines.Any(static line => line.StartsWith("lines", StringComparison.Ordinal) || line.StartsWith("name", StringComparison.Ordinal)), string.Join('\n', lines));
        Assert.Contains("odd", scope.Call("ui_get", """{ "node": "#bound" }"""));
    }

    [TestMethod]
    public void WhatGoesOutOfTheWindowIsAtNoPlaceThere()
    {
        using var scope = new ToolScope(() => new Window("Test") { Width = 200, Height = 200, Content = new Button("Wide") { Width = 300, Height = 300 } });
        var picked = scope.Wait(scope.Client.PickAsync(new PickRequest([new Place(100, 100), new Place(220, 100), new Place(100, 220), new Place(-1, 100)])));
        Assert.AreEqual("Wide, , , ", string.Join(", ", picked.Nodes.Select(static node => node?.Name)));
    }

    [TestMethod]
    public void ManyPlacesFitIntoAnAnswer()
    {
        var text = new string('ü', 400);
        using var scope = new ToolScope(() => new Window("Test") { Width = 200, Height = 100, Content = new TextBox { Name = text, Id = text, Text = text, Width = 200, Height = 100 } });
        var picked = scope.Wait(scope.Client.PickAsync(new PickRequest([.. Enumerable.Repeat(new Place(50, 50), PickRequest.MaxPlaces)])));
        Assert.HasCount(PickRequest.MaxPlaces, picked.Nodes);
        Assert.StartsWith("üüü", picked.Nodes[^1]!.Name);
    }

    /// <summary>The app does nothing after the picture, so nobody may be told that it works on something.</summary>
    [TestMethod]
    public void APictureOfAHiddenWindowIsNoWorkThatGoesOn()
    {
        var count = new State<int>(0);
        using var scope = new ToolScope(() => new Window("Test") { Width = 200, Height = 100, Content = new TextBlock(() => $"{count.Value}") });
        scope.App.ChangeState(WindowState.Hidden);
        scope.App.Run(() => count.Value++);
        Assert.AreNotEqual(true, scope.CallRaw("ui_screenshot", "{}").IsError);
        Assert.IsNull(scope.App.Application.Changes!.GetActivity());
    }

    private static TextBlock CreateBound(State<int> count)
    {
        var label = new TextBlock().Id("bound");
        label.Bind.Text.BindTo(new Computed<string?>(() => $"{count.Value}"));
        return label;
    }
}
