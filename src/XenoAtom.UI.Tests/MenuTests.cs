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

/// <summary>Menus, each time in the window of the owner and in windows of their own.</summary>
[TestClass]
public sealed class MenuTests
{
    private readonly List<string> _log = [];
    private readonly Button _button = new("File");
    private readonly VStack _place = new();
    private Menu _menu;

    public MenuTests()
    {
        _menu = CreateMenu();
        _button.Click(() => _menu.Open(_button));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Keyboard_GoesThroughMenusAndBack(bool hasWindows)
    {
        using var app = Show(hasWindows);
        _button.Focus();
        app.PressKey(Key.Enter);
        Assert.AreEqual("New", GetChosen(app), "A key has opened it.");
        app.PressKey(Key.Down);
        Assert.AreEqual("Recent", GetChosen(app));
        app.PressKey(Key.Down);
        Assert.AreEqual("Quit", GetChosen(app), "The one that is off is left out.");
        app.PressKey(Key.Down);
        Assert.AreEqual("New", GetChosen(app));
        app.PressKey(Key.Up);
        Assert.AreEqual("Quit", GetChosen(app));
        app.PressKey(Key.Home);
        app.PressKey(Key.Right);
        Assert.AreEqual("New", GetChosen(app), "It has no menu.");
        app.Type("r");
        Assert.AreEqual("Recent", GetChosen(app));
        app.PressKey(Key.Right);
        app.Turn();
        Assert.AreEqual("One", GetChosen(app));
        Assert.AreEqual(hasWindows ? 2 : 0, CountWindows(app));
        app.PressKey(Key.Left);
        Assert.AreEqual("Recent", GetChosen(app));
        app.PressKey(Key.Enter);
        app.PressKey(Key.End);
        Assert.AreEqual("More", GetChosen(app));
        app.PressKey(Key.Right);
        app.PressKey(Key.Escape);
        Assert.AreEqual("More", GetChosen(app), "Escape closes one of them.");
        app.PressKey(Key.Right);
        Assert.HasCount(3, app.Window.Layers);
        app.PressKey(Key.Enter);
        Assert.AreEqual("three", string.Join(", ", _log));
        Assert.IsFalse(_menu.IsOpen);
        Assert.IsEmpty(app.Window.Layers);
        Assert.IsTrue(_button.IsFocused);
        app.Turn();
        Assert.AreEqual(0, CountWindows(app));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Pointer_GoesThroughMenus(bool hasWindows)
    {
        using var app = Show(hasWindows);
        app.Find(Role.Button, "File").Click();
        app.Turn();
        Assert.IsTrue(_menu.IsFocused, "The pointer has opened it, so nothing is chosen.");
        app.Find(Role.MenuItem, "Recent").Hover();
        Assert.AreEqual("Recent", GetChosen(app));
        Assert.HasCount(1, app.Window.Layers);
        app.Advance(TimeSpan.FromMilliseconds(260));
        app.Turn();
        Assert.HasCount(2, app.Window.Layers);
        Assert.AreEqual("Recent", GetChosen(app), "The keyboard stays until the pointer is there.");
        app.Find(Role.MenuItem, "Two").Hover();
        Assert.AreEqual("Two", GetChosen(app));
        app.Find(Role.MenuItem, "More").Click();
        app.Turn();
        Assert.HasCount(3, app.Window.Layers);
        app.Find(Role.MenuItem, "Three").Click();
        Assert.AreEqual("three", string.Join(", ", _log));
        Assert.IsEmpty(app.Window.Layers);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PointerThatRestsBelowTheMenu_LeavesTheChoiceToTheKeyboard(bool hasWindows)
    {
        using var app = Show(hasWindows);
        _button.Focus();
        app.PressKey(Key.Enter);
        app.PressKey(Key.End);

        // Another popup has just closed below the pointer, so the window did not know where it is.
        var recent = GetCenter(app, "Recent");
        app.MovePointer(recent);
        Assert.AreEqual("Quit", GetChosen(app));
        app.MovePointer(new PointF64(recent.X + 1, recent.Y));
        Assert.AreEqual("Recent", GetChosen(app), "Now somebody moves it.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PressOnTheOwner_ClosesTheMenu_AndDoesNotOpenItAgain(bool hasWindows)
    {
        using var app = Show(hasWindows);
        app.Find(Role.Button, "File").Click();
        app.Turn();
        Assert.IsTrue(_menu.IsOpen);
        var place = _button.GetPositionInWindow();
        Click(app, new PointF64(place.X + 3, place.Y + 3));
        Assert.IsFalse(_menu.IsOpen);
        Assert.IsFalse(_button.IsPressed);
        app.Find(Role.Button, "File").Click();
        Assert.IsTrue(_menu.IsOpen);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PressInTheOuterMenu_IsAChoice(bool hasWindows)
    {
        using var app = Show(hasWindows);
        app.Find(Role.Button, "File").Click();
        app.Turn();
        var recent = app.Find(Role.MenuItem, "Recent");
        recent.Click();
        app.Turn();
        Assert.HasCount(2, app.Window.Layers);
        recent.Click();
        Assert.HasCount(2, app.Window.Layers, "A press does not close what it has opened.");
        app.Find(Role.MenuItem, "New").Click();
        Assert.AreEqual("new", string.Join(", ", _log));
        Assert.IsEmpty(app.Window.Layers);
    }

    [TestMethod]
    [DataRow(FlowDirection.LeftToRight)]
    [DataRow(FlowDirection.RightToLeft)]
    public void PointerOnItsWayToTheSubmenu_DoesNotCloseIt(FlowDirection direction)
    {
        using var app = Show(hasWindows: false);
        app.Window.FlowDirection = direction;
        app.Turn();
        app.Find(Role.Button, "File").Click();
        app.Turn();
        app.Find(Role.MenuItem, "Recent").Click();
        app.Turn();
        var (from, quit, more) = (GetCenter(app, "Recent"), GetCenter(app, "Quit"), GetCenter(app, "More"));
        Assert.AreEqual(direction == FlowDirection.LeftToRight, more.X > from.X);

        // The way from the item to the last one of the submenu crosses another item.
        var to = new PointF64(quit.X + (more.X > from.X ? 30 : -30), quit.Y - 10);
        app.MovePointer(new PointF64((from.X + to.X) / 2, (from.Y + to.Y) / 2));
        app.MovePointer(to);
        Assert.HasCount(2, app.Window.Layers);
        Assert.AreEqual("Recent", GetChosen(app));
        app.MovePointer(more);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual("More", GetChosen(app));
    }

    [TestMethod]
    public void PointerThatStaysOnItsWay_ChoosesWhatIsThere()
    {
        using var app = Show(hasWindows: false);
        app.Find(Role.Button, "File").Click();
        app.Turn();
        app.Find(Role.MenuItem, "Recent").Click();
        app.Turn();
        var quit = GetCenter(app, "Quit");
        app.MovePointer(new PointF64(GetCenter(app, "Recent").X + 25, quit.Y - 9));
        Assert.HasCount(2, app.Window.Layers);
        app.Advance(TimeSpan.FromMilliseconds(260));
        Assert.AreEqual("Quit", GetChosen(app));
        Assert.HasCount(1, app.Window.Layers);

        // Straight down is not on the way.
        app.Find(Role.MenuItem, "Recent").Click();
        app.MovePointer(new PointF64(GetCenter(app, "Recent").X, quit.Y));
        Assert.AreEqual("Quit", GetChosen(app));
    }

    [TestMethod]
    public void OwnerWithAMenu_GetsNoKey()
    {
        using var app = Show(hasWindows: false);
        app.Window.Commands.Add(new Command("Save", () => _log.Add("save")) { Gesture = KeyGesture.Primary(Key.S) });
        app.Application.Commands.Add(new Command("Help", () => _log.Add("help")) { Gesture = new KeyGesture(Key.F1) });
        _button.Focus();
        app.PressKey(Key.Enter);
        app.PressKey(Key.S, KeyModifiers.Control);
        app.PressKey(Key.F1);
        app.PressKey(Key.Tab);
        app.PressKey(Key.F6);
        Assert.AreEqual("New", GetChosen(app));
        Assert.IsEmpty(_log);
        Assert.IsEmpty(app.Window.GetCommands());
        app.PressKey(Key.Escape);
        Assert.HasCount(2, app.Window.GetCommands());
        app.PressKey(Key.S, KeyModifiers.Control);
        Assert.AreEqual("save", string.Join(", ", _log));
    }

    [TestMethod]
    public void KeyThatStaysDown_ChoosesNothingInTheNewMenu()
    {
        using var app = Show(hasWindows: false);
        _button.Focus();
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter });
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, IsRepeat = true });
        Assert.AreEqual("New", GetChosen(app));
        Assert.IsEmpty(_log);
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Enter });
        app.PressKey(Key.Space);
        Assert.AreEqual("new", string.Join(", ", _log));
        Assert.IsFalse(_menu.IsOpen, "The button has not got the end of the key.");
    }

    [TestMethod]
    public void Choice_IsAnActOfWhoHasMadeIt()
    {
        SeenWatch? seen = null;
        _menu = new Menu(new MenuItem(new Command("Allow", context => _log.Add($"{(seen!.IsAnsweredByPerson(TimeSpan.Zero) ? "person" : "program")} {context.IsFromProgram} {ReferenceEquals(context.Source, _button)}"))));
        using var app = Show(hasWindows: false);
        app.Activate();
        seen = app.Window.WatchSeen();
        foreach (var isFromProgram in new[] { false, true })
        {
            _button.Focus();
            foreach (var key in new[] { Key.Enter, Key.Enter })
            {
                // A person needs time to read what is there now.
                app.Turn();
                app.Advance(TimeSpan.FromSeconds(1));
                app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = key, IsFromProgram = isFromProgram });
                app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = key, IsFromProgram = isFromProgram });
            }
        }

        app.Find(Role.Button, "File").Press();
        app.Find(Role.MenuItem, "Allow").Press();
        Assert.AreEqual("person False True, program True True, program True True", string.Join(", ", _log));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ContextMenu_StandsAtThePointer_OrAtTheVisualWithAKey(bool isKey)
    {
        var list = new Button("List") { Width = 150, Height = 60 };
        var menu = CreateMenu();
        list.ContextMenu(menu);
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 300, Content = new VStack(new Probe(10, 20), list) });
        list.Focus();
        if (isKey)
        {
            app.PressKey(Key.F10, KeyModifiers.Shift);
        }
        else
        {
            RightClick(app, new PointF64(70, 50));
        }

        app.Turn();
        Assert.IsTrue(menu.IsOpen);
        Assert.AreEqual(isKey ? new PointF64(0, 84) : new PointF64(70, 51), menu.GetPositionInWindow());
        app.PressKey(Key.Enter);
        Assert.AreEqual(isKey, _log is ["new"]);
        app.PressKey(Key.Escape);
        Assert.IsTrue(list.IsFocused);
    }

    [TestMethod]
    public void ContextMenu_CanBeMadeEachTime_AndTheVisualAroundIsAskedWithoutOne()
    {
        var hasOwn = true;
        var inner = new Button("Inner").ContextMenu(() => hasOwn ? new Menu(new MenuItem("Own", () => _log.Add("own"))) : null);
        var outer = new VStack(inner) { Padding = new InsetsF64(20) }.ContextMenu(() => new Menu(new MenuItem("Outer", () => _log.Add("outer"))));
        using var app = TestApplication.Show(outer);
        app.Find(Role.Button, "Inner").RightClick();
        app.Find(Role.MenuItem, "Own").Click();
        hasOwn = false;
        app.Find(Role.Button, "Inner").RightClick();
        app.Find(Role.MenuItem, "Outer").Click();
        Assert.AreEqual("own, outer", string.Join(", ", _log));
        Assert.AreNotEqual(SemanticActions.None, app.Find(Role.Button, "Inner").Node.Actions & SemanticActions.ShowMenu);
    }

    [TestMethod]
    public void Items_FollowTheirCommands_AndStructures()
    {
        var (isOn, canRun, files) = (new State<bool>(false), new State<bool>(true), new BindableList<string>());
        var grid = new Command("Grid", () => isOn.Value = !isOn.Peek()) { CheckedWhen = () => isOn.Value, CanExecute = () => canRun.Value, Gesture = KeyGesture.Primary(Key.G), Description = "Shows the grid" };
        _menu = new Menu(new MenuItem(grid), new MenuSeparator(), new ForEach<string, string>(files, static file => file, file => new MenuItem(file.Value, () => _log.Add(file.Value))));
        using var app = Show(hasWindows: false);
        _button.Focus();
        files.Add("a.txt");
        app.PressKey(Key.Enter);
        app.Turn();
        var item = app.Find(Role.MenuItem, "Grid");
        Assert.IsFalse(item.IsChecked);
        Assert.AreEqual("Shows the grid", item.Help);
        Assert.IsTrue(_menu.HasMarks);
        app.PressKey(Key.Enter);
        Assert.IsTrue(isOn.Value);
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.IsTrue(item.IsChecked);
        files.Add("b.txt");
        app.Turn();
        app.Type("b");
        Assert.AreEqual("b.txt", GetChosen(app));
        canRun.Value = false;
        app.Turn();
        app.PressKey(Key.Home);
        Assert.AreEqual("a.txt", GetChosen(app));
        files.Remove("a.txt");
        app.Turn();
        Assert.AreEqual("b.txt", GetChosen(app));
        app.PressKey(Key.Enter);
        Assert.AreEqual("b.txt", string.Join(", ", _log));
    }

    [TestMethod]
    [DataRow("goes", false)]
    [DataRow("goes", true)]
    [DataRow("hidden", false)]
    [DataRow("closes", true)]
    [DataRow("sleeps", true)]
    public void OwnerThatGoes_ClosesTheMenus(string how, bool hasWindows)
    {
        using var app = Show(hasWindows);
        var closed = 0;
        _menu.Closed += (_, _) => closed++;
        _button.Focus();
        app.PressKey(Key.Enter);
        app.Type("r");
        app.PressKey(Key.Right);
        Assert.HasCount(2, app.Window.Layers);
        switch (how)
        {
            case "goes":
                _place.Remove(_button);
                break;
            case "hidden":
                _button.IsVisible = false;
                break;
            case "closes":
                app.Window.Close();
                break;
            case "sleeps":
                app.Activate();
                app.ChangeState(WindowState.None);
                break;
        }

        app.Turn();
        Assert.IsFalse(_menu.IsOpen);
        Assert.AreEqual(1, closed);
        if (how == "goes")
        {
            // It opens at another one, with nothing left from before.
            _place.Add(_button);
            app.Turn();
            _button.Focus();
            app.PressKey(Key.Enter);
            Assert.HasCount(1, app.Window.Layers);
            Assert.AreEqual("New", GetChosen(app));
        }
    }

    [TestMethod]
    public void CommandThatThrows_LeavesNoMenu()
    {
        _menu = new Menu(new MenuItem("Bad", static () => throw new InvalidOperationException("bad")), new MenuItem("Good", () => _log.Add("good")));
        using var app = Show(hasWindows: false);
        app.Find(Role.Button, "File").Click();
        app.Turn();
        var item = GetCenter(app, "Bad");
        Assert.ThrowsExactly<InvalidOperationException>(() => Click(app, item));
        Assert.IsFalse(_menu.IsOpen);
        app.Find(Role.Button, "File").Click();
        app.Turn();
        app.Find(Role.MenuItem, "Good").Click();
        Assert.AreEqual("good", string.Join(", ", _log));
    }

    [TestMethod]
    public void LongMenu_ScrollsToTheChosenItem()
    {
        _menu = new Menu([.. Enumerable.Range(1, 40).Select(index => (Visual)new MenuItem($"Item {index}", () => _log.Add($"{index}")))]);
        using var app = Show(hasWindows: false, PlatformFeatures.None);
        _button.Focus();
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.IsLessThanOrEqualTo(app.Window.Size.Height, _menu.GetPositionInWindow().Y + _menu.Size.Height);
        app.PressKey(Key.Down);
        Assert.AreEqual("Item 2", GetChosen(app), "The key moves the choice, and does not only scroll.");
        app.PressKey(Key.End);
        app.FinishMotion();
        Assert.AreEqual("Item 40", GetChosen(app));
        var last = app.Find(Role.MenuItem, "Item 40");
        Assert.IsTrue(last.IsVisible);
        last.Click();
        Assert.AreEqual("40", string.Join(", ", _log));
    }

    [TestMethod]
    public void Letters_OfAnotherScript_FindAnItem()
    {
        _menu = new Menu(new MenuItem("Open", static () => { }), new MenuItem("Закрыть", static () => { }), new MenuItem("Записать", static () => { }), new MenuItem("New window", static () => { }));
        using var app = Show(hasWindows: false);
        _button.Focus();
        app.PressKey(Key.Enter);

        // The key has the name of a Latin letter.
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.P });
        app.Type("з");
        Assert.AreEqual("Закрыть", GetChosen(app));
        app.Type("ап");
        Assert.AreEqual("Записать", GetChosen(app));
        app.Advance(TimeSpan.FromSeconds(2));
        app.Type("new w");
        Assert.AreEqual("New window", GetChosen(app));
        Assert.HasCount(1, app.Window.Layers, "The space was a part of the name.");
    }

    [TestMethod]
    [DataRow("Nocturne")]
    [DataRow("Aubade")]
    [DataRow("Marcato")]
    [DataRow("Draft")]
    public void Menu_LooksRight(string name)
    {
        _menu = new Menu(
            new MenuItem(new Command("Show the grid", static () => { }) { CheckedWhen = static () => true, Gesture = KeyGesture.Primary(Key.G) }),
            new MenuItem(new Command("Keep at the top", static () => { }) { CanExecute = static () => false, Icon = Icons.Pin }),
            new MenuSeparator(),
            new MenuItem("Permissions", new MenuItem("Read", static () => { }), new MenuItem(new Command("Write", static () => { }) { Gesture = new KeyGesture(Key.F2) })) { Icon = Icons.Key },
            new MenuItem("Remove\u2026", static () => { }) { Icon = Icons.Close, IsDanger = true });
        using var app = Show(hasWindows: false);
        if (name == "Draft")
        {
            app.Window.Use(new DraftSkin());
        }
        else
        {
            app.Window.Use(new[] { Theme.Nocturne, Theme.Aubade, Theme.Marcato }.Single(theme => theme.Name == name));
        }

        _button.Focus();
        app.PressKey(Key.Enter);
        app.Type("p");
        app.PressKey(Key.Right);
        app.FinishMotion();
        app.Verify(name);
    }

    private TestApplication Show(bool hasWindows, PlatformFeatures features = PlatformFeatures.Popups | PlatformFeatures.Transparency)
    {
        _place.Add(_button);
        return new TestApplication(() => new Window("Test") { Width = hasWindows ? 120 : 420, Height = hasWindows ? 60 : 260, Content = _place }, new TestOptions { Features = features });
    }

    private Menu CreateMenu() => new(
        new MenuItem("New", () => _log.Add("new")),
        new MenuItem(new Command("Never", static () => { }) { CanExecute = static () => false }),
        new MenuSeparator(),
        new MenuItem("Recent", new MenuItem("One", () => _log.Add("one")), new MenuItem("Two", () => _log.Add("two")), new MenuItem("More", new MenuItem("Three", () => _log.Add("three")))),
        new MenuItem("Quit", () => _log.Add("quit")));

    private static string? GetChosen(TestApplication app) => (app.Window.FocusedVisual as MenuItem)?.Text;

    private static int CountWindows(TestApplication app) => app.Window.Layers.Count(static layer => layer.HasWindow);

    private static PointF64 GetCenter(TestApplication app, string item)
    {
        var bounds = app.Find(Role.MenuItem, item).Bounds;
        return new PointF64((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2);
    }

    private static void Click(TestApplication app, PointF64 position) => Click(app, position, PointerButton.Left, PointerButtons.Left);

    private static void RightClick(TestApplication app, PointF64 position) => Click(app, position, PointerButton.Right, PointerButtons.Right);

    private static void Click(TestApplication app, PointF64 position, PointerButton button, PointerButtons held)
    {
        app.MovePointer(position);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = button, HeldButtons = held });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = button });
    }
}
