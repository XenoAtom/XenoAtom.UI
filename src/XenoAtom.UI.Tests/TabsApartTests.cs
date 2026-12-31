// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Tabs in a title bar, whose content is in the window, with a button for one more and a color for each.</summary>
[TestClass]
public sealed class TabsApartTests
{
    private int _opened;

    [TestMethod]
    public void Tabs_AreInTheTitleBar_AndTheirKeysWorkInTheWholeWindow()
    {
        var view = CreateView();
        using var app = new TestApplication(() => CreateWindow(view));
        Assert.AreEqual("[One] Two Three", GetShown(view));
        var tab = app.Find(Role.Tab, "One").Bounds;
        Assert.AreEqual(view.ContentPart.GetPositionInWindow().Y, tab.Bottom, "An open tab stands on what is below it.");

        // The keyboard is in the content, and also beside it.
        app.Find(Role.TextBox, "Text of One").Focus();
        app.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.IsTrue(app.Find(Role.TextBox, "Text of Two").IsFocused);
        app.PressKey(Key.PageDown, KeyModifiers.Control);
        Assert.IsTrue(app.Find(Role.TextBox, "Text of Three").IsFocused);
        app.Find(Role.Button, "Beside").Focus();
        app.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.AreEqual("[One] Two Three", GetShown(view));
        app.PressKey(Key.W, KeyModifiers.Control);
        Assert.AreEqual("[Two] Three", GetShown(view));

        // The keys go with the tabs.
        app.Run(() => app.Window.TitleBar = null);
        app.PressKey(Key.W, KeyModifiers.Control);
        Assert.AreEqual(2, view.Tabs.Count);
        Assert.IsEmpty(app.Window.Commands);
    }

    [TestMethod]
    public void Keys_GoToTheTabsWithTheKeyboard_WhenThereAreSeveral()
    {
        var (left, right, beside) = (CreateTabs("One", "Two", "Three"), CreateTabs("Four", "Five", "Six"), new Button("Beside"));
        using var app = new TestApplication(() => new Window("Test")
        {
            Width = 900,
            Height = 400,
            TitleBar = new TitleBar { Content = new HStack(left.Width(400), right.Width(400)) },
            Content = new EdgeLayout().Bottom(beside).Center(new Splitter(left.ContentPart, right.ContentPart)),
        });

        // From the content.
        app.Find(Role.TextBox, "Text of Four").Focus();
        app.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.AreEqual("[One] Two Three | Four [Five] Six", GetAll());
        Assert.IsTrue(app.Find(Role.TextBox, "Text of Five").IsFocused);
        app.PressKey(Key.W, KeyModifiers.Control);
        Assert.AreEqual("[One] Two Three | Four [Six]", GetAll());

        // From somewhere else they are for those in which somebody has worked last.
        app.Find(Role.Button, "Beside").Focus();
        app.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.AreEqual("[One] Two Three | [Four] Six", GetAll());
        app.Find(Role.TextBox, "Text of One").Focus();
        app.Find(Role.Button, "Beside").Focus();
        app.PressKey(Key.W, KeyModifiers.Control);
        Assert.AreEqual("[Two] Three | [Four] Six", GetAll());

        // Those that stay have the keys after the others have gone.
        app.Run(() => ((HStack)left.Parent!).Remove(left));
        app.PressKey(Key.W, KeyModifiers.Control);
        Assert.AreEqual("[Two] Three | [Six]", GetAll());
        app.Run(() => app.Window.TitleBar = null);
        Assert.IsEmpty(app.Window.Commands);

        string GetAll() => $"{GetTabs(left)} | {GetTabs(right)}";
        static string GetTabs(TabView view) => string.Join(' ', view.Tabs.Select(static tab => tab.IsSelected ? $"[{tab.Text}]" : tab.Text));
    }

    [TestMethod]
    public void Keys_LeaveTabsAlone_ThatNobodySees()
    {
        var (left, right, beside) = (CreateTabs("One", "Two"), CreateTabs("Three", "Four"), new Button("Beside"));
        using var app = new TestApplication(() => new Window("Test")
        {
            Width = 900,
            Height = 400,
            TitleBar = new TitleBar { Content = new HStack(left.Width(400), right.Width(400)) },
            Content = new EdgeLayout().Bottom(beside).Center(new Splitter(left.ContentPart, right.ContentPart)),
        });
        app.Find(Role.TextBox, "Text of Three").Focus();
        app.Find(Role.Button, "Beside").Focus();
        app.Run(() => right.IsVisible = false);
        app.PressKey(Key.W, KeyModifiers.Control);
        Assert.AreEqual((1, 2), (left.Tabs.Count, right.Tabs.Count));

        // When they are there again, they are still the last ones in which somebody has worked.
        app.Run(() => right.IsVisible = true);
        app.PressKey(Key.W, KeyModifiers.Control);
        Assert.AreEqual((1, 1), (left.Tabs.Count, right.Tabs.Count));
    }

    [TestMethod]
    public void TabsInATab_LeaveTheKeysToTheOnesAround()
    {
        var inner = new TabView(new Tab("A", new TextBox { Name = "Text of A" }), new Tab("B", new TextBox { Name = "Text of B" })) { HasKeys = false };
        var view = new TabView(new Tab("One", inner), new Tab("Two", new TextBlock("Two")), new Tab("Three", new TextBlock("Three")));
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 300, Content = view });
        app.Find(Role.TextBox, "Text of A").Focus();
        app.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.AreEqual("One [Two] Three", GetShown(view));
        app.PressKey(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);
        app.Find(Role.TextBox, "Text of A").Focus();
        app.PressKey(Key.PageDown, KeyModifiers.Control);
        Assert.AreEqual("One [Two] Three", GetShown(view));
        app.PressKey(Key.PageUp, KeyModifiers.Control);
        app.Find(Role.TextBox, "Text of A").Focus();
        app.PressKey(Key.W, KeyModifiers.Control);
        Assert.AreEqual("[Two] Three", GetShown(view));
        Assert.AreEqual(2, inner.Tabs.Count);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void NewTabButton_StandsBehindTheLastTab_AndKeepsItsRoom(bool isApart)
    {
        var view = CreateView(isApart);
        using var app = new TestApplication(() => CreateWindow(view));
        var button = app.Find(Role.Button, "New tab");
        Assert.AreEqual(app.Find(Role.Tab, "Three").Bounds.Right + 2, button.Bounds.Left);
        app.Find(Role.TextBox, "Text of One").Focus();
        button.Click();
        Assert.AreEqual(1, _opened);
        Assert.IsTrue(app.Find(Role.TextBox, "Text of One").IsFocused, "The button of a bar leaves the keyboard where it is.");

        for (var width = 400; width >= 60; width -= 20)
        {
            app.Run(() => view.Width = width);
            var place = app.Find(Role.Button, "New tab").Bounds;
            Assert.IsTrue(place.Width >= 24 && place.Right <= view.GetPositionInWindow().X + width + .01, $"{width}: {place}");
            foreach (var tab in view.Tabs)
            {
                Assert.IsTrue(!tab.IsEffectivelyVisible || new RectF64(tab.GetPositionInWindow(), tab.Size).Right <= place.Left, $"{width}");
            }
        }

        // Without a tab it is still there.
        app.Run(() =>
        {
            foreach (var tab in view.Tabs.ToArray())
            {
                view.Remove(tab);
            }

            view.Width = 400;
        });
        Assert.IsGreaterThan(20, app.Find(Role.Button, "New tab").Bounds.Height);
        app.Run(() => view.NewTabCommand = null);
        Assert.IsFalse(app.Exists(Role.Button, "New tab"));
        Assert.IsNull(view.NewTabPart);
        Assert.ThrowsExactly<ArgumentException>(() => app.Run(() => view.NewTabCommand = new Command("Without an icon", static () => { })));
    }

    [TestMethod]
    public void Mark_IsInThePlaceOfTheIcon()
    {
        var tab = new Tab("One", new TextBlock("Content")) { Icon = Icons.Code };
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new TabView(tab) });
        var icon = ((HStack)tab.LabelPart).Children[0];
        Assert.IsTrue(icon.IsVisible);
        var mark = new Icon(Icons.Folder) { Width = 20 };
        app.Run(() => tab.Mark = mark);
        Assert.IsFalse(icon.IsVisible);
        Assert.IsTrue(mark.IsEffectivelyVisible && mark.GetPositionInWindow().X < app.Find(Role.Tab, "One").Bounds.Center.X);
        app.Run(() => tab.Mark = null);
        Assert.IsTrue(icon.IsVisible);
        Assert.IsNull(mark.Parent);
    }

    [TestMethod]
    public void Tint_LeavesEachTextReadable()
    {
        ThemeColor[] colors = [ThemeColor.Chart1, ThemeColor.Chart2, ThemeColor.Chart3, ThemeColor.Chart4, ThemeColor.Chart5, ThemeColor.Chart6, ThemeColor.Accent, Colors.White, Colors.Black, Colors.Yellow, Colors.Blue];
        foreach (var theme in (Theme[])[Theme.Nocturne, Theme.Aubade, Theme.Marcato, Theme.Nocturne.WithAccent(Colors.Yellow), Theme.Aubade.WithAccent(Colors.Lime)])
        {
            foreach (var color in colors)
            {
                var tint = theme.GetTint(color);
                foreach (var ink in (ThemeColor[])[ThemeColor.Ink, ThemeColor.InkSoft, ThemeColor.InkFaint])
                {
                    Assert.IsGreaterThanOrEqualTo(4.5, ThemeColors.GetContrast(theme[ink], tint), $"{theme.Name} {color} {ink}");
                }
            }
        }

        Assert.AreEqual(Theme.Marcato[ThemeColor.Plate], Theme.Marcato.GetTint(ThemeColor.Chart2));
        Assert.AreNotEqual(Theme.Nocturne[ThemeColor.Plate], Theme.Nocturne.GetTint(ThemeColor.Chart2));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void View_KeepsTheContract(bool isApart) => ControlContract.Verify(() => CreateView(isApart));

    [TestMethod]
    public void Tabs_LookLikeTimbre() => StateSheet.Capture(
        () =>
        {
            var view = CreateView();
            view.Width = 400;
            return view;
        },
        new StateSheetOptions
        {
            States =
            [
                ControlState.Normal,
                new ControlState("Second", static (app, node) => ((TabView)app.Inspector.GetVisual(node.Target)!).SelectedTab = ((TabView)app.Inspector.GetVisual(node.Target)!).Tabs[1]),
                new ControlState("Hovered", static (app, _) => app.Find(Role.Button, "New tab").Hover()),
                new ControlState("Focused", static (app, _) => app.PressKey(Key.Tab)),
                new ControlState("Narrow", static (app, node) => app.Inspector.GetVisual(node.Target)!.Width = 200),
                ControlState.Disabled,
            ],
        }).Verify();

    [TestMethod]
    public void TheContent_FillsTheWindow_AsThatOfTabsWithTheirContentDoes()
    {
        var view = new TabView { HasContentApart = true };
        var page = new ZStack(new TextBlock("Small"));
        view.Add(new Tab("One", page));
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, TitleBar = new TitleBar { Content = view }, Content = view.ContentPart });
        var place = new RectF64(view.ContentPart.GetPositionInWindow(), view.ContentPart.Size);
        Assert.IsGreaterThan(20, place.Top, "It is below the title.");
        Assert.AreEqual(new RectF64(0, place.Top, 300, 200), place);
        Assert.AreEqual(place.Size, page.Size);
    }

    private TabView CreateView(bool isApart = true)
    {
        var view = new TabView { HasContentApart = isApart, NewTabCommand = new Command("New tab", () => _opened++) { Icon = Icons.Plus } };
        (string Name, ThemeColor Color)[] tabs = [("One", ThemeColor.Chart5), ("Two", ThemeColor.Chart2), ("Three", ThemeColor.Chart6)];
        foreach (var (name, color) in tabs)
        {
            view.Add(new Tab(name, new TextBox { Name = $"Text of {name}" }) { Mark = new Icon(Icons.Folder) { Color = color }, Tint = color });
        }

        return view;
    }

    private static TabView CreateTabs(params ReadOnlySpan<string> names)
    {
        var view = new TabView { HasContentApart = true };
        foreach (var name in names)
        {
            view.Add(new Tab(name, new TextBox { Name = $"Text of {name}" }));
        }

        return view;
    }

    private static Window CreateWindow(TabView view) => view.HasContentApart
        ? new Window("Test") { Width = 700, Height = 400, TitleBar = new TitleBar { Content = view }, Content = new EdgeLayout().Bottom(new Button("Beside")).Center(view.ContentPart) }
        : new Window("Test") { Width = 700, Height = 400, Content = new VStack(view) };

    private static string GetShown(TabView view) => string.Join(' ', view.Tabs.Where(static tab => tab.IsEffectivelyVisible).Select(static tab => tab.IsSelected ? $"[{tab.Text}]" : tab.Text));
}
