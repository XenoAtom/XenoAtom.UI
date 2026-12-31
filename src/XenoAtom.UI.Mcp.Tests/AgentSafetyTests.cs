// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Mcp.Agents;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What an agent does goes where it was meant to go, and nothing stays down, also when the app or somebody else does something meanwhile.</summary>
[TestClass]
public class AgentSafetyTests
{
    [TestMethod]
    [DataRow("person")]
    [DataRow("now")]
    [Timeout(60_000)]
    public void AControlThatGoesAwayUnderThePointerIsNotTakenForAnotherOne(string pace)
    {
        var (first, second) = (0, 0);
        using var scope = new ToolScope(() =>
        {
            var a = new Button("Safe") { Width = 280, Height = 130, Id = "safe" }.Click(() => first++);
            var b = new Button("Delete") { Width = 280, Height = 130, Id = "delete" }.Click(() => second++);
            a.PreviewPointerMoved += (Visual _, ref PointerEvent e) => a.IsVisible = false;
            return CreateWindow(new ZStack(b, a));
        }) { RunsClock = true };
        ToolScope.GetText(scope.CallRaw("ui_act", $$"""{ "action": "press", "node": "#safe", "pace": "{{pace}}" }"""));
        Assert.AreEqual(0, second);
    }

    [TestMethod]
    public void WhatTakesNoPointerIsNotClicked()
    {
        var (first, second) = (0, 0);
        using var scope = new ToolScope(() => CreateWindow(new ZStack(
            new Button("Delete") { Width = 280, Height = 130 }.Click(() => second++),
            new Button("Safe") { Width = 280, Height = 130, Id = "safe", IsHitTestVisible = false }.Click(() => first++))));
        scope.Call("ui_act", """{ "action": "press", "node": "#safe" }""");
        Assert.AreEqual((1, 0), (first, second), "The control does it itself.");
    }

    [TestMethod]
    public void AnOpenMenuDoesNotSwallowTheClick()
    {
        var saved = 0;
        using var scope = new ToolScope(() => CreateWindow(new VStack(
            new MenuBar(new MenuBarItem("File", new MenuItem("New", static () => { }), new MenuItem("Open", static () => { }))),
            new Button("Save").Id("save").Margin(new InsetsF64(150, 100, 0, 0)).Click(() => saved++))));
        scope.App.Find(Role.MenuItem, "File").Click();
        Assert.IsTrue(scope.App.Exists(Role.MenuItem, "Open"));
        scope.Call("ui_act", """{ "action": "press", "node": "#save" }""");
        Assert.AreEqual(1, saved);
    }

    [TestMethod]
    public void AFillKeepsToItsField_WhenTheAppMovesTheKeyboard()
    {
        using var scope = new ToolScope(() =>
        {
            var a = new TextBox { Id = "a" };
            var b = new TextBox { Id = "b", Text = "keep" };
            a.PreviewPointerPressed += (Visual _, ref PointerEvent e) => Application.Current.Dispatcher.Post(() => b.Focus());
            return CreateWindow(new VStack(a, b));
        });
        scope.Call("ui_act", """{ "action": "fill", "node": "#a", "value": "hello" }""");
        Assert.AreEqual("hello", scope.App.Find("a").Value);
        Assert.AreEqual("keep", scope.App.Find("b").Value);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AFillKeepsToItsField_WhenTheKeyboardGoesInTheMiddle()
    {
        using var scope = new ToolScope(() =>
        {
            var b = new TextBox { Id = "b", Text = "keep" };
            var a = new TextBox { Id = "a" };
            a.KeyUp += (Visual _, ref KeyEvent e) =>
            {
                if (a.Text == "hel")
                {
                    b.Focus();
                }
            };
            return CreateWindow(new VStack(a, b));
        }) { RunsClock = true };
        foreach (var pace in new[] { "person", "now" })
        {
            Assert.Contains("itself", scope.Call("ui_act", $$"""{ "action": "fill", "node": "#a", "value": "hello", "pace": "{{pace}}" }"""));
            Assert.AreEqual("hello", scope.App.Find("a").Value, pace);
            Assert.AreEqual("keep", scope.App.Find("b").Value, pace);
        }
    }

    [TestMethod]
    public void AFillReplacesTheText_WhenTheAppUsesTheShortcut()
    {
        using var scope = new ToolScope(() => CreateWindow(new TextBox { Id = "a", Text = "old" }));
        scope.App.Application.PreviewKey = static (_, e) => e.Key == Key.A;
        scope.Call("ui_act", """{ "action": "fill", "node": "#a", "value": "hello" }""");
        Assert.AreEqual("hello", scope.App.Find("a").Value);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AnActWithoutPointerWaitsForTheGestureOfAnotherAgent()
    {
        var (a, b) = (new TextBox { Id = "a" }, new TextBox { Id = "b" });
        using var scope = new ToolScope(() => CreateWindow(new VStack(a, b))) { RunsClock = true };
        scope.Call("app_list", "{}");
        var desk = AgentDesk.Get(scope.App.Application);
        var other = new InspectedApp(scope.App.Application, new McpEndpointOptions(), "second", desk.Join());
        scope.Wait(other.IntroduceAsync(new AgentRequest("Other")));
        var write = scope.Client.InputAsync(new InputRequest(InputKind.Steps, Pace: InputPace.Person, Steps: [new(InputStepKind.Click, "#a"), new(InputStepKind.Wait, Seconds: .3), new(InputStepKind.Text, Text: "Hello")]));
        while (!a.IsFocused && !write.IsCompleted)
        {
            scope.App.Advance(TimeSpan.FromMilliseconds(16));
            scope.App.Turn();
            Thread.Sleep(1);
        }

        Assert.IsFalse(write.IsCompleted, write.Exception?.ToString());
        Assert.IsTrue(scope.Wait(other.ActAsync(new ActRequest("#b", "Focus", Way: ActWay.Direct))).IsDone);
        Assert.IsTrue(write.IsCompleted);
        Assert.AreEqual("Hello", a.Text);
        Assert.IsTrue(b.IsFocused);
    }

    [TestMethod]
    public void AKeyThatIsCanceledDoesNothing()
    {
        var clicks = 0;
        using var scope = new ToolScope(() => CreateWindow(new Button("Go").Id("go").Click(() => clicks++)));
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "key_down", "node": "#go", "key": "Space" }] }""");
        Assert.IsTrue(scope.App.Find("go").States.HasFlag(SemanticStates.Pressed));

        // The user clicks somewhere else, and the agent has to let go.
        scope.App.MovePointer(new PointF64(280, 160));
        scope.App.PointerDown();
        scope.App.PointerUp();
        Assert.AreEqual(0, clicks);
        Assert.IsFalse(scope.App.Find("go").States.HasFlag(SemanticStates.Pressed));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AnInputThatNobodyWaitsForIsNotSentLater()
    {
        var presses = 0;
        using var scope = new ToolScope(() =>
        {
            var button = new Button("A") { Width = 280, Height = 130 };
            button.PreviewPointerPressed += (Visual _, ref PointerEvent e) => presses++;
            return CreateWindow(button);
        });
        scope.Call("app_list", "{}");
        var desk = AgentDesk.Get(scope.App.Application);
        var agent = desk.GetAgents()[0].Agent;
        var turn = scope.Wait(desk.BeginAsync(agent, TimeSpan.Zero, default)).Turn!;
        turn.Begin(AgentPace.Now);
        scope.Wait(Complete(turn.MoveAsync(scope.App.Window, new PointF64(150, 100), null, true, false, true, static () => Task.CompletedTask, default)));
        using var go = new ManualResetEventSlim();
        using var blocked = new ManualResetEventSlim();
        desk.Post(_ => { blocked.Set(); go.Wait(5000); });
        var press = default(Task);
        using var canceled = new CancellationTokenSource();
        try
        {
            Assert.IsTrue(blocked.Wait(5000));
            press = turn.PressAsync(PointerButton.Left, canceled.Token);
            canceled.Cancel();
            Assert.Throws<OperationCanceledException>(() => press.GetAwaiter().GetResult());
            turn.End();
        }
        finally
        {
            go.Set();
        }

        var next = scope.Wait(desk.BeginAsync(agent, TimeSpan.Zero, default)).Turn!;
        scope.Wait(Complete(next.RunAsync(static _ => { }, default)));
        scope.App.Turn();
        next.End();
        Assert.AreEqual(0, presses);
        Assert.IsFalse(turn.IsHolding);

        static async Task<bool> Complete(Task task)
        {
            await task;
            return true;
        }
    }

    [TestMethod]
    public void AButtonGoesUpWithThePointerThatHasPressedIt()
    {
        using var scope = new ToolScope(() => CreateWindow(new Button("Go").Id("go")));
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "press", "node": "#go" }] }""");
        Assert.Contains("mouse", scope.CallWithError("ui_input", """{ "kind": "steps", "pointer": "pen", "steps": [{ "kind": "release" }] }"""));
        scope.App.Turn();
        Assert.IsFalse(scope.App.Find("go").States.HasFlag(SemanticStates.Pressed));
    }

    [TestMethod]
    public void AButtonGoesUp_WhenTheWindowUnderThePointerHasClosed()
    {
        using var scope = new ToolScope(() => CreateWindow(new Button("Go").Id("go")));
        scope.App.Run(() => scope.App.Application.Show(new Window("Other") { Width = 300, Height = 200, Content = new Button("B").Id("b") }));
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "press", "node": "#go" }, { "kind": "move", "node": "#b" }] }""");
        scope.App.Run(() => scope.App.Application.Windows[1].Close());
        scope.App.Turn();
        _ = scope.CallRaw("ui_input", """{ "kind": "steps", "steps": [{ "kind": "release" }] }""");
        scope.App.Turn();
        Assert.IsFalse(scope.App.Find("go").States.HasFlag(SemanticStates.Pressed));
    }

    [TestMethod]
    public void EachKeyGoesUpInItsWindow()
    {
        var seen = new List<string>();
        using var scope = new ToolScope(() => CreateWindow(new Button("A").Id("a")));
        scope.App.Run(() => scope.App.Application.Show(new Window("Other") { Width = 300, Height = 200, Content = new Button("B").Id("b") }));
        scope.App.Application.PreviewKey = (window, e) =>
        {
            seen.Add($"{window.Title} {e.Kind} {e.Key}");
            return false;
        };
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "key_down", "node": "#a", "key": "F7" }, { "kind": "key_down", "node": "#b", "key": "F8" }, { "kind": "release" }] }""");
        Assert.AreEqual("Test KeyDown F7, Other KeyDown F8, Test KeyUp F7, Other KeyUp F8", string.Join(", ", seen));
    }

    [TestMethod]
    public void AKeyOfASecretIsNotInTheAnswer()
    {
        using var scope = new ToolScope(() => CreateWindow(new PasswordBox { Id = "code" }));
        var answer = scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "key_down", "node": "#code", "key": "Q" }] }""");
        Assert.Contains("Still down", answer);
        Assert.DoesNotContain("key Q", answer);
        Assert.DoesNotContain("Key.Q", scope.Call("ui_test", """{ "window": "new Window()" }"""));
    }

    [TestMethod]
    public void TheTestHasOnlyWhatWasDone()
    {
        using var scope = new ToolScope(() => CreateWindow(new VStack(new Button("Go").Id("go"), new PasswordBox { Id = "code", IsEnabled = false })));
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "move", "node": "#go" }, { "kind": "release" }, { "kind": "click", "node": "#go" }] }""");
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "click", "node": "#go" }, { "kind": "text", "node": "#code", "text": "hunter2" }] }""");
        var test = scope.Call("ui_test", """{ "window": "new Window()" }""");
        Assert.DoesNotContain("hunter2", test);
        Assert.DoesNotContain("PointerUp", test);
        Assert.AreEqual(2, test.Split(".Click();").Length, test);
    }

    [TestMethod]
    public void FilesOfAnAgentAreNotThoseOfAPerson()
    {
        bool? isByPerson = null;
        using var scope = new ToolScope(() => CreateWindow(new TextBlock("Here").Id("target").Drop((DropEvent _, FileList? _) => { }, (DropEvent e, FileList _) => isByPerson = e.Target.Window!.PersonActedAt is not null)));
        scope.Call("ui_input", $$"""{ "kind": "files", "node": "#target", "files": [{{System.Text.Json.JsonSerializer.Serialize(typeof(AgentSafetyTests).Assembly.Location)}}] }""");
        Assert.AreEqual(false, isByPerson);
    }

    [TestMethod]
    public void AButtonThatThePersonHoldsAlreadyCounts()
    {
        var clicks = 0;
        using var scope = new ToolScope(() => CreateWindow(new VStack(new Button("One").Id("one"), new Button("Two").Id("two").Click(() => clicks++))));
        scope.App.MovePointer(scope.App.Find("one").Bounds.Center);
        scope.App.PointerDown();
        AgentDesk.Get(scope.App.Application).Patience = TimeSpan.FromMilliseconds(100);
        Assert.Contains("The user holds a button", scope.CallWithError("ui_input", """{ "kind": "click", "node": "#two" }"""));
        Assert.IsTrue(scope.App.Find("one").States.HasFlag(SemanticStates.Pressed));
        scope.App.PointerUp();
        Assert.AreEqual(0, clicks);
        scope.Call("ui_input", """{ "kind": "click", "node": "#two" }""");
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void AMouseThatMovesWithoutButtonsHoldsNone()
    {
        using var scope = new ToolScope(() => CreateWindow(new VStack(new Button("One").Id("one"), new Button("Two").Id("two"))));
        scope.Call("app_list", "{}");
        var application = scope.App.Application;
        var desk = AgentDesk.Get(application);
        desk.Patience = TimeSpan.FromMilliseconds(100);
        scope.App.MovePointer(scope.App.Find("one").Bounds.Center);
        scope.App.PointerDown();
        Assert.Contains("The user holds a button", scope.CallWithError("ui_input", """{ "kind": "click", "node": "#two" }"""));

        // A drag of the system has ended elsewhere, and nobody has told of the release.
        var told = new TaskCompletionSource<bool>();
        application.WindowLoop.Post(() => told.SetResult(desk.Keeps(application.Windows[0].View!, new Input.InputEvent { Kind = Input.InputEventKind.PointerMoved })));
        scope.Wait(told.Task);
        scope.Call("ui_input", """{ "kind": "click", "node": "#two" }""");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ACallThatComesEarlyGoesOnWithTheGesture()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        scope.Call("app_list", "{}");
        var desk = AgentDesk.Get(scope.App.Application);
        var agent = desk.GetAgents()[0].Agent;
        var first = scope.Wait(desk.BeginAsync(agent, TimeSpan.Zero, default)).Turn!;
        var early = desk.BeginAsync(agent, TimeSpan.FromSeconds(20), default);
        first.StayOpen();
        Assert.AreSame(first, scope.Wait(early).Turn);
        first.End();
    }

    [TestMethod]
    [Timeout(60_000)]
    public void APointerThatRestsIsFound_WhileOthersAreBusy()
    {
        using var scope = new ToolScope(() => CreateWindow(new Button("Here").Id("target")));
        scope.App.Find("target").Hover();
        var desk = AgentDesk.Get(scope.App.Application);
        var other = desk.Join();
        using var timer = new Timer(_ => desk.Introduce(other, "Tester", isPerson: true), null, 50, 100);
        Assert.Contains("Here", scope.Call("ui_find", """{ "under_pointer": true, "timeout": 5 }"""));
    }

    private static Window CreateWindow(Visual content) => new("Test") { Width = 300, Height = 200, Content = content };
}
