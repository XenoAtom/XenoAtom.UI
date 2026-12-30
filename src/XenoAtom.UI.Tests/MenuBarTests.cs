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
    [DataRow(false)]
    [DataRow(true)]
    public void PressOnAnotherName_GoesOnIntoItsMenu(bool hasWindows)
    {
        using var app = Show(hasWindows);
        _box.Focus();
        app.MovePointer(GetCenter(_edit));
        app.PressKey(Key.F, KeyModifiers.Alt);
        Assert.AreEqual("File", GetOpen());
        Press(app);
        Assert.AreEqual("Edit", GetOpen());
        app.Turn();
        Drag(app, app.Find(Role.MenuItem, "Copy").Bounds.Center);
        Release(app);
        Assert.AreEqual("Copy for Text", string.Join(", ", _log));
    }

    [TestMethod]
    public void Escape_EndsAHeldPress()
    {
        using var app = Show(hasWindows: false);
        app.MovePointer(GetCenter(_file));
        Press(app);
        app.PressKey(Key.Escape);
        Assert.IsNull(GetOpen());
        Drag(app, GetCenter(_edit));
        Assert.IsNull(GetOpen());
        Release(app);
        Assert.IsNull(GetOpen());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PressInAMenu_GoesOnIntoTheNextOne_AndBack(bool hasWindows)
    {
        using var app = Show(hasWindows);
        app.MovePointer(GetCenter(_file));
        Press(app);
        Release(app);
        app.Turn();

        // The next menu opens with the press, and its shadow lies over the first one.
        app.MovePointer(app.Find(Role.MenuItem, "Recent").Bounds.Center);
        Press(app);
        app.Turn();
        Drag(app, app.Find(Role.MenuItem, "Two").Bounds.Center);
        Assert.AreEqual("Two", GetChosen(app));
        var quit = app.Find(Role.MenuItem, "Quit").Bounds;
        Drag(app, new PointF64(quit.Right - 2, quit.Center.Y));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual("Quit", GetChosen(app));
        Press(app);
        app.MovePointer(app.Find(Role.MenuItem, "Recent").Bounds.Center);
        Press(app);
        app.Turn();
        Drag(app, app.Find(Role.MenuItem, "Two").Bounds.Center);
        Release(app);
        Assert.AreEqual("Two", _log[^1].Split(' ')[0]);
    }

    [TestMethod]
    public void HeldButton_FindsTheFirstMenuBelowTheShadowOfTheNext()
    {
        using var app = Show(hasWindows: true);
        app.MovePointer(GetCenter(_file));
        Press(app);
        app.Turn();
        Drag(app, app.Find(Role.MenuItem, "Recent").Bounds.Center);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.HasCount(2, app.Window.Layers);
        var quit = app.Find(Role.MenuItem, "Quit").Bounds;
        Drag(app, new PointF64(quit.Right - 2, quit.Center.Y));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual("Quit", GetChosen(app));
        Release(app);
        Assert.HasCount(1, _log);
    }

    [TestMethod]
    public void NarrowBar_KeepsTheKeyboard()
    {
        var width = new State<double>(400);
        using var app = Show(hasWindows: false, content: new VStack(new Button("First"), new HStack(_bar).Width(() => width.Value), _box));
        _box.Focus();
        app.PressKey(Key.F10);
        app.PressKey(Key.End);
        Assert.IsTrue(_find.IsFocused);
        width.Value = 60;
        app.Turn();
        Assert.AreEqual("More", app.Find(Role.MenuItem, "More").Name);
        Assert.IsTrue(app.Find(Role.MenuItem, "More").IsFocused);
        width.Value = 400;
        app.Turn();
        Assert.IsTrue(app.Window.FocusedVisual is MenuBarItem { IsMore: false }, $"{app.Window.FocusedVisual}");
        app.PressKey(Key.Escape);
        Assert.IsTrue(_box.IsFocused);

        // The same while a menu is open.
        app.PressKey(Key.F10);
        app.PressKey(Key.End);
        app.PressKey(Key.Down);
        Assert.AreEqual("Find", GetOpen());
        width.Value = 60;
        app.Turn();
        Assert.IsTrue(app.Find(Role.MenuItem, "More").IsFocused, $"{app.Window.FocusedVisual}");
        app.PressKey(Key.Escape);
        Assert.IsTrue(_box.IsFocused);
    }

    [TestMethod]
    public void OnlyOneOfTwoBars_HearsOfAKey()
    {
        var other = new MenuBar(new MenuBarItem("Format", new MenuItem("Bold", static () => { })));
        using var app = Show(hasWindows: false, content: new VStack(_bar, other, _box));
        app.PressKey(Key.F, KeyModifiers.Alt);
        Assert.HasCount(1, app.Window.Layers);
        app.PressKey(Key.F10);
        Assert.IsEmpty(app.Window.Layers);
        app.PressKey(Key.E, KeyModifiers.Alt);
        Assert.AreEqual("Edit", GetOpen());
        Assert.HasCount(1, app.Window.Layers);
    }

    [TestMethod]
    public void ShortcutOfTheApplication_ComesBeforeALetter()
    {
        using var app = Show(hasWindows: false);
        app.Application.Commands.Add(new Command("Fast", () => _log.Add("fast")) { Gesture = new KeyGesture(Key.F, KeyModifiers.Alt) });
        app.PressKey(Key.F, KeyModifiers.Alt);
        Assert.AreEqual("fast", string.Join(", ", _log));
        Assert.IsNull(GetOpen());
        app.PressKey(Key.E, KeyModifiers.Alt);
        Assert.AreEqual("Edit", GetOpen());
    }

    [TestMethod]
    public void LetterThatIsNotLatin_ComesAsText()
    {
        (_file.Text, _edit.Text) = ("Файл", "Правка");
        using var app = Show(hasWindows: false);
        app.PressKey(Key.F10);

        // The key is where a keyboard of another country has G.
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.G, PhysicalKey = PhysicalKey.G });
        app.Type("п");
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.G, PhysicalKey = PhysicalKey.G });
        Assert.IsTrue(_edit.IsOpen);
        Assert.HasCount(1, app.Window.Layers);
    }

    [TestMethod]
    public void NameThatIsHidden_HasNoLetter()
    {
        _file.IsVisible = false;
        using var app = Show(hasWindows: false);
        app.PressKey(Key.F, KeyModifiers.Alt);
        Assert.AreEqual("Find", GetOpen());
    }

    [TestMethod]
    public void SameChosenLetters_GoFromOneToTheNext()
    {
        (_file.Letter, _edit.Letter, _find.Letter) = ('I', 'I', '\u00AD');
        using var app = Show(hasWindows: false);
        app.PressKey(Key.F10);
        app.Type("i");
        Assert.AreEqual("Edit", GetOpen(), "The first one has the keyboard.");
        app.PressKey(Key.Escape);
        app.Type("i");
        Assert.AreEqual("File", GetOpen());
    }

    [TestMethod]
    public void NameWithoutText_HasNoLetter()
    {
        (_file.Text, _file.Letter) = ("", '\u00AD');
        using var app = Show(hasWindows: false);
        app.PressKey(Key.E, KeyModifiers.Alt);
        Assert.AreEqual("Edit", GetOpen());
    }

    [TestMethod]
    public void BarThatGoesWhenItGetsTheKeyboard_OpensNothing()
    {
        var place = new VStack(_bar, _box);
        var leaving = new LeavingBox(() => place.Remove(_bar));
        place.Add(leaving);
        using var app = Show(hasWindows: false, content: place);
        leaving.Focus();
        app.PressKey(Key.F, KeyModifiers.Alt);
        Assert.IsNull(_bar.Window);
        Assert.IsEmpty(app.Window.Layers);
    }

    [TestMethod]
    public void DialogThatOpensWhenAMenuCloses_StaysOnTop()
    {
        using var app = Show(hasWindows: false);
        _file.Menu.Closed += (_, _) => _ = new Dialog("Really?", "It cannot be undone.").ShowAsync(_box);
        app.PressKey(Key.F, KeyModifiers.Alt);
        app.PressKey(Key.Right);
        app.Turn();
        Assert.IsNull(GetOpen());
        Assert.HasCount(1, app.Window.Layers);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void OpenPopup_ClosesWhenTheBarGetsTheKeyboard(bool withLetter)
    {
        var button = new Button("Open");
        var popup = new Popup(new TextBox { Name = "In the popup" });
        using var app = Show(hasWindows: false, content: new VStack(_bar, _box, button));
        _box.Focus();
        popup.Open(button);
        app.Turn();
        if (withLetter)
        {
            app.PressKey(Key.E, KeyModifiers.Alt);
            Assert.AreEqual("Edit", GetOpen());
            app.PressKey(Key.Escape);
        }
        else
        {
            app.PressKey(Key.F10);
            Assert.IsTrue(_file.IsFocused);
        }

        Assert.IsFalse(popup.IsOpen);
        app.PressKey(Key.Escape);
        Assert.IsTrue(_box.IsFocused, $"{app.Window.FocusedVisual}");
    }

    [TestMethod]
    public void RightAlt_IsAnAltToo()
    {
        using var app = Show(hasWindows: false);
        Send(isDown: true);
        Assert.IsNotNull(_file.LetterArea);
        Send(isDown: false);
        Assert.IsTrue(_file.IsFocused);

        void Send(bool isDown)
        {
            app.Send(new InputEvent { Kind = isDown ? InputEventKind.KeyDown : InputEventKind.KeyUp, PhysicalKey = PhysicalKey.AltRight, Modifiers = isDown ? KeyModifiers.Alt : KeyModifiers.None });
            app.Turn();
        }
    }

    [TestMethod]
    public void HeldEscape_ClosesOnlyOneMenu()
    {
        using var app = Show(hasWindows: false);
        _box.Focus();
        app.PressKey(Key.F, KeyModifiers.Alt);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Escape });
        Assert.IsNull(GetOpen());
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Escape, IsRepeat = true });
        Assert.IsTrue(_file.IsFocused);
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Escape });
        app.PressKey(Key.Escape);
        Assert.IsTrue(_box.IsFocused);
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

    private sealed class LeavingBox(Action left) : Visual
    {
        protected internal override bool IsFocusable => true;

        protected internal override void OnFocusLost() => left();
    }
}
