// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Commands in the palette whose control or menu changes while it is open.</summary>
[TestClass]
public sealed class CommandPaletteOwnerTests
{
    private readonly List<string> _log = [];
    private readonly State<bool> _isItemOn = new(true);
    private readonly TextBox _name = new() { Name = "Name" };
    private readonly VStack _place;
    private readonly MenuItem _item;
    private readonly MenuBar _bar;
    private readonly CommandPalette _palette;

    public CommandPaletteOwnerTests()
    {
        _item = new MenuItem(Create("Deep")).IsEnabled(() => _isItemOn.Value);
        _bar = new MenuBar(new MenuBarItem("File", new MenuItem("More", _item)), new MenuBarItem("View", new MenuItem(Create("Side"))));
        _palette = new CommandPalette().Add(_bar);
        _place = new VStack(_bar, _name);
    }

    [TestMethod]
    [DataRow("disabled")]
    [DataRow("hidden")]
    [DataRow("removed")]
    public void ACommandOfAControlThatCannotBeUsed_DoesNothing(string change)
    {
        using var app = Show();
        _name.Focus();
        app.Type("abc");
        Open(app, "undo");
        app.Run(() =>
        {
            switch (change)
            {
                case "disabled":
                    _name.IsEnabled = false;
                    break;
                case "hidden":
                    _name.IsVisible = false;
                    break;
                default:
                    _place.Remove(_name);
                    break;
            }
        });
        app.PressKey(Key.Enter);
        Assert.AreEqual("abc", _name.Text);
        Assert.IsTrue(_palette.IsOpen);
        AssertIsNotLastUsed(app);
    }

    [TestMethod]
    [DataRow("item")]
    [DataRow("menu in a menu")]
    [DataRow("menu")]
    [DataRow("hidden menu")]
    [DataRow("bar")]
    public void ACommandOfAMenuThatCannotBeUsed_DoesNothing(string change)
    {
        using var app = Show();
        Open(app, "deep");
        app.Run(() =>
        {
            var file = (MenuBarItem)_bar.Items[0];
            switch (change)
            {
                case "item":
                    _isItemOn.Value = false;
                    break;
                case "menu in a menu":
                    ((MenuItem)file.Menu.ItemsPart.Children[0]).IsEnabled = false;
                    break;
                case "menu":
                    file.IsEnabled = false;
                    break;
                case "hidden menu":
                    file.IsVisible = false;
                    break;
                default:
                    _bar.IsVisible = false;
                    break;
            }
        });
        Assert.IsFalse(app.Find(Role.ListItem, "More: Deep").IsEnabled);
        app.PressKey(Key.Enter);
        Assert.IsEmpty(_log);
        Assert.IsTrue(_palette.IsOpen);
        AssertIsNotLastUsed(app);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ACommandForTheControlWithTheKeyboard_Runs(bool isInMenu)
    {
        using var app = Show();
        var command = new Command("Where I am", () => _log.Add("here")) { CanExecute = () => _name.IsFocused };
        if (isInMenu)
        {
            ((MenuBarItem)_bar.Items[1]).Menu.Add(new MenuItem(command));
        }
        else
        {
            app.Window.Commands.Add(command);
        }

        _name.Focus();
        Open(app, "where");
        Assert.IsTrue(app.Find(Role.ListItem, "Where I am").IsEnabled);
        app.PressKey(Key.Enter);
        Assert.AreEqual("here", _log.Single());
        Assert.IsTrue(_name.IsFocused);
    }

    /// <summary>The function reads something that tells nobody of its changes.</summary>
    [TestMethod]
    public void ACommandThatSaysNoAtLast_StaysAndIsNotLastUsed()
    {
        var canRun = true;
        using var app = Show();
        app.Window.Commands.Add(new Command("Quiet", () => _log.Add("quiet")) { CanExecute = () => canRun });
        Open(app, "quiet");
        canRun = false;
        app.PressKey(Key.Enter);
        Assert.IsEmpty(_log);
        Assert.IsTrue(_palette.IsOpen);
        canRun = true;
        AssertIsNotLastUsed(app);
    }

    [TestMethod]
    public void ACommandThatIsOffWhenThePaletteHasClosed_IsNotLastUsed()
    {
        var canRun = new State<bool>(true);
        using var app = Show();
        app.Window.Commands.Add(new Command("Quiet", () => _log.Add("quiet")) { CanExecute = () => canRun.Value });
        _palette.Closed += (_, _) => canRun.Value = false;
        Open(app, "quiet");
        app.PressKey(Key.Enter);
        Assert.IsEmpty(_log);
        Assert.IsFalse(_palette.IsOpen);
        canRun.Value = true;
        AssertIsNotLastUsed(app);
    }

    private Command Create(string text) => new(text, () => _log.Add(text));

    private void Open(TestApplication app, string text)
    {
        app.Run(() => _palette.Open(app.Window));
        app.Turn();
        app.Type(text);
    }

    private void AssertIsNotLastUsed(TestApplication app)
    {
        app.Run(() =>
        {
            _palette.Close();
            _palette.Open(app.Window);
        });
        app.Turn();
        Assert.IsFalse(app.FindAll(Role.Heading).Any(static node => string.Equals(node.Name, "Last used", StringComparison.OrdinalIgnoreCase)));
    }

    private TestApplication Show() => new(() => new Window("Test") { Width = 700, Height = 500, Content = _place });
}
