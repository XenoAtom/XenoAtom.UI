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

/// <summary>A list with a check box for each item, and one for all of them.</summary>
[TestClass]
public sealed class SelectionListTests
{
    [TestMethod]
    public void SelectionList_KeepsTheContract() => ControlContract.Verify(static () => Create().With(static list => list.ShowsAll = false), new ContractOptions
    {
        Change = static control =>
        {
            var list = (SelectionList<string, string>)control;
            if (!list.Checked.Remove("Mail"))
            {
                list.Checked.Add("Mail");
            }
        },
    });

    [TestMethod]
    public void SelectionList_LooksLikeTimbre() => StateSheet.Capture(static () => new Plate(Create().With(static list => list.Checked.Add("Mail"))) { Width = 220, Height = 170 }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Hovered", static (app, _) => app.Find(Role.ListItem, "Music").Hover()),
            new("With the keyboard", static (app, _) =>
            {
                app.PressKey(Key.Tab);
                app.PressKey(Key.Tab);
                app.PressKey(Key.Down);
            }),
            new("All", static (app, _) => app.Find(Role.CheckBox).Click()),
            ControlState.Disabled,
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    [TestMethod]
    public void PressAndSpace_TurnTheCheck()
    {
        var changes = 0;
        var list = Create().OnCheckedChanged(_ => changes++);
        using var app = Show(list);
        app.Find(Role.ListItem, "Mail").Click();
        AssertChecked(list, "Mail");
        app.PressKey(Key.Down);
        app.PressKey(Key.Space);
        AssertChecked(list, "Mail", "Music");
        app.Find(Role.ListItem, "Mail").Click();
        AssertChecked(list, "Music");
        Assert.AreEqual(3, changes);
        Assert.IsTrue(list.Selection.IsEmpty, "Checks are no selection.");

        list.Checked.Clear();
        app.Turn();
        Assert.AreEqual(SemanticToggle.Off, app.Find(Role.ListItem, "Music").Node.Toggle);
        Assert.AreEqual(3, changes, "The app knows what it does itself.");
    }

    [TestMethod]
    public void TheBoxForAll_HasThreeStates()
    {
        var items = new BindableList<string>(["Documents", "Mail", "Music"]);
        var list = Create(items);
        using var app = Show(list);
        AssertAll(SemanticToggle.Off);
        app.Find(Role.ListItem, "Mail").Click();
        AssertAll(SemanticToggle.Mixed);
        app.Find(Role.CheckBox).Click();
        AssertChecked(list, "Documents", "Mail", "Music");
        AssertAll(SemanticToggle.On);
        app.Find(Role.CheckBox).Click();
        AssertChecked(list);

        // What comes later is not checked by itself.
        app.Find(Role.CheckBox).Click();
        items.Add("Pictures");
        app.Turn();
        AssertAll(SemanticToggle.Mixed);
        items.RemoveAt(3);
        app.Turn();
        AssertAll(SemanticToggle.On);

        void AssertAll(SemanticToggle expected) => Assert.AreEqual(expected, app.Find(Role.CheckBox).Node.Toggle);
    }

    [TestMethod]
    public void TheBoxForAll_LeavesWhatTheFilterHides()
    {
        var list = Create();
        list.Checked.Add("Documents");
        list.ItemFilter = static name => name.StartsWith('M');
        using var app = Show(list);
        Assert.AreEqual(SemanticToggle.Off, app.Find(Role.CheckBox).Node.Toggle);
        app.Find(Role.CheckBox).Click();
        AssertChecked(list, "Documents", "Mail", "Music");
        app.Find(Role.CheckBox).Click();
        AssertChecked(list, "Documents");
        list.ItemFilter = static _ => false;
        app.Turn();
        Assert.IsFalse(app.Find(Role.CheckBox).IsEnabled, "There is nothing to check.");
        list.ItemFilter = null;
        app.Turn();
        Assert.AreEqual(SemanticToggle.Mixed, app.Find(Role.CheckBox).Node.Toggle);
    }

    [TestMethod]
    public void AScreenReader_TurnsTheCheck()
    {
        var list = Create();
        using var app = Show(list);
        var row = app.Find(Role.ListItem, "Mail");
        Assert.AreEqual(SemanticToggle.Off, row.Node.Toggle);
        row.Toggle();
        AssertChecked(list, "Mail");
        Assert.AreEqual(SemanticToggle.On, app.Find(Role.ListItem, "Mail").Node.Toggle);
    }

    [TestMethod]
    public void WithoutTheLineForAll_ItIsNotThere()
    {
        var list = Create();
        list.ShowsAll = false;
        using var app = Show(list);
        Assert.IsFalse(app.Exists(Role.CheckBox));
        app.PressKey(Key.Tab);
        Assert.AreSame(list, app.Window.FocusedVisual);
    }

    [TestMethod]
    public void WithLargeTexts_TheRowsKeepTheirRoom()
    {
        // The header would have three lines here, and there would be no room for a row with the mark of the keyboard.
        var list = Create().With(static list => (list.Width, list.Height) = (170, 110));
        using var app = Show(list);
        app.Run(() => app.Window.Use(Theme.Nocturne with { TextScale = 2 }));
        app.PressKey(Key.Tab);
        var row = app.Find(Role.ListItem, "Documents").Bounds;
        Assert.IsTrue(row.Height > 20 && row.Bottom <= list.Bounds.Bottom + .5, $"{row} in {list.Bounds}");
    }

    private static SelectionList<string, string> Create(BindableList<string>? items = null)
        => new(items ?? ["Documents", "Mail", "Music"], static name => name) { Name = "Folders", ShowsAll = true };

    private static void AssertChecked(SelectionList<string, string> list, params string[] expected) => CollectionAssert.AreEquivalent(expected, list.Checked.Keys.ToArray());

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 260, Content = content });
}
