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

/// <summary>A bar with menus, each time with menus in the window and in windows of their own.</summary>
[TestClass]
public sealed class MenuBarTests
{
    private readonly List<string> _log = [];
    private readonly TextBox _box = new() { Name = "Text" };
    private readonly MenuBar _bar;
    private readonly MenuBarItem _file;
    private readonly MenuBarItem _edit;
    private readonly MenuBarItem _off;
    private readonly MenuBarItem _find;

    public MenuBarTests()
    {
        _file = new MenuBarItem("File", CreateItem("New"), new MenuItem("Recent", CreateItem("One"), CreateItem("Two")), CreateItem("Quit"));
        _edit = new MenuBarItem("Edit", CreateItem("Copy"));
        _off = new MenuBarItem("Off", CreateItem("Never")) { IsEnabled = false };
        _find = new MenuBarItem("Find", CreateItem("Next"));
        _bar = new MenuBar(_file, _edit, _off, _find);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Press_OpensTheMenu_AndThePointerGoesToTheNextOne(bool hasWindows)
    {
        using var app = Show(hasWindows);
        _box.Focus();
        app.MovePointer(GetCenter(_file));
        Press(app);
        Release(app);
        Assert.AreEqual("File", GetOpen());
        Assert.HasCount(1, app.Window.Layers);
        Assert.IsTrue(_file.Menu.IsFocused, "The pointer has opened it, so nothing is chosen.");

        app.MovePointer(GetCenter(_edit));
        Assert.AreEqual("Edit", GetOpen(), "It is there at once.");
        Assert.HasCount(1, app.Window.Layers);
        app.MovePointer(GetCenter(_off));
        Assert.AreEqual("Edit", GetOpen(), "One that is off does not open.");

        Press(app);
        Release(app);
        Assert.IsNull(GetOpen(), "A press beside the menu closes it.");
        Assert.IsTrue(_box.IsFocused);
        app.MovePointer(GetCenter(_file));
        Assert.IsNull(GetOpen(), "The pointer alone opens nothing.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PressOnTheOpenName_ClosesItsMenu(bool hasWindows)
    {
        using var app = Show(hasWindows);
        app.MovePointer(GetCenter(_file));
        Press(app);
        Release(app);
        Press(app);
        Release(app);
        Assert.IsNull(GetOpen());
        Press(app);
        Release(app);
        Assert.AreEqual("File", GetOpen());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void HeldButton_ChoosesWhereItIsLetGo(bool hasWindows)
    {
        using var app = Show(hasWindows);
        _box.Focus();
        app.MovePointer(GetCenter(_file));
        Press(app);
        app.Turn();
        Drag(app, GetCenter(_edit));
        app.Turn();
        Assert.AreEqual("Edit", GetOpen());
        Drag(app, app.Find(Role.MenuItem, "Copy").Bounds.Center);
        Release(app);
        Assert.AreEqual("Copy for Text", string.Join(", ", _log));
        Assert.IsNull(GetOpen());

        // While the button is down, the system gives all moves to the window with the bar, also those over a menu with a window of its own.
        _log.Clear();
        app.MovePointer(GetCenter(_file));
        Press(app);
        Assert.AreEqual(hasWindows, app.Window.Layers[0].HasWindow);
        Drag(app, app.Find(Role.MenuItem, "Recent").Bounds.Center);
        app.Turn();
        Assert.AreEqual("Recent", GetChosen(app));
        app.Advance(TimeSpan.FromSeconds(1));
        Drag(app, app.Find(Role.MenuItem, "Two").Bounds.Center);
        app.Turn();
        Assert.AreEqual("Two", GetChosen(app));
        Release(app);
        Assert.AreEqual("Two for Text", string.Join(", ", _log));
        Assert.IsNull(GetOpen());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void F10_GivesTheKeyboard_AndTheArrowsGoThroughTheMenus(bool hasWindows)
    {
        using var app = Show(hasWindows);
        _box.Focus();
        app.PressKey(Key.F10);
        Assert.IsTrue(_file.IsFocused);
        Assert.IsNull(GetOpen());
        app.PressKey(Key.Right);
        app.PressKey(Key.Right);
        Assert.IsTrue(_find.IsFocused, "The one that is off is left out.");
        app.PressKey(Key.Right);
        Assert.IsTrue(_file.IsFocused);
        app.PressKey(Key.Down);
        app.Turn();
        Assert.AreEqual("New", GetChosen(app));
        app.PressKey(Key.Right);
        app.Turn();
        Assert.AreEqual("Edit", GetOpen());
        Assert.AreEqual("Copy", GetChosen(app));
        app.PressKey(Key.Left);
        app.PressKey(Key.Down);
        app.PressKey(Key.Right);
        app.Turn();
        Assert.AreEqual("One", GetChosen(app), "An item with a menu opens it.");
        app.PressKey(Key.Right);
        app.Turn();
        Assert.AreEqual("Edit", GetOpen(), "At its end, the arrow leaves all menus.");
        app.PressKey(Key.Escape);
        Assert.IsTrue(_edit.IsFocused, "The first Escape closes the menu.");
        app.PressKey(Key.Escape);
        Assert.IsTrue(_box.IsFocused, "The second one goes back.");
        app.PressKey(Key.F10);
        app.PressKey(Key.F10);
        Assert.IsTrue(_box.IsFocused);
    }

    [TestMethod]
    public void Command_RunsForWhatHadTheKeyboard()
    {
        using var app = Show(hasWindows: false);
        _box.Focus();
        app.PressKey(Key.F10);
        app.PressKey(Key.Right);
        app.PressKey(Key.Enter);
        app.PressKey(Key.Enter);
        Assert.AreEqual("Copy for Text", string.Join(", ", _log));
        Assert.IsTrue(_box.IsFocused);
        Assert.IsEmpty(app.Window.Layers);
    }

    [TestMethod]
    public void AltAlone_GivesTheKeyboard_AndWithSomethingElseItDoesNot()
    {
        using var app = Show(hasWindows: false);
        _box.Focus();
        Assert.IsNull(_file.LetterArea);
        Alt(app, isDown: true);
        Assert.IsNotNull(_file.LetterArea, "The letters are there while Alt is down.");
        Assert.IsFalse(_file.IsFocused);
        Alt(app, isDown: false);
        Assert.IsTrue(_file.IsFocused);
        Assert.IsNotNull(_file.LetterArea);
        Alt(app, isDown: true);
        Alt(app, isDown: false);
        Assert.IsTrue(_box.IsFocused);
        Assert.IsNull(_file.LetterArea);

        Alt(app, isDown: true);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        Alt(app, isDown: false);
        Assert.IsTrue(_box.IsFocused, "Alt was for the other key.");

        Alt(app, isDown: true);
        app.MovePointer(GetCenter(_box));
        Press(app);
        Release(app);
        Alt(app, isDown: false);
        Assert.IsTrue(_box.IsFocused, "Alt was for the pointer.");
    }

    [TestMethod]
    public void AltWithALetter_OpensAMenu()
    {
        using var app = Show(hasWindows: false);
        _box.Focus();
        Alt(app, isDown: true);
        app.PressKey(Key.I, KeyModifiers.Alt);
        Alt(app, isDown: false);
        Assert.AreEqual("Find", GetOpen(), "File has the F already.");
        Assert.AreEqual("Next", GetChosen(app));
        Alt(app, isDown: true);
        Assert.IsNull(GetOpen(), "Alt closes the menus.");
        Assert.IsTrue(_box.IsFocused);
        Alt(app, isDown: false);
        Assert.IsTrue(_box.IsFocused);

        app.PressKey(Key.F10);
        app.Type("e");
        Assert.AreEqual("Edit", GetOpen(), "In the bar, the letter is enough.");
        Assert.AreEqual("", _box.Text);
    }

    [TestMethod]
    public void MenuThatOpensBelowTheRestingPointer_KeepsWhatTheKeyHasChosen()
    {
        using var app = Show(hasWindows: false);
        _box.Focus();
        app.MovePointer(GetCenter(_box));
        Press(app);
        Release(app);
        app.LeavePointer();
        Alt(app, isDown: true);
        app.PressKey(Key.F, KeyModifiers.Alt);
        Alt(app, isDown: false);
        var chosen = GetChosen(app);
        Assert.IsNotNull(chosen);

        // The window of the menu tells first that the pointer is over it.
        app.MovePointer(GetCenter(_file.Menu.ItemsPart.Children[^1]));
        Assert.AreEqual(chosen, GetChosen(app));
        app.MovePointer(GetCenter(_file.Menu.ItemsPart.Children[^1]) + new SizeF64(1, 0));
        Assert.AreNotEqual(chosen, GetChosen(app), "Now the user has moved it.");
    }

    [TestMethod]
    public void AltAlone_ShowsWhereTheKeyboardIs()
    {
        using var app = Show(hasWindows: false);
        app.MovePointer(GetCenter(_box));
        Press(app);
        Release(app);
        Assert.IsFalse(app.Window.IsFocusVisible);
        Alt(app, isDown: true);
        Assert.IsFalse(app.Window.IsFocusVisible);
        Alt(app, isDown: false);
        Assert.IsTrue(_file.IsFocused);
        Assert.IsTrue(app.Window.IsFocusVisible);
    }

    [TestMethod]
    public void ChosenLetter_ComesFirst()
    {
        _find.Letter = 'f';
        using var app = Show(hasWindows: false);
        app.PressKey(Key.F, KeyModifiers.Alt);
        Assert.AreEqual("Find", GetOpen());
        app.PressKey(Key.Escape);
        app.PressKey(Key.Escape);
        app.PressKey(Key.I, KeyModifiers.Alt);
        Assert.AreEqual("File", GetOpen());
    }

    [TestMethod]
    public void OnAMac_AltWritesLetters()
    {
        using var app = Show(hasWindows: false, KeyboardStyle.Mac);
        _box.Focus();
        Alt(app, isDown: true);
        Assert.IsNull(_file.LetterArea);
        Alt(app, isDown: false);
        Assert.IsTrue(_box.IsFocused);
        app.PressKey(Key.F, KeyModifiers.Alt);
        Assert.IsNull(GetOpen());
        app.PressKey(Key.F10);
        Assert.IsTrue(_file.IsFocused);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void NarrowBar_KeepsTheLastMenusInOne(bool hasWindows)
    {
        var width = new State<double>(400);
        _bar.HorizontalAlignment = HorizontalAlignment.Start;
        using var app = Show(hasWindows, content: new VStack(new HStack(_bar).Width(() => width.Value), _box));
        var natural = _bar.Size.Width;
        Assert.IsTrue(_find.IsEffectivelyVisible);
        width.Value = natural - 4;
        app.Turn();
        Assert.IsTrue(_file.IsEffectivelyVisible);
        Assert.IsFalse(_find.IsEffectivelyVisible);
        Assert.IsTrue(_bar.Size.Width <= width.Value);

        app.Find(Role.MenuItem, "More").Click();
        app.Turn();
        app.Find(Role.MenuItem, "Find").Click();
        app.Turn();
        app.Find(Role.MenuItem, "Next").Click();
        Assert.HasCount(1, _log);
        Assert.IsEmpty(app.Window.Layers);

        // Its letter goes there too.
        app.PressKey(Key.I, KeyModifiers.Alt);
        app.Turn();
        Assert.AreEqual("Next", GetChosen(app));
        app.PressKey(Key.Escape);
        app.PressKey(Key.Escape);
        app.PressKey(Key.Escape);
        Assert.IsEmpty(app.Window.Layers);

        width.Value = 1;
        app.Turn();
        Assert.IsFalse(_file.IsEffectivelyVisible, "The menu for the others stays as the only one.");
        width.Value = 400;
        app.Turn();
        Assert.IsTrue(_find.IsEffectivelyVisible);
        Assert.AreEqual(natural, _bar.Size.Width);
    }

    [TestMethod]
    public void MenuWithoutRoom_FollowsItsNameWhileTheListIsOpen()
    {
        using var app = Show(hasWindows: false, content: new VStack(new HStack(_bar) { Width = 60 }, _box));
        app.Find(Role.MenuItem, "More").Click();
        app.Turn();
        Assert.AreEqual("More, File, Edit, Off, Find", GetNames());
        app.Find(Role.MenuItem, "Edit").Click();
        Assert.IsTrue(app.Exists(Role.MenuItem, "Copy"));

        // Nobody can use what is in it any more.
        _edit.IsEnabled = false;
        _find.Text = "Search";
        _file.IsVisible = false;
        app.Turn();
        app.Find(Role.MenuItem, "Copy").Click();
        Assert.IsEmpty(_log);
        Assert.AreEqual("More, Edit, Copy, Off, Search", GetNames());

        string GetNames() => string.Join(", ", app.FindAll(Role.MenuItem).Select(static item => item.Name));
    }

    [TestMethod]
    public void WindowThatLosesTheKeyboard_LeavesTheBar()
    {
        using var app = Show(hasWindows: false);
        app.Activate();
        _box.Focus();
        app.PressKey(Key.F10);
        app.PressKey(Key.Down);
        app.ChangeState(app.Window.State & ~WindowState.Active);
        Assert.IsNull(GetOpen());
        Assert.IsTrue(_box.IsFocused);
    }

    [TestMethod]
    public void Bar_KeepsTheContract() => ControlContract.Verify(static () => new MenuBar(new MenuBarItem("File", new MenuItem("New", static () => { }))),
        new ContractOptions().Skip(ContractCheck.Allocations, "A press opens a menu, and the visuals of its layer are new."));

    [TestMethod]
    public void Bar_LooksLikeTimbre() => StateSheet.Capture(
        static () => new MenuBar(new MenuBarItem("File", new MenuItem("New", static () => { })), new MenuBarItem("Edit"), new MenuBarItem("Off") { IsEnabled = false }, new MenuBarItem("Help")),
        new StateSheetOptions
        {
            Scale = 1,
            Skins = [Skin.Default, new DraftSkin()],
            States =
            [
                ControlState.Normal,
                new("Hovered", static (app, _) => app.MovePointer(app.Find(Role.MenuItem, "Edit").Bounds.Center)),
                new("With the keyboard", static (app, _) => app.PressKey(Key.F10)),
                new("Open", static (app, _) => app.Find(Role.MenuItem, "File").Click()),
                ControlState.Disabled,
                new("Narrow", static (_, control) => control.As<MenuBar>().Visual.Width = 120),
                new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
            ],
        }).Verify();

    private static PointF64 GetCenter(Visual visual)
    {
        var place = visual.GetPositionInWindow();
        return new PointF64(place.X + (visual.Size.Width / 2), place.Y + (visual.Size.Height / 2));
    }

    private static void Press(TestApplication app) => SendButton(app, InputEventKind.PointerPressed);

    private static void Release(TestApplication app) => SendButton(app, InputEventKind.PointerReleased);

    private static void SendButton(TestApplication app, InputEventKind kind)
    {
        app.Send(new InputEvent { Kind = kind, Position = app.Window.PointerPosition!.Value, Button = PointerButton.Left, HeldButtons = kind == InputEventKind.PointerPressed ? PointerButtons.Left : PointerButtons.None });
        app.Turn();
    }

    private static void Drag(TestApplication app, PointF64 position)
    {
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = position, HeldButtons = PointerButtons.Left });
        app.Turn();
    }

    private static void Alt(TestApplication app, bool isDown)
    {
        app.Send(new InputEvent { Kind = isDown ? InputEventKind.KeyDown : InputEventKind.KeyUp, PhysicalKey = PhysicalKey.AltLeft, Modifiers = isDown ? KeyModifiers.Alt : KeyModifiers.None });
        app.Turn();
    }

    private string? GetOpen() => new[] { _file, _edit, _off, _find }.SingleOrDefault(static item => item.IsOpen)?.Text;

    private static string? GetChosen(TestApplication app) => (app.Window.FocusedVisual as MenuItem)?.Text;

    private MenuItem CreateItem(string text) => new(new Command(text, context => _log.Add($"{text} for {context.Source?.Name}")));

    private TestApplication Show(bool hasWindows, KeyboardStyle style = KeyboardStyle.Windows, Visual? content = null) => new(
        () => new Window("Test") { Width = 400, Height = hasWindows ? 70 : 300, Content = content ?? new VStack(_bar, _box) },
        new TestOptions { KeyboardStyle = style });
}
