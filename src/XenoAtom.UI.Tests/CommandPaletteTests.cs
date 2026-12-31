// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The palette with all commands of an app.</summary>
[TestClass]
public sealed class CommandPaletteTests
{
    private readonly List<string> _log = [];
    private readonly State<bool> _hasDocument = new(true);
    private readonly TextBox _name = new() { Name = "Name" };
    private readonly CommandPalette _palette;
    private readonly MenuBar _bar;
    private readonly Command _save;

    public CommandPaletteTests()
    {
        _save = new Command("Save", () => _log.Add("save")) { Gesture = KeyGesture.Primary(Key.S), Icon = Icons.Save, CanExecute = () => _hasDocument.Value };
        _bar = new MenuBar(
            new MenuBarItem("File", new MenuItem(Create("New", Key.N)), new MenuItem(_save), new MenuItem("Recent", new MenuItem(Create("Take 7"))), new MenuSeparator(), new MenuItem(Create("Delete…")) { IsDanger = true }),
            new MenuBarItem("View", new MenuItem(new Command("Side bar", () => _log.Add("side")) { CheckedWhen = static () => true })));
        _palette = new CommandPalette().Add(_bar).Add("Services", () => [Create("Restart melody.network", Key.R), Create("Restart melody.notes"), Create("Réglages")]);
    }

    [TestMethod]
    [DataRow("Nocturne")]
    [DataRow("Aubade")]
    [DataRow("Marcato")]
    [DataRow("Large")]
    [DataRow("Draft")]
    [DataRow("RightToLeft")]
    public void Open_LooksLikeTimbre(string name)
    {
        using var app = Show();
        app.Window.Use(name switch { "Aubade" or "RightToLeft" => Theme.Aubade, "Marcato" => Theme.Marcato, _ => Theme.Nocturne } with { TextScale = name == "Large" ? 2 : 1 });
        app.Window.FlowDirection = name == "RightToLeft" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        app.Window.Use(name == "Draft" ? new DraftSkin() : Skin.Default);
        Choose(app, "take 7");
        Open(app);
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        app.Find(Role.ListItem, "Side bar").Hover();
        app.Capture().Verify(name);
    }

    [TestMethod]
    [DataRow("Found", "rest n")]
    [DataRow("Nothing", "xyz")]
    public void Results_LookLikeTimbre(string name, string text)
    {
        using var app = Show();
        Open(app);
        app.Type(text);
        app.Capture().Verify(name);
    }

    [TestMethod]
    [DataRow("save", "Save")]
    [DataRow("SAVE", "Save")]
    [DataRow("sa", "Save")]
    [DataRow("ne", "New, Restart melody.network", DisplayName = "A start of the name is before one of a word")]
    [DataRow("net", "Restart melody.network")]
    [DataRow("n rest", "Restart melody.network, Restart melody.notes", DisplayName = "The parts have no order")]
    [DataRow("services not", "Restart melody.notes", DisplayName = "The name of the group counts too")]
    [DataRow("reg", "Réglages")]
    [DataRow("rég", "Réglages")]
    [DataRow("7", "Recent: Take 7")]
    [DataRow("  bar  ", "Side bar")]
    [DataRow("xyz", "")]
    [DataRow("\ud800", "", DisplayName = "Half of a character")]
    public void Text_FindsCommands(string text, string expected)
    {
        using var app = Show();
        Open(app);
        app.Find(Role.SearchBox, "Find a command").Fill(text);
        Assert.AreEqual(expected, string.Join(", ", GetShown(app)));
        Assert.AreEqual(expected.Split(", ")[0], GetCurrent(app) ?? "");
    }

    [TestMethod]
    public void Keyboard_ChoosesACommand_AndRunsItWhereTheUserWas()
    {
        Visual? source = null;
        using var app = Show();
        app.Window.Commands.Add(new Command("Where", context => source = context.Source));
        _name.Focus();
        Open(app);
        Assert.IsFalse(_name.IsFocused);
        Assert.AreEqual("New", GetCurrent(app));
        app.PressKey(Key.Down);
        Assert.AreEqual("Save", GetCurrent(app));
        app.PressKey(Key.Up);
        app.PressKey(Key.Up);
        Assert.AreEqual("New", GetCurrent(app));

        app.Type("whe");
        app.PressKey(Key.Enter);
        Assert.IsFalse(_palette.IsOpen);
        Assert.AreSame(_name, source);
        Assert.IsTrue(_name.IsFocused);
        Assert.IsEmpty(app.Window.Layers);
        Assert.AreEqual("", _name.Text);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Pointer_RunsACommand(bool isByTool)
    {
        using var app = Show();
        Open(app);
        var row = app.Find(Role.ListItem, "Side bar");
        if (isByTool)
        {
            row.Press();
        }
        else
        {
            row.Click();
        }

        Assert.AreEqual("side", string.Join(", ", _log));
        Assert.IsFalse(_palette.IsOpen);
    }

    [TestMethod]
    public void Escape_AndAPressBeside_Close()
    {
        var closed = 0;
        _palette.Closed += (_, _) => closed++;
        using var app = Show();
        _name.Focus();
        Open(app);
        app.Type("sa");
        app.PressKey(Key.Escape);
        Assert.IsFalse(_palette.IsOpen, "Also when there is a text.");
        Assert.IsTrue(_name.IsFocused);
        Open(app);
        Assert.HasCount(9, GetShown(app), "It begins anew, and has what the field can do.");
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(5, 390), Button = PointerButton.Left });
        app.Turn();
        Assert.IsFalse(_palette.IsOpen);
        Assert.AreEqual(2, closed);
        Assert.IsEmpty(_log);
    }

    [TestMethod]
    public void CommandsThatCannotRun_AreNotThere()
    {
        using var app = Show();
        _hasDocument.Value = false;
        _bar.Items[1].IsVisible = false;
        Open(app);
        CollectionAssert.AreEqual(new[] { "New", "Recent: Take 7", "Delete…", "Restart melody.network", "Restart melody.notes", "Réglages" }, GetShown(app));
    }

    [TestMethod]
    public void ACommandThatIsOffMeanwhile_StaysAndDoesNothing()
    {
        using var app = Show();
        Open(app);
        app.Type("save");
        _hasDocument.Value = false;
        app.PressKey(Key.Enter);
        Assert.IsTrue(_palette.IsOpen);
        Assert.IsFalse(app.Find(Role.ListItem, "Save").IsEnabled);
        Assert.IsEmpty(_log);
    }

    [TestMethod]
    public void ACommandInTheWindowAndInAMenu_IsThereOnce()
    {
        using var app = Show();
        app.Window.Commands.Add(_save);
        app.Window.Commands.Add(Create("Lonely"));
        Open(app);
        Assert.HasCount(1, GetShown(app).FindAll(static text => text == "Save"));
        Assert.AreEqual("FILE, VIEW, SERVICES, OTHER", string.Join(", ", GetHeaders(app)));
    }

    [TestMethod]
    public void LastUsed_ComesFirst()
    {
        using var app = Show();
        Choose(app, "notes");
        Choose(app, "take");
        Open(app);
        Assert.AreEqual("LAST USED, FILE, VIEW, SERVICES", string.Join(", ", GetHeaders(app)));
        Assert.AreEqual("Recent: Take 7, Restart melody.notes", string.Join(", ", GetShown(app)[..2]));
        Assert.HasCount(8, GetShown(app), "Each one is there once.");
        app.Type("restart");
        Assert.AreEqual("SERVICES", string.Join(", ", GetHeaders(app)));
        Assert.AreEqual("Restart melody.notes, Restart melody.network", string.Join(", ", GetShown(app)), "It is before one that matches as well.");
    }

    [TestMethod]
    public void OneGroup_HasNoHeader()
    {
        using var app = Show();
        app.Window.Commands.Add(Create("One"));
        app.Window.Commands.Add(Create("Two"));
        var palette = new CommandPalette();
        palette.Open(app.Window);
        app.Turn();
        Assert.IsEmpty(GetHeaders(app));
        CollectionAssert.IsSubsetOf(new[] { "One", "Two" }, GetShown(app));
        app.Type("two");
        app.PressKey(Key.Enter);
        Assert.AreEqual("Two", _log.Single());
        palette.Open(app.Window);
        app.Turn();
        Assert.AreEqual("LAST USED, OTHER", string.Join(", ", GetHeaders(app)));
        app.Type("o");
        Assert.IsEmpty(GetHeaders(app));
    }

    [TestMethod]
    public void InADialog_OnlyItsCommandsAreThere()
    {
        using var app = Show();
        var field = new TextBox { Name = "Answer" };
        var dialog = new Dialog("Really?", field, DialogButton.Ok);
        _ = dialog.ShowAsync(_name);
        app.Turn();
        field.Commands.Add(Create("In the dialog"));
        field.Focus();
        app.Window.Commands.Add(Create("Behind"));
        Open(app);
        Assert.Contains("In the dialog", GetShown(app));
        Assert.DoesNotContain("Behind", GetShown(app));
        Assert.DoesNotContain("New", GetShown(app));
        app.Type("in the");
        app.PressKey(Key.Enter);
        Assert.AreEqual("In the dialog", _log.Single());
        Assert.IsTrue(field.IsFocused);
    }

    [TestMethod]
    public void AnOpenMenu_ClosesFirst()
    {
        using var app = Show();
        app.Find(Role.MenuItem, "File").Click();
        app.Turn();
        Open(app);
        Assert.HasCount(1, app.Window.Layers);
        app.Type("new");
        app.PressKey(Key.Enter);
        Assert.AreEqual("New", _log.Single());
    }

    [TestMethod]
    public void AScreenReader_HearsTheCommandAndTheNumber()
    {
        using var app = Show();
        Open(app);
        var field = app.Find(Role.SearchBox, "Find a command");
        Assert.IsTrue(field.IsFocused);
        Assert.AreEqual("New", GetActive(app));
        app.Type("notes");
        Assert.AreEqual("Restart melody.notes", GetActive(app));
        Assert.AreEqual("1 of 8", app.Find(Role.Status).Name);
        app.Type("x");
        Assert.IsNull(GetActive(app));
        Assert.AreEqual("0 of 8", app.Find(Role.Status).Name);
    }

    [TestMethod]
    public void ThePlate_KeepsItsHeightAndItsPlace()
    {
        using var app = Show();
        Open(app);
        var plate = app.Window.Layers[0].Content;
        var (place, size) = (plate.GetPositionInWindow(), plate.Size);
        Assert.AreEqual((app.Window.Size.Width - 560) / 2, place.X, .5);
        app.Type("notes");
        Assert.AreEqual((place, size), (plate.GetPositionInWindow(), plate.Size));
        app.Type("zzz");
        Assert.AreEqual((place, size), (plate.GetPositionInWindow(), plate.Size));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASmallWindow_CutsNothingOff(bool hasWindows)
    {
        using var app = Show(new SizeF64(300, 240), hasWindows);
        Open(app);
        var layer = app.Window.Layers[0];
        Assert.AreEqual(hasWindows, layer.HasWindow);
        var (place, size) = (layer.Content.GetPositionInWindow(), layer.Content.Size);
        Assert.AreEqual(hasWindows ? new SizeF64(560, 355) : new SizeF64(300 - (2 * Layer.EdgeMargin), 195), size);
        Assert.AreEqual((300 - size.Width) / 2, place.X, .5);
        for (var i = 0; i < 8; i++)
        {
            app.PressKey(Key.PageDown);
        }

        Assert.AreEqual("Réglages", GetCurrent(app));
    }

    [TestMethod]
    public void Open_Verifies()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => _palette.Open(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => _palette.Add(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => _palette.Add(null!, static () => []));
        Assert.ThrowsExactly<ArgumentNullException>(() => _palette.Add("Group", null!));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new CommandPalette { Width = 0 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new CommandPalette { Width = double.PositiveInfinity });
        _palette.Close();
        Assert.IsFalse(_palette.IsOpen);
    }

    /// <summary>
    /// With very many commands, each key is answered in the next frame. The limit is far above what it needs, and the fastest of some keys counts, for a computer
    /// that does much else.
    /// </summary>
    [TestMethod]
    public void ManyCommands_AreFast()
    {
        var commands = Enumerable.Range(0, 5000).Select(i => Create($"Restart the service number {i}")).ToArray();
        var palette = new CommandPalette().Add("Services", () => commands);
        using var app = Show();
        app.Run(() => palette.Open(app.Window));
        app.Type("9");
        app.Type("9");
        var fastest = TimeSpan.MaxValue;
        for (var i = 0; i < 5; i++)
        {
            var start = Stopwatch.GetTimestamp();
            app.Type("8");
            var time = Stopwatch.GetElapsedTime(start);
            fastest = time < fastest ? time : fastest;
            Assert.AreEqual("Restart the service number 998", GetCurrent(app));
            app.PressKey(Key.Backspace);
        }

        Assert.IsLessThan(200, fastest.TotalMilliseconds);
    }

    [TestMethod]
    public void TheKeys_AllocateNothing()
    {
        using var app = Show();
        Open(app);
        GoThrough();
        Assert.AreEqual(0, app.Allocations(GoThrough));

        void GoThrough()
        {
            for (var i = 0; i < 7; i++)
            {
                app.PressKey(Key.Down);
            }

            for (var i = 0; i < 7; i++)
            {
                app.PressKey(Key.Up);
            }
        }
    }

    private static string? GetActive(TestApplication app)
        => app.Find(Role.SearchBox, "Find a command").As<SearchBox>().Visual is var field && field.Results is ILeadsKeys { ActiveItem: CommandRow row } ? row.Text : null;

    private static string? GetCurrent(TestApplication app) => FindAll<CommandRow>(app.Window).Find(static row => row.IsCurrent)?.Text;

    private static List<string> GetHeaders(TestApplication app) => FindAll<ListHeader>(app.Window).OrderBy(static row => row.Index).Select(row => app.FindAll(Role.Heading).First(node => node.As<ListHeader>().Visual == row).Name ?? "").ToList();

    private static List<string> GetShown(TestApplication app) => FindAll<CommandRow>(app.Window).OrderBy(static row => row.Index).Select(static row => row.Text).ToList();

    private static List<T> FindAll<T>(Window window) where T : ItemRow
    {
        var found = new List<T>();
        foreach (var layer in window.Layers)
        {
            Visit(layer);
        }

        return found;

        void Visit(Visual visual)
        {
            foreach (var child in visual.Children)
            {
                if (child is T { Index: >= 0, IsEffectivelyVisible: true } row)
                {
                    found.Add(row);
                }

                Visit(child);
            }
        }
    }

    [TestMethod]
    public void ASmallWindow_ShowsTheCurrentCommand()
    {
        using var app = Show(new SizeF64(300, 130));
        Open(app);
        app.FinishMotion();
        var list = app.Find(Role.List).As<ItemsView>().Visual;
        var row = list.Rows.Find(list.CurrentIndex)!;
        Assert.AreEqual(Math.Min(row.Size.Height, list.ScrollPart.Viewport.Height), Inspection.SnapshotBuilder.GetVisibleBounds(row).Height, .5);
    }

    private Command Create(string text, Key key = Key.None) => new(text, () => _log.Add(text)) { Gesture = key == Key.None ? default : KeyGesture.Primary(key) };

    private void Open(TestApplication app)
    {
        app.Run(() => _palette.Open(app.Window));
        app.Turn();
        Assert.IsTrue(_palette.IsOpen);
    }

    private void Choose(TestApplication app, string text)
    {
        Open(app);
        app.Type(text);
        app.PressKey(Key.Enter);
        Assert.IsFalse(_palette.IsOpen);
        _log.Clear();
    }

    private TestApplication Show(SizeF64? size = null, bool hasWindows = false) => new(() => new Window("Test")
    {
        Width = size?.Width ?? 700,
        Height = size?.Height ?? 500,
        Content = new VStack(_bar, _name),
    }, new TestOptions { Features = hasWindows ? new TestOptions().Features : new TestOptions().Features & ~PlatformFeatures.Popups });
}
