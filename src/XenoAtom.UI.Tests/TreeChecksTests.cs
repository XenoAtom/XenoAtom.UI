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

/// <summary>Check boxes in the rows of a tree, and letters of the names that are marked.</summary>
[TestClass]
public sealed partial class TreeChecksTests
{
    private readonly BindableList<Feature> _features =
    [
        new("Editor") { Parts = { new("Spelling") { IsOn = true }, new("Snippets"), new("Themes") { Parts = { new("Dark") { IsOn = true }, new("Light") { IsOn = true } } } } },
        new("Terminal"),
        new("About") { HasNoCheck = true },
    ];

    [TestMethod]
    public void Checks_KeepTheContract()
    {
        TreeChecksTests? last = null;
        ControlContract.Verify(probe => (last = new TreeChecksTests()).Create().OnSelectionChanged(probe.Acted), new ContractOptions
        {
            Change = _ => last!._features[1].IsOn ^= true,
        });
    }

    [TestMethod]
    public void Checks_LookLikeTimbre() => StateSheet.Capture(static () => new TreeChecksTests().Create(), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Pointed box", static (app, _) => app.Find(Role.CheckBox, "Snippets").Hover()),
            new("With the keyboard", static (app, tree) =>
            {
                tree.Focus();
                app.PressKey(Key.Down);
                app.PressKey(Key.Space);
            }),
            new("Marked letters", static (app, _) => app.Find<TreeView<Feature, string>>().Visual.MarkedText = "e"),
            ControlState.Disabled,
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    [TestMethod]
    public void APress_ChecksTheItem_AndNotTheSelection()
    {
        var tree = Create();
        using var app = TestApplication.Show(tree);
        Assert.AreEqual(SemanticToggle.Mixed, app.Find(Role.CheckBox, "Editor").Node.Toggle);

        app.Find(Role.CheckBox, "Editor").Click();
        Assert.IsTrue(_features[0].IsChosen, "A box that is checked in part checks all");
        Assert.AreEqual(SemanticToggle.On, app.Find(Role.CheckBox, "Snippets").Node.Toggle);
        Assert.IsTrue(tree.Selection.IsEmpty);
        Assert.AreEqual(0, tree.CurrentIndex);
        Assert.IsTrue(tree.IsFocused, "The keys go on from there");

        app.Find(Role.CheckBox, "Dark").Click();
        Assert.AreEqual(SemanticToggle.Mixed, app.Find(Role.CheckBox, "Themes").Node.Toggle);
        Assert.AreEqual(SemanticToggle.Mixed, app.Find(Role.CheckBox, "Editor").Node.Toggle);

        app.Find(Role.TreeItem, "Spelling").Click();
        Assert.IsTrue(_features[0].Parts[0].IsOn, "A press on the name selects");
        Assert.IsTrue(tree.Selection.Contains("Spelling"));
    }

    [TestMethod]
    public void TwoFastPresses_TurnItTwice_AndTheItemStaysOpen()
    {
        var tree = Create();
        using var app = TestApplication.Show(tree);
        app.Find(Role.CheckBox, "Themes").Click();
        app.Find(Role.CheckBox, "Themes").Click();
        Assert.IsTrue(tree.Expanded.Contains("Themes"));
        Assert.IsTrue(_features[0].Parts[2].IsChosen);
    }

    [TestMethod]
    public void Space_ChecksAllSelectedOnes_AndWithControlItSelects()
    {
        var tree = Create();
        using var app = TestApplication.Show(tree, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });
        tree.Selection.Add("Snippets");
        tree.Selection.Add("Terminal");
        tree.Selection.Add("About");
        tree.Focus();
        tree.GoTo(6);
        app.PressKey(Key.Space);
        Assert.IsTrue(_features[1].IsOn);

        tree.Selection.Add("Snippets");
        app.PressKey(Key.Space);
        Assert.IsFalse(_features[1].IsOn);
        Assert.IsFalse(_features[0].Parts[1].IsOn);
        app.PressKey(Key.Space);
        Assert.IsTrue(_features[1].IsOn && _features[0].Parts[1].IsOn);

        app.PressKey(Key.Space, KeyModifiers.Control);
        Assert.IsFalse(tree.Selection.Contains("Terminal"));
        Assert.IsTrue(_features[1].IsOn);
    }

    [TestMethod]
    public void AnItemWithoutACheck_HasNoBox_AndSpaceDoesNothing()
    {
        var tree = Create();
        using var app = TestApplication.Show(tree);
        Assert.IsEmpty(app.FindAll(Role.CheckBox, "About"));
        Assert.AreEqual(SemanticToggle.None, app.Find(Role.TreeItem, "About").Node.Toggle);
        tree.Focus();
        tree.GoTo(7);
        app.PressKey(Key.Space);
        Assert.IsFalse(_features[2].IsOn);

        // Names stay below each other.
        var rows = app.FindAll<TreeRow>();
        Assert.AreEqual(rows[^2].Visual.Content!.Position.X, rows[^1].Visual.Content!.Position.X);
    }

    [TestMethod]
    public void AScreenReader_ChecksTheRow()
    {
        using var app = TestApplication.Show(Create());
        var row = app.Find(Role.TreeItem, "Editor");
        Assert.AreEqual(SemanticToggle.Mixed, row.Node.Toggle);
        row.Toggle();
        Assert.IsTrue(_features[0].IsChosen);
        Assert.AreEqual(SemanticToggle.On, app.Find(Role.TreeItem, "Editor").Node.Toggle);
    }

    [TestMethod]
    public void Tab_DoesNotStopAtTheBoxes()
    {
        var after = new Button("After");
        using var app = TestApplication.Show(new VStack(Create(), after));
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        Assert.IsTrue(after.IsFocused);
    }

    [TestMethod]
    public void MarkedText_MarksEachPlace()
    {
        var tree = Create();
        using var app = TestApplication.Show(tree);
        tree.MarkedText = "SP";
        app.Turn();
        var name = Find("Spelling");
        Assert.AreEqual(new TextSpan(0, 2) { Weight = 700, Color = ThemeColor.AccentInk }, name.Spans!.Single());
        Assert.IsNull(Find("Terminal").Spans);

        tree.MarkedText = "l";
        app.Turn();
        CollectionAssert.AreEqual(new[] { 3, 4 }, Find("Spelling").Spans!.Select(static span => span.Start).ToArray());

        tree.MarkedText = "";
        app.Turn();
        Assert.IsNull(Find("Spelling").Spans);

        TextBlock Find(string name) => app.FindAll<TextBlock>().Select(static node => node.Visual).First(text => text.Text == name || text.Shown?.Text.ToString() == name);
    }

    private TreeView<Feature, string> Create()
    {
        var tree = new TreeView<Feature, string>(_features, static f => f.Name, static f => f.Parts.Count > 0 ? f.Parts : TreeItems<Feature>.None)
        {
            Name = "Features",
            ItemText = static f => f.Name,
            Checks = new TreeChecks<Feature>(static f => f.IsChosen, static (f, isOn) => f.Choose(isOn)) { ShownWhen = static f => !f.HasNoCheck },
            SelectionMode = SelectionMode.Several,
            Width = 220,
            Height = 230,
        };
        tree.Expanded.SetAll();
        return tree;
    }

    private sealed partial class Feature(string name)
    {
        public string Name => name;

        public bool HasNoCheck { get; init; }

        public BindableList<Feature> Parts { get; } = [];

        [Bindable]
        public partial bool IsOn { get; set; }

        public bool? IsChosen => Parts.Count == 0 ? IsOn : Parts.All(static part => part.IsChosen == true) ? true : Parts.All(static part => part.IsChosen == false) ? false : null;

        public void Choose(bool isOn)
        {
            IsOn = isOn;
            foreach (var part in Parts)
            {
                part.Choose(isOn);
            }
        }
    }
}
