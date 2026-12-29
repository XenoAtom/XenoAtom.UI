// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>How a test finds a control, and what it reads when it does not.</summary>
[TestClass]
public sealed partial class TestingFindTests
{
    [TestMethod]
    public void Find_ByRoleIdTypeAndFunction()
    {
        using var app = TestApplication.Show(new VStack(new Button("Save") { Id = "save" }, new Button("Close"), new HStack("Text") { Id = "panel" }));
        var save = app.Find(Role.Button, "Save");
        Assert.AreEqual(save.Number, app.Find("save").Number);
        Assert.AreEqual(save.Number, app.Find<Button>(static button => button.Id == "save").Number);
        Assert.AreEqual("Close", app.Find(Role.Button, node => node.Number != save.Number).Name);
        Assert.AreEqual("Save", app.Find("save").Name, "The text in a button is its name, however it was found.");
        Assert.AreEqual(Role.None, app.Find("panel").Role);
        Assert.AreEqual("Text", app.Find<HStack>().Find(Role.Text).Name);
        Assert.AreSame(app.Find<HStack>().Visual, app.Find<HStack>().Find<TextBlock>().Visual.Parent);
        Assert.HasCount(2, app.FindAll<Button>());
        Assert.HasCount(2, app.FindAll(Role.Button));
        Assert.HasCount(1, app.FindAll(Role.Button, "Close"));
        Assert.IsEmpty(app.FindAll(Role.Dialog));
        Assert.IsTrue(app.Exists(Role.Button) && app.Exists("panel") && app.Exists<Control>());
        Assert.IsFalse(app.Exists(Role.Dialog) || app.Exists("other") || app.Exists(Role.Button, "save"));
        Assert.ThrowsExactly<ArgumentException>(() => app.Find(Role.None));
        Assert.ThrowsExactly<ArgumentNullException>(() => app.Find(Role.Button, (string)null!));
    }

    [TestMethod]
    public void Find_InsideOfAnother()
    {
        using var app = TestApplication.Show(new VStack(
            new HStack(new Button("Restart")) { Name = "resolver" },
            new HStack(new Button("Restart")) { Name = "daemon" }));
        var daemon = app.Find(Role.Group, "daemon");
        var clicked = "";
        foreach (var node in app.FindAll<Button>())
        {
            node.Visual.Clicked += (sender, _) => clicked += ((Button)sender!).Parent!.Name;
        }

        daemon.Find(Role.Button, "Restart").Click();
        Assert.AreEqual("daemon", clicked);

        var failure = Assert.ThrowsExactly<TestFailedException>(() => daemon.Find(Role.Button, "Start"));
        Assert.StartsWith("There is no Button \"Start\" in Group \"daemon\".", failure.Message);
        Assert.DoesNotContain("resolver", failure.Message, "Only the tree where the test looked.");
    }

    [TestMethod]
    public void Find_SaysWhatIsNear()
    {
        using var app = TestApplication.Show(new VStack(new Button("Save as…") { Id = "saveAs" }, new Button("Quit"), "Sav"));
        var failure = Assert.ThrowsExactly<TestFailedException>(() => app.Find(Role.Button, "Save"));
        var (near, tree) = (failure.Message.IndexOf("Near it is:", StringComparison.Ordinal), failure.Message.IndexOf("The tree:", StringComparison.Ordinal));
        var candidates = failure.Message[near..tree];
        Assert.Contains("Button \"Save as…\" #saveAs", candidates);
        Assert.Contains("Text \"Sav\"", candidates);
        Assert.DoesNotContain("Quit", candidates);
        Assert.Contains("Button \"Quit\"", failure.Message[tree..]);
        Assert.Contains("#saveAs", Assert.ThrowsExactly<TestFailedException>(() => app.Find("saveas")).Message.Split("The tree:")[0]);
    }

    [TestMethod]
    public void Find_IsStrict()
    {
        using var app = TestApplication.Show(new VStack(new Button("Go"), new Button("Go")));
        var failure = Assert.ThrowsExactly<TestFailedException>(() => app.Find(Role.Button, "Go"));
        Assert.StartsWith("There are 2 of Button \"Go\"", failure.Message);
    }

    [TestMethod]
    public void Node_IsAQuestion()
    {
        var stack = new VStack(new Button("Go") { Id = "go" });
        using var app = TestApplication.Show(stack);
        var node = app.Find("go");
        var fixedNode = app.FindAll(Role.Button)[0];
        var number = node.Number;

        // Another control with the same id is the answer now, but not for what was found before.
        stack.Remove(stack.Children[0]);
        stack.Add("Text");
        stack.Add(new Button("Went") { Id = "go" });
        app.Turn();
        Assert.AreEqual("Went", node.Name);
        Assert.AreNotEqual(number, node.Number);
        Assert.ThrowsExactly<TestFailedException>(() => fixedNode.Name);

        stack.Remove(stack.Children[1]);
        app.Turn();
        Assert.Contains("There is no visual #go", Assert.ThrowsExactly<TestFailedException>(node.Click).Message);
        Assert.ThrowsExactly<TestFailedException>(() => node.IsEnabled);
    }

    [TestMethod]
    public void Node_FollowsItsControl_WhenAListIsSorted()
    {
        var (first, second) = (new Button("1"), new Button("2"));
        var stack = new VStack(first, second);
        using var app = TestApplication.Show(stack);
        var node = app.Find(Role.Button, "1");
        var top = node.Bounds.Top;
        stack.Remove(first);
        stack.Add(first);
        app.Turn();
        Assert.IsGreaterThan(top, node.Bounds.Top);
        Assert.IsTrue(node.IsEnabled);
    }

    [TestMethod]
    public void States_AreThoseOfNow()
    {
        var box = new Box();
        using var app = TestApplication.Show(new VStack(box, new Button("Go")));
        var node = app.Find(Role.CheckBox);
        Assert.IsTrue(node is { IsEnabled: true, IsVisible: true, IsFocused: false, IsChecked: false, IsSelected: false });
        node.Toggle();
        node.Focus();
        node.Select();
        Assert.IsTrue(node is { IsFocused: true, IsChecked: true, IsSelected: true });
        node.Fill("12");
        Assert.AreEqual("12", node.Value);
        Assert.IsNull(node.Error);
        node.Fill("x");
        Assert.AreEqual("Not a number.", node.Error);
        Assert.Contains("has refused SetValue with \"\"", Assert.ThrowsExactly<TestFailedException>(() => node.Fill("")).Message);
        Assert.Contains("does not have the action Expand", Assert.ThrowsExactly<TestFailedException>(node.Expand).Message);
        box.IsEnabled = false;
        app.Turn();
        Assert.IsFalse(node.IsEnabled);
        Assert.Contains("is disabled", Assert.ThrowsExactly<TestFailedException>(node.Toggle).Message);
    }

    [TestMethod]
    public void Windows_AreFoundByTitle()
    {
        using var app = new TestApplication(static () => new Window("Main") { Content = new Button("Go") });
        var clicked = 0;
        var details = new Window("Details") { Width = 300, Height = 200, Content = new Button("Go").Click(() => clicked++) };
        app.Application.Show(details);
        app.Turn();

        var both = Assert.ThrowsExactly<TestFailedException>(() => app.Find(Role.Button, "Go")).Message;
        Assert.Contains("in Window \"Main\"", both);
        Assert.Contains("in Window \"Details\"", both);
        var several = Assert.ThrowsExactly<TestFailedException>(() => app.Resize(new SizeF64(100, 100))).Message;
        Assert.Contains("Window \"Main\"", several);
        Assert.Contains("Window \"Details\"", several);
        Assert.ThrowsExactly<TestFailedException>(() => app.MovePointer(default));
        Assert.ThrowsExactly<TestFailedException>(() => app.PressKey(Key.Tab));
        Assert.Contains("Window \"Details\"", Assert.ThrowsExactly<TestFailedException>(() => app.FindWindow("Detail")).Message);

        var window = app.FindWindow("Details");
        window.Find(Role.Button, "Go").Click();
        Assert.AreEqual(1, clicked);
        window.Resize(new SizeF64(400, 250));
        window.SetScale(2);
        Assert.AreEqual((new SizeF64(400, 250), 2d), (window.Size, window.Scale));
        Assert.AreEqual(new Size32(800, 500), window.Capture().Size);
        Assert.AreEqual(new SizeF64(960, 640), app.FindWindow("Main").Size);

        window.Activate();
        app.PressKey(Key.Enter);
        Assert.AreEqual(2, clicked, "The keys go to the active window.");
        app.FindWindow("Main").Activate();
        Assert.IsFalse(window.IsActive);
        app.PressKey(Key.Tab);
        Assert.IsTrue(app.FindWindow("Main").Find(Role.Button).IsFocused);

        window.RequestClose();
        Assert.ThrowsExactly<TestFailedException>(() => window.Title);
        Assert.AreEqual("Main", app.FindWindow("Main").Title);
        app.Find(Role.Button, "Go").Click();
        app.RequestClose();
        Assert.IsFalse(app.IsRunning);
    }

    [TestMethod]
    public void AWindowThatIsJustOpened_CanBeUsedAtOnce()
    {
        using var app = new TestApplication(static () => new Window("Main"));
        app.Application.Show(new Window("Details") { Width = 300, Height = 200 });
        app.FindWindow("Details").Resize(new SizeF64(320, 240));
        Assert.AreEqual(new SizeF64(320, 240), app.FindWindow("Details").Size);
    }

    [TestMethod]
    [DataRow("Window \"Test\"\n  Button \"Go\"\n  Text \"a\"\n  Text \"b\"", null)]
    [DataRow("Window \"Test\"  \r\n  Button \"Go\"\r\n  Text \"a\"\r\n  Text \"b\"", null)]
    [DataRow("…", null)]
    [DataRow("…\n  Text \"b\"", null)]
    [DataRow("Window \"Test\"\n  …", null)]
    [DataRow("Window \"Test\"\n  …\n  Text \"a\"\n…\n  Text \"b\"\n  …", null)]
    [DataRow("…\n…\n  Text \"a\"\n  …", null)]
    [DataRow("Window \"Test\"\n  Button \"Go\"\n  Text \"b\"\n  Text \"a\"", "Line 3 of the text differs.\n  expected:   Text \"b\"\n  is there:   Text \"a\"")]
    [DataRow("Window \"Test\"\n  Button \"Go\"", "Line 3 of the text differs.\n  expected: no more lines\n  is there:   Text \"a\"")]
    [DataRow("Window \"Test\"\n  Button \"Go\"\n  Text \"a\"\n  Text \"b\"\n  Text \"c\"", "Line 5 of the text differs.\n  expected:   Text \"c\"\n  is there: no more lines")]
    [DataRow("…\n  Text \"a\"", "Line 2 of the text differs.\n  expected:   Text \"a\"\n  is there:   Text \"b\"")]
    [DataRow("…\n  Text \"b\"\n  …\n  Text \"a\"\n  …", "Line 4 of the text differs.\n  expected:   Text \"a\"\n  is there: no such line")]
    [DataRow("…\n  Text \"x\"\n  …", "Line 2 of the text differs.\n  expected:   Text \"x\"\n  is there: no such line")]
    [DataRow("Window \"Test\"\n    Button \"Go\"\n…", "Line 2 of the text differs.\n  expected:     Button \"Go\"\n  is there:   Button \"Go\"")]
    public void ExpectTree_ComparesLines(string expected, string? difference)
    {
        using var app = TestApplication.Show(new VStack(new Button("Go"), "a", "b"));
        if (difference is null)
        {
            app.ExpectTree(expected);
            return;
        }

        var message = Assert.ThrowsExactly<TestFailedException>(() => app.ExpectTree(expected)).Message;
        Assert.AreEqual($"{difference}\nThe tree:\n{app.GetTree()}", message);
    }

    [TestMethod]
    public void ExpectTree_OfOneControl()
    {
        using var app = TestApplication.Show(new VStack(new VStack("a", "b") { Name = "Letters" }, "c"));
        app.Find(Role.Group, "Letters").ExpectTree("""
            Group "Letters"
              Text "a"
              Text "b"
            """);
    }

    /// <summary>A control with all states that no control of the framework has yet.</summary>
    private sealed partial class Box : Visual
    {
        [Bindable]
        private partial bool IsOn { get; set; }

        [Bindable]
        private partial bool IsChosen { get; set; }

        [Bindable]
        private partial string? Text { get; set; }

        protected internal override bool IsFocusable => true;

        protected internal override void Describe(ref Semantics semantics)
        {
            semantics.Role = Role.CheckBox;
            semantics.Toggle = IsOn ? SemanticToggle.On : SemanticToggle.Off;
            semantics.States |= IsChosen ? SemanticStates.Selected : SemanticStates.None;
            semantics.Value = Text;
            semantics.Error = Text is null || int.TryParse(Text, out _) ? null : "Not a number.";
            semantics.Actions |= SemanticActions.Toggle | SemanticActions.Select | SemanticActions.SetValue;
        }

        protected internal override bool OnAction(in SemanticRequest request)
        {
            switch (request.Action)
            {
                case SemanticActions.Toggle:
                    IsOn = !IsOn;
                    return true;
                case SemanticActions.Select:
                    IsChosen = true;
                    return true;
                case SemanticActions.SetValue when request.Value is not "":
                    Text = request.Value;
                    return true;
                default:
                    return base.OnAction(request);
            }
        }

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(20, 20));
    }
}
