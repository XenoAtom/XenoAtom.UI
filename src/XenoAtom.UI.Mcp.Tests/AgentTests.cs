// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.JsonRpc;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Mcp.Agents;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What an agent does with the pointer is input as that of a person, and each has its turn.</summary>
[TestClass]
public sealed class AgentTests
{
    private const string Pressed = "pressed";
    private const string Released = "released";
    private const string Canceled = "canceled";

    [TestMethod]
    [Timeout(60_000)]
    public void AClickHasItsWay_AndThePointerIsDrawnWhereTheInputIs()
    {
        var events = new List<string>();
        var places = new List<PointF64>();
        using var scope = new ToolScope(() => CreateArea(events, places)) { RunsClock = true };
        scope.Call("ui_input", """{ "kind": "hover", "x": 20, "y": 20, "pace": "person" }""");
        places.Clear();
        events.Clear();
        scope.Call("ui_input", """{ "kind": "click", "x": 320, "y": 220, "pace": "person" }""");
        CollectionAssert.AreEqual(new[] { Pressed, Released }, events);
        Assert.IsGreaterThan(8, places.Count, "The app hears of the way.");
        for (var i = 1; i < places.Count; i++)
        {
            Assert.IsTrue(places[i].X >= places[i - 1].X && places[i].Y >= places[i - 1].Y, "It is a line.");
        }

        Assert.AreEqual(new PointF64(320, 220), places[^1]);

        // Each frame of the way has one place. The time of the call says less: the clock runs on while the threads wait for each other.
        Assert.IsLessThan(60, places.Count, "It takes less than a second.");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ALongGestureEndsBeforeItsCall()
    {
        var places = new List<PointF64>();
        using var scope = new ToolScope(() => CreateArea([], places)) { RunsClock = true };
        var start = GetTime(scope);
        var steps = string.Join(", ", Enumerable.Range(0, 200).Select(static i => $$"""{ "kind": "move", "x": {{(i % 2 == 0 ? 20 : 380)}}, "y": {{20 + i}} }"""));
        scope.Call("ui_input", $$"""{ "kind": "steps", "pace": "person", "steps": [{{steps}}] }""");
        Assert.AreEqual(new PointF64(380, 219), places[^1]);
        Assert.IsGreaterThan(TimeSpan.FromSeconds(5), GetTime(scope) - start, "A person can follow the first ones.");

        var last = Enumerable.Range(100, 100).Select(static i => new PointF64(i % 2 == 0 ? 20 : 380, 20 + i)).ToArray();
        CollectionAssert.AreEqual(last, places.TakeLast(100).ToArray(), "The last ones go at once, without a way.");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ADragEndsOverANode()
    {
        using var scope = new ToolScope(() => new Window("Test")
        {
            Width = 300, Height = 200, Content = new VStack(new Button("From").Id("from"), new Button("To").Id("to")),
        }) { RunsClock = true };
        scope.Call("ui_input", """{ "kind": "drag", "node": "#from", "to": "#to" }""");
        var position = GetPointer(scope).Position;
        var bounds = scope.App.Find("to").Bounds;
        Assert.IsTrue(bounds.Contains(position), $"{position} is in {bounds}");
        Assert.Contains("node where a drag ends", scope.CallWithError("ui_input", """{ "kind": "click", "node": "#from", "to": "#to" }"""));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void NobodyWaits_WhenTheAgentAsksForIt()
    {
        var places = new List<PointF64>();
        using var scope = new ToolScope(() => CreateArea([], places));
        scope.Call("ui_input", """{ "kind": "click", "x": 320, "y": 220, "pace": "now" }""");
        Assert.HasCount(1, places);
        scope.Call("ui_input", """{ "kind": "drag", "x": 320, "y": 220, "to_x": 20, "to_y": 20 }""");
        Assert.AreEqual(TimeSpan.Zero, GetTime(scope), "The clock of a test stands still, and nothing waits for it.");
        Assert.AreEqual(new PointF64(20, 20), places[^1]);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ATextComesLetterByLetter()
    {
        var texts = new List<string>();
        var moments = new HashSet<TimeSpan>();
        ToolScope? watched = null;
        using var scope = new ToolScope(() =>
        {
            var name = new State<string>("Old");
            var box = new TextBox().Text(name).Id("name");
            return new Window("Test") { Width = 300, Height = 200, Content = new VStack(new Button("Other"), box, new TextBlock(() =>
            {
                texts.Add(name.Value);
                if (watched is not null)
                {
                    moments.Add(GetTime(watched));
                }

                return name.Value;
            })) };
        }) { RunsClock = true };
        var answer = scope.Call("ui_act", """{ "node": "#name", "action": "fill", "value": "Ada Lovelace", "pace": "person" }""");
        Assert.Contains("written with the keyboard", answer);
        Assert.AreEqual("Ada Lovelace", scope.App.Find("name").Value);
        Assert.IsTrue(scope.App.Find("name").IsFocused);
        Assert.AreEqual("Ada Lovelace", texts[^1]);

        // A longer text takes no longer than a second and a half.
        watched = scope;
        var text = string.Concat(Enumerable.Repeat("long ", 180)).Trim();
        scope.Call("ui_input", $$"""{ "kind": "text", "text": "{{text}}", "pace": "person" }""");
        Assert.AreEqual($"Ada Lovelace{text}", scope.App.Find("name").Value);
        Assert.IsLessThan(200, moments.Count, "Several of the 899 letters come at once.");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AControlThatThePointerDoesNotReachDoesItItself()
    {
        var presses = 0;
        using var scope = new ToolScope(() => new Window("Test")
        {
            Width = 300,
            Height = 200,
            Content = new ZStack(new Button("Below").Id("below").Click(() => presses++), new Button("Above") { Width = 300, Height = 200 }),
        });
        var answer = scope.Call("ui_act", """{ "node": "#below", "action": "press" }""");
        Assert.Contains("something else is over the node", answer);
        Assert.AreEqual(1, presses);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ANodeComesIntoViewFirst()
    {
        var presses = 0;
        using var scope = new ToolScope(() => new Window("Test")
        {
            Width = 300,
            Height = 200,
            Content = new ScrollViewer(new VStack([.. Enumerable.Range(0, 40).Select(i => new Button($"Button {i}").Id($"b{i}").Click(() => presses = i))])),
        }) { RunsClock = true };
        Assert.Contains("It was a click", scope.Call("ui_act", """{ "node": "#b35", "action": "press" }"""));
        Assert.AreEqual(35, presses);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AButtonStaysDownBetweenTwoCalls()
    {
        var events = new List<string>();
        using var scope = new ToolScope(() => CreateArea(events, []));
        var answer = scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "press", "x": 20, "y": 20 }, { "kind": "move", "x": 100, "y": 90 }] }""");
        Assert.Contains("Still down: Left button", answer);
        Assert.IsTrue(GetPointer(scope).IsDragging, "The name does not cover what is selected.");
        CollectionAssert.AreEqual(new[] { Pressed }, events);

        // The agent looks in between.
        Assert.IsFalse(scope.CallRaw("ui_screenshot", "{}").IsError == true);
        answer = scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "move", "x": 200, "y": 150 }, { "kind": "release" }] }""");
        Assert.DoesNotContain("Still down", answer);
        Assert.IsFalse(GetPointer(scope).IsDragging);
        CollectionAssert.AreEqual(new[] { Pressed, Released }, events);
        Assert.Contains("not down", scope.CallWithError("ui_input", """{ "kind": "steps", "steps": [{ "kind": "release" }] }"""));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AButtonThatIsForgottenGoesUp()
    {
        var events = new List<string>();
        using var scope = new ToolScope(() => CreateArea(events, []));
        AgentDesk.Get(scope.App.Application).MaxOpenTime = TimeSpan.FromMilliseconds(50);
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "key_down", "key": "Shift" }, { "kind": "press", "x": 20, "y": 20 }] }""");
        scope.App.WaitUntil(() => events.Contains(Canceled));
        Assert.Contains("without a call, so the gesture was canceled", scope.CallWithError("ui_input", """{ "kind": "steps", "steps": [{ "kind": "release" }] }"""));

        // It is said once, and then the agent begins again.
        events.Clear();
        scope.Call("ui_input", """{ "kind": "click", "x": 20, "y": 20 }""");
        CollectionAssert.AreEqual(new[] { Pressed, Released }, events);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AStepThatIsWrongEndsTheGesture()
    {
        var events = new List<string>();
        using var scope = new ToolScope(() => CreateArea(events, []));
        var answer = scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "press", "x": 20, "y": 20 }, { "kind": "move", "x": 1000, "y": 90 }, { "kind": "release" }] }""");
        Assert.Contains("Step 2 of 3 was not done, and what was down was let go", answer);
        Assert.Contains("outside of the window", answer);
        CollectionAssert.AreEqual(new[] { Pressed, Canceled }, events);
        Assert.Contains("outside of the window", scope.CallWithError("ui_input", """{ "kind": "steps", "steps": [{ "kind": "press", "x": 1000, "y": 20 }] }"""));
        CollectionAssert.AreEqual(new[] { Pressed, Canceled }, events);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AGestureIsNotMixedWithThatOfAnotherAgent()
    {
        var events = new List<string>();
        using var scope = new ToolScope(() => CreateArea(events, []));
        using var other = new OtherAgent(scope, "Codex");
        scope.Call("app_list", """{ "name": "Claude" }""");
        var desk = AgentDesk.Get(scope.App.Application);
        desk.Patience = TimeSpan.FromMilliseconds(50);
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "press", "x": 20, "y": 20 }] }""");
        var refusal = Assert.ThrowsExactly<JsonRpcException>(() => scope.Wait(other.Client.InputAsync(new InputRequest(InputKind.Click, X: 50, Y: 50))));
        Assert.Contains("\"Claude\" uses the pointer, with the left button down", refusal.Message);

        // Who waits long enough gets it when the first one is done.
        desk.Patience = TimeSpan.FromSeconds(10);
        var waiting = other.Client.InputAsync(new InputRequest(InputKind.Click, X: 50, Y: 50));
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "release" }] }""");
        Assert.IsTrue(scope.Wait(waiting).IsDone);
        CollectionAssert.AreEqual(new[] { Pressed, Released, Pressed, Released }, events);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ThePersonIsAlwaysFirst()
    {
        var events = new List<string>();
        using var scope = new ToolScope(() => CreateArea(events, []));
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "press", "x": 20, "y": 20 }] }""");
        scope.App.MovePointer(new PointF64(60, 60));
        scope.App.PointerDown();
        CollectionAssert.AreEqual(new[] { Pressed, Canceled, Pressed }, events);
        AgentDesk.Get(scope.App.Application).Patience = TimeSpan.FromMilliseconds(50);
        Assert.Contains("The user has used the mouse", scope.CallWithError("ui_input", """{ "kind": "steps", "steps": [{ "kind": "release" }] }"""));
        Assert.Contains("The user holds a button", scope.CallWithError("ui_input", """{ "kind": "click", "x": 20, "y": 20 }"""));
        scope.App.PointerUp();
        scope.Call("ui_input", """{ "kind": "click", "x": 20, "y": 20 }""");
        CollectionAssert.AreEqual(new[] { Pressed, Canceled, Pressed, Released, Pressed, Released }, events);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void TheMouseGetsItsPlaceBack()
    {
        using var scope = new ToolScope(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(new Button("One").Id("one"), new Button("Two").Id("two")) });
        scope.Call("app_list", "{}");
        var one = scope.App.Find("one").Bounds.Center;
        scope.App.MovePointer(one);
        Assert.IsTrue(HasPointer("one"));
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "press", "node": "#two" }] }""");

        // The mouse moves, and does not pull the drag away.
        scope.App.MovePointer(new PointF64(one.X + 2, one.Y));
        Assert.IsTrue(HasPointer("two"));
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "release" }] }""");
        Assert.IsTrue(HasPointer("two"));
        scope.App.Advance(AgentPointer.RestTime + AgentPointer.FadeTime + TimeSpan.FromSeconds(1));
        Assert.IsTrue(HasPointer("one"), "The agent rests, so the app has the mouse again where it is.");

        bool HasPointer(string id) => scope.App.Application.Windows[0].HoveredVisual is { } hovered && IsIn(hovered, scope.App.Inspector.GetVisual(scope.App.Find(id).Target)!);

        static bool IsIn(Visual visual, Visual around) => ReferenceEquals(visual, around) || (visual.Parent is { } parent && IsIn(parent, around));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AnAgentThatGoesLetsGo()
    {
        var events = new List<string>();
        using var scope = new ToolScope(() => CreateArea(events, []));
        using (var other = new OtherAgent(scope, "Codex"))
        {
            scope.Wait(other.Client.InputAsync(new InputRequest(InputKind.Steps, Steps: [new InputStep(InputStepKind.Press, X: 20, Y: 20)])));
            Assert.Contains("Also connected: \"Codex\" (violet), last: gesture", scope.Call("app_list", """{ "name": "Claude" }"""));
        }

        scope.App.WaitUntil(() => events.Contains(Canceled));
        Assert.DoesNotContain("Codex", scope.Call("app_list", "{}"));
        scope.Call("ui_input", """{ "kind": "click", "x": 20, "y": 20 }""");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AReaderThatOnlyLooksHasNoPointer()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter, new McpEndpointOptions { ShowsAgents = false });
        Assert.DoesNotContain("the user sees your pointer", scope.Call("app_list", "{}"));
        scope.Call("ui_act", """{ "node": "#click", "action": "press" }""");
        Assert.Contains("Clicked 1 times", scope.Call("ui_tree", "{}"));
        Assert.AreEqual(GetPicture(scope, hasPointers: false), GetPicture(scope, hasPointers: true));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ThePointerIsNoPartOfTheApp()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        var tree = scope.Call("ui_tree", """{ "visual": true }""");
        scope.Call("ui_input", """{ "kind": "hover", "x": 5, "y": 5 }""");
        Assert.AreEqual(tree, scope.Call("ui_tree", """{ "visual": true }"""));
        var picture = GetPicture(scope, hasPointers: false);
        Assert.AreNotEqual(picture, GetPicture(scope, hasPointers: true));

        // It goes after some seconds, and then the app is at rest.
        scope.App.Advance(AgentPointer.RestTime + AgentPointer.FadeTime + TimeSpan.FromSeconds(1));
        Assert.AreEqual(picture, GetPicture(scope, hasPointers: true));
        var frames = scope.App.Inspector.Frames.CountFrames();
        scope.App.Advance(TimeSpan.FromMinutes(10));
        Assert.AreEqual(frames, scope.App.Inspector.Frames.CountFrames());
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ItsFramesAreNotThoseOfTheApp()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter) { RunsClock = true };
        scope.Call("ui_act", """{ "node": "#click", "action": "focus" }""");
        scope.App.Advance(TimeSpan.FromSeconds(20));
        var before = scope.App.Inspector.Frames.CountFrames();
        scope.Call("ui_act", """{ "node": "#click", "action": "focus", "pace": "person" }""");
        scope.App.Advance(AgentPointer.RestTime - TimeSpan.FromSeconds(1));
        Assert.AreEqual(before, scope.App.Inspector.Frames.CountFrames());
        Assert.IsTrue(GetPointer(scope).IsShown, "The pointer has moved over the window.");
        Assert.Contains("0 frames shown", scope.Call("ui_explain", """{ "seconds": 15 }"""));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void NothingOfASecretIsShown()
    {
        using var scope = new ToolScope(() => new Window("Test") { Width = 300, Height = 200, Content = new PasswordBox { Id = "secret" } }) { RunsClock = true };
        using var other = new OtherAgent(scope, "Codex");
        scope.Call("ui_act", """{ "node": "#secret", "action": "fill", "value": "hunter2" }""");
        scope.Call("ui_input", """{ "kind": "key", "key": "Q", "modifiers": "Alt" }""");
        var pointer = GetPointer(scope);
        Assert.IsNotNull(pointer.Label);
        Assert.IsNull(pointer.Keys);
        var agents = scope.Wait(other.Client.GetAgentsAsync());
        Assert.DoesNotContain("hunter2", string.Join(' ', agents.Agents.SelectMany(static entry => entry.Steps)));
        Assert.DoesNotContain("Q", string.Join(' ', agents.Agents.SelectMany(static entry => entry.Steps).Select(static step => step.What)));
        Assert.DoesNotContain("hunter2", scope.Call("ui_test", """{ "window": "new Window()" }"""));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void OnlyWhatTheControlDoesNotShowIsMarked()
    {
        using var scope = new ToolScope(static () => new Window("Test") { Width = 300, Height = 200, Content = new VStack(new Button("One").Id("one"), new TextBox { Id = "two" }) }) { RunsClock = true };
        scope.Call("ui_input", """{ "kind": "click", "node": "#one" }""");
        var pointer = GetPointer(scope);
        Assert.IsFalse(pointer.IsMarked, "A button shows by itself that the pointer is on it.");
        scope.Call("ui_input", """{ "kind": "text", "node": "#two", "text": "a" }""");
        Assert.IsFalse(pointer.IsMarked);
        Assert.IsNull(pointer.Keys, "The text is in the field.");
        scope.Call("ui_input", """{ "kind": "key", "key": "A", "modifiers": "Control" }""");
        Assert.IsFalse(pointer.IsMarked);
        Assert.IsNotNull(pointer.Keys);
        scope.Call("ui_act", """{ "node": "#one", "action": "focus" }""");
        Assert.IsTrue(pointer.IsMarked);
        Assert.IsNull(pointer.Keys);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AMenuIsWalkedWithThePointer()
    {
        var chosen = "";
        using var scope = new ToolScope(() => new Window("Test")
        {
            Width = 400,
            Height = 300,
            Content = new VStack(
                new MenuBar(new MenuBarItem("File", new MenuItem(new Command("Open", static () => { })), new MenuItem("Recent", new MenuItem(new Command("One", static () => { })), new MenuItem(new Command("Two", () => chosen = "Two"))))),
                new TextBlock("Text")),
        }) { RunsClock = true };
        scope.Call("ui_act", $$"""{ "node": "{{Find("File")}}", "action": "press", "way": "pointer" }""");
        scope.Call("ui_input", $$"""{ "kind": "hover", "node": "{{Find("Recent")}}", "pace": "person" }""");
        scope.Call("ui_wait", """{ "name": "Two" }""");
        scope.Call("ui_input", $$"""{ "kind": "click", "node": "{{Find("Two")}}", "pace": "person" }""");
        Assert.AreEqual("Two", chosen);

        string Find(string name) => ToolTests.GetNumber(scope.Call("ui_find", $$"""{ "role": "MenuItem", "name": "{{name}}" }"""));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ATextOverTwoParagraphsIsSelected_AndTheTestDoesTheSame()
    {
        using var scope = new ToolScope(CreateText) { RunsClock = true };
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "press", "node": "#one", "index": 4 }, { "kind": "move", "node": "#two", "index": 3 }, { "kind": "release" }, { "kind": "key", "key": "C", "modifiers": "Control" }] }""");
        Assert.AreEqual($"paragraph{Environment.NewLine}Two", scope.App.System.Clipboard.Text?.ReplaceLineEndings());
        var code = WrittenTest.GetCode(scope.Call("ui_test", """{ "name": "SelectsText", "window": "XenoAtom.UI.Mcp.Tests.AgentTests.CreateText()", "expect": ["#one"] }"""));
        Assert.Contains("HoverText(4);", code);
        Assert.Contains("app.PointerDown();", code);
        WrittenTest.Run(code, "SelectsText");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void RowsAreSelectedWithShiftHeld_AlsoInTheWrittenTest()
    {
        using var scope = new ToolScope(CreateList) { RunsClock = true };
        scope.Call("ui_input", $$"""{ "kind": "steps", "steps": [{ "kind": "click", "node": "{{Row(1)}}" }, { "kind": "key_down", "key": "Shift" }, { "kind": "click", "node": "{{Row(4)}}" }] }""");
        Assert.AreEqual(4, scope.App.FindAll(Role.ListItem, static node => (node.States & SemanticStates.Selected) != 0).Count);
        Assert.DoesNotContain("Still down", scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "key_up", "key": "Shift" }] }"""));
        var code = WrittenTest.GetCode(scope.Call("ui_test", $$"""{ "name": "SelectsRows", "window": "XenoAtom.UI.Mcp.Tests.AgentTests.CreateList()", "expect": ["{{Row(4)}}"] }"""));
        Assert.Contains("app.HoldKeys(KeyModifiers.Shift);", code);
        Assert.Contains("app.HoldKeys(KeyModifiers.None);", code);
        WrittenTest.Run(code, "SelectsRows");

        string Row(int number) => ToolTests.GetNumber(scope.Call("ui_find", $$"""{ "role": "ListItem", "name": "Row {{number}}" }"""));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ADragGoesToAnotherWindow()
    {
        var said = new List<string>();
        var source = new Plate(new TextBlock("Source")) { Id = "source" }.Drag(() => new DragData("text") { Ended = effect => said.Add($"ended {effect}") });
        var target = new Plate(new TextBlock("Target")) { Id = "target" }.Drop((DropEvent _, string? _) => { }, (DropEvent _, string text) => said.Add(text));
        using var scope = new ToolScope(() => new Window("Test") { Width = 300, Height = 200, Content = source }) { RunsClock = true };
        scope.App.Run(() => scope.App.Application.Show(new Window("Other") { Width = 200, Height = 100, Content = target }));
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "press", "node": "#source" }, { "kind": "move", "node": "#target" }] }""");
        Assert.IsEmpty(said);
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "release" }] }""");
        Assert.AreEqual("text, ended Move", string.Join(", ", said));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AFingerIsAFinger()
    {
        var kinds = new List<PointerKind>();
        using var scope = new ToolScope(() =>
        {
            var button = new Button("Touch").Id("touch");
            button.PreviewPointerPressed += (Visual _, ref PointerEvent e) => kinds.Add(e.Kind);
            return new Window("Test") { Width = 300, Height = 200, Content = button };
        }) { RunsClock = true };
        scope.Call("ui_input", """{ "kind": "click", "node": "#touch", "pointer": "touch" }""");
        scope.Call("ui_input", """{ "kind": "click", "node": "#touch" }""");
        CollectionAssert.AreEqual(new[] { PointerKind.Touch, PointerKind.Mouse }, kinds);
    }

    public static Window CreateText() => new("Text")
    {
        Width = 400,
        Height = 200,
        Content = new TextSelectionArea(new VStack(new Paragraph("One paragraph") { Id = "one" }, new Paragraph("Two of them") { Id = "two" })),
    };

    public static Window CreateList() => new("List")
    {
        Width = 300,
        Height = 300,
        Content = new ListView<string, string>(new BindableList<string>(Enumerable.Range(0, 6).Select(static i => $"Row {i}")), static name => name) { ItemContent = static (item, _) => new TextBlock(() => item.Value), SelectionMode = SelectionMode.Several },
    };

    private static Window CreateArea(List<string> events, List<PointF64> places) => new("Area") { Width = 400, Height = 300, Content = new Area(events, places) { Id = "area", Width = 400, Height = 300 } };

    /// <summary>Gets the pointer of the first agent.</summary>
    private static AgentPointer GetPointer(ToolScope scope) => AgentDesk.Get(scope.App.Application).GetPointer(AgentDesk.Get(scope.App.Application).GetAgents()[0].Agent);

    private static TimeSpan GetTime(ToolScope scope) => scope.App.Application.TimeProvider.GetElapsedTime(0);

    private static string GetPicture(ToolScope scope, bool hasPointers)
    {
        var result = scope.CallRaw("ui_screenshot", hasPointers ? """{ "pointers": true }""" : "{}");
        var picture = Bitmap.Decode(result.Content.OfType<ModelContextProtocol.Protocol.ImageContentBlock>().Single().DecodedData.Span);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(picture.Pixels));
    }

    /// <summary>Another agent, with a connection of its own.</summary>
    private sealed class OtherAgent : IDisposable
    {
        private readonly JsonRpcConnection _endpoint;
        private readonly JsonRpcConnection _reader;

        public OtherAgent(ToolScope scope, string name)
        {
            var (one, two) = JsonRpcMemoryTransport.CreatePair();
            _endpoint = McpEndpoint.Serve(scope.App.Application, one, new McpEndpointOptions());
            _reader = new JsonRpcConnection(two);
            _reader.Start();
            Client = _reader.GetClient<IInspectedApp>();
            scope.Wait(Client.IntroduceAsync(new AgentRequest(name)));
        }

        public IInspectedApp Client { get; }

        public void Dispose()
        {
            _reader.DisposeAsync().AsTask().Wait();
            _endpoint.DisposeAsync().AsTask().Wait();
        }
    }

    private sealed class Area(List<string> events, List<PointF64> places) : Visual
    {
        protected internal override bool IsPointerTarget => true;

        protected internal override void OnPointerMoved(ref PointerEvent e) => places.Add(e.PositionInWindow);

        protected internal override void OnPointerPressed(ref PointerEvent e)
        {
            events.Add(Pressed);
            CapturePointer();
        }

        protected internal override void OnPointerReleased(ref PointerEvent e) => events.Add(Released);

        protected internal override void OnPointerCanceled() => events.Add(Canceled);
    }
}
