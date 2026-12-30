// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A bar whose menus the system shows, as on macOS.</summary>
[TestClass]
public sealed class SystemMenuTests
{
    private static readonly TestOptions s_options = new() { Features = TestPlatform.AllFeatures | PlatformFeatures.SystemMenu, KeyboardStyle = KeyboardStyle.Mac };

    private readonly List<string> _log = [];
    private readonly TextBox _box = new() { Name = "Text" };

    [TestMethod]
    public void Menus_GoToTheSystem_AndFollowTheirValues()
    {
        var files = new BindableList<string> { "One" };
        var isOn = new State<bool>(false);
        var name = new State<string>("Save");
        var save = new Command("Save", context => _log.Add($"save for {context.Source?.Name}")) { Gesture = KeyGesture.Primary(Key.S), CanExecute = () => isOn.Value };
        var bar = new MenuBar(
            new MenuBarItem(
                "File",
                new MenuItem(save),
                new MenuSeparator(),
                new MenuItem("Recent", new ForEach<string, string>(files, static file => file, file => new MenuItem(file.Value, () => _log.Add(file.Value)))),
                new If(() => isOn.Value, () => new MenuItem("Extra", static () => { }))),
            new MenuBarItem("View", new MenuItem(new Command("Details", () => isOn.Value = !isOn.Value) { CheckedWhen = () => isOn.Value })).Text(() => name.Value));
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(bar, _box) { Spacing = 10 } }, s_options);
        Assert.IsTrue(bar.IsInSystemMenu);
        Assert.AreEqual(0, _box.GetPositionInWindow().Y, "The bar takes no room, and no spacing.");
        Assert.AreEqual("File(Save! ⌘S, -, Recent(One)), Save(Details)", Describe(app));

        isOn.Value = true;
        files.Add("Two");
        name.Value = "View";
        app.Turn();
        Assert.AreEqual("File(Save ⌘S, -, Recent(One, Two), Extra), View(Details*)", Describe(app));
        files.RemoveAt(0);
        app.Turn();
        Assert.AreEqual("File(Save ⌘S, -, Recent(Two), Extra), View(Details*)", Describe(app));

        _box.Focus();
        Choose(app, "File", "Save");
        Choose(app, "File", "Recent", "Two");
        Choose(app, "View", "Details");
        Assert.AreEqual("save for Text, Two", string.Join(", ", _log));
        Assert.IsFalse(isOn.Value);
        Assert.IsTrue(_box.IsFocused);
    }

    [TestMethod]
    public void OldItem_DoesNothingWhenItCannotBeUsedAnyMore()
    {
        var isOn = new State<bool>(true);
        var bar = new MenuBar(new MenuBarItem("File", new MenuItem(new Command("Save", () => _log.Add("save")) { CanExecute = () => isOn.Value }), new MenuItem("Open", () => _log.Add("open"))));
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(bar, _box) }, s_options);
        var old = GetMenus(app);
        isOn.Value = false;
        app.Turn();
        Choose(app, old, "File", "Save");
        Assert.IsEmpty(_log);

        // Nobody goes past a dialog.
        var answer = new Dialog("Really?", "It cannot be undone.").ShowAsync(_box);
        app.Turn();
        Choose(app, "File", "Open");
        Assert.IsEmpty(_log);
        app.PressKey(Key.Escape);
        Assert.IsTrue(answer.IsCompleted);
        Choose(app, "File", "Open");
        Assert.AreEqual("open", string.Join(", ", _log));
    }

    [TestMethod]
    public void Bar_KnowsWhoseMenusItHas()
    {
        var isThere = new State<bool>(true);
        var own = new MenuBar(new MenuBarItem("Own", new MenuItem("Go", static () => { }))) { UsesSystemMenu = false };
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(new If(() => isThere.Value, static () => new MenuBar(new MenuBarItem("File", new MenuItem("Save", static () => { })))), own, _box) }, s_options);
        Assert.IsFalse(own.IsInSystemMenu);
        Assert.IsTrue(own.IsEffectivelyVisible);
        Assert.AreEqual("File(Save)", Describe(app));
        isThere.Value = false;
        app.Turn();
        Assert.AreEqual("", Describe(app));
        isThere.Value = true;
        app.Turn();
        Assert.AreEqual("File(Save)", Describe(app));
    }

    [TestMethod]
    public void WhatIsHidden_IsNotInTheSystem_AndDoesNothing()
    {
        var (hasBar, hasFile, hasRecent) = (new State<bool>(true), new State<bool>(true), new State<bool>(true));
        var file = new MenuBarItem("File", new MenuItem("Save", () => _log.Add("save")), new MenuItem("Recent", new MenuItem("One", () => _log.Add("one"))).IsVisible(() => hasRecent.Value)).IsVisible(() => hasFile.Value);
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(new VStack(new MenuBar(file)).IsVisible(() => hasBar.Value), _box) }, s_options);
        var old = GetMenus(app);
        Assert.AreEqual("File(Save, Recent(One))", Describe(app));

        // The user has chosen each before the app has hidden it.
        hasRecent.Value = false;
        Choose(app, old, "File", "Recent", "One");
        Assert.AreEqual("File(Save)", Describe(app));
        hasFile.Value = false;
        Choose(app, old, "File", "Save");
        Assert.AreEqual("", Describe(app));
        (hasFile.Value, hasRecent.Value) = (true, true);
        app.Turn();
        Assert.AreEqual("File(Save, Recent(One))", Describe(app));
        hasBar.Value = false;
        Choose(app, old, "File", "Save");
        Assert.AreEqual("", Describe(app));
        Assert.IsEmpty(_log);

        hasBar.Value = true;
        app.Turn();
        Choose(app, "File", "Save");
        Assert.AreEqual("save", string.Join(", ", _log));
    }

    [TestMethod]
    public void NewBar_KeepsItsMenusWhenTheOldOneGoes()
    {
        var (hasOld, hasNew) = (new State<bool>(true), new State<bool>(false));
        var name = new State<string>("Old");
        using var app = new TestApplication(
            () => new Window("Test")
            {
                Content = new VStack(
                    new If(() => hasOld.Value, () => new MenuBar(new MenuBarItem("", new MenuItem("Go", static () => { })).Text(() => name.Value))),
                    new If(() => hasNew.Value, static () => new MenuBar(new MenuBarItem("New", new MenuItem("Go", static () => { }))))),
            },
            s_options);
        Assert.AreEqual("Old(Go)", Describe(app));
        hasNew.Value = true;
        app.Turn();
        Assert.AreEqual("New(Go)", Describe(app));
        name.Value = "Changed";
        app.Turn();
        Assert.AreEqual("New(Go)", Describe(app));
        hasOld.Value = false;
        app.Turn();
        Assert.AreEqual("New(Go)", Describe(app));
    }

    [TestMethod]
    public void ChosenItem_ClosesWhatIsOpen_AndRunsForWhatIsBehindIt()
    {
        var bar = new MenuBar(new MenuBarItem("File", new MenuItem(new Command("Save", context => _log.Add($"save for {context.Source?.Name}")))));
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(bar, _box) }, s_options);
        _box.Focus();
        var menu = new Menu(new MenuItem("Copy", static () => { }));
        menu.Open(_box);
        app.Turn();
        Choose(app, "File", "Save");
        Assert.IsFalse(menu.IsOpen);
        Assert.AreEqual("save for Text", string.Join(", ", _log));
    }

    [TestMethod]
    public void Menus_AreOffBehindADialog()
    {
        var bar = new MenuBar(new MenuBarItem("File", new MenuItem("Recent", new MenuItem("One", static () => { })), new MenuItem("Save", static () => { })));
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(bar, _box) }, s_options);
        _ = new Dialog("Really?", "It cannot be undone.").ShowAsync(_box);
        app.Turn();
        Assert.AreEqual("File(Recent(One!), Save!)", Describe(app));
        app.PressKey(Key.Escape);
        app.Turn();
        Assert.AreEqual("File(Recent(One), Save)", Describe(app));

        // The same with a dialog that is a window.
        var dialog = new Window("Dialog") { Width = 100, Height = 60, Owner = app.Window, IsModal = true };
        app.Run(() => Application.Current.Show(dialog));
        app.Turn();
        Assert.AreEqual("File(Recent(One!), Save!)", Describe(app));
        dialog.Close();
        app.Turn();
        Assert.AreEqual("File(Recent(One), Save)", Describe(app));
    }

    [TestMethod]
    public void Bar_GoesFromTheSystemIntoTheWindow()
    {
        var recent = new MenuItem("Recent", new MenuItem("One", () => _log.Add("one")));
        var file = new MenuBarItem("File", recent);
        var bar = new MenuBar(file);
        var place = new VStack(bar);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(place, _box) }, s_options);
        Assert.AreEqual("File(Recent(One))", Describe(app));
        place.Remove(bar);
        app.Turn();
        bar.UsesSystemMenu = false;
        place.Add(bar);
        app.Turn();
        Assert.AreEqual("", Describe(app));
        app.PressKey(Key.F10);
        app.PressKey(Key.Down);
        app.PressKey(Key.Right);
        Assert.IsTrue(recent.Submenu!.IsOpen);
        app.PressKey(Key.Enter);
        Assert.AreEqual("one", string.Join(", ", _log));

        // And back.
        place.Remove(bar);
        app.Turn();
        bar.UsesSystemMenu = true;
        place.Add(bar);
        app.Turn();
        Assert.AreEqual("File(Recent(One))", Describe(app));
    }

    private static ImmutableArray<SystemMenuItem> GetMenus(TestApplication app) => app.Platform.Windows[0].Menus;

    private static void Choose(TestApplication app, params string[] path) => Choose(app, GetMenus(app), path);

    private static void Choose(TestApplication app, ImmutableArray<SystemMenuItem> menus, params string[] path)
    {
        var item = path.Aggregate((SystemMenuItem?)null, (around, text) => (around?.Items ?? menus).Single(item => item.Text == text))!;
        app.Platform.Do(() => app.Platform.Windows[0].Sink.MenuChosen(item));
        app.Turn();
    }

    private static string Describe(TestApplication app) => Describe(GetMenus(app));

    private static string Describe(ImmutableArray<SystemMenuItem> items) => string.Join(", ", items.Select(static item =>
        $"{item}{(item.IsEnabled ? "" : "!")}{(item.IsChecked ? "*" : "")}{(item.Gesture.Key == Key.None ? "" : " " + item.Gesture.ToString(KeyboardStyle.Mac))}{(item.Items.IsDefault ? "" : $"({Describe(item.Items)})")}"));
}
