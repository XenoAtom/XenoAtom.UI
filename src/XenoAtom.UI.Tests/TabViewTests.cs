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
public sealed class TabViewTests
{
    private readonly State<double> _width = new(560);
    private readonly List<string> _log = [];

    [TestMethod]
    public void FirstTab_IsOpen_AndAPressOpensAnother()
    {
        var view = CreateView("One", "Two", "Three");
        view.SelectionChanged += (_, e) => _log.Add($"{view.SelectedTab!.Text} {e.IsFromProgram}");
        using var app = Show(view);
        Assert.AreEqual("[One] Two Three", GetShown(view));
        Assert.IsTrue(app.Exists(Role.TextBox, "Text of One"));
        Assert.IsFalse(app.Exists(Role.TextBox, "Text of Two"));

        // It opens when the button goes down.
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = app.Find(Role.Tab, "Two").Bounds.Center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        Assert.AreEqual("One [Two] Three", GetShown(view));
        Assert.AreEqual("Two False", string.Join(", ", _log));
        Assert.IsTrue(app.Find(Role.TextBox, "Text of Two").IsFocused, "Who opens a document wants to write in it.");

        // The app does not hear of what it does itself.
        view.SelectedTab = view.Tabs[2];
        app.Turn();
        Assert.HasCount(1, _log);
        Assert.IsTrue(app.Find(Role.TextBox, "Text of Three").IsFocused, "The keyboard was in the content, and stays in it.");
    }

    [TestMethod]
    public void HiddenTab_KeepsWhatIsInIt_AndNothingRunsThere()
    {
        var value = new State<int>(0);
        var runs = 0;
        var view = new TabView(
            new Tab("One", new VStack(new TextBox { Name = "Name" }, new TextBlock(() => $"{value.Value} {++runs}"))),
            new Tab("Two", new Button("Other")));
        using var app = Show(view);
        app.Find(Role.TextBox, "Name").Focus();
        app.Type("abc");
        app.Find(Role.Tab, "Two").Click();
        var before = runs;
        value.Value++;
        app.Turn();
        Assert.AreEqual(before, runs);
        app.Find(Role.Tab, "One").Click();
        Assert.IsTrue(runs > before);
        app.Type("d");
        Assert.AreEqual("abcd", app.Find(Role.TextBox, "Name").Value, "The caret is where it was.");
    }

    [TestMethod]
    [DataRow(true, 1)]
    [DataRow(false, 2)]
    public void Content_IsMadeWhenItIsNeeded(bool keeps, int expected)
    {
        var made = 0;
        var tab = new Tab("Two", () =>
        {
            made++;
            return new Button("Content");
        }) { KeepsContent = keeps };
        var view = new TabView(new Tab("One", new Button("Other")), tab);
        using var app = Show(view);
        Assert.AreEqual(0, made);
        view.SelectedTab = tab;
        app.Turn();
        Assert.AreEqual(1, made);
        view.SelectedTab = view.Tabs[0];
        app.Turn();
        Assert.AreEqual(keeps, tab.Content is not null);
        view.SelectedTab = tab;
        app.Turn();
        Assert.AreEqual(expected, made);
    }

    /// <summary>What is in a structure comes only while the frame is made, and the keyboard goes there nevertheless.</summary>
    [TestMethod]
    public void Keyboard_GoesIntoContentThatComesLater_OrStaysOnTheTab()
    {
        var view = new TabView(
            new Tab("One", new Button("First")),
            new Tab("Two", () => new If(new State<bool>(true), static () => new TextBox { Name = "Late" })),
            new Tab("Three", new TextBlock("Nothing to do here")));
        using var app = Show(view);
        app.Find(Role.Tab, "Two").Click();
        Assert.IsTrue(app.Find(Role.TextBox, "Late").IsFocused);
        app.Find(Role.Tab, "Three").Click();
        Assert.IsTrue(app.Find(Role.Tab, "Three").IsFocused);
    }

    [TestMethod]
    public void Keys_GoThroughTheTabs()
    {
        var view = CreateView("One", "Two", "Three", "Four");
        view.Tabs[1].IsEnabled = false;
        using var app = Show(view);
        app.PressKey(Key.Tab);
        Assert.IsTrue(view.Tabs[0].IsFocused, "All tabs are one stop.");
        app.PressKey(Key.Right);
        Assert.IsTrue(view.Tabs[2].IsFocused);
        Assert.AreEqual("One Two [Three] Four", GetShown(view));
        app.PressKey(Key.End);
        app.PressKey(Key.Right);
        Assert.IsTrue(view.Tabs[0].IsFocused);
        app.PressKey(Key.Left);
        Assert.IsTrue(view.Tabs[3].IsFocused);
        app.PressKey(Key.Home);
        app.PressKey(Key.Tab);
        Assert.IsTrue(app.Find(Role.TextBox, "Text of One").IsFocused);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.PressKey(Key.Enter);
        Assert.IsTrue(app.Find(Role.TextBox, "Text of One").IsFocused);
    }

    [TestMethod]
    public void CtrlTab_GoesToTheNextTab_FromItsContent()
    {
        var view = CreateView("One", "Two", "Three");
        using var app = Show(view);
        app.Find(Role.TextBox, "Text of One").Focus();
        app.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.IsTrue(app.Find(Role.TextBox, "Text of Two").IsFocused);
        app.PressKey(Key.PageDown, KeyModifiers.Control);
        app.PressKey(Key.PageDown, KeyModifiers.Control);
        Assert.IsTrue(app.Find(Role.TextBox, "Text of One").IsFocused);
        app.PressKey(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.AreEqual("One Two [Three]", GetShown(view));
        CollectionAssert.IsSubsetOf(new[] { "Next tab", "Previous tab", "Close tab" }, app.Window.GetCommands().Select(static command => command.Text).ToArray());
    }

    [TestMethod]
    public void ClosedTab_GivesTheKeyboardToTheNextOne()
    {
        var view = CreateView("One", "Two", "Three");
        foreach (var tab in view.Tabs)
        {
            tab.Closed += (sender, _) => _log.Add(((Tab)sender!).Text);
        }

        using var app = Show(view);
        view.SelectedTab = view.Tabs[1];
        app.Turn();
        app.Find(Role.TextBox, "Text of Two").Focus();
        app.PressKey(Key.W, KeyGesture.Primary(Key.W).GetModifiers(app.Application.KeyboardStyle));
        Assert.AreEqual("One [Three]", GetShown(view));
        Assert.IsTrue(app.Find(Role.TextBox, "Text of Three").IsFocused);

        // On the tab itself the keyboard stays with the tabs.
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.IsTrue(view.Tabs[1].IsFocused);
        app.PressKey(Key.Delete);
        Assert.AreEqual("[One]", GetShown(view));
        Assert.IsTrue(view.Tabs[0].IsFocused);
        app.PressKey(Key.Delete);
        Assert.IsNull(view.SelectedTab);
        Assert.AreEqual("Two, Three, One", string.Join(", ", _log));

        view.Add(new Tab("New", new Button("New")));
        app.Turn();
        Assert.AreEqual("[New]", GetShown(view));
    }

    [TestMethod]
    public void MiddleButtonAndCross_CloseATab()
    {
        var view = CreateView("One", "Two", "Three", "Four");
        view.Tabs[3].CanClose = false;
        using var app = Show(view);
        Click(view.Tabs[1], PointerButton.Middle);
        Assert.AreEqual("[One] Three Four", GetShown(view));
        app.MovePointer(GetCenter(view.Tabs[1].ClosePart));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = GetCenter(view.Tabs[1].ClosePart), Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = GetCenter(view.Tabs[1].ClosePart), Button = PointerButton.Left });
        Assert.AreEqual("[One] Four", GetShown(view), "The cross of a tab does not open it.");
        Click(view.Tabs[1], PointerButton.Middle);
        Assert.AreEqual("[One] Four", GetShown(view));
        view.CanCloseTabs = false;
        app.Turn();
        Assert.IsFalse(app.Exists(Role.Button, "Close tab"));
        view.Tabs[0].RequestClose();
        Assert.AreEqual("[One] Four", GetShown(view));

        void Click(Visual visual, PointerButton button)
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = GetCenter(visual), Button = button, HeldButtons = PointerButtons.Middle });
            app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = GetCenter(visual), Button = button });
        }
    }

    [TestMethod]
    public void TabWithWork_AsksBeforeItCloses()
    {
        var answer = new TaskCompletionSource<bool>();
        var asked = 0;
        var view = CreateView("One", "Two");
        view.Tabs[0].IsChanged = true;
        view.Tabs[0].Closing += async e =>
        {
            asked++;
            e.IsCanceled = !await answer.Task;
        };
        using var app = Show(view);
        Assert.AreEqual("Not saved", app.Find(Role.Tab, "One").Value);
        view.Tabs[0].RequestClose();
        view.Tabs[0].RequestClose();
        Assert.AreEqual(1, asked);
        Assert.AreEqual("[One] Two", GetShown(view));
        answer.SetResult(false);
        app.Turn();
        Assert.AreEqual("[One] Two", GetShown(view));
        answer = new TaskCompletionSource<bool>();
        view.Tabs[0].RequestClose();
        answer.SetResult(true);
        app.WaitUntil(() => view.Tabs.Count == 1);
        Assert.AreEqual("[Two]", GetShown(view));
    }

    /// <summary>The app can have turned it off while somebody thought about the answer.</summary>
    [TestMethod]
    public void ATabThatCannotBeClosedAnyMore_StaysAfterTheAnswer()
    {
        var answer = new TaskCompletionSource();
        var view = CreateView("One", "Two");
        view.Tabs[0].Closing += async _ => await answer.Task;
        using var app = Show(view);
        view.Tabs[0].RequestClose();
        view.CanCloseTabs = false;
        answer.SetResult();
        for (var i = 0; i < 20; i++)
        {
            app.Turn();
            Thread.Sleep(1);
        }

        Assert.AreEqual("[One] Two", GetShown(view));
    }

    /// <summary>The app itself is not asked, also not while a question is open.</summary>
    [TestMethod]
    public void RemovedTab_CanGoToAnotherView_WhileItAsks()
    {
        var answer = new TaskCompletionSource();
        var (one, other) = (CreateView("One", "Two"), new TabView());
        var tab = one.Tabs[0];
        tab.Closing += async _ => await answer.Task;
        tab.Closed += (_, _) => _log.Add("Closed");
        using var app = new TestApplication(() => new Window("Test") { Width = 600, Height = 400, Content = new VStack(one, other) });
        tab.RequestClose();
        Assert.IsTrue(one.Remove(tab));
        Assert.IsFalse(one.Remove(tab));
        other.Add(tab);
        app.Turn();
        answer.SetResult();
        app.Turn();
        Assert.AreEqual("[One]", GetShown(other));
        Assert.AreEqual("[Two]", GetShown(one));
        Assert.IsEmpty(_log);
        Assert.IsTrue(app.Exists(Role.TextBox, "Text of One"));
    }

    /// <summary>No list takes the room that the only tab needs. The list comes when not even a few letters fit.</summary>
    [TestMethod]
    public void TheOnlyTab_GetsNarrower_BeforeAListStandsForIt()
    {
        var view = CreateView("Arrangement of the song.cs");
        using var app = Show(view);
        var width = 300;
        for (; GetShown(view) != "+1"; width -= 5)
        {
            Assert.AreEqual("[Arrangement of the song.cs]", GetShown(view));
            _width.Value = width;
            app.Turn();
        }

        // Neither the button of the list nor the space before it counts.
        Assert.IsLessThan(80, width);
    }

    [TestMethod]
    public void NarrowView_KeepsTheOpenTab_AndTheListHasAll()
    {
        var view = CreateView("Program.cs", "Theme.cs", "Window.cs", "Layout.cs", "Input.cs");
        using var app = Show(view);
        view.SelectedTab = view.Tabs[3];
        _width.Value = 300;
        app.Turn();
        Assert.AreEqual("Program.cs [Layout.cs] +3", GetShown(view));
        app.Find(Role.Button, "All tabs").Click();
        app.Turn();
        var names = app.FindAll(Role.MenuItem).Select(static node => node.Name).ToArray();
        CollectionAssert.AreEqual(new[] { "Program.cs", "Theme.cs", "Window.cs", "Layout.cs", "Input.cs" }, names);
        app.Find(Role.MenuItem, "Input.cs").Click();
        app.Turn();
        Assert.AreEqual("Program.cs [Input.cs] +3", GetShown(view));
        Assert.IsTrue(app.Find(Role.TextBox, "Text of Input.cs").IsFocused);

        // The keys reach also those without room.
        view.SelectedTab!.Focus();
        app.PressKey(Key.Left);
        Assert.AreEqual("Program.cs [Layout.cs] +3", GetShown(view));
        Assert.IsTrue(view.Tabs[3].IsFocused);

        // The open one stays the longest, and gets narrower.
        for (var width = 300; width >= 144; width -= 6)
        {
            _width.Value = width;
            app.Turn();
            Assert.Contains("[Layout.cs]", GetShown(view), $"{width}");
            var more = app.Find(Role.Button, "All tabs").Bounds;
            Assert.IsTrue(more.Left >= app.Find(Role.Tab, "Layout.cs").Bounds.Right && more.Width > 20, $"{width}");
        }

        // When nobody could read it any more, only the list is there, and it takes the keyboard.
        _width.Value = 60;
        app.Turn();
        Assert.AreEqual("+5", GetShown(view));
        Assert.IsTrue(app.Find(Role.Button, "All tabs").IsFocused);
        view.SelectedTab = view.Tabs[0];
        app.Turn();
        Assert.AreEqual("+5", GetShown(view));

        // Nothing in the next one takes the keyboard, and its tab is not there.
        view.Add(new Tab("Empty", new TextBlock("Nothing")));
        app.Turn();
        app.PressKey(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.AreEqual("Empty", view.SelectedTab!.Text);
        Assert.IsTrue(app.Window.IsFocusVisible);
        Assert.IsTrue(app.Find(Role.Button, "All tabs").IsFocused);
        view.SelectedTab = view.Tabs[0];
        _width.Value = 300;
        app.Turn();
        Assert.Contains("[Program.cs]", GetShown(view));
    }

    [TestMethod]
    public void Tab_HasTheWidthOfItsText_AndDoesNotMoveTheOthersWhenItOpens()
    {
        var text = new State<string>("Two");
        var view = CreateView("One", "", "Three");
        view.Tabs[1].Text(text);
        using var app = Show(view);
        var last = GetCenter(view.Tabs[2]);
        view.SelectedTab = view.Tabs[1];
        app.Turn();
        Assert.AreEqual(last, GetCenter(view.Tabs[2]));
        view.SelectedTab = view.Tabs[0];
        app.Turn();
        Assert.AreEqual(last, GetCenter(view.Tabs[2]));

        // The text of a flat tab changes.
        text.Value = "A long name";
        app.Turn();
        Assert.IsGreaterThan(last.X + 20, GetCenter(view.Tabs[2]).X);
        text.Value = "Two";
        app.Turn();
        Assert.AreEqual(last, GetCenter(view.Tabs[2]));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Drag_MovesATab_WithThePointer(bool isRightToLeft)
    {
        var view = CreateView("One", "Two", "Three", "Four");
        using var app = Show(view);
        view.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        app.Turn();
        var (tab, side) = (view.Tabs[0], isRightToLeft ? -1 : 1);
        var start = GetCenter(tab);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = start, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });

        // A hand that shakes moves nothing.
        Move(3);
        Assert.IsFalse(tab.IsDragged);
        Move(30);
        Assert.IsTrue(tab.IsDragged);
        Assert.AreEqual(start.X + (30 * side), GetCenter(tab).X, 1, "It is where the pointer is.");
        Assert.AreEqual("[One] Two Three Four", GetShown(view));

        // More than one move can come before the next frame.
        app.Run(() =>
        {
            for (var way = 30; way <= 100; way++)
            {
                Move(way);
            }
        });
        Assert.AreEqual("Two [One] Three Four", GetShown(view));
        Assert.AreEqual(start.X + (100 * side), GetCenter(tab).X, 1);
        Move(2000);
        Assert.AreEqual("Two Three Four [One]", GetShown(view));
        Move(70);
        Assert.AreEqual("Two [One] Three Four", GetShown(view));
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(start.X + (70 * side), start.Y), Button = PointerButton.Left });
        app.Turn();
        Assert.IsFalse(tab.IsDragged);
        Assert.AreEqual(2, Math.Abs(isRightToLeft ? tab.Position.X + tab.Size.Width - view.Tabs[0].Position.X : tab.Position.X - view.Tabs[0].Position.X - view.Tabs[0].Size.Width), .01);

        void Move(double way) => app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(start.X + (way * side), start.Y), HeldButtons = PointerButtons.Left });
    }

    [TestMethod]
    public void Escape_BringsATabBack()
    {
        var view = CreateView("One", "Two", "Three");
        view.Tabs[0].Content = new TextBlock("No control, so the keyboard is on the tab");
        using var app = Show(view);
        var start = GetCenter(view.Tabs[0]);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = start, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.MovePointer(new PointF64(start.X + 300, start.Y));
        Assert.AreEqual("Two Three [One]", GetShown(view));
        app.PressKey(Key.Escape);
        Assert.AreEqual("[One] Two Three", GetShown(view));
        app.MovePointer(new PointF64(start.X + 200, start.Y));
        Assert.AreEqual("[One] Two Three", GetShown(view));
    }

    [TestMethod]
    public void AppThatDecides_KeepsItsTab()
    {
        var index = new State<int>(0);
        var view = CreateView("One", "Two");
        view.SelectedTab(() => view.Tabs[index.Value]);
        view.SelectionChanged += (_, _) => _log.Add("Changed");
        using var app = Show(view);
        app.Find(Role.Tab, "Two").Click();
        Assert.AreEqual("[One] Two", GetShown(view));
        Assert.IsEmpty(_log, "Nothing has changed.");
        index.Value = 1;
        app.Turn();
        Assert.AreEqual("One [Two]", GetShown(view));
    }

    [TestMethod]
    [DoNotParallelize]
    public void OpeningAndMoving_AllocateNothing()
    {
        var view = CreateView("One", "Two", "Three");
        using var app = Show(view);
        var (one, two) = (GetCenter(view.Tabs[0]), GetCenter(view.Tabs[1]));
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.MovePointer(one);
            app.MovePointer(two);
        }));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = one, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.MovePointer(new PointF64(one.X + 10, one.Y));
        var way = 0;
        Assert.AreEqual(0, app.Allocations(() => app.MovePointer(new PointF64(one.X + 10 + (way++ % 100), one.Y))));
    }

    [TestMethod]
    public void View_KeepsTheContract() => ControlContract.Verify(static () => CreateView("One", "Two", "Three"));

    [TestMethod]
    public void View_LooksLikeTimbre() => StateSheet.Capture(
        static () => new TabView(
            new Tab("Program.cs", new TextBlock("The content of Program.cs")) { Icon = Icons.Code },
            new Tab("Theme.cs", new TextBlock("Theme")) { Icon = Icons.Code, IsChanged = true },
            new Tab("Window.cs", new TextBlock("Window")) { Icon = Icons.Code }) { Width = 400, Height = 90 },
        new StateSheetOptions
        {
            States =
            [
                ControlState.Normal,
                new ControlState("Second", static (app, node) => ((TabView)app.Inspector.GetVisual(node.Target)!).SelectedTab = ((TabView)app.Inspector.GetVisual(node.Target)!).Tabs[1]),
                new ControlState("Hovered", static (app, _) => app.Find(Role.Tab, "Theme.cs").Hover()),
                new ControlState("Focused", static (app, _) => app.PressKey(Key.Tab)),
                new ControlState("Narrow", static (app, node) => app.Inspector.GetVisual(node.Target)!.Width = 230),
                ControlState.Disabled,
            ],
        }).Verify();

    private static TabView CreateView(params string[] names)
    {
        var view = new TabView();
        foreach (var name in names)
        {
            view.Add(new Tab(name, new TextBox { Name = $"Text of {name}" }));
        }

        return view;
    }

    private static PointF64 GetCenter(Visual visual) => new RectF64(visual.GetPositionInWindow(), visual.Size).Center;

    private static string GetShown(TabView view)
    {
        var row = (OverflowRow)view.TabsPart;
        return string.Join(' ', row.Children.ToArray().Where(static item => item.IsEffectivelyVisible && item.Size.Width > 0).Select(static item => item is Tab tab ? tab.IsSelected ? $"[{tab.Text}]" : tab.Text : $"+{((OverflowRow)item.Parent!).LeftOutCount}"));
    }

    private TestApplication Show(TabView view) => new(() => new Window("Test") { Width = 600, Height = 400, Content = new VStack(view.Width(() => _width.Value), new Button("After")) });
}
