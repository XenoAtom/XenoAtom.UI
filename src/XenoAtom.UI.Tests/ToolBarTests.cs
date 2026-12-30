// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class ToolBarTests
{
    private readonly List<string> _log = [];
    private readonly State<double> _width = new(400);
    private readonly State<bool> _canCut = new(true);
    private readonly TextBox _box = new() { Name = "Text" };

    [TestMethod]
    public void Commands_AreButtonsInGroups()
    {
        var bar = CreateBar();
        using var app = Show(bar);
        Assert.AreEqual("Undo Redo | Cut Copy Paste | Find", GetShown(bar));
        app.Find(Role.Button, "Copy").Click();
        Assert.AreEqual("Copy", string.Join(", ", _log));
        Assert.IsFalse(bar.HasMore);
        _canCut.Value = false;
        app.Turn();
        Assert.IsFalse(app.Find(Role.Button, "Cut").IsEnabled);
    }

    [TestMethod]
    public void Press_LeavesTheKeyboardWhereItIs()
    {
        var bar = CreateBar();
        using var app = Show(bar);
        _box.Focus();
        app.Find(Role.Button, "Copy").Click();
        Assert.IsTrue(_box.IsFocused);
    }

    [TestMethod]
    public void NarrowBar_KeepsWhatIsImportant_AndTheRestIsInAMenu()
    {
        var bar = CreateBar();
        using var app = Show(bar);
        var seen = new List<string>();
        for (var width = 400; width >= 30; width -= 5)
        {
            _width.Value = width;
            app.Turn();
            if (seen is not [.., var last] || last != GetShown(bar))
            {
                seen.Add(GetShown(bar));
            }

            Assert.IsTrue(bar.ItemsPart.Size.Width <= width);
        }

        // Paste is wanted most, and redo and find least. A line stands only between two others.
        Assert.AreEqual("Undo Redo | Cut Copy Paste | Find; Undo Redo | Cut Copy Paste More; Undo | Cut Copy Paste More; Undo | Cut Paste More; Undo | Paste More; Paste More; More", string.Join("; ", seen));
    }

    [TestMethod]
    public void Menu_HasTheCommandsWithoutRoom_InTheirGroups()
    {
        var bar = CreateBar();
        using var app = Show(bar);
        _width.Value = 70;
        app.Turn();
        Assert.IsTrue(bar.HasMore);
        app.Find(Role.Button, "More").Click();
        app.Turn();
        var menu = app.Window.Layers[^1].Content;
        Assert.AreEqual("Undo Redo - Cut Copy - Find", string.Join(' ', GetItems(menu)));
        app.Find(Role.MenuItem, "Find").Click();
        app.Turn();
        Assert.AreEqual("Find", string.Join(", ", _log));
        Assert.IsEmpty(app.Window.Layers);

        // It is made again each time.
        _width.Value = 160;
        app.Turn();
        app.Find(Role.Button, "More").Click();
        app.Turn();
        Assert.DoesNotContain("Undo", GetItems(app.Window.Layers[^1].Content));
    }

    [TestMethod]
    public void Keys_GoThroughTheBar_AndTabLeavesIt()
    {
        var bar = CreateBar();
        using var app = Show(bar);
        app.PressKey(Key.Tab);
        Assert.AreEqual("Undo", app.Window.FocusedVisual?.Name);
        app.PressKey(Key.Right);
        app.PressKey(Key.Right);
        Assert.AreEqual("Cut", app.Window.FocusedVisual?.Name);
        app.PressKey(Key.End);
        Assert.AreEqual("Find", app.Window.FocusedVisual?.Name);
        app.PressKey(Key.Tab);
        Assert.IsTrue(_box.IsFocused);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.AreEqual("Find", app.Window.FocusedVisual?.Name);

        // It has no room any more.
        _width.Value = 160;
        app.Turn();
        app.Turn();
        Assert.AreEqual("More", app.Window.FocusedVisual?.Name);
    }

    [TestMethod]
    public void OtherVisuals_StayLongest()
    {
        var bar = new ToolBar(new Command("One", () => { }) { Importance = CommandImportance.High });
        bar.BeginGroup();
        bar.Add(new TextBox { Name = "Search", Width = 60 });
        using var app = Show(bar);
        _width.Value = 100;
        app.Turn();
        Assert.AreEqual("Search More", GetShown(bar));
    }

    [TestMethod]
    public void Commands_CanShowTheirTexts()
    {
        var bar = new ToolBar();
        bar.Add(new Command("Save", static () => { }) { Icon = Icons.Save }, showsText: true);
        bar.Add(new Command("Send", static () => { }));
        using var app = Show(bar);
        Assert.IsTrue(app.Find(Role.Button, "Save").Bounds.Width > 40);
        Assert.IsTrue(app.Find(Role.Button, "Send").Bounds.Width > 40);
        Assert.ThrowsExactly<ArgumentException>(() => bar.Add(new Command("Send", static () => { }), showsText: false));
    }

    [TestMethod]
    public void Bar_KeepsTheContract() => ControlContract.Verify(static () => new ToolBar([new Command("Save", static () => { }) { Icon = Icons.Save }], [new Command("Find", static () => { }) { Icon = Icons.Search }]));

    [TestMethod]
    public void Bar_LooksLikeTimbre() => StateSheet.Capture(
        static () => new Plate(CreateTools()) { Padding = new InsetsF64(5) },
        new StateSheetOptions { States = [ControlState.Normal, new ControlState("Hovered", static (app, _) => app.Find(Role.Button, "Copy").Hover()), new ControlState("Narrow", static (app, node) => app.Inspector.GetVisual(node.Target)!.Width = 150), ControlState.Disabled] }).Verify();

    private static ToolBar CreateTools()
    {
        var bar = new ToolBar(
            [new Command("Undo", static () => { }) { Icon = Icons.Undo }, new Command("Redo", static () => { }) { Icon = Icons.Redo, CanExecute = static () => false }],
            [new Command("Cut", static () => { }) { Icon = Icons.Cut }, new Command("Copy", static () => { }) { Icon = Icons.Copy }, new Command("Bold", static () => { }) { Icon = Icons.Star, CheckedWhen = static () => true }]);
        bar.BeginGroup();
        bar.Add(new Command("Find", static () => { }) { Icon = Icons.Search }, showsText: true);
        return bar;
    }

    private static string GetShown(ToolBar bar)
    {
        var row = (OverflowRow)bar.ItemsPart;
        return string.Join(' ', row.Children.ToArray().Where(static item => item.IsEffectivelyVisible && item.Size.Width > 0).Select(static item => item is Rule ? "|" : item.Name));
    }

    private static List<string> GetItems(Visual visual)
    {
        var items = new List<string>();
        Visit(visual);
        return items;

        void Visit(Visual around)
        {
            foreach (var child in around.UntrackedChildren)
            {
                if (child is MenuItem item)
                {
                    items.Add(item.Text);
                }
                else if (child is MenuSeparator)
                {
                    items.Add("-");
                }
                else
                {
                    Visit(child);
                }
            }
        }
    }

    private ToolBar CreateBar()
    {
        return new ToolBar(
            [Create("Undo", Icons.Undo), Create("Redo", Icons.Redo, CommandImportance.Low)],
            [new Command("Cut", () => _log.Add("Cut")) { Icon = Icons.Cut, CanExecute = () => _canCut.Value }, Create("Copy", Icons.Copy), Create("Paste", Icons.Paste, CommandImportance.High)],
            [Create("Find", Icons.Search, CommandImportance.Low)]);

        Command Create(string text, IconData icon, CommandImportance importance = CommandImportance.Normal) => new(text, () => _log.Add(text)) { Icon = icon, Importance = importance };
    }

    private TestApplication Show(ToolBar bar) => new(() => new Window("Test") { Width = 500, Height = 300, Content = new VStack(new HStack(bar).Width(() => _width.Value), _box) });
}
