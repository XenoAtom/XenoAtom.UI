// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A column whose cells are of another kind in each row, cells that only some items let somebody change, and editors of an app.</summary>
[TestClass]
public sealed class DataGridMixedTests
{
    private enum Kind
    {
        Section,
        Text,
        Number,
        Check,
    }

    [TestMethod]
    public void EachRow_ShowsAndChangesItsOwnKind()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Assert.IsTrue(app.Exists(Role.Row, "Studio"));
        Assert.IsTrue(app.Exists(Role.Row, "Tempo, 120"));
        Assert.IsTrue(app.Exists(Role.Row, "Metronome, No"));

        // A click turns the check box, and nothing else.
        Click(app, grid, 3, 1);
        Assert.IsTrue(items[3].IsOn);
        app.PressKey(Key.Space);
        Assert.IsFalse(items[3].IsOn);
        app.PressKey(Key.F2);
        Assert.IsFalse(grid.IsEditing);

        // A number has the field of a number, a text one of a text.
        app.PressKey(Key.Up);
        app.PressKey(Key.Enter);
        Assert.AreEqual("Value", app.Find(Role.NumberBox).Name);
        app.Type("-4");
        app.PressKey(Key.Enter);
        Assert.IsTrue(grid.IsEditing);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("90");
        app.PressKey(Key.Enter);
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual(90, items[2].Number);
        app.PressKey(Key.Up);
        app.PressKey(Key.Enter);
        app.Type("Ada");
        app.PressKey(Key.Enter);
        Assert.AreEqual("Ada", items[1].Text);

        // Nobody writes in an empty cell.
        app.PressKey(Key.Up);
        app.PressKey(Key.Enter);
        Assert.IsFalse(grid.IsEditing);
        app.Run(() => Assert.IsFalse(grid.BeginEdit()));
    }

    [TestMethod]
    public void AnItemOfAnotherKind_DoesNotGetTheValueOfTheOldOne()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Click(app, grid, 2, 1);
        app.PressKey(Key.Enter);
        app.Type("7");
        app.Run(() => items[2] = new Setting("Tempo", Kind.Text) { Text = "fast" });
        app.Turn();
        app.PressKey(Key.Enter);
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual(0, items[2].Number);
        Assert.AreEqual("fast", items[2].Text);
    }

    [TestMethod]
    public void CellsThatCannotBeWritten_AreLeftOut()
    {
        var items = new BindableList<Setting>([new("Fixed", Kind.Text), new("Free", Kind.Text)]);
        var grid = new DataGrid<Setting, string>(items, static item => item.Name)
        {
            Columns =
            {
                new TextColumn<Setting>("Text", static item => item.Text) { Write = static (item, text) => item.Text = text, CanWrite = static item => item.Name != "Fixed" },
                new CheckColumn<Setting>("On", static item => item.IsOn) { Write = static (item, isOn) => item.IsOn = isOn, CanWrite = static item => item.Name != "Fixed" },
                new NumberColumn<Setting, double>("Number", static item => item.Number) { Write = static (item, number) => item.Number = number },
            },
        };
        using var app = Show(grid);
        Click(app, grid, 0, 1);
        Assert.IsFalse(items[0].IsOn);
        Click(app, grid, 1, 1);
        Assert.IsTrue(items[1].IsOn);

        // Without a cell that somebody can write in under the keys, it is the first one of this item.
        app.PressKey(Key.Home);
        app.PressKey(Key.F2);
        Assert.AreEqual("Number", app.Find(Role.NumberBox).Name);
        app.PressKey(Key.Escape);
        app.PressKey(Key.End);
        app.PressKey(Key.Left);
        app.PressKey(Key.Left);
        app.PressKey(Key.F2);
        Assert.AreEqual("Text", app.Find(Role.TextBox).Name);

        // What is refused while somebody writes is not written.
        app.Type("x");
        app.Run(() => items[1] = new Setting("Fixed", Kind.Text));
        app.Turn();
        Assert.IsFalse(items.Any(static item => item.Text == "x"));
    }

    [TestMethod]
    public void AColumnOfTheApp_HasAnEditorAndAToggle()
    {
        var items = new BindableList<Setting>([new("One", Kind.Number), new("Two", Kind.Number)]);
        var grid = new DataGrid<Setting, string>(items, static item => item.Name) { Columns = { new StarsColumn(canToggle: false), new StarsColumn(canToggle: true) } };
        using var app = Show(grid);
        Click(app, grid, 0, 0);
        app.PressKey(Key.Enter);
        app.Type("9");
        app.PressKey(Key.Enter);
        Assert.IsTrue(grid.IsEditing);
        app.PressKey(Key.Backspace);
        app.Type("4");
        app.PressKey(Key.Enter);
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual(4, items[0].Number);
        Click(app, grid, 0, 1);
        Assert.AreEqual(5, items[0].Number);
        app.PressKey(Key.Space);
        Assert.AreEqual(0, items[0].Number);
    }

    [TestMethod]
    public void VisualsInAMixedColumn_AreRefused()
    {
        var visual = new VisualColumn<Setting>("Button", static _ => new Button("Go"), static _ => "");
        var grid = new DataGrid<Setting, string>(new BindableList<Setting>([new("One", Kind.Text)]), static item => item.Name) { Columns = { new MixedColumn<Setting>("Value", _ => visual) } };
        var error = Assert.Throws<InvalidOperationException>(() => Show(grid).Dispose());
        Assert.Contains("Button", error.Message);
    }

    [TestMethod]
    public void EachRow_LooksLikeItsKind()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        app.Verify();
    }

    private static (DataGrid<Setting, string> Grid, BindableList<Setting> Items) Create()
    {
        var items = new BindableList<Setting>(
        [
            new("Studio", Kind.Section),
            new("Engineer", Kind.Text) { Text = "Grace" },
            new("Tempo", Kind.Number) { Number = 120 },
            new("Metronome", Kind.Check),
            new("Count-in", Kind.Check) { IsOn = true },
            new("Level", Kind.Number) { Number = 82.5 },
        ]);
        var text = new TextColumn<Setting>("Text", static item => item.Text) { Write = static (item, value) => item.Text = value };
        var number = new NumberColumn<Setting, double>("Number", static item => item.Number) { Write = static (item, value) => item.Number = value, Validate = static value => value >= 0 ? null : "Use 0 or more.", Unit = "BPM" };
        var level = new NumberColumn<Setting, double>("Level", static item => item.Number) { Write = static (item, value) => item.Number = value, Unit = "%" };
        var check = new CheckColumn<Setting>("Check", static item => item.IsOn) { Write = static (item, isOn) => item.IsOn = isOn };
        return (new DataGrid<Setting, string>(items, static item => item.Name)
        {
            Name = "Settings",
            Columns =
            {
                new TextColumn<Setting>("Setting", static item => item.Name) { Width = Track.Share(1) },
                new MixedColumn<Setting>("Value", item => item.Kind switch { Kind.Number => item.Name == "Level" ? level : number, Kind.Check => check, Kind.Text => text, _ => null }) { Width = Track.Fixed(140) },
            },
        }, items);
    }

    private static TestApplication Show(Visual grid)
        => new(() => new Window("Test") { Width = 400, Height = 260, Content = grid }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows, Culture = CultureInfo.InvariantCulture });

    private static void Click(TestApplication app, DataGrid<Setting, string> grid, int row, int column)
    {
        app.Advance(TimeSpan.FromSeconds(2));
        var cells = ((DataGridRow)grid.Rows.Find(row)!).ScrolledPart;
        var place = cells.Columns.Bind.Places.Peek()!.Items[column];
        var at = cells.GetPositionInWindow() + new SizeF64(place.Left + (place.Width / 2), cells.Size.Height / 2);
        app.MovePointer(at);
        app.PointerDown();
        app.PointerUp();
        app.Turn();
    }

    private sealed class Setting(string name, Kind kind)
    {
        private readonly State<(string Text, double Number, bool IsOn)> _value = new(("", 0, false));

        public string Name => name;

        public Kind Kind => kind;

        public string Text
        {
            get => _value.Value.Text;
            set => _value.Value = _value.Value with { Text = value };
        }

        public double Number
        {
            get => _value.Value.Number;
            set => _value.Value = _value.Value with { Number = value };
        }

        public bool IsOn
        {
            get => _value.Value.IsOn;
            set => _value.Value = _value.Value with { IsOn = value };
        }
    }

    /// <summary>What an app can write itself, with public members only.</summary>
    private sealed class StarsColumn(bool canToggle) : DataGridColumn<Setting>(canToggle ? "Next" : "Stars")
    {
        protected internal override void Show(Setting item, in CellWriter cell) => cell.Text(GetText(item));

        protected internal override string GetText(Setting item) => new('*', (int)item.Number);

        protected internal override bool CanEdit(Setting item) => !canToggle;

        protected internal override DataGridCellEditor<Setting> CreateEditor(Setting item) => new Editor(new State<string>(""));

        protected internal override bool CanToggle(Setting item) => canToggle;

        protected internal override void Toggle(Setting item) => item.Number = (item.Number + 1) % 6;

        private sealed class Editor(State<string> text) : DataGridCellEditor<Setting>(new TextBox().Text(text))
        {
            public override string? Error => text.Value is ['0' or '1' or '2' or '3' or '4' or '5'] ? null : "Use 0 to 5.";

            public override void Write(Setting item) => item.Number = text.Value[0] - '0';
        }
    }
}
