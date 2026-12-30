// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A field with a list of choices, for any text and for one of the choices.</summary>
[TestClass]
public sealed class ComboBoxTests
{
    private static readonly string[] s_places = ["Aachen", "Genève", "New Delhi", "New York", "Old New Town", "Renew", "York"];

    [TestMethod]
    public void Choice_KeepsTheContract() => ControlContract.Verify(
        static probe => new ComboBox<string>("New York", s_places) { Name = "Place" }.OnChosen(probe.Acted),
        new ContractOptions { Change = static control => ((ComboBox<string>)control).Value = s_places[1 - Math.Clamp(((ComboBox<string>)control).ChosenIndex, 0, 1)] });

    [TestMethod]
    public void Text_KeepsTheContract() => ControlContract.Verify(
        static probe => new ComboBox("New York", s_places) { Name = "Place" }.OnChosen(probe.Acted),
        new ContractOptions { Change = static control => ((ComboBox)control).Text = s_places[1 - Math.Clamp(((ComboBox)control).ChosenIndex, 0, 1)] });

    [TestMethod]
    public void ComboBox_LooksLikeTimbre() => StateSheet.Capture(static () => new ComboBox<string>("New York", s_places) { Name = "Place", Width = 160 }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            ControlState.Focused,
            ControlState.Disabled,
            new("Fits nothing", static (app, control) =>
            {
                control.As<ComboBox<string>>().Visual.Focus();
                app.Type("x");
            }),
            new("Can be emptied", static (_, control) => control.As<ComboBox<string>>().Visual.IsClearable = true),
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    [TestMethod]
    [DataRow("Nocturne", false, false)]
    [DataRow("Aubade", false, false)]
    [DataRow("Marcato", false, false)]
    [DataRow("Draft", false, true)]
    [DataRow("RightToLeft", true, false)]
    public void Open_LooksLikeTimbre(string name, bool isRightToLeft, bool isDraft)
    {
        var combo = new ComboBox<string>("New York", s_places) { Name = "Place" };
        using var app = Show(combo, new SizeF64(300, 260));
        app.Window.Use(name switch { "Aubade" or "RightToLeft" => Theme.Aubade, "Marcato" => Theme.Marcato, _ => Theme.Nocturne });
        app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        app.Window.Use(isDraft ? new DraftSkin() : Skin.Default);
        combo.Focus();
        app.PressKey(Key.Down);
        app.PressKey(Key.Up);
        app.Find(Role.ListItem, "Aachen").Hover();
        app.FinishMotion();
        app.Capture().Verify(name);
    }

    [TestMethod]
    public void Letters_FindWhatBeginsWithThem_ThenWordsThatDo_ThenTheRest()
    {
        var (value, chosen) = (new State<string>("Aachen"), 0);
        var combo = new ComboBox<string>(value, s_places) { Name = "Place" }.OnChosen(_ => chosen++);
        using var app = Show(combo);
        Begin(app, combo);
        app.Type("new");
        CollectionAssert.AreEqual(new[] { "New Delhi", "New York", "Old New Town", "Renew" }, GetRows(app));
        Assert.AreEqual("New Delhi", GetCurrent(app), "Enter takes the best one.");
        Assert.AreEqual(("Aachen", 0), (value.Value, chosen), "Nobody has chosen yet.");
        app.PressKey(Key.Down);
        Assert.AreEqual("New York", GetCurrent(app));
        app.PressKey(Key.Enter);
        Assert.AreEqual(("New York", 1, false), (value.Value, chosen, combo.IsOpen));
        Assert.AreEqual("New York", app.Find(Role.ComboBox).Value);
        Assert.IsTrue(combo.IsFocused);
    }

    [TestMethod]
    public void Accents_MakeNoDifference()
    {
        var value = new State<string>("Aachen");
        var combo = new ComboBox<string>(value, s_places);
        using var app = Show(combo);
        Begin(app, combo);
        app.Type("GENEVE");
        CollectionAssert.AreEqual(new[] { "Genève" }, GetRows(app));
        app.PressKey(Key.Enter);
        Assert.AreEqual("Genève", value.Value);
        Assert.AreEqual("Genève", app.Find(Role.ComboBox).Value, "The text is the one of the choice.");
    }

    [TestMethod]
    public void TextThatFitsNothing_IsAnError_AndLeavingBringsTheValueBack()
    {
        var (value, chosen) = (new State<string>("York"), 0);
        var combo = new ComboBox<string>(value, s_places).OnChosen(_ => chosen++);
        using var app = Show(new HStack(combo, new Button("Next")));
        Begin(app, combo);
        app.Type("q");
        Assert.IsFalse(combo.IsOpen);
        Assert.AreEqual("No choice has this text.", combo.Error);
        app.PressKey(Key.Backspace);
        Assert.IsNull(combo.Error, "Without a text all choices fit.");
        Assert.HasCount(s_places.Length, GetRows(app));
        Assert.IsNull(GetCurrent(app), "Enter does not take the first of all.");
        app.Type("q");
        app.PressKey(Key.Tab);
        Assert.AreEqual(("York", "York", null, 0), (value.Value, app.Find(Role.ComboBox).Value, combo.Error, chosen));
    }

    [TestMethod]
    public void Escape_ClosesTheList_AndBringsTheValueBack()
    {
        var value = new State<string>("York");
        var combo = new ComboBox<string>(value, s_places);
        using var app = Show(combo);
        Begin(app, combo);
        app.Type("new");
        app.PressKey(Key.Escape);
        Assert.AreEqual((false, "York", "York", true), (combo.IsOpen, value.Value, app.Find(Role.ComboBox).Value, combo.IsFocused));
        app.Type("q");
        Assert.IsNotNull(combo.Error);
        app.PressKey(Key.Escape);
        Assert.AreEqual((null, "York", true), (combo.Error, app.Find(Role.ComboBox).Value, combo.IsFocused), "Also while no list is open.");
        app.PressKey(Key.Escape);
        Assert.IsFalse(combo.IsFocused, "Then it does what it does in each field.");
    }

    [TestMethod]
    public void Tab_TakesTheCurrentRow_AndGoesOn()
    {
        var value = new State<string>("York");
        var combo = new ComboBox<string>(value, s_places);
        var next = new Button("Next");
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(combo, next) });
        Begin(app, combo);
        app.Type("gen");
        app.PressKey(Key.Tab);
        Assert.AreEqual(("Genève", false, true), (value.Value, combo.IsOpen, next.IsFocused));
    }

    [TestMethod]
    public void Down_OpensAll_WithTheChosenOne()
    {
        var combo = new ComboBox<string>("New York", s_places);
        using var app = Show(combo);
        combo.Focus();
        app.PressKey(Key.Down);
        CollectionAssert.AreEqual(s_places, GetRows(app));
        Assert.AreEqual("New York", GetCurrent(app));
        Assert.IsTrue(app.Find(Role.ListItem, "New York").Node.States.HasFlag(SemanticStates.Selected));
        app.PressKey(Key.Down, KeyModifiers.Alt);
        Assert.IsFalse(combo.IsOpen);
        app.PressKey(Key.Up, KeyModifiers.Alt);
        Assert.IsTrue(combo.IsOpen);
    }

    [TestMethod]
    public void AnyText_IsTaken_AndTheListOnlyHelps()
    {
        var (text, chosen, committed) = (new State<string>(""), 0, 0);
        var combo = new ComboBox(text, "studio.local", "stage.local", "melody") { Name = "Host" }.OnChosen(_ => chosen++).OnCommitted(_ => committed++);
        using var app = Show(combo);
        combo.Focus();
        app.Type("st");
        Assert.AreEqual("st", text.Value);
        CollectionAssert.AreEqual(new[] { "studio.local", "stage.local" }, GetRows(app));
        Assert.IsNull(GetCurrent(app), "Enter means the text.");
        app.PressKey(Key.Enter);
        Assert.AreEqual(("st", 0, 1, false), (text.Value, chosen, committed, combo.IsOpen));
        app.Type("a");
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        Assert.AreEqual(("stage.local", 1, 2, false), (text.Value, chosen, committed, combo.IsOpen));
        combo.SelectAll();
        app.Type("other");
        Assert.AreEqual(("other", null, false), (text.Value, combo.Error, combo.IsOpen), "It fits nothing, and is no error.");
        combo.SelectAll();
        app.Type("melod");
        Assert.IsTrue(combo.IsOpen);
        app.Type("y");
        Assert.IsFalse(combo.IsOpen, "The list has nothing more to say.");
    }

    [TestMethod]
    public void Escape_InAnyText_ClosesOnlyTheList()
    {
        var text = new State<string>("");
        var combo = new ComboBox(text, "studio.local");
        using var app = Show(combo);
        combo.Focus();
        app.Type("stu");
        app.PressKey(Key.Escape);
        Assert.AreEqual((false, "stu", true), (combo.IsOpen, text.Value, combo.IsFocused));
    }

    [TestMethod]
    public void Press_OnARow_TakesIt_AndTheKeyboardStays()
    {
        var value = new State<string>("York");
        var combo = new ComboBox<string>(value, s_places) { IsClearable = true };
        using var app = Show(combo);
        PressArrow(app, combo);
        Assert.AreEqual((true, true), (combo.IsOpen, combo.IsFocused));
        app.Find(Role.ListItem, "Renew").Click();
        Assert.AreEqual((false, true, "Renew"), (combo.IsOpen, combo.IsFocused, value.Value));
        PressArrow(app, combo);
        Assert.IsTrue(combo.IsOpen);
        PressArrow(app, combo);
        Assert.IsFalse(combo.IsOpen);
    }

    [TestMethod]
    public void Press_Beside_ClosesTheList_AndStillDoesWhatItDoesThere()
    {
        var (text, clicks) = (new State<string>(""), 0);
        var combo = new ComboBox(text, "studio.local");
        var button = new Button("Connect").Click(() => clicks++);
        using var app = new TestApplication(() => new Window("Test") { Content = new HStack(combo, button) { Spacing = 20 } });
        combo.Focus();
        app.Type("stu");
        Assert.IsTrue(combo.IsOpen);
        app.Find(Role.Button, "Connect").Click();
        Assert.AreEqual((false, 1, "stu"), (combo.IsOpen, clicks, text.Value));
    }

    [TestMethod]
    public void AnotherWindow_ClosesTheList()
    {
        var combo = new ComboBox("", "studio.local");
        using var app = Show(combo);
        app.Activate();
        combo.Focus();
        app.PressKey(Key.Down);
        Assert.IsTrue(combo.IsOpen);
        app.ChangeState(WindowState.None);
        app.Turn();
        Assert.IsFalse(combo.IsOpen);
    }

    [TestMethod]
    public void Choices_ChangeWhileTheListIsOpen()
    {
        var places = new BindableList<string>(s_places);
        var value = new State<string>("York");
        var combo = new ComboBox<string>(value) { Choices = places };
        using var app = Show(combo);
        Begin(app, combo);
        app.Type("new");
        app.PressKey(Key.Down);
        places.Insert(0, "New Castle");
        app.Turn();
        CollectionAssert.AreEqual(new[] { "New Castle", "New Delhi", "New York", "Old New Town", "Renew" }, GetRows(app));
        places.Clear();
        app.Turn();
        Assert.IsFalse(combo.IsOpen, "There is nothing to choose.");
    }

    [TestMethod]
    public void FieldThatCannotBeWritten_ClosesItsList()
    {
        var combo = new ComboBox<string>("York", s_places);
        using var app = Show(combo);
        combo.Focus();
        app.PressKey(Key.Down);
        combo.IsReadOnly = true;
        app.Turn();
        Assert.IsFalse(combo.IsOpen);
        app.PressKey(Key.Down);
        Assert.IsFalse(combo.IsOpen);
        Assert.IsFalse(app.Find(Role.ComboBox).Node.Actions.HasFlag(SemanticActions.Expand));
    }

    [TestMethod]
    public void Tool_WritesAChoice_WithoutAList_AndHearsThatAnotherTextIsNone()
    {
        var value = new State<string>("York");
        var combo = new ComboBox<string>(value, s_places) { Name = "Place" };
        using var app = Show(combo);
        app.Find(Role.ComboBox).Fill("new york");
        Assert.AreEqual(("New York", false), (value.Value, combo.IsOpen));
        Assert.IsFalse(((ITestDriver)app).Perform(app.Find(Role.ComboBox).Node.Target, SemanticActions.SetValue, "Nowhere"));
        Assert.AreEqual(("New York", "New York"), (value.Value, app.Find(Role.ComboBox).Value));
    }

    [TestMethod]
    public void Undo_BringsTheTextBack_AndEnterTheValue()
    {
        var value = new State<string>("York");
        var combo = new ComboBox<string>(value, s_places);
        using var app = Show(combo);
        Begin(app, combo);
        app.Type("gen");
        app.PressKey(Key.Enter);
        Assert.AreEqual("Genève", value.Value);
        app.PressKey(Key.Z, app.Window.Application!.KeyboardStyle == KeyboardStyle.Mac ? KeyModifiers.System : KeyModifiers.Control);
        app.PressKey(Key.Escape);
        Assert.AreEqual(("Genève", "Genève"), (value.Value, app.Find(Role.ComboBox).Value));
    }

    [TestMethod]
    public void TwoChoicesWithOneText_AreBothThere()
    {
        var value = new State<int>(0);
        var combo = new ComboBox<int>(value, static number => number < 2 ? "Same" : "Other", 0, 1, 2);
        using var app = Show(combo);
        combo.Focus();
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        Assert.AreEqual(1, value.Value);
        app.PressKey(Key.Tab);
        Assert.AreEqual(1, value.Value, "Leaving does not take the first one with this text.");
    }

    [TestMethod]
    [SuppressMessage("Performance", "CA1861", Justification = "Once.")]
    public void ManyChoices_AreFoundAtOnce_WithRowsForThoseThatAreSeen()
    {
        var combo = new ComboBox<int>(0, static number => $"Take {number}") { Choices = [.. Enumerable.Range(0, 100_000)] };
        using var app = Show(combo);
        Begin(app, combo);
        app.Type("99999");
        CollectionAssert.AreEqual(new[] { "Take 99999" }, GetRows(app));
        app.PressKey(Key.Backspace);
        Assert.IsLessThan(40, GetRows(app).Length);
        Assert.AreEqual(19, app.Find(Role.List).Node.ItemCount);
    }

    private static TestApplication Show(Visual combo, SizeF64? size = null)
    {
        combo.HorizontalAlignment = HorizontalAlignment.Start;
        var (width, height) = size is { } wanted ? (wanted.Width, wanted.Height) : (400, 400);
        return new TestApplication(() => new Window("Test") { Width = width, Height = height, Content = new VStack(combo) { Padding = new InsetsF64(12) } });
    }

    private static void Begin(TestApplication app, TextField field)
    {
        field.Focus();
        field.SelectAll();
        app.Turn();
    }

    private static void PressArrow(TestApplication app, TextField field)
    {
        var place = field.GetPositionInWindow();
        var arrow = new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left, Position = new PointF64(place.X + field.Size.Width - 14, place.Y + (field.Size.Height / 2)) };
        app.Send(arrow);
        app.Send(arrow with { Kind = InputEventKind.PointerReleased });
    }

    private static string[] GetRows(TestApplication app) => [.. app.FindAll(Role.ListItem).Select(static row => row.Name!)];

    private static string? GetCurrent(TestApplication app)
    {
        var target = app.Find(Role.ComboBox).Node.ActiveItem;
        return target.IsNone ? null : app.FindAll(Role.ListItem).First(row => row.Node.Target == target).Name;
    }
}
