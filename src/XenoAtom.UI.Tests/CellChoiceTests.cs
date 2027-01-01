// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A choice from a list in a cell is the end of the edit, in both grids.</summary>
[TestClass]
public sealed class CellChoiceTests
{
    private static readonly string[] s_states = ["Open", "Sent", "Paid"];

    private sealed class Invoice(int number)
    {
        public int Number => number;

        public string State { get; set; } = "Open";
    }

    private sealed class ChoiceEditor(Visual visual, Func<string> getValue) : CellEditor(visual)
    {
        public override object? Value => getValue();
    }

    /// <summary>A control of an app that is finished with a press of a button in it.</summary>
    private sealed class Flag : Visual
    {
        public Flag(State<string> value, bool isSaid)
        {
            AddChild(new Button("Flag").OnClicked(_ =>
            {
                value.Value = "Paid";
                if (isSaid)
                {
                    Raise(CellEditing.FinishedEvent);
                }
            }));
        }
    }

    /// <summary>One of the two grids with a cell that is edited with a control.</summary>
    private sealed record Sheet(Visual Grid, Func<bool> Begin, Func<bool> IsEditing, Func<string> GetValue);

    private static Sheet Create(bool hasItems, Func<State<string>, Visual> create, Func<string>? getValue = null)
    {
        if (hasItems)
        {
            var invoice = new Invoice(1);
            var grid = new DataGrid<Invoice, int>(new BindableList<Invoice>([invoice, new Invoice(2)]), static invoice => invoice.Number)
            {
                Columns = { new TextColumn<Invoice>("State", static invoice => invoice.State) { Write = static (invoice, text) => invoice.State = text, Editor = value => create(value) } },
            };
            return new Sheet(grid, grid.BeginEdit, () => grid.IsEditing, () => invoice.State);
        }

        var notes = new CellEditingTests.Notes(20, 6)
        {
            Editor = (_, _, text) =>
            {
                var value = new State<string>(text);
                return new ChoiceEditor(create(value), getValue ?? (() => value.Value));
            },
        };
        notes[0, 0] = "Open";
        var cells = new CellGrid(notes);
        return new Sheet(cells, cells.BeginEdit, () => cells.IsEditing, () => notes[0, 0]);
    }

    private static TestApplication Open(Sheet sheet)
    {
        var app = TestApplication.Show(sheet.Grid);
        app.Run(() => sheet.Grid.Focus());
        app.PressKey(Key.Home);
        app.Run(() => Assert.IsTrue(sheet.Begin()));
        return app;
    }

    private static Visual CreateSelect(State<string> value) => new Select<string>(value, s_states);

    private static Visual CreateComboBox(State<string> value) => new ComboBox(value, s_states);

    private static Visual CreateOnlyChoices(State<string> value) => new ComboBox<string>(value, s_states);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AClickInASelect_EndsTheEdit(bool hasItems)
    {
        var sheet = Create(hasItems, CreateSelect);
        using var app = Open(sheet);
        app.Find(Role.ComboBox).Click();
        Assert.IsTrue(sheet.IsEditing());
        app.Find(Role.ListItem, "Paid").Click();
        Assert.IsFalse(sheet.IsEditing());
        Assert.AreEqual("Paid", sheet.GetValue());
        Assert.IsTrue(sheet.Grid.IsFocused);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheKeysInASelect_EndTheEditWithEnter_AndEscapeClosesOnlyTheList(bool hasItems)
    {
        var sheet = Create(hasItems, CreateSelect);
        using var app = Open(sheet);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.PressKey(Key.Down);
        app.PressKey(Key.Escape);
        Assert.IsTrue(sheet.IsEditing());
        Assert.IsEmpty(app.FindAll(Role.ListItem));
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.PressKey(Key.Down);
        Assert.IsTrue(sheet.IsEditing());
        app.PressKey(Key.Enter);
        Assert.IsFalse(sheet.IsEditing());
        Assert.AreEqual("Sent", sheet.GetValue());

        // The next Escape leaves the cell as it was.
        app.Run(() => Assert.IsTrue(sheet.Begin()));
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.PressKey(Key.Down);
        app.PressKey(Key.Escape);
        app.PressKey(Key.Escape);
        Assert.IsFalse(sheet.IsEditing());
        Assert.AreEqual("Sent", sheet.GetValue());
    }

    [TestMethod]
    [DataRow(true, true)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(false, false)]
    public void AChoiceInAComboBox_EndsTheEdit(bool hasItems, bool hasOnlyChoices)
    {
        foreach (var hasMouse in new[] { false, true })
        {
            var sheet = Create(hasItems, hasOnlyChoices ? CreateOnlyChoices : CreateComboBox);
            using var app = Open(sheet);
            app.PressKey(Key.Down, KeyModifiers.Alt);
            Assert.HasCount(3, app.FindAll(Role.ListItem));
            if (hasMouse)
            {
                app.Find(Role.ListItem, "Sent").Click();
            }
            else
            {
                app.PressKey(Key.Down);
                app.PressKey(Key.Escape);
                Assert.IsTrue(sheet.IsEditing());
                app.PressKey(Key.Down, KeyModifiers.Alt);
                app.PressKey(Key.Down);
                Assert.IsTrue(sheet.IsEditing());
                app.PressKey(Key.Enter);
            }

            Assert.IsFalse(sheet.IsEditing());
            Assert.AreEqual("Sent", sheet.GetValue());
        }
    }

    [TestMethod]
    public void TheSameChoiceAgain_EndsTheEditToo()
    {
        var sheet = Create(hasItems: true, CreateSelect);
        using var app = Open(sheet);
        app.PressKey(Key.Enter);
        Assert.IsTrue(sheet.IsEditing());
        app.PressKey(Key.Enter);
        Assert.IsFalse(sheet.IsEditing());
        Assert.AreEqual("Open", sheet.GetValue());
    }

    [TestMethod]
    public void ADayInTheCalendar_EndsTheEdit()
    {
        var day = new State<DateOnly?>(new DateOnly(2027, 1, 4));
        var sheet = Create(hasItems: false, _ => new DatePicker(day), () => day.Value!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        using var app = Open(sheet);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.PressKey(Key.Right);
        Assert.IsTrue(sheet.IsEditing());
        app.PressKey(Key.Enter);
        Assert.IsFalse(sheet.IsEditing());
        Assert.AreEqual("2027-01-05", sheet.GetValue());
    }

    [TestMethod]
    [DataRow(true, true)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(false, false)]
    public void AControlOfAnApp_SaysThatItHasFinished(bool hasItems, bool isSaid)
    {
        var sheet = Create(hasItems, value => new Flag(value, isSaid));
        using var app = Open(sheet);
        app.Find(Role.Button, "Flag").Click();
        Assert.AreEqual(!isSaid, sheet.IsEditing());
        Assert.AreEqual(isSaid ? "Paid" : "Open", sheet.GetValue());
    }

    [TestMethod]
    public void AChoiceInsideOfALargerEditor_EndsNothing()
    {
        var sheet = Create(hasItems: true, static value => new HStack(CreateSelect(value), new Button("Now")));
        using var app = Open(sheet);
        app.Find(Role.ComboBox).Click();
        app.Find(Role.ListItem, "Paid").Click();
        Assert.IsTrue(sheet.IsEditing());
    }
}
