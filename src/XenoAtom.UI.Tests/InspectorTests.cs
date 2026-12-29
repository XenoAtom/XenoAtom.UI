// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class InspectorTests
{
    [TestMethod]
    public void Numbers_StayAndAreNeverUsedAgain()
    {
        var random = new Random(1);
        var visuals = Enumerable.Range(0, 40).Select(static index => (Visual)new Button($"{index}")).ToArray();
        var panel = new VStack();
        using var app = new TestApplication(() => new Window("Test") { Content = panel });
        var numbers = new Dictionary<int, Visual>();
        for (var i = 0; i < 1000; i++)
        {
            var visual = random.Next(4) == 0 ? new Button("new") : visuals[random.Next(visuals.Length)];
            if (!panel.Remove(visual))
            {
                panel.Insert(random.Next(panel.Children.Length + 1), visual);
                var number = app.Inspector.GetNode(visual).Number;
                Assert.IsTrue(numbers.TryAdd(number, visual) || ReferenceEquals(numbers[number], visual), $"The number {number} is used again.");
            }
        }

        app.Turn();
        foreach (var node in app.Inspector.Capture(default).Nodes)
        {
            Assert.IsTrue(!numbers.TryGetValue(node.Number, out var visual) || ReferenceEquals(visual, app.Inspector.GetVisual(node.Target)));
        }

        var all = app.Inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual }).Nodes;
        Assert.AreEqual(all.Length, all.Select(static node => node.Number).Distinct().Count());
    }

    [TestMethod]
    public void Numbers_AreUniqueInAllWindows()
    {
        using var app = new TestApplication(() => new Window("First") { Content = "a" });
        app.Application.Show(new Window("Second") { Content = "b" });
        app.Turn();
        var snapshot = app.Inspector.Capture(default);
        Assert.AreEqual("Window \"First\"\n  Text \"a\"\nWindow \"Second\"\n  Text \"b\"", snapshot.ToString());
        Assert.AreEqual(4, snapshot.Nodes.Select(static node => node.Number).Distinct().Count());
        Assert.HasCount(2, snapshot.Windows);
        Assert.AreEqual(snapshot.Nodes[2].Target, snapshot.Windows[1].Target);
        Assert.AreEqual(0, snapshot.Nodes[2].Parent);
        Assert.AreEqual(snapshot.Nodes[2].Number, snapshot.Nodes[3].Parent);
    }

    [TestMethod]
    public void AnOldNode_FindsNothing()
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        using var app = new TestApplication(() => new Window("Test") { Content = button });
        var old = app.Inspector.GetNode(button);
        Assert.IsTrue(app.Inspector.Perform(old, SemanticActions.Press, ActionOrigin.Test));
        app.Window.Content = null;
        Assert.IsFalse(app.Inspector.Perform(old, SemanticActions.Press, ActionOrigin.Test), "It has left the window.");
        Assert.IsTrue(app.Inspector.GetNode(button).IsNone);
        app.Window.Content = button;
        Assert.IsFalse(app.Inspector.Perform(old, SemanticActions.Press, ActionOrigin.Test), "It is another time in the window.");
        var now = app.Inspector.GetNode(button);
        Assert.AreEqual(old with { Version = old.Version + 1 }, now);
        Assert.IsTrue(app.Inspector.Perform(now, SemanticActions.Press, ActionOrigin.Test));
        Assert.AreEqual(2, clicks);
        Assert.IsNull(app.Inspector.GetVisual(default));
        Assert.IsEmpty(app.Inspector.Capture(new SnapshotOptions { Target = old }).Nodes);
    }

    [TestMethod]
    public void WhatHasLeft_IsNotKeptAlive()
    {
        using var app = new TestApplication(static () => new Window("Test"));
        var gone = Show(app);
        app.Turn();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(gone.TryGetTarget(out _));

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference<Visual> Show(TestApplication app)
        {
            var visual = new Button("Go");
            app.Window.Content = visual;
            app.Turn();
            _ = app.Inspector.Capture(default);
            app.Window.Content = null;
            return new WeakReference<Visual>(visual);
        }
    }

    [TestMethod]
    public void Perform_TakesOnlyItsActions()
    {
        var button = new Button("Go");
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack("text", button) });
        var inspector = app.Inspector;
        var nodes = inspector.Capture(default).Nodes;
        var (text, go) = (nodes[1].Target, nodes[2].Target);
        Assert.ThrowsExactly<ArgumentException>(() => inspector.Perform(text, SemanticActions.Press, ActionOrigin.Test));
        Assert.ThrowsExactly<ArgumentException>(() => inspector.Perform(go, SemanticActions.None, ActionOrigin.Test));
        Assert.ThrowsExactly<ArgumentException>(() => inspector.Perform(go, SemanticActions.Press | SemanticActions.Focus, ActionOrigin.Test));
        Assert.ThrowsExactly<ArgumentException>(() => inspector.Perform(go, SemanticActions.Press, "value", ActionOrigin.Test));
        Assert.ThrowsExactly<ArgumentException>(() => inspector.Perform(go, SemanticActions.SetValue, ActionOrigin.Test));
        button.IsEnabled = false;
        Assert.IsFalse(inspector.Perform(go, SemanticActions.Focus, ActionOrigin.Test));
        button.IsEnabled = true;
        Assert.IsTrue(inspector.Perform(go, SemanticActions.Focus, ActionOrigin.Test));
        Assert.IsTrue(button.IsFocused);
    }

    [TestMethod]
    public void BehindADialog_NothingCanBeDone()
    {
        var clicks = 0;
        var (behind, inside, above) = (Create("behind"), Create("inside"), Create("above"));
        using var app = new TestApplication(() => new Window("Test") { Content = behind });
        var dialog = new Layer { Content = inside, IsModal = true };
        var menu = new Layer { Content = above, Anchor = inside };
        dialog.Open(app.Window);
        menu.Open(inside);
        app.Turn();
        Assert.IsFalse(Press(behind));
        Assert.IsTrue(Press(inside));
        Assert.IsTrue(Press(above));
        Assert.AreEqual(2, clicks);
        Assert.IsTrue(app.Inspector.Capture(default).Nodes.Single(static node => node.Role == Role.Dialog).States.HasFlag(SemanticStates.Modal));
        dialog.Close();
        Assert.IsTrue(Press(behind));

        Button Create(string name) => new Button(name).Click(() => clicks++);
        bool Press(Visual visual) => app.Inspector.Perform(app.Inspector.GetNode(visual), SemanticActions.Press, ActionOrigin.Test);
    }

    [TestMethod]
    public void ATooltip_IsNoPartOfTheName()
    {
        var button = new Button("Save");
        using var app = new TestApplication(() => new Window("Test") { Content = button });
        new Layer { Content = "Writes the file", Anchor = button }.Open(button);
        app.Turn();
        Assert.AreEqual("""
            Window "Test"
              Button "Save"
                Text "Writes the file"
            """.ReplaceLineEndings("\n"), app.Window.GetSemanticTree().ToString());
        var other = new Button("Other");
        new Layer { Content = other, Anchor = button }.Open(button);
        new Layer { Content = "Another file", Anchor = other }.Open(other);
        new Layer { Content = "Last", Anchor = button }.Open(button);
        app.Turn();
        Assert.AreEqual("""
            Window "Test"
              Button "Save"
                Text "Writes the file"
                Button "Other"
                  Text "Another file"
                Text "Last"
            """.ReplaceLineEndings("\n"), app.Window.GetSemanticTree().ToString());
        var icon = new Button(new Probe(8, 8));
        app.Window.Content = icon;
        new Layer { Content = "Writes the file", Anchor = icon }.Open(icon);
        app.Turn();
        Assert.IsNull(app.Window.GetSemanticTree().Nodes[1].Name);
    }

    [TestMethod]
    public void Perform_GivesValueAndOrigin()
    {
        var field = new Described
        {
            Semantics = new Semantics { Role = Role.TextBox, Actions = SemanticActions.SetValue },
        };
        using var app = new TestApplication(() => new Window("Test") { Content = field });
        var target = app.Inspector.GetNode(field);
        Assert.IsTrue(app.Inspector.Perform(target, SemanticActions.SetValue, "melody", ActionOrigin.Agent));
        Assert.AreEqual(new SemanticRequest(SemanticActions.SetValue, "melody", ActionOrigin.Agent), field.Request);
        Assert.IsTrue(field.Request.Origin.IsFromProgram);
        Assert.IsTrue(app.Inspector.Perform(target, SemanticActions.SetValue, "", ActionOrigin.VouchedScreenReader(7)));
        Assert.IsFalse(field.Request.Origin.IsFromProgram);
        field.Refuses = true;
        Assert.IsFalse(app.Inspector.Perform(target, SemanticActions.SetValue, "x", ActionOrigin.Agent));
        Assert.IsTrue(default(ActionOrigin).IsFromProgram);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ActionOrigin.VouchedScreenReader(0));
    }

    [TestMethod]
    public void VisualTree_HasEachPanel()
    {
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(new Button("Save").Id("save")).Id("form") });
        var tree = app.Inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual });
        Assert.AreEqual("""
            Window "Test"
              VStack #form
                Button #save
                  TextBlock "Save"
            """.ReplaceLineEndings("\n"), tree.ToString());
        Assert.AreEqual("Button #save [3]", tree.ToString(includeNumbers: true).Split('\n')[2].Trim());
        Assert.AreEqual("Window \"Test\"\n  Button \"Save\" #save", app.Window.GetSemanticTree().ToString());
        var button = tree.Nodes[2];
        var part = app.Inspector.Capture(new SnapshotOptions { Target = button.Target });
        Assert.AreEqual("Button \"Save\" #save", part.ToString());
        Assert.AreEqual(0, part.Nodes[0].Parent);
        Assert.AreEqual(tree.Nodes[0].Target, part.Windows[0].Target);
    }

    [TestMethod]
    public void EqualIds_AreReported()
    {
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(new Button("a").Id("x"), new VStack().Id("x"), new Button("b").Id("y")) });
        app.Application.Show(new Window("Other") { Content = new Button("c").Id("y") });
        CollectionAssert.AreEqual(new[] { "x" }, app.Inspector.Capture(default).DuplicateIds.ToArray(), "Each window has its own ids.");
        Assert.ThrowsExactly<ArgumentException>(() => app.Window.Id = "");
    }

    [TestMethod]
    public void Limits_TellWhatIsLeftOut()
    {
        using var app = new TestApplication(() => new Window("Test")
        {
            Content = new VStack(new Button("first"), new Button(new HStack("a", "long name")), new VStack("one", "two") { Name = "Group" }),
        });
        var snapshot = app.Inspector.Capture(new SnapshotOptions { MaxNodes = 3, MaxTextLength = 6 });
        Assert.AreEqual("""
            Window "Test"
              Button "first"
              Button "a long…"
              …
            … 3 more visuals
            """.ReplaceLineEndings("\n"), snapshot.ToString());
        Assert.AreEqual(3, snapshot.OmittedVisuals);
        Assert.IsTrue(snapshot.Nodes[0].IsCut);
        Assert.IsFalse(snapshot.Nodes[2].IsCut);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SnapshotOptions { MaxNodes = -1 });
    }

    [TestMethod]
    public void Texts_StayInTheirLine()
    {
        using var app = new TestApplication(() => new Window("a \"b\"\\\r\n\tc\u0007") { Content = new Button("x").Id("my id") });
        Assert.AreEqual("Window \"a \\\"b\\\"\\\\\\r\\n\\tc\\u0007\"\n  Button \"x\" #\"my id\"", app.Window.GetSemanticTree().ToString());
    }

    [TestMethod]
    public void AllThatCanBeSaid_IsInTheTree()
    {
        var label = new TextBlock("Host name");
        using var app = new TestApplication(() => new Window("Test")
        {
            Content = new VStack(
                label,
                Describe(new Semantics { Role = Role.TextBox, Value = "a b", LabeledBy = label, Error = "No spaces.", Help = "The name.", Selection = new(1, 1) }),
                Describe(new Semantics { Role = Role.Switch, Name = "DHCP", Toggle = SemanticToggle.On }),
                Describe(new Semantics { Role = Role.Slider, Name = "Gain", Range = new(.5, 0, 1, .25) }),
                Describe(new Semantics { Role = Role.List, Name = "Rows", ItemCount = 100_000 }),
                Describe(new Semantics { Role = Role.ListItem, Name = "third", Position = new(2, 100_000), States = SemanticStates.Selected })),
        });
        var tree = app.Window.GetSemanticTree();
        Assert.AreEqual("""
            Window "Test"
              Text "Host name"
              TextBox "Host name" = "a b" (Invalid) error "No spaces." help "The name."
              Switch "DHCP" = on
              Slider "Gain" = 0.5 in 0..1
              List "Rows", 100000 items
              ListItem "third", 3 of 100000 (Selected)
            """.ReplaceLineEndings("\n"), tree.ToString());
        Assert.AreEqual(tree.Nodes[1].Target, tree.Nodes[2].LabeledBy);
        Assert.AreEqual(new SemanticSelection(1, 1), tree.Nodes[2].Selection);

        static Described Describe(in Semantics semantics) => new() { Semantics = semantics };
    }

    [TestMethod]
    public void ASecret_TellsOnlyItsLength()
    {
        var field = new Described { Semantics = new Semantics { Role = Role.PasswordBox, Name = "Password", Value = "hunter2", IsSecret = true }, Child = "hunter2" };
        using var app = new TestApplication(() => new Window("Test") { Content = field });
        foreach (var tree in new[] { SnapshotTree.Semantic, SnapshotTree.Visual })
        {
            var snapshot = app.Inspector.Capture(new SnapshotOptions { Tree = tree });
            Assert.DoesNotContain("hunter", snapshot.ToString());
            Assert.AreEqual("•••••••", snapshot.Nodes[^1].Value);
            Assert.HasCount(2, snapshot.Nodes);
        }
    }

    [TestMethod]
    public void TurnEnded_TellsOfAChangeThatDrawsNothing()
    {
        using var app = new TestApplication(() => new Window("Test") { Content = new Button("Go") });
        var turns = 0;
        app.Inspector.TurnEnded += Count;
        app.Turn();
        Assert.AreEqual(0, turns, "Nothing has run.");
        var frames = app.FrameCount;
        app.Application.Dispatcher.Post(() => app.Window.Name = "Other");
        app.Turn();
        Assert.AreEqual(1, turns);
        Assert.AreEqual(frames, app.FrameCount);
        app.Inspector.TurnEnded -= Count;
        app.MovePointer(new PointF64(10, 10));
        Assert.AreEqual(1, turns);

        void Count() => turns++;
    }

    [TestMethod]
    public void ANode_IsVisibleInTheWindow()
    {
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(new Probe(50, 80) { Name = "a" }, new Probe(50, 80) { Name = "b" }, new Probe(50, 80) { Name = "c" }) });
        var nodes = app.Window.GetSemanticTree().Nodes;
        CollectionAssert.AreEqual(new[] { true, true, true, false }, nodes.Select(static node => node.IsVisible).ToArray());
    }

    /// <summary>Says what a test tells it.</summary>
    private sealed class Described : Visual
    {
        public Semantics Semantics { get; init; }

        public SemanticRequest Request { get; private set; }

        public bool Refuses { get; set; }

        public Visual Child
        {
            init => AddChild(value);
        }

        protected internal override void Describe(ref Semantics semantics) => semantics = Semantics;

        protected internal override bool OnAction(in SemanticRequest request)
        {
            Request = request;
            return !Refuses;
        }
    }
}
