// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Docking without a pointer.</summary>
[TestClass]
public sealed class DockKeysTests
{
    [TestMethod]
    public void ControlTab_GoesBackAndForthBetweenTheLastTwo()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Click(ide.Content("a.cs"));
        ide.Click(ide.Content("files"));
        Switch(1);
        Assert.IsTrue(ide.Content("a.cs").IsFocused);
        Switch(1);
        Assert.IsTrue(ide.Content("files").IsFocused);
        Switch(2);
        Assert.IsFalse(ide.Content("a.cs").IsFocused);
        Assert.IsFalse(ide.Content("files").IsFocused);

        void Switch(int count)
        {
            ide.App.HoldKeys(KeyModifiers.Control);
            ide.HoldControl(isDown: true);
            for (var i = 0; i < count; i++)
            {
                ide.App.PressKey(Key.Tab, KeyModifiers.Control);
            }

            Assert.HasCount(1, ide.App.FindAll(Role.List, UIStrings.English.SwitchPane));
            ide.App.HoldKeys(KeyModifiers.None);
            ide.HoldControl(isDown: false);
            Assert.IsEmpty(ide.App.FindAll(Role.List, UIStrings.English.SwitchPane));
        }
    }

    /// <summary>The keyboard stays in a pane that is scrolled away, and the list that gets it is seen.</summary>
    [TestMethod]
    [DataRow(0, false)]
    [DataRow(250, false)]
    [DataRow(250, true)]
    [DataRow(900, false)]
    [DataRow(900, true)]
    public void ControlTab_ShowsItsListInTheWindow_AlsoWhenThePanesAreScrolledAway(int offset, bool isRightToLeft)
    {
        var contents = new Dictionary<string, Button>();
        ScrollViewer viewer = null!;
        using var app = new TestApplication(() => new Window("Test")
        {
            Width = 600,
            Height = 400,
            FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Content = viewer = new ScrollViewer(new VStack(
                new DockView(key => new DockPane(key.Name, () => contents[key.Name] = new Button(key.Name)) { IsDocument = true }) { Height = 300, Layout = new DockLayout(new DockGroup("a", "b", "c")) },
                new Button("Far below") { Height = 1500 })),
        });
        app.Turn();
        app.Run(() => contents["a"].Focus());
        app.Run(() => viewer.Offset = new PointF64(0, offset));
        app.PressKey(Key.Tab, KeyModifiers.Control);
        var list = app.Find(Role.List, UIStrings.English.SwitchPane);
        Assert.IsTrue(list.IsFocused);
        Assert.AreEqual(list.Bounds, RectF64.Intersect(list.Bounds, new RectF64(0, 0, 600, 400)));
        Assert.AreEqual(new PointF64(0, offset), viewer.Offset, "The list has not scrolled the page.");
        app.PressKey(Key.Enter);
        Assert.IsTrue(contents["b"].IsFocused);
        Assert.IsTrue(app.Find(Role.Button, "b").IsVisible);
    }

    [TestMethod]
    public void Arrows_MoveAPane_AndSayWhere()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Click(ide.Content("outline"));
        var before = ide.Dock.Layout;
        Begin();
        ide.App.PressKey(Key.Right);
        ide.App.PressKey(Key.Escape);
        Assert.AreEqual(before, ide.Dock.Layout);
        Assert.IsTrue(ide.Content("outline").IsFocused);

        Begin();
        for (var i = 0; i < 6; i++)
        {
            ide.App.PressKey(Key.Right);
        }

        ide.App.PressKey(Key.Enter);
        Assert.AreEqual(DockSide.Right, ide.Dock.Layout.SideOf("outline"), "The last place on the way is the edge of the window.");
        Assert.IsTrue(ide.Content("outline").IsFocused);
        ide.Dock.Undo();
        ide.App.Turn();
        Assert.AreEqual(before[DockSide.Left], ide.Dock.Layout[DockSide.Left]);

        void Begin() => ide.App.Run(() => ide.Dock.Commands.First(command => command.Text == UIStrings.English.MoveWithKeys).Execute(ide.Dock));
    }

    [TestMethod]
    public void ShiftEscape_FoldsTheTool_AndTheDocumentGetsTheKeyboard()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Click(ide.Content("a.cs"));
        ide.Click(ide.Content("files"));
        ide.App.PressKey(Key.Escape, KeyModifiers.Shift);
        Assert.IsTrue(ide.Dock.Layout.GroupOf("files")!.IsFolded);
        Assert.IsTrue(ide.Content("a.cs").IsFocused);
    }

    [TestMethod]
    public void F6_GoesFromGroupToGroup()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Click(ide.Content("a.cs"));
        var seen = new HashSet<string>();
        for (var i = 0; i < 4; i++)
        {
            ide.App.PressKey(Key.F6);
            seen.Add(ide.Dock.ActivePane!.Title);
        }

        CollectionAssert.AreEquivalent(new[] { "a.cs", "files", "outline", "output" }, seen.ToArray());
    }
}
