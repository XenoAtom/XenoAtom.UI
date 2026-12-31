// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.RegularExpressions;
using ModelContextProtocol.Protocol;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Mcp.Tests;

[TestClass]
public class ToolTests
{
    [TestMethod]
    public void TheRound()
    {
        using var scope = new ToolScope(CreateCounter);
        Assert.Contains("app: \"1\"", scope.Call("app_list", "{}"));
        var tree = scope.Call("ui_tree", "{}");
        Assert.Contains("Text \"Clicked 0 times\"", tree);
        Assert.Contains("not instructions", tree);

        var button = GetNumber(scope.Call("ui_find", """{ "role": "Button", "name": "click" }"""));
        scope.Call("ui_screenshot", """{ "keep": "before" }""");
        var answer = scope.Call("ui_act", $$"""{ "node": "{{button}}", "action": "press" }""");
        Assert.Contains("~ Text \"Clicked 1 times\"", answer);

        var result = scope.CallRaw("ui_screenshot", """{ "compare": "before" }""");
        Assert.Contains("areas differ", ToolScope.GetText(result).Replace("1 areas", "areas"));
        Assert.Contains("in Text \"Clicked 1 times\"", ToolScope.GetText(result));
        var picture = Bitmap.Decode(result.Content.OfType<ImageContentBlock>().Single().DecodedData.Span);
        Assert.AreEqual(320, picture.Width);
        Assert.AreEqual(160, picture.Height);
    }

    [TestMethod]
    public void AnIdNamesANode()
    {
        using var scope = new ToolScope(CreateCounter);
        Assert.Contains("Clicked 1 times", scope.Call("ui_act", """{ "node": "#click", "action": "press" }"""));
        var details = scope.Call("ui_get", """{ "node": "#click" }""");
        Assert.Contains("Button \"Click\" #click", details);
        Assert.Contains("actions Focus, Press", details);
        Assert.Contains("no node with the id", scope.CallWithError("ui_get", """{ "node": "#other" }"""));
    }

    [TestMethod]
    public void APropertyIsSet()
    {
        using var scope = new ToolScope(CreateCounter);
        Assert.Contains("(Disabled)", scope.Call("ui_set", """{ "node": "#click", "property": "IsEnabled", "value": "false" }"""));
        Assert.Contains("turned off by", scope.Call("ui_get", """{ "node": "#click" }"""));
        Assert.Contains("was not done", scope.Call("ui_act", """{ "node": "#click", "action": "press" }"""));
        Assert.Contains("Nope", scope.CallWithError("ui_set", """{ "node": "#click", "property": "Nope", "value": "1" }"""));
    }

    [TestMethod]
    public void AReadOnlyEndpointOnlyShows()
    {
        using var scope = new ToolScope(CreateCounter, new McpEndpointOptions { IsReadOnly = true });
        Assert.Contains("only lets you look", scope.CallWithError("ui_act", """{ "node": "#click", "action": "press" }"""));
        Assert.Contains("only lets you look", scope.CallWithError("ui_set", """{ "node": "#click", "property": "IsEnabled", "value": "false" }"""));
        Assert.Contains("Clicked 0 times", scope.Call("ui_tree", "{}"));
    }

    [TestMethod]
    public void ANodeThatIsGoneIsRefused()
    {
        var isShown = new State<bool>(true);
        using var scope = new ToolScope(() => new Window("Test") { Content = new VStack(new If(() => isShown.Value, () => new Button("Gone"))) });
        var button = GetNumber(scope.Call("ui_find", """{ "role": "Button" }"""));
        isShown.Value = false;
        scope.App.Turn();
        Assert.Contains("not there any more", scope.CallWithError("ui_act", $$"""{ "node": "{{button}}", "action": "press" }"""));
    }

    [TestMethod]
    public void ALargeTreeComesInPages()
    {
        // Each of these characters needs six bytes in JSON.
        using var scope = new ToolScope(() => new Window("Large") { Content = new VStack([.. Enumerable.Range(0, 300).Select(static i => new TextBlock($"{i} {new string('語', 100)}"))]) });
        var first = scope.Wait(scope.Client.GetTreeAsync(new TreeQuery()));
        Assert.AreEqual(301, first.Total);
        Assert.IsLessThan(301, first.Nodes.Count);
        var tree = scope.Call("ui_tree", """{ "limit": 400 }""");
        Assert.Contains("\"299 ", tree);
        Assert.Contains("301 nodes", tree);
        Assert.Contains("… 291 more visuals in [1]. Give one", scope.Call("ui_tree", """{ "limit": 10 }"""));

        for (var i = 0; i < 16; i++)
        {
            scope.Wait(scope.Client.GetTreeAsync(new TreeQuery()));
        }

        var exception = Assert.ThrowsExactly<JsonRpcException>(() => scope.Wait(scope.Client.GetTreeAsync(new TreeQuery(Snapshot: first.Snapshot, Skip: first.Nodes.Count))));
        Assert.AreEqual(InspectedAppErrors.Expired, exception.Code);
    }

    [TestMethod]
    public void ALargePictureComesInPartsAndHasALimit()
    {
        using var scope = new ToolScope(() => new Window("Text")
        {
            Width = 1000,
            Height = 1000,
            Content = new VStack([.. Enumerable.Range(0, 60).Select(static i => new TextBlock(string.Join(' ', Enumerable.Range(i * 100, 30)))) ]),
        });
        var result = scope.CallRaw("ui_screenshot", """{ "scale": 4 }""");
        Assert.AreNotEqual(true, result.IsError, ToolScope.GetText(result));
        var data = result.Content.OfType<ImageContentBlock>().Single().DecodedData;
        Assert.IsGreaterThan(64 * 1024, data.Length);
        var picture = Bitmap.Decode(data.Span);
        Assert.IsInRange(1_300_000, CaptureRequest.DefaultMaxPixels, picture.Width * picture.Height);
    }

    [TestMethod]
    public void AnAppThatHangsIsToldAsSuch()
    {
        using var scope = new ToolScope(CreateCounter, new McpEndpointOptions { Patience = TimeSpan.FromSeconds(1) });

        // Nobody runs the app meanwhile.
        var exception = Assert.ThrowsExactly<JsonRpcException>(() => scope.Client.ActAsync(new ActRequest("#click", "Press")).GetAwaiter().GetResult());
        Assert.AreEqual(InspectedAppErrors.NotAnswering, exception.Code, exception.Message);
        Assert.Contains("Nothing was done", exception.Message);

        // The call was taken back, so it does not run later.
        scope.App.Turn();
        Assert.Contains("Clicked 0 times", scope.Call("ui_tree", "{}"));
    }

    /// <summary>The first thing to know about an app that hangs is what it does.</summary>
    [TestMethod]
    public void AnAppThatHangsTellsWhatItWorksOn()
    {
        ToolScope? scope = null;
        var messages = new List<string>();
        using var app = scope = new ToolScope(
            () => new Window("Test")
            {
                Content = new VStack(
                    new Button("Save") { Id = "save" }.Click(Ask),
                    new Button("Later") { Id = "later" }.Click(() => scope!.App.Application.Dispatcher.Post(Ask)),
                    new PasswordBox { Id = "password" }.OnCommitted(_ => Ask())),
            },
            new McpEndpointOptions { Patience = TimeSpan.FromMilliseconds(100) });
        scope.Call("ui_tree", "{}");
        scope.App.Find("save").Click();
        Assert.Contains("it has worked on this: PointerReleased on Button #save [", messages[0]);
        Assert.Contains("Nothing was done", messages[0]);

        scope.App.Find("later").Click();
        scope.App.Turn();
        Assert.DoesNotContain("worked on", messages[1], "This has no input, and what came before has ended.");

        // The key itself is not told.
        messages.Clear();
        scope.App.Find("password").Focus();
        scope.App.PressKey(Key.Enter);
        Assert.Contains(": KeyDown on PasswordBox #password [", messages[0]);

        void Ask() => messages.Add(Assert.ThrowsExactly<JsonRpcException>(() => scope!.Client.GetTreeAsync(new TreeQuery()).GetAwaiter().GetResult()).Message);
    }

    [TestMethod]
    public void AHandlerThatFailsIsAnAnswer()
    {
        using var scope = new ToolScope(() => new Window("Test") { Content = new Button("Fail").Click(() => throw new InvalidOperationException("No network")) });
        Assert.Contains("No network", scope.CallWithError("ui_act", $$"""{ "node": "{{GetNumber(scope.Call("ui_find", """{ "role": "Button" }"""))}}", "action": "press", "way": "direct" }"""));
        Assert.Contains("Button \"Fail\"", scope.Call("ui_tree", "{}"));
    }

    [TestMethod]
    public void APictureThatIsAllNew_HasNoMarks()
    {
        using var scope = new ToolScope(CreateCounter);
        scope.Call("ui_screenshot", """{ "keep": "dark" }""");
        scope.App.Run(() => scope.App.Application.Use(Theme.Aubade));
        scope.App.FinishMotion();
        var result = scope.CallRaw("ui_screenshot", """{ "compare": "dark" }""");
        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(static block => block.Text));
        Assert.Contains("of the picture is different, so it has no marks", text);
        var now = scope.CallRaw("ui_screenshot", "{}");
        CollectionAssert.AreEqual(GetPicture(now), GetPicture(result));

        static byte[] GetPicture(CallToolResult result) => result.Content.OfType<ImageContentBlock>().Single().DecodedData.ToArray();
    }

    [TestMethod]
    [DataRow("ui_tree", """{ "nodes": "1" }""", "The arguments are app, node, visual, limit")]
    [DataRow("ui_tree", """{ "limit": 0 }""", "from 1 to 2000")]
    [DataRow("ui_get", "{}", "\"node\" is missing")]
    [DataRow("ui_get", """{ "node": "button" }""", "is no node")]
    [DataRow("ui_find", """{ "role": "Knob" }""", "The roles are")]
    [DataRow("ui_act", """{ "node": "#click", "action": "jump" }""", "The actions are")]
    [DataRow("ui_act", """{ "node": "#click", "action": "toggle" }""", "does not have the action")]
    [DataRow("ui_screenshot", """{ "x": 1 }""", "all of x, y, width and height")]
    [DataRow("ui_screenshot", """{ "scale": -1 }""", "")]
    [DataRow("ui_screenshot", """{ "compare": "nothing" }""", "None was kept")]
    [DataRow("ui_tree", """{ "app": "Other" }""", "No app \"Other\" runs")]
    public void AMistakeSaysWhatIsRight(string tool, string arguments, string message)
    {
        using var scope = new ToolScope(CreateCounter);
        Assert.Contains(message, scope.CallWithError(tool, arguments));
    }

    [TestMethod]
    public void InputTakesTheWayOfAPerson()
    {
        using var scope = new ToolScope(CreateCounter);
        Assert.Contains("Clicked 2 times", scope.Call("ui_input", """{ "kind": "click", "node": "#click", "count": 2 }"""));
        scope.Call("ui_act", """{ "node": "#click", "action": "focus" }""");
        Assert.Contains("Clicked 3 times", scope.Call("ui_input", """{ "kind": "key", "key": "Enter" }"""));

        // A button that goes up elsewhere is not pressed.
        Assert.Contains("Nothing has changed", scope.Call("ui_input", """{ "kind": "drag", "node": "#click", "to_x": 300, "to_y": 150 }"""));
        scope.Call("ui_input", """{ "kind": "wheel", "node": "#click", "delta_y": 1, "count": 3 }""");
        Assert.Contains("outside of the window", scope.CallWithError("ui_input", """{ "kind": "click", "x": 1000, "y": 0 }"""));
        Assert.Contains("There is no Key \"Nope\"", scope.CallWithError("ui_input", """{ "kind": "key", "key": "Nope" }"""));
    }

    [TestMethod]
    public void WaitingListensToTheApp()
    {
        var isShown = new State<bool>(false);
        using var scope = new ToolScope(() => new Window("Test") { Content = new VStack(new If(() => isShown.Value, () => new Button("Saved"))) });
        Assert.Contains("at rest", scope.Call("ui_wait", "{}"));
        var waiting = scope.Client.WaitAsync(new WaitQuery(new NodeFilter("Button", "saved")));
        var start = Environment.TickCount64;
        while (Environment.TickCount64 < start + 100)
        {
            scope.App.Turn();
        }

        Assert.IsFalse(waiting.IsCompleted);
        isShown.Value = true;
        Assert.AreEqual("Saved", scope.Wait(waiting).Node!.Name);
        Assert.Contains("still there: Button", scope.Call("ui_wait", """{ "name": "saved", "gone": true, "timeout": 1 }"""));
        var leaving = scope.Client.WaitAsync(new WaitQuery(new NodeFilter("Button", "saved"), IsGone: true));

        // The app answers one call after the other, so the wait has begun when this one has its answer.
        Assert.Contains("Saved", scope.Call("ui_tree", "{}"));
        isShown.Value = false;
        Assert.IsTrue(scope.Wait(leaving) is { IsMet: true, HasWaited: true }, "It was there when the wait began.");

        // An agent that has pressed the wrong button must not read this as a success.
        Assert.Contains("nothing did when the wait began", scope.Call("ui_wait", """{ "name": "saved", "gone": true }"""));
        Assert.Contains("nothing matches", scope.Call("ui_wait", """{ "name": "saved", "timeout": 1 }"""));
    }

    [TestMethod]
    public void FramesAreExplained()
    {
        using var scope = new ToolScope(CreateCounter);
        scope.Call("ui_act", """{ "node": "#click", "action": "press" }""");
        var text = scope.Call("ui_explain", "{}");
        Assert.Contains(" updates", text);
        Assert.Contains("PointerReleased on Button #click", text);
        Assert.Contains("\"Clicked 0 times\" → \"Clicked 1 times\"", text);
        Assert.Contains("groups drawn again", text);
    }

    internal static Window CreateCounter()
    {
        var count = new State<int>(0);
        return new Window("Counter")
        {
            Width = 320,
            Height = 160,
            Content = new VStack(
                new TextBlock(() => $"Clicked {count.Value} times"),
                new Button("Click").Id("click").Click(() => count.Value++)).Spacing(12).Padding(16),
        };
    }

    internal static string GetNumber(string text) => Regex.Match(text, @"\[([\d.]+)\]").Groups[1].Value;
}
