// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>Several windows, what is at a place, what moves by itself, and pages that others push out.</summary>
[TestClass]
public sealed class PlaceTests
{
    [TestMethod]
    public void TheFrameOfEachWindowIsTold()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        Assert.Contains("frame 1 ·", scope.Call("ui_tree", "{}"));
        var button = new Button("Second");
        var window = Open(scope, button);
        var (one, two) = (scope.App.Application.Windows[0], window);
        Assert.Contains($"frame 1 of [{scope.App.Inspector.GetNode(one)}], 1 of [{scope.App.Inspector.GetNode(two)}]", scope.Call("ui_tree", "{}"));
        scope.App.Run(() => button.IsEnabled = false);
        scope.App.Turn();
        Assert.Contains($"frame 1 of [{scope.App.Inspector.GetNode(one)}], 2 of [{scope.App.Inspector.GetNode(two)}]", scope.Call("ui_tree", "{}"));
    }

    [TestMethod]
    public void ADifferenceIsNamedInTheRightWindow()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        var label = new TextBlock("Before");
        var node = scope.App.Inspector.GetNode(Open(scope, label)).ToString();
        scope.Call("ui_screenshot", $$"""{ "node": "{{node}}", "keep": "before" }""");
        scope.App.Run(() => label.Text = "Behind");
        scope.App.Turn();
        Assert.Contains("in Text \"Behind\"", scope.Call("ui_screenshot", $$"""{ "node": "{{node}}", "compare": "before" }"""));
    }

    /// <summary>The first text goes on below the second one, where nobody can see it.</summary>
    [TestMethod]
    public void WhatIsCutOffIsAtNoPlace()
    {
        using var scope = new ToolScope(() => new Window("Test")
        {
            Width = 200,
            Height = 200,
            Content = new VStack(new Clip(new Button("Tall") { Width = 100, Height = 150 }) { Width = 100, Height = 40 }, new Button("Below") { Width = 100, Height = 40 }),
        });
        var picked = scope.Wait(scope.Client.PickAsync(new PickRequest([new Place(20, 20), new Place(20, 60), new Place(150, 150), new Place(500, 20)])));
        Assert.AreEqual("Tall, Below, Test, ", string.Join(", ", picked.Nodes.Select(static node => node?.Name)));
        Assert.AreEqual("TextBlock", scope.Wait(scope.Client.PickAsync(new PickRequest([new Place(50, 60)], IsVisual: true))).Nodes[0]!.Type);
    }

    /// <summary>The rows of a list go on below it, where something else is.</summary>
    [TestMethod]
    public void WhatIsScrolledAwayIsAtNoPlace()
    {
        using var scope = new ToolScope(() => new Window("Test")
        {
            Width = 200,
            Height = 200,
            Content = new DockLayout()
                .Top(new Button("Above") { Height = 40 })
                .Bottom(new TextBlock("Below") { Height = 40 })
                .Center(new ScrollViewer(new VStack([.. Enumerable.Range(0, 20).Select(static i => new Button($"Row {i}") { Height = 40 })])) { Id = "list" }),
        });
        PickRequest request = new([new Place(20, 20), new Place(20, 50), new Place(20, 180)]);
        Assert.AreEqual("Above, Row 0, Below", string.Join(", ", scope.Wait(scope.Client.PickAsync(request)).Nodes.Select(static node => node?.Name)));
        scope.Call("ui_input", """{ "kind": "wheel", "node": "#list", "delta_y": 5 }""");
        scope.App.FinishMotion();
        var names = scope.Wait(scope.Client.PickAsync(request)).Nodes.Select(static node => node?.Name).ToArray();
        Assert.AreEqual("Above", names[0]);
        Assert.StartsWith("Row ", names[1]);
        Assert.AreNotEqual("Row 0", names[1]);
        Assert.AreEqual("Below", names[2]);
    }

    [TestMethod]
    public void WhatIsOnTopIsAtAPlace()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        scope.App.Run(() => _ = new Dialog("Sure?", null, DialogButton.OK).ShowAsync(scope.App.Window));
        scope.App.Turn();
        var ok = scope.Wait(scope.Client.GetTreeAsync(new TreeQuery(Filter: new NodeFilter("Button", "OK")))).Nodes.Single();
        var place = new Place(ok.Bounds.X + (ok.Bounds.Width / 2), ok.Bounds.Y + (ok.Bounds.Height / 2));
        Assert.AreEqual(ok.Node, scope.Wait(scope.Client.PickAsync(new PickRequest([place]))).Nodes[0]!.Node);
    }

    [TestMethod]
    public void WhatTheWindowThreadMovesIsNoRest()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        scope.App.Run(() => scope.App.Window.Use(Theme.Nocturne with { AnimatesControls = true }));
        scope.App.FinishMotion();
        scope.App.MovePointer(scope.App.Find(Role.Button, "Click").Bounds.Center);
        scope.App.LeavePointer();

        // The hover fades away. The clock of the app stands still, so this takes for ever.
        Assert.Contains("still changes or moves", scope.Call("ui_wait", """{ "timeout": 1 }"""));
        scope.App.FinishMotion();
        Assert.Contains("at rest", scope.Call("ui_wait", """{ "timeout": 1 }"""));
    }

    /// <summary>Nobody knows whether something moves while the window thread does not answer, so the app is not said to be at rest.</summary>
    [TestMethod]
    public void AWindowThreadThatDoesNotAnswerIsNoRest()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        scope.App.FinishMotion();
        var query = new WaitQuery(Seconds: 1);

        // The first turn begins to listen, and in the second one the UI thread says that it has nothing to do. Then the question to the window thread
        // comes, which is this thread here, and it sleeps for longer than the call waits.
        var turns = 0;
        void Stall()
        {
            if (++turns == 2)
            {
                Thread.Sleep(1500);
            }
        }

        var inspector = AppInspector.Get(scope.App.Application);
        inspector.TurnEnded += Stall;
        Assert.IsFalse(scope.Wait(scope.Client.WaitAsync(query)).IsMet);
        inspector.TurnEnded -= Stall;
        Assert.IsTrue(scope.Wait(scope.Client.WaitAsync(query)).IsMet);
    }

    [TestMethod]
    public void TheEndOfALongTextIsFound()
    {
        using var scope = new ToolScope(() => new Window("Test") { Content = new TextBlock(new string('a', 500) + " tail") });
        Assert.Contains("1 found", scope.Call("ui_find", """{ "text": "tail" }"""));
        Assert.Contains("0 found", scope.Call("ui_find", """{ "text": "head" }"""));
    }

    [TestMethod]
    public void ManyLargeAnswersAtOnceAllArrive()
    {
        using var scope = new ToolScope(() => new Window("Large") { Content = new VStack([.. Enumerable.Range(0, 300).Select(static i => new TextBlock($"{i} {new string('語', 100)}"))]) });
        using var arguments = System.Text.Json.JsonDocument.Parse("""{ "limit": 400 }""");
        var values = arguments.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value);
        var calls = Enumerable.Range(0, 8).Select(_ => scope.Tools.CallAsync("ui_tree", values, CancellationToken.None)).ToArray();
        foreach (var result in scope.Wait(Task.WhenAll(calls)))
        {
            Assert.Contains("\"299 ", ToolScope.GetText(result!));
        }
    }

    [TestMethod]
    public void AnActionIsDoneAlsoWhenTheTreeCannotBeReadAfterIt()
    {
        var control = new Failing { Width = 50, Height = 50 };
        using var scope = new ToolScope(() => new Window("Test") { Content = control });
        var answer = scope.Call("ui_act", $$"""{ "node": "{{scope.App.Inspector.GetNode(control)}}", "action": "press", "way": "direct" }""");
        Assert.Contains("Done.", answer);
        Assert.Contains("What has changed cannot be told", answer);
        Assert.Contains("It cannot say what it is.", answer);
    }

    [TestMethod]
    public void OnlyAFileOfAnAppOfThisUserCounts()
    {
        var folder = Directory.CreateTempSubdirectory("XenoAtom.UI.Mcp.Tests").FullName;
        try
        {
            // The first process of the system belongs to somebody else, and does not tell when it has started.
            var app = new RunningApp(Guid.NewGuid().ToString("N"), "Other", ProcessId: 1, DateTime.UtcNow, "xaui-0");
            app.Write(folder);
            var large = Path.Combine(folder, "large.json");
            File.WriteAllBytes(large, new byte[1024 * 1024]);
            Assert.IsEmpty(RunningApp.Find(folder));
            Assert.AreEqual(large, Directory.GetFiles(folder).Single());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static Window Open(ToolScope scope, Visual content)
    {
        var window = new Window("Other") { Width = 200, Height = 100, Content = content };
        scope.App.Run(() => scope.App.Application.Show(window));
        scope.App.Turn();
        return window;
    }

    private sealed class Clip : Visual
    {
        public Clip(Visual child)
        {
            AddChild(child);
            ClipToBounds = true;
        }
    }

    private sealed class Failing : Visual
    {
        private bool _fails;

        protected internal override void Describe(ref Semantics semantics)
            => (semantics.Role, semantics.Actions) = (_fails ? throw new InvalidOperationException("It cannot say what it is.") : Role.Button, SemanticActions.Press);

        protected internal override bool OnAction(in SemanticRequest request) => _fails = true;
    }
}
