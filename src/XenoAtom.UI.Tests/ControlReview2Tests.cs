// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>Faults that the second reviews of the controls have found.</summary>
[TestClass]
public sealed class ControlReview2Tests
{
    [TestMethod]
    public void Tab_LeavesARadioGroup_WithAGroupInIt()
    {
        var field = new TextBox { Name = "Field" };
        var group = new RadioGroup<int>(new State<int>(1), new HStack(new RadioButton<int>(1, "One"), new RadioButton<int>(2, "Two"), field).FocusScope(FocusScope.Group));
        var (before, after) = (new Button("Before"), new Button("After"));
        using var app = TestApplication.Show(new VStack(before, group, after));
        var window = app.Application.Windows[0];
        var way = new List<string>();
        foreach (var modifiers in new[] { KeyModifiers.None, KeyModifiers.Shift })
        {
            for (var i = 0; i < 5; i++)
            {
                app.PressKey(Key.Tab, modifiers);
                way.Add(window.FocusedVisual switch { RadioButton => "radio", TextBox => "field", Button button => ReferenceEquals(button, before) ? "before" : "after", _ => "none" });
            }
        }

        Assert.AreEqual("before radio field after before after field radio before after", string.Join(' ', way));
    }

    [TestMethod]
    public void Select_ChoiceInsertedDuringAPress_TakesTheRowThatWasPressed()
    {
        var choices = new BindableList<int>(Enumerable.Range(0, 5));
        var select = new Select<int>(0) { Choices = choices };
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.Advance(TimeSpan.FromSeconds(1));
        var place = app.FindAll<SelectItem>()[2].Bounds.Center;
        app.MovePointer(place);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Run(() => choices.Insert(0, 100));
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });
        Assert.AreEqual(2, select.Value);
    }

    [TestMethod]
    public void NumberBox_UndoToAWrongTextAfterHotReload_KeepsTheError()
    {
        using var app = new TestApplication(static () => new Window("Reload") { Content = new NumberBox<double> { Value = .125, Format = "0.0" } });
        app.PressKey(Key.Tab);
        app.Type("77/");
        app.Run(() => HotReload.Reload(app.Application));
        var box = (NumberBox<double>)app.Application.Windows[0].Content!;
        app.Run(() => box.Focus());
        app.PressKey(Key.Up);
        Assert.IsNull(box.Error);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.IsNotNull(box.Error);
    }

    [TestMethod]
    public void NumberBox_UndoToANumberOutOfTheNewRange_IsAnError()
    {
        var box = new NumberBox<double> { Value = 10.125, Format = "0.0" };
        using var app = TestApplication.Show(box);
        app.PressKey(Key.Tab);
        app.Type("3");
        app.Run(() => box.Maximum = 5);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(3, box.Value);
        Assert.IsNotNull(box.Error);
    }

    [TestMethod]
    [DataRow(20)]
    [DataRow(0)]
    public void NumberBox_CanceledDragOfAWrongText_KeepsTheError(double end)
    {
        var box = new NumberBox<int> { Value = 50 };
        using var app = TestApplication.Show(new VStack(box, new Button("After")));
        app.PressKey(Key.Tab);
        app.Type("77/");
        app.PressKey(Key.Tab);
        Assert.IsNotNull(box.Error);

        var center = app.Find<NumberBox<int>>().Bounds.Center;
        app.MovePointer(center);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = center + new SizeF64(20, 0), HeldButtons = PointerButtons.Left });
        Assert.IsNull(box.Error);
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = center + new SizeF64(end, 0), HeldButtons = PointerButtons.Left });
        app.PressKey(Key.Escape);
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center, Button = PointerButton.Left });
        Assert.AreEqual((77, "77/"), (box.Value, app.Find<NumberBox<int>>().Node.Value));
        Assert.IsNotNull(box.Error);
    }

    [TestMethod]
    public void NumberBox_EnterWhileAnArrowIsDown_EndsAStepOfUndo()
    {
        var box = new NumberBox<int> { Value = 5 };
        using var app = TestApplication.Show(box);
        app.PressKey(Key.Tab);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up });
        app.PressKey(Key.Enter);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up, IsRepeat = true });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Up });
        Assert.AreEqual(7, box.Value);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(6, box.Value);
    }

    [TestMethod]
    public void KeyWithAnotherMeaningWhenItGoesUp_EndsTheChange()
    {
        var count = 0;
        var slider = new Slider { Step = .1 }.OnValueCommitted(_ => count++);
        var box = new NumberBox<int>().OnCommitted(_ => count++);
        using var app = TestApplication.Show(new VStack(slider, box));
        for (var i = 1; i <= 2; i++)
        {
            app.PressKey(Key.Tab);
            app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up, PhysicalKey = PhysicalKey.NumPad8 });
            app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.D8, PhysicalKey = PhysicalKey.NumPad8 });
            Assert.AreEqual(i, count);
        }
    }

    [TestMethod]
    public void Steps_TooSmallForALargeNumber_CountTogether()
    {
        Assert.AreEqual(1e21 + 200000, NumberMath.StepBy(1e21, 10, double.MinValue, double.MaxValue, 20000));
        Assert.AreEqual(1.3e308, NumberMath.StepBy(-1.7e308, 10, double.MinValue, double.MaxValue, 3e307), 1e294);
    }

    [TestMethod]
    public void TextBox_FormatWithANewLine_KeepsItsValueAfterRedo()
    {
        var box = new TextBox<string>(static (string text, [MaybeNullWhen(false)] out string value) =>
        {
            value = text.TrimEnd('\n');
            return true;
        }, static text => text + "\n", "old");
        using var app = TestApplication.Show(box);
        app.PressKey(Key.Tab);
        app.Type("new");
        app.PressKey(Key.Enter);
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.PressKey(Key.Y, KeyModifiers.Control);
        Assert.AreEqual("new", box.Value);
    }

    [TestMethod]
    public void PasteOfAPerson_IsNoActOfAProgram()
    {
        var acts = new List<bool>();
        var box = new TextBox().OnCommitted(e => acts.Add(e.IsFromProgram));
        using var app = TestApplication.Show(box);
        app.System.Clipboard.Text = "text";
        app.System.Clipboard.IsBusy = true;
        app.PressKey(Key.Tab);
        app.PressKey(Key.V, KeyModifiers.Control);
        app.System.Clipboard.IsBusy = false;
        app.PressKey(Key.Enter);
        Assert.AreEqual("text", box.Text);
        Assert.AreEqual("False", string.Join(", ", acts));
    }

    [TestMethod]
    [DataRow(false, "after")]
    [DataRow(true, "field")]
    public void Tab_AfterEscapeInAFieldOfARadioGroup_GoesOnFromThere(bool isBackwards, string expected)
    {
        var field = new TextBox { Name = "field" };
        var group = new RadioGroup<int>(new State<int>(1), new RadioButton<int>(1, "One"), field, new RadioButton<int>(2, "Two"));
        using var app = TestApplication.Show(new VStack(new Button("Before") { Name = "before" }, group, new Button("After") { Name = "after" }));
        app.Run(() => field.Focus());
        app.PressKey(Key.Escape);
        Assert.IsNull(app.Application.Windows[0].FocusedVisual);
        app.PressKey(Key.Tab, isBackwards ? KeyModifiers.Shift : KeyModifiers.None);
        Assert.AreEqual(expected, app.Application.Windows[0].FocusedVisual?.Name);
    }

    [TestMethod]
    public void NumberBox_AfterAPressOnItsClearButton_SelectsWithTheHand()
    {
        var box = new NumberBox<int> { Value = 50, IsClearable = true, Width = 200 };
        using var app = TestApplication.Show(box);
        var clear = app.Find<ClearButton>().Bounds.Center;
        var center = app.Find<NumberBox<int>>().Bounds.Center;
        app.MovePointer(clear);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = clear, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(1, 1), Button = PointerButton.Left });
        Assert.AreEqual(50, box.Value);
        Assert.IsTrue(box.IsFocused);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = center + new SizeF64(40, 0), HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center + new SizeF64(40, 0), Button = PointerButton.Left });
        Assert.AreEqual(50, box.Value);
    }

    [TestMethod]
    public void FieldDocument_StepAfterUndo_HasANewNumber()
    {
        var text = new FieldDocument();
        void Add(string added) => text.Replace(text.Length, 0, added, EditKind.Other, default, default, default);
        Add("a");
        Add("b");
        var old = text.LastStep;
        text.Undo();
        var first = text.LastStep;
        Assert.IsTrue(text.HasStep(old));
        text.Undo();
        Assert.AreEqual(0, text.LastStep);
        Add("c");
        Add("d");
        Assert.IsFalse(text.HasStep(old) || text.HasStep(first));
        Assert.IsTrue(text.HasStep(text.LastStep) && text.HasStep(0));
    }

    [TestMethod]
    public void NumberBox_UndoAfterTwoStepsAtOnce_DoesNotBringBackAnotherNumber()
    {
        var box = new NumberBox<double> { Step = .125, Format = "0.0" };
        using var app = TestApplication.Show(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        Assert.AreEqual(.125, box.Value);
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.PressKey(Key.Home);
        app.PressKey(Key.Right);
        app.PressKey(Key.Right, KeyModifiers.Shift);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Delete, DeleteBefore = 1, DeleteAfter = 1 });
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(0, box.Value);
    }

    [TestMethod]
    public void Select_ChosenRowRemoved_GoesToARowThatCanBeUsed()
    {
        var choices = new BindableList<string>(["A", "B", "C"]);
        var select = new Select<string>("B") { Choices = choices, Filter = static choice => choice != "C" };
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.Run(() => choices.RemoveAt(1));
        Assert.AreEqual(0, (app.Application.Windows[0].FocusedVisual as SelectItem)?.Index);
        app.PressKey(Key.Enter);
        Assert.AreEqual("A", select.Value);
    }

    [TestMethod]
    public void Select_ClosedByItsFilterDuringAKey_DoesNotThrow()
    {
        var choices = new BindableList<string>(["A", "B"]);
        var closes = false;
        var select = new Select<string>("B") { Choices = choices };
        select.Filter = _ =>
        {
            if (closes)
            {
                select.Close();
            }

            return true;
        };
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.Run(() =>
        {
            closes = true;
            choices.RemoveAt(1);
            app.Application.Windows[0].HandleInput(app.Application.Windows[0].View!, new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Z, Modifiers = KeyModifiers.Alt });
        });
        Assert.IsFalse(select.IsOpen);
    }

    [TestMethod]
    public void Slider_WithMoreStepsThanADouble_GoesTheRightWay()
    {
        Assert.AreEqual(0, RangeMath.StepBy(0, -1, -1e200, 1e200, 1e-200), 1e-190);
        Assert.AreEqual(0, RangeMath.GetValue(.5, -1e200, 1e200, 1e-200), 1e190);
    }
}
