// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Cut, Copy and Paste do with the keyboard what a drag does, on the same sources and targets.</summary>
[TestClass]
public sealed class KeyDropTests
{
    private readonly List<string> _said = [];

    [TestMethod]
    [DataRow(KeyboardStyle.Windows, KeyModifiers.Control)]
    [DataRow(KeyboardStyle.Mac, KeyModifiers.System)]
    public void CutRows_GoAfterTheCurrentRowOfAnotherList_AndTheSourceHearsOfTheMove(KeyboardStyle style, KeyModifiers primary)
    {
        var (first, second) = (new BindableList<string>(["a", "b", "c", "d"]), new BindableList<string>(["x", "y"]));
        using var app = Show(style, Create("First", first), Create("Second", second));
        app.Find(Role.ListItem, "b").Click();
        Find<string>(app, "First").Selection.Add("d");
        app.PressKey(Key.X, primary);
        Assert.AreEqual("b\nd", app.System.Clipboard.Data?.Text);
        Assert.AreEqual("a b c d", string.Join(' ', first), "Nothing goes before the paste.");

        app.Find(Role.ListItem, "x").Click();
        app.PressKey(Key.V, primary);
        Assert.AreEqual("x b d y", string.Join(' ', second));
        Assert.AreEqual("a c", string.Join(' ', first));
        AssertSaid("First ended Move");

        // What was cut is somewhere else now.
        app.PressKey(Key.V, primary);
        Assert.AreEqual("x b d y", string.Join(' ', second));
    }

    [TestMethod]
    public void AMenu_DoesWhatTheKeysDo()
    {
        var (first, second) = (new BindableList<string>(["a", "b"]), new BindableList<string>(["x"]));
        using var app = Show(KeyboardStyle.Windows, Create("First", first), Create("Second", second));
        app.Find(Role.ListItem, "b").Click();
        app.Run(() => Assert.IsTrue(Find<string>(app, "First").CutToClipboard()));
        app.Find(Role.ListItem, "x").Click();
        app.Run(() => Assert.IsTrue(Find<string>(app, "Second").PasteFromClipboard()));
        Assert.AreEqual("x b", string.Join(' ', second));
        Assert.AreEqual("a", string.Join(' ', first));
        AssertSaid("First ended Move");

        app.Run(() =>
        {
            Assert.IsFalse(app.Window.CopyToClipboard(), "The window has nothing to copy.");
            Assert.IsFalse(app.Window.PasteFromClipboard());
            Find<string>(app, "Second").IsEnabled = false;
            Assert.IsFalse(Find<string>(app, "Second").CopyToClipboard());
        });
    }

    [TestMethod]
    public void ACopy_GoesAgainAndAgain_AndTheSourceHearsNothing()
    {
        var (first, second) = (new BindableList<string>(["a", "b"]), new BindableList<string>(["x"]));
        using var app = Show(KeyboardStyle.Windows, Create("First", first, DropEffect.Copy | DropEffect.Move), Create("Second", second));
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.C, KeyModifiers.Control);
        app.Find(Role.ListItem, "x").Click();
        app.PressKey(Key.V, KeyModifiers.Control);
        app.PressKey(Key.Insert, KeyModifiers.Shift);
        Assert.AreEqual("x a a", string.Join(' ', second));
        Assert.AreEqual("a b", string.Join(' ', first));
        AssertSaid();
    }

    [TestMethod]
    public void ACopyOfWhatOnlyMoves_GoesOnlyToOtherApps()
    {
        var (first, second) = (new BindableList<string>(["a", "b"]), new BindableList<string>(["x"]));
        using var app = Show(KeyboardStyle.Windows, Create("First", first), Create("Second", second));
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("a", app.System.Clipboard.Data?.Text);
        app.Find(Role.ListItem, "x").Click();
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("x", string.Join(' ', second));
        Assert.AreEqual("a b", string.Join(' ', first));
    }

    [TestMethod]
    public void RowsThatAreCut_GoToAnotherPlaceOfTheirOwnList()
    {
        var items = new BindableList<string>(["a", "b", "c", "d"]);
        using var app = Show(KeyboardStyle.Windows, new ListView<string, string>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), Name = "List" }.CanMoveItems());
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.X, KeyModifiers.Control);
        app.Find(Role.ListItem, "c").Click();
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("b c a d", string.Join(' ', items));
    }

    [TestMethod]
    public void TheTextOfAnotherApp_GoesToATargetForTexts_AndACutThatIsNotPastedEnds()
    {
        var (first, second) = (new BindableList<string>(["a", "b"]), new BindableList<string>(["x"]));
        using var app = Show(KeyboardStyle.Windows, Create("First", first), Create("Second", second));
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.X, KeyModifiers.Control);
        app.System.Clipboard.Data = null;
        app.System.Clipboard.Text = "z";
        app.Find(Role.ListItem, "x").Click();
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("x z", string.Join(' ', second));
        Assert.AreEqual("a b", string.Join(' ', first));
        AssertSaid("First ended None");
    }

    [TestMethod]
    [DataRow(false, "drop a.txt Copy")]
    [DataRow(true, "drop a.txt Move")]
    public void FilesOfAnotherApp_AreMovedWhenTheyWereCut(bool isCut, string expected)
    {
        var target = new Button("Target").Drop((DropEvent e, FileList files) => _said.Add($"drop {string.Join(' ', files.Select(static file => file.Name))} {e.Effect}"));
        using var app = Show(KeyboardStyle.Windows, target);
        app.System.Clipboard.Data = new ClipboardData { Files = new FileList(["/tmp/a.txt"]), IsCut = isCut };
        app.Find(Role.Button, "Target").Focus();
        app.PressKey(Key.V, KeyModifiers.Control);
        AssertSaid(expected);
    }

    [TestMethod]
    public void ARepeatedKey_PastesOnce()
    {
        var target = new Button("Target").Drop((DropEvent e, string text) => _said.Add($"drop {text}"));
        using var app = Show(KeyboardStyle.Windows, target);
        app.System.Clipboard.Text = "z";
        app.Find(Role.Button, "Target").Focus();
        app.PressKey(Key.V, KeyModifiers.Control);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.V, Modifiers = KeyModifiers.Control, IsRepeat = true });
        AssertSaid("drop z");
    }

    [TestMethod]
    public void AFieldKeepsItsOwnPaste()
    {
        var field = new TextBox { Name = "Field" };
        var target = new Plate(field).Drop((DropEvent e, string text) => _said.Add($"drop {text}"));
        using var app = Show(KeyboardStyle.Windows, target);
        app.System.Clipboard.Text = "z";
        app.Find(Role.TextBox, "Field").Focus();
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("z", field.Text);
        AssertSaid();
    }

    [TestMethod]
    public void ADataGridWithTheDataOfTheApp_CopiesThat()
    {
        var items = new BindableList<string>(["a", "b"]);
        var grid = new DataGrid<string, string>(items, static item => item) { Name = "Grid", Columns = { new TextColumn<string>("Name", static item => item) } }
            .DragItems(static rows => new DragData(new Rows(rows, null!), "rows " + string.Join(' ', rows)));
        using var app = Show(KeyboardStyle.Windows, grid);
        app.Find(Role.Grid, "Grid").Focus();
        app.PressKey(Key.Home);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("rows a", app.System.Clipboard.Data?.Text);
    }

    [TestMethod]
    public void Copy_TakesWhatIsSelected_AndNotTheCurrentRowBesideIt()
    {
        var items = new BindableList<string>(["a", "b", "c"]);
        using var app = Show(KeyboardStyle.Windows, Create("List", items));
        var list = Find<string>(app, "List");

        // Without a current row.
        app.Run(() => list.Focus());
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("a\nb\nc", app.System.Clipboard.Data?.Text);

        // The user has taken the current one out.
        app.Run(() =>
        {
            list.GoTo(1);
            list.Selection.Clear();
            list.Selection.Add(["a", "c"]);
        });
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("a\nc", app.System.Clipboard.Data?.Text);
        app.Run(() => list.Selection.Clear());
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("b", app.System.Clipboard.Data?.Text);
    }

    [TestMethod]
    public void Cut_DoesNothing_WhileAFilterHidesWhatIsSelected()
    {
        var (items, term) = (new BindableList<string>(["a", "b", "c"]), new State<string>(""));
        using var app = Show(KeyboardStyle.Windows, Create("List", items).Filter(() => term.Value is var text ? item => text.Length == 0 || item == text : null));
        var list = Find<string>(app, "List");
        app.Find(Role.ListItem, "a").Click();
        app.Run(() => term.Value = "b");
        app.PressKey(Key.Down, KeyModifiers.Control);
        Assert.AreEqual(0, list.CurrentIndex);
        Assert.IsTrue(list.Selection.Contains("a"), "A filter takes nothing out of the selection.");
        app.PressKey(Key.X, KeyModifiers.Control);
        Assert.IsNull(app.System.Clipboard.Data, "Nobody has selected b.");
        app.Run(() => term.Value = "");
        app.PressKey(Key.X, KeyModifiers.Control);
        Assert.AreEqual("a", app.System.Clipboard.Data?.Text);
    }

    private ListView<string, string> Create(string name, BindableList<string> items, DropEffect allowed = DropEffect.Move)
        => new ListView<string, string>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), Name = name, ItemText = static item => item, SelectionMode = SelectionMode.Several }
            .DragItems(rows => new DragData(new Rows(rows, items))
            {
                Allowed = allowed,
                Ended = effect =>
                {
                    _said.Add($"{name} ended {effect}");
                    if (effect == DropEffect.Move)
                    {
                        foreach (var row in rows)
                        {
                            items.Remove(row);
                        }
                    }
                },
            })
            .DropBetweenItems((DropEvent e, int index, Rows rows) =>
            {
                for (var i = 0; i < rows.Items.Count; i++)
                {
                    items.Insert(index + i, rows.Items[i]);
                }
            })
            .DropBetweenItems((DropEvent e, int index, string text) => items.Insert(index, text));

    private static ListView<T, T> Find<T>(TestApplication app, string name) where T : notnull
        => app.Find<ListView<T, T>>(list => list.Name == name).Visual;

    private static TestApplication Show(KeyboardStyle style, params Visual[] content)
        => new(() => new Window("Test") { Width = 400, Height = 300, Content = new HStack(content) { Spacing = 20, Padding = new InsetsF64(20) } }, new TestOptions { KeyboardStyle = style });

    private void AssertSaid(params string[] expected) => Assert.AreEqual(string.Join("\n", expected), string.Join("\n", _said));

    private sealed record Rows(IReadOnlyList<string> Items, BindableList<string> From);
}
