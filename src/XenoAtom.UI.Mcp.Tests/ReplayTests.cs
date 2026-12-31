// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>A test that <c>ui_test</c> writes means the same node, window and state as the agent did, and a remote test does the same as a local one.</summary>
[TestClass]
public sealed class ReplayTests
{
    private const string Window = "XenoAtom.UI.Mcp.Tests.ReplayTests.CreateWindow()";
    private const string OtherWindow = "XenoAtom.UI.Mcp.Tests.ReplayTests.CreateOtherWindow()";

    private static readonly string s_long = string.Concat(Enumerable.Repeat("0123456789", 50));

    /// <summary>In the other window only the first of three fields with the same name still has the text.</summary>
    [TestMethod]
    [Timeout(60_000)]
    [DataRow("#second")]
    [DataRow("the third")]
    [DataRow("the long text")]
    public void AnExpectationIsAboutTheNodeThatWasMeant(string node)
    {
        using var scope = new ToolScope(CreateWindow) { RunsClock = true };
        node = node switch
        {
            "the third" => scope.App.FindAll(Role.TextBox, "Label")[2].Number.ToString(),
            "the long text" => scope.App.Find(Role.Text, s_long).Number.ToString(),
            _ => node,
        };
        scope.Call("ui_act", """{ "node": "#go", "action": "press" }""");
        var code = WrittenTest.GetCode(scope.Call("ui_test", $$"""{ "name": "ExpectsTheField", "window": "{{Window}}", "expect": ["{{node}}"] }"""));
        WrittenTest.Run(code, "ExpectsTheField");
        Assert.Throws<Exception>(() => WrittenTest.Run(code.Replace(Window, OtherWindow).Replace("ExpectsTheField", "FailsThere"), "FailsThere"), code);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow("\"role\": \"TextBox\", \"text\": \"hello\", \"id\": \"second\"")]
    [DataRow("\"id\": \"second\", \"text\": \"hello\"")]
    [DataRow("\"role\": \"TextBox\", \"name\": \"Label\", \"text\": \"hello\", \"type\": \"TextBox\", \"id\": \"second\"")]
    public void AWaitKeepsAllThatItHasWaitedFor(string filter)
    {
        using var scope = new ToolScope(CreateWindow) { RunsClock = true };
        scope.Call("ui_wait", $$"""{ {{filter}} }""");
        var code = WrittenTest.GetCode(scope.Call("ui_test", $$"""{ "name": "WaitsForTheText", "window": "{{Window}}" }"""));
        WrittenTest.Run(code, "WaitsForTheText");
        Assert.ThrowsExactly<TestFailedException>(() => WrittenTest.Run(code.Replace(Window, OtherWindow).Replace("WaitsForTheText", "WaitsInVain"), "WaitsInVain"), code);
    }

    /// <summary>Both windows have a button with the id "go", and the second one is active.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public void StepsInSeveralWindowsStayInTheirWindow()
    {
        using var scope = new ToolScope(CreateWindow) { RunsClock = true };
        scope.Call("ui_act", """{ "node": "#open", "action": "press" }""");
        var second = scope.App.FindWindow("Second");
        scope.Call("ui_act", $$"""{ "node": "{{second.Find(Role.Button).Number}}", "action": "press" }""");
        scope.Call("ui_input", $$"""{ "kind": "hover", "node": "{{second.GetTarget()}}", "x": 5, "y": 5 }""");
        scope.Call("ui_input", """{ "kind": "text", "node": "#second", "text": "!" }""");
        scope.Call("ui_input", """{ "kind": "key", "node": "#second", "key": "End" }""");
        var code = WrittenTest.GetCode(scope.Call("ui_test", $$"""{ "name": "UsesTwoWindows", "window": "{{Window}}", "expect": ["#second", "{{second.Find(Role.Text, "Went 1").Number}}"] }"""));
        Assert.Contains("!", scope.App.Find("second").Value!);
        WrittenTest.Run(code, "UsesTwoWindows");
    }

    /// <summary>The name would hide the type with which the test says a role.</summary>
    [TestMethod]
    public void ANameCanBeTaken()
    {
        using var scope = new ToolScope(CreateWindow) { RunsClock = true };
        scope.Call("ui_act", """{ "node": "#go", "action": "press" }""");
        Assert.Contains("Role", scope.CallWithError("ui_test", $$"""{ "name": "Role", "window": "{{Window}}" }"""));
    }

    [TestMethod]
    [DataRow("\"key\": \" 999\"")]
    [DataRow("\"key\": \"Enter, Tab\"")]
    [DataRow("\"key\": \"A\", \"modifiers\": \" 1024\"")]
    public void ANumberIsNoKey(string key)
    {
        using var scope = new ToolScope(CreateWindow) { RunsClock = true };
        Assert.Contains("There is no Key", scope.CallWithError("ui_input", $$"""{ "kind": "key", {{key}} }"""));
        Assert.IsTrue(scope.App.IsRunning);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void WhatATestCannotDoIsSaid()
    {
        using var scope = new ToolScope(CreateWindow) { RunsClock = true };
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "wheel", "x": 5, "y": 5, "delta_y": 1 }] }""");
        scope.Call("ui_input", $$"""{ "kind": "key", "key": "F5", "node": "{{scope.App.Inspector.GetNode(scope.App.Find<Plate>().Visual)}}" }""");
        var code = scope.Call("ui_test", $$"""{ "window": "{{Window}}" }""");
        Assert.Contains("Here the wheel was turned", code);
        Assert.Contains("keyboard", code);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void BothDriversSendTheSameInput()
    {
        var here = new List<string>();
        using (var app = new TestApplication(() => CreateWatchedWindow(here)))
        {
            Run(app);
        }

        var there = new List<string>();
        using (var host = new RemoteHost(() => CreateWatchedWindow(there)))
        {
            Run(host.App);
        }

        Assert.AreEqual(string.Join('\n', here), string.Join('\n', there));

        static void Run(TestScope app)
        {
            app.Find("watched").Click();
            app.Find("watched").RightClick();
            app.Find("watched").DragTo(new PointF64(150, 150));
            app.Find("watched").Wheel(0, 1);
            app.Find("watched").DoubleClick();
            app.Find("first").DoubleClick();
            Assert.IsTrue(app.Exists(Role.Text, "Second"), app.GetTree());
        }
    }

    /// <summary>
    /// On a busy computer, the window shows only later what the first click has changed. The second one waits for it. The app is slow at the three places where the endpoint can be
    /// faster than the window.
    /// </summary>
    [TestMethod]
    [Timeout(60_000)]
    public void TheSecondClick_GoesToWhatTheFirstHasOpened_AlsoWhenItsFrameIsLate()
    {
        var slow = Slow.No;
        using var host = new RemoteHost(
            () =>
            {
                var hasClicked = new State<bool>(false);
                var clicks = new State<int>(0);
                var first = new Button("First").Id("first").IsVisible(() => !hasClicked.Value).Click(() => (slow, hasClicked.Value) = (Slow.TurnOfTheClick, true));
                first.PreviewPointerPressed += (Visual _, ref PointerEvent _) => slow = Slow.TurnOfThePress;
                AppInspector.Get(Application.Current).TurnEnded += () =>
                {
                    // The button goes up after the first of them. After the second one the other button is in the scene, and no frame has it yet.
                    WaitIn(Slow.TurnOfThePress, next: Slow.FrameOfThePress);
                    WaitIn(Slow.TurnOfTheClick, next: Slow.No);
                };
                return new Window("Test")
                {
                    Width = 300,
                    Height = 300,
                    Content = new VStack(first, new Button("Next").IsVisible(() => hasClicked.Value).Click(() => clicks.Value++), new TextBlock(() => $"Clicks: {clicks.Value}")),
                };
            },

            // The app hears that the button went up only after this frame, together with the question for the end of the turn.
            new TestOptions { Threads = TestThreads.One, Presenting = () => WaitIn(Slow.FrameOfThePress, next: Slow.No) });
        host.App.Find("first").DoubleClick();
        Assert.IsTrue(host.App.Exists(Role.Text, "Clicks: 1"), host.App.GetTree());

        void WaitIn(Slow place, Slow next)
        {
            if (slow == place)
            {
                Thread.Sleep(200);
                slow = next;
            }
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public void BothDriversRefuseTheSame()
    {
        using var app = new TestApplication(CreateWindow);
        using var host = new RemoteHost(CreateWindow);
        foreach (var (type, capture) in new (Action<string>, Action<CaptureOptions>)[] { (app.Type, options => app.Capture(options)), (host.App.Type, options => host.App.Capture(options)) })
        {
            app.Find("second").Focus();
            host.App.Find("second").Focus();
            Assert.ThrowsExactly<TestFailedException>(() => type("a\nb"));
            Assert.AreEqual("hello", app.Find("second").Value);
            Assert.ThrowsExactly<ArgumentException>(() => capture(new CaptureOptions { Region = RectF64.FromSize(0, 0, -5, 5) }));
            Assert.ThrowsExactly<ArgumentException>(() => capture(new CaptureOptions { Scale = 100 }));
        }
    }

    private enum Slow
    {
        No,
        TurnOfThePress,
        FrameOfThePress,
        TurnOfTheClick,
    }

    public static Window CreateWindow() => CreateWindow("hello", s_long);

    public static Window CreateOtherWindow() => CreateWindow("other", s_long + "0");

    private static Window CreateWindow(string text, string longText) => new("First")
    {
        Width = 400,
        Height = 400,
        Content = new VStack(
            new HStack(new TextBlock("Fields")),
            new Plate { Height = 5 },
            new TextBox { Name = "Label", Id = "first", Text = "hello" },
            new TextBox { Name = "Label", Id = "second", Text = text },
            new TextBox { Name = "Label", Text = text },
            new Button("Go").Id("go"),
            new Button("Open").Id("open").Click(static () => Application.Current.Show(CreateSecondWindow())),
            new TextBlock(longText) { MaxLines = 1 }),
    };

    /// <summary>It takes the keyboard, and says nothing about itself.</summary>
    private sealed class Plate : Visual
    {
        protected internal override bool IsFocusable => true;
    }

    private static Window CreateSecondWindow()
    {
        var count = new State<int>(0);
        return new Window("Second") { Width = 200, Height = 200, Content = new VStack(new Button("Go").Id("go").Click(() => count.Value++), new TextBlock(() => $"Went {count.Value}")) };
    }

    private static Window CreateWatchedWindow(List<string> events)
    {
        var hasClicked = new State<bool>(false);
        var clicks = new State<int>(0);
        var watched = new Button("Watched").Id("watched");
        watched.PreviewPointerMoved += (Visual _, ref PointerEvent e) => events.Add($"moved {e.PositionInWindow}");
        watched.PreviewPointerPressed += (Visual _, ref PointerEvent e) => events.Add($"pressed {e.PositionInWindow} {e.Button}");
        return new Window("Watched")
        {
            Width = 300,
            Height = 300,
            Content = new VStack(
                watched,
                new Button("First").Id("first").IsVisible(() => !hasClicked.Value).Click(() => hasClicked.Value = true),
                new Button("Next").IsVisible(() => hasClicked.Value).Click(() => clicks.Value++),
                new TextBlock(() => clicks.Value == 1 ? "Second" : "None")),
        };
    }
}
