// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>Faults that two reviews of the controls have found.</summary>
[TestClass]
public sealed class ControlReviewTests
{
    [TestMethod]
    public void Slider_ThatAProgramHasBegun_IsNoActOfAPerson()
    {
        var origins = new List<bool>();
        using var app = TestApplication.Show(new Slider().OnValueCommitted(e => origins.Add(e.IsFromProgram)));
        app.PressKey(Key.Tab);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up, IsFromProgram = true });
        app.PressKey(Key.A);
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Up, IsFromProgram = true });
        Assert.AreEqual("True", string.Join(",", origins));
    }

    [TestMethod]
    public void Slider_ValueOfTheApp_IsNotCommitted()
    {
        int count = 0;
        var slider = new Slider { Value = 1 }.OnValueCommitted(_ => count++);
        using var app = TestApplication.Show(slider);
        app.PressKey(Key.Tab);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up });
        app.Run(() => slider.Value = .25);
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Up });
        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public void Slider_FromNoNumber_Commits()
    {
        int count = 0;
        var slider = new Slider { Value = double.NaN }.OnValueCommitted(_ => count++);
        using var app = TestApplication.Show(slider);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        Assert.AreEqual((.01, 1), (slider.Value, count));
    }

    [TestMethod]
    public void Slider_WithATinyStep_Moves()
    {
        var slider = new Slider { Step = 1e-9, Maximum = 1e-7 };
        using var app = TestApplication.Show(slider);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        Assert.AreEqual(1e-9, slider.Value);
    }

    [TestMethod]
    public void NumberBox_LargeSteps_EndAtTheEndOfTheType()
    {
        var box = new NumberBox<UInt128> { Step = UInt128.One << 127 };
        using var app = TestApplication.Show(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.PageUp);
        Assert.AreEqual(UInt128.MaxValue, box.Value);
    }

    [TestMethod]
    public void NumberBox_LargeDecimalSteps_AreExact()
    {
        var box = new NumberBox<decimal> { Value = -5e28m, Step = 1e28m };
        using var app = TestApplication.Show(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.PageUp);
        Assert.AreEqual(5e28m, box.Value);
    }

    [TestMethod]
    public void NumberBox_Undo_BringsBackTheWholeNumber()
    {
        var box = new NumberBox<double> { Value = .125, Format = "0.0" };
        using var app = TestApplication.Show(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(.125, box.Value);
    }

    [TestMethod]
    public void NumberBox_StepThatTheTextDoesNotShow_Commits()
    {
        int count = 0;
        var box = new NumberBox<double> { Value = .125, Format = "0.0", Step = .01 }.OnCommitted(_ => count++);
        using var app = TestApplication.Show(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        Assert.AreEqual((.135, 1), (box.Value, count));
    }

    [TestMethod]
    public void NumberBox_Undo_DoesNotKnowACanceledDrag()
    {
        var box = new NumberBox<int> { Value = 50 };
        using var app = TestApplication.Show(box);
        var center = app.Find<NumberBox<int>>().Bounds.Center;
        app.MovePointer(center);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = center + new SizeF64(20, 0), HeldButtons = PointerButtons.Left });
        app.PressKey(Key.Escape);
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center, Button = PointerButton.Left });
        Assert.AreEqual(50, box.Value);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(50, box.Value);
    }

    [TestMethod]
    public void NumberReader_FormulaLargerThanTheType_IsNoNumber()
    {
        Assert.IsFalse(NumberReader.TryRead<Half>("60000+60000", null, CultureInfo.InvariantCulture, out var value), $"{value}");
    }

    [TestMethod]
    public void Select_Disabled_Closes()
    {
        var select = new Select<int>(1, 1, 2, 3);
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.Run(() => select.IsEnabled = false);
        app.FinishMotion();
        Assert.IsFalse(select.IsOpen);
    }

    [TestMethod]
    public void Select_RemovedRow_LeavesTheKeyboardToItsNeighbor()
    {
        var choices = new BindableList<int> { 1, 2, 3 };
        var select = new Select<int>(2) { Choices = choices };
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.PressKey(Key.Down);
        app.Run(() => choices.RemoveAt(2));
        app.PressKey(Key.Home);
        app.PressKey(Key.Enter);
        Assert.AreEqual((false, 1), (select.IsOpen, select.Value));
    }

    [TestMethod]
    public void RadioGroup_InAnother_HasItsOwnButtons()
    {
        var inner = new RadioGroup<int>(new RadioButton<int>(3, "Three"), new RadioButton<int>(4, "Four")) { Value = 3 };
        var outer = new RadioGroup<int>(new RadioButton<int>(1, "One"), inner, new RadioButton<int>(2, "Two")) { Value = 1 };
        using var app = TestApplication.Show(outer);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down);
        Assert.AreEqual(2, outer.Value);
    }

    [TestMethod]
    public void Select_OtherOrder_KeepsTheRow()
    {
        var choices = new BindableList<string> { "A", "B", "C", "D" };
        var select = new Select<string>("A") { Choices = choices };
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.PressKey(Key.End);
        app.Run(() => { choices[2] = "D"; choices[3] = "C"; });
        app.PressKey(Key.Enter);
        Assert.AreEqual("D", select.Value);
    }

    [TestMethod]
    public void Select_ChoicesThatGoWhileItOpens_DoNotFail()
    {
        var choices = new BindableList<int> { 1, 2, 3 };
        var select = new Select<int>(3) { Choices = choices };
        var editor = new TextBox().OnCommitted(_ => choices.Clear());
        using var app = TestApplication.Show(new VStack(editor, select));
        app.PressKey(Key.Tab);
        app.Type("123");
        app.Run(select.Open);
        app.FinishMotion();
    }

    [TestMethod]
    public void NumberBox_ThatAProgramHasBegun_IsNoActOfAPerson()
    {
        var origins = new List<bool>();
        using var app = TestApplication.Show(new NumberBox<int>().OnCommitted(e => origins.Add(e.IsFromProgram)));
        app.PressKey(Key.Tab);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up, IsFromProgram = true });
        app.PressKey(Key.A);
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Up, IsFromProgram = true });
        Assert.AreEqual("True", string.Join(",", origins));
    }

    [TestMethod]
    public void Slider_LeftByAPerson_IsStillOfTheProgram()
    {
        var origins = new List<bool>();
        using var app = TestApplication.Show(new VStack(new Slider().OnValueCommitted(e => origins.Add(e.IsFromProgram)), new Button("After")));
        app.PressKey(Key.Tab);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up, IsFromProgram = true });
        app.PressKey(Key.Tab);
        Assert.AreEqual("True", string.Join(",", origins));
    }

    [TestMethod]
    public void Select_SameValueTwice_IsNoOtherChoice()
    {
        int count = 0;
        var select = new Select<string>("A", "A", "A", "B").OnChosen(_ => count++);
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        Assert.AreEqual(0, count);
    }

    [TestMethod]
    [DataRow(1.25, false, 35, false)]
    [DataRow(1.25, true, 35, false)]
    [DataRow(1.25, true, 435, false)]
    [DataRow(1.5, true, 220, false)]
    [DataRow(1.0, false, 220, true)]
    public void Select_LiesOverItsText_WithEachScale(double scale, bool rtl, int y, bool change)
    {
        var select = new Select<int>(20, Enumerable.Range(0, 40).ToArray()) { HorizontalAlignment = HorizontalAlignment.Start };
        using var app = new TestApplication(() => new Window("Test") { Width = 640, Height = 480, Content = new VStack(select) { Padding = new InsetsF64(100, y, 100, 0) } }, new TestOptions { Scale = scale, Features = new TestOptions().Features & ~PlatformFeatures.Popups });
        if (rtl) app.Run(() => app.Window.FlowDirection = FlowDirection.RightToLeft);
        app.Turn();
        app.Find<Select>().Click();
        app.FinishMotion();
        if (change) { app.SetScale(1.25); app.FinishMotion(); }
        var label = select.Label;
        var row = app.FindAll<SelectItem>()[20].Visual.Label;
        var a = new RectF64(label.GetPositionInWindow(), label.Size);
        var b = new RectF64(row.GetPositionInWindow(), row.Size);
        Assert.AreEqual(a.Center.Y, b.Center.Y, 1, $"select={a}, row={b}");
        Assert.AreEqual(rtl ? a.Right : a.Left, rtl ? b.Right : b.Left, 1, $"select={a}, row={b}");
    }

    [TestMethod]
    public void Select_ChoicesBeforeTheRow_KeepItInView()
    {
        var choices = new BindableList<int>();
        for (int i = 0; i < 40; i++) choices.Add(i);
        var select = new Select<int>(20) { Choices = choices, HorizontalAlignment = HorizontalAlignment.Start };
        using var app = new TestApplication(() => new Window("Test") { Width = 640, Height = 480, Content = new VStack(select) { Padding = new InsetsF64(100, 220, 100, 0) } });
        app.Find<Select>().Click();
        app.FinishMotion();
        app.Run(() => { for (int i = 0; i < 10; i++) choices.Insert(0, 100 + i); });
        app.FinishMotion();
        var row = app.FindAll<SelectItem>()[30].Visual;
        Assert.IsTrue(row.IsFocused);
        var list = app.Find(Role.List).As<Visual>().Visual;
        var area = new RectF64(list.GetPositionInWindow(), list.Size);
        var item = new RectF64(row.GetPositionInWindow(), row.Size);
        Assert.IsTrue(area.Contains(item), $"list={area} focused row={item}");
    }

    [TestMethod]
    public void Select_Closed_KeepsNoChoice()
    {
        var select = new Select<object>(new State<object>("A"));
        using var app = TestApplication.Show(select);
        var weak = ChooseThenClose(app, select);
        app.ExpectCollected(weak.Item1);
        app.ExpectCollected(weak.Item2);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static (WeakReference, WeakReference) ChooseThenClose(TestApplication app, Select<object> select)
    {
        var removed = new object();
        app.Run(() => select.Choices = new object[] { "A", removed });
        app.Find<Select>().Click();
        app.PressKey(Key.End);
        var weak = new WeakReference(app.Window.FocusedVisual);
        app.PressKey(Key.Escape);
        app.Run(() => select.Choices = new object[] { "A" });
        app.FinishMotion();
        return (weak, new WeakReference(removed));
    }

    [TestMethod]
    public void Menu_LetterWithAltGr_FindsAnItem()
    {
        var selected = "";
        var menu = new Menu(new MenuItem("Go", () => selected = "Go"), new MenuItem("@here", () => selected = "here"));
        var button = new Button("File");
        button.Click(() => menu.Open(button));
        using var app = TestApplication.Show(button);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Enter);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Q, Modifiers = KeyModifiers.AltGr });
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "@" });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Q });
        app.PressKey(Key.Enter);
        Assert.AreEqual("here", selected);
    }

    [TestMethod]
    public void Select_LetterWithOption_FindsARow()
    {
        var select = new Select<string>("Other", "Other", "π");
        using var app = new TestApplication(() => new Window("Test") { Content = select }, new TestOptions { KeyboardStyle = KeyboardStyle.Mac });
        app.Find<Select>().Click();
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.P, Modifiers = KeyModifiers.Alt });
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "π" });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.P });
        app.PressKey(Key.Enter);
        Assert.AreEqual("π", select.Value);
    }

    [TestMethod]
    public void NumberBox_WithoutSteps_KeepsTheContract() => ControlContract.Verify(static probe => new NumberBox<int> { Name = "Count", Step = 0, Value = 3 }.OnCommitted(probe.Acted));

    [TestMethod]
    public void Slider_OfAFunction_KeepsTheContract()
    {
        var state = new State<double>(.125);
        ControlContract.Verify(() => new Slider { Name = "Fixed" }.Value(() => state.Value));
    }

    [TestMethod]
    public void Select_SlideWithoutAPlaceBetween_Chooses()
    {
        var select = new Select<int>(1, 1, 2, 3) { HorizontalAlignment = HorizontalAlignment.Start };
        using var app = TestApplication.Show(new VStack(select) { Padding = new InsetsF64(100, 100) });
        var start = app.Find<Select>().Bounds.Center;
        app.MovePointer(start);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = start, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.FinishMotion();
        var end = app.FindAll<SelectItem>()[2].Bounds.Center;
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = end, Button = PointerButton.Left });
        Assert.AreEqual((false, 3), (select.IsOpen, select.Value));
    }

    [TestMethod]
    public void Slider_WithTheLargestRange_GoesAHundredth()
    {
        var slider = new Slider { Minimum = double.MinValue, Maximum = double.MaxValue };
        using var app = TestApplication.Show(slider);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        Assert.AreEqual(double.MaxValue / 50, slider.Value, 1e295);
    }

    [TestMethod]
    public void Slider_Escape_BringsBackNoNumber()
    {
        var slider = new Slider { Value = double.NaN, Width = 212 };
        using var app = TestApplication.Show(slider);
        var start = app.Find<Slider>().Bounds.Center;
        app.MovePointer(start);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = start, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.PressKey(Key.Escape);
        Assert.IsTrue(double.IsNaN(slider.Value), $"{slider.Value}");
    }

    [TestMethod]
    public void NumberBox_EnterAfterALargerMaximum_TakesTheText()
    {
        var box = new NumberBox<int> { Value = 1, Maximum = 10 };
        using var app = TestApplication.Show(box);
        app.Find(Role.NumberBox).Fill("11");
        Assert.IsNotNull(box.Error);
        app.Run(() => box.Maximum = 20);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Enter);
        Assert.IsNull(box.Error);
    }

    [TestMethod]
    public void Select_ClickWhileItScrolls_TakesTheRowThatIsSeen()
    {
        var select = new Select<int>(0, Enumerable.Range(0, 40).ToArray()) { HorizontalAlignment = HorizontalAlignment.Start };
        using var app = TestApplication.Show(new VStack(select) { Padding = new InsetsF64(100, 50, 0, 0) });
        app.Find<Select>().Click();
        app.FinishMotion();
        var rows = app.FindAll<SelectItem>().Select(row => row.Visual).ToArray();
        app.PressKey(Key.End);
        app.Advance(TimeSpan.FromMilliseconds(20));
        var list = app.Find(Role.List).As<Visual>().Visual.GetSeenBounds();
        var item = rows.First(row => list.Contains(row.GetSeenBounds()) && row.GetSeenBounds().Top >= list.Center.Y);
        var position = item.GetSeenBounds().Center;
        app.MovePointer(position);

        // The pointer has made its row the current one, and the list goes another way now.
        item = rows.First(row => row.GetSeenBounds().Contains(position));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Advance(TimeSpan.FromMilliseconds(20));
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });
        Assert.AreEqual(item.Index, select.Value);
    }

    [TestMethod]
    public void Select_FewerChoices_StaysOverItsText()
    {
        var select = new Select<int>(39, Enumerable.Range(0, 40).ToArray()) { HorizontalAlignment = HorizontalAlignment.Start };
        using var app = new TestApplication(() => new Window("Test") { Width = 640, Height = 480, Content = new VStack(select) { Padding = new InsetsF64(100, 320, 0, 0) } }, new TestOptions { Features = new TestOptions().Features & ~PlatformFeatures.Popups });
        app.Find<Select>().Click();
        app.FinishMotion();
        app.Run(() => select.Choices = new[] { 37, 38, 39 });
        app.FinishMotion();
        var focused = app.Window.FocusedVisual as SelectItem;
        Assert.AreEqual(2, focused?.Index);
        Assert.AreEqual(select.Label.GetSeenBounds().Center.Y, focused!.Label.GetSeenBounds().Center.Y, 1);
    }

    [TestMethod]
    public void RadioGroup_FromADisabledButton_GoesToTheNext()
    {
        var a = new RadioButton<int>(1, "One");
        var b = new RadioButton<int>(2, "Two");
        var c = new RadioButton<int>(3, "Three");
        var group = new RadioGroup<int>(a, b, c) { Value = 2 };
        using var app = TestApplication.Show(new VStack(group, new Button("After")));
        app.PressKey(Key.Tab);
        app.Run(() => b.IsEnabled = false);
        app.PressKey(Key.Down);
        Assert.AreEqual(3, group.Value);
    }

    [TestMethod]
    public void Select_Arrows_AllocateNothing()
    {
        var select = new Select<string>("First", "First", "Middle", "Last");
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.FinishMotion();
        var bytes = app.Allocations(() => { app.PressKey(Key.Down); app.PressKey(Key.Up); });
        Assert.AreEqual(0L, bytes);
    }

    [TestMethod]
    public void RadioGroup_Arrows_AllocateNothing()
    {
        var group = new RadioGroup<int>(new RadioButton<int>(1, "A"), new RadioButton<int>(2, "B")) { Value = 1 };
        using var app = TestApplication.Show(group);
        app.PressKey(Key.Tab);
        var bytes = app.Allocations(() => { app.PressKey(Key.Down); app.PressKey(Key.Up); });
        Assert.AreEqual(0L, bytes);
    }

    [TestMethod]
    public void Slider_Arrows_AllocateNothing()
    {
        using var app = TestApplication.Show(new Slider { Value = .5, Step = .01 });
        app.PressKey(Key.Tab);
        var bytes = app.Allocations(() => { app.PressKey(Key.Down); app.PressKey(Key.Up); });
        Assert.AreEqual(0L, bytes);
    }

    [TestMethod]
    public void Select_LetterAfterARemoval_DoesNotFail()
    {
        var choices = new BindableList<string> { "Alfa", "Bravo", "Charlie" };
        var select = new Select<string>("Alfa") { Choices = choices };
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.FinishMotion();
        app.Run(() =>
        {
            choices.RemoveAt(2);
            app.Window.View!.TextInput(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "Z" });
        });
    }

    [TestMethod]
    public void Slider_AnotherKeyUp_DoesNotEndTheChange()
    {
        var slider = new Slider { Value = .5 };
        var count = 0;
        slider.OnValueCommitted(_ => count++);
        using var app = TestApplication.Show(slider);
        app.PressKey(Key.Tab);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up });
        app.PressKey(Key.A);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up, IsRepeat = true });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Up });
        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public void Select_EnterAfterAnInsertion_TakesTheSameChoice()
    {
        var choices = new BindableList<string> { "Alfa", "Bravo", "Charlie" };
        var select = new Select<string>("Alfa") { Choices = choices };
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.PressKey(Key.Down);
        app.FinishMotion();
        app.Run(() =>
        {
            choices.Insert(0, "Delta");
            app.Window.View!.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter });
        });
        app.Turn();
        Assert.AreEqual("Bravo", select.Value);
    }

    [TestMethod]
    public void NumberBox_HotReload_ShowsTheNewFormat()
    {
        var format = "0.0";
        using var app = new TestApplication(() => new Window("Test") { Content = new NumberBox<double> { Value = .125, Format = format } });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        format = "0.000";
        app.Run(() => HotReload.Reload(app.Application));
        app.FinishMotion();
        var box = app.Find<NumberBox<double>>();
        Assert.AreEqual((1.125, "1.125"), (box.Visual.Value, box.Node.Value));
    }

    [TestMethod]
    public void Select_SameLetterInAnotherCase_GoesOn()
    {
        var select = new Select<string>("Other", "Other", "Kappa", "Kilo");
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.Type("Kk");
        app.PressKey(Key.Enter);
        Assert.AreEqual("Kilo", select.Value);
    }

    [TestMethod]
    public void Slider_ManyMarks_DrawsAnEnd()
    {
        using var app = TestApplication.Show(new Slider { Maximum = double.MaxValue, MarkDistance = 1e307, Width = 212 });
        app.Capture();
        app.Run(() => ((Slider)app.Window.Content!).MarkDistance = double.MaxValue / 2);
        app.Capture();
    }

    [TestMethod]
    public void Select_WithoutChoices_Closes()
    {
        var choices = new BindableList<int> { 1, 2, 3 };
        var select = new Select<int>(2) { Choices = choices };
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.Run(choices.Clear);
        app.FinishMotion();
        Assert.IsFalse(select.IsOpen);
        Assert.IsTrue(select.IsFocused);
    }

    [TestMethod]
    public void Select_RemovedRowThatComesBack_TakesNoKeyboard()
    {
        var choices = new BindableList<string> { "A", "B", "C" };
        var select = new Select<string>("C") { Choices = choices };
        using var app = TestApplication.Show(select);
        app.Find<Select>().Click();
        app.Run(() => choices.RemoveAt(2));
        app.FinishMotion();
        app.Run(() => choices.Insert(0, "C"));
        app.FinishMotion();
        app.PressKey(Key.Enter);
        Assert.AreEqual("B", select.Value);
    }

    [TestMethod]
    public void SegmentedControl_SameValueTwice_Throws() => Assert.ThrowsExactly<ArgumentException>(static () => new SegmentedControl<string>("A", "A", "A", "B"));

    [TestMethod]
    public void ValueOfAFunction_TheAppHearsWhatWasChosen()
    {
        var log = new List<int>();
        var state = new State<int>(1);
        var select = new Select<int>(1, 1, 2, 3).Value(() => state.Value).OnChosen(e => log.Add(e.Value));
        var segments = new SegmentedControl<int>(1, 1, 2, 3).Value(() => state.Value).OnChosen(e => log.Add(e.Value * 10));
        var group = new RadioGroup<int>(new RadioButton<int>(1, "One"), new RadioButton<int>(2, "Two")).Value(() => state.Value).OnChosen(e => log.Add(e.Value * 100));
        using var app = TestApplication.Show(new VStack(select, segments, group));
        app.Find<Select>().Click();
        app.PressKey(Key.End);
        app.PressKey(Key.Enter);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down);
        Assert.AreEqual("3, 30, 200", string.Join(", ", log));
        Assert.AreEqual((1, 1, 1), (select.Value, segments.Value, group.Value));
    }

    [TestMethod]
    public void RadioGroup_FieldInIt_IsAStopOfItsOwn()
    {
        var group = new RadioGroup<int>(new RadioButton<int>(1, "Never"), new HStack(new RadioButton<int>(2, "After"), new TextBox { Name = "Days" }), new RadioButton<int>(3, "Always")) { Value = 3 };
        using var app = TestApplication.Show(new VStack(new Button("Before"), group, new Button("Behind")));
        var way = new List<string?>();
        for (var i = 0; i < 9; i++)
        {
            app.PressKey(Key.Tab, i < 5 ? KeyModifiers.None : KeyModifiers.Shift);
            way.Add(app.Window.FocusedVisual is RadioButton { IsOn: true } ? "Always" : DocumentForm.GetFocused(app.Window));
        }

        Assert.AreEqual("Before, Always, Days, Behind, Before, Behind, Days, Always, Before", string.Join(", ", way));
    }

    [TestMethod]
    public void HeldButton_StaysTheActOfThePerson()
    {
        var acts = new List<bool>();
        var button = new Button("More") { IsRepeating = true };
        button.Clicked += (_, e) => acts.Add(e.IsFromProgram);
        using var app = TestApplication.Show(button);
        var center = app.Find<Button>().Bounds.Center;
        foreach (var isFromProgram in new[] { false, true })
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left, IsFromProgram = isFromProgram });
            app.Advance(TimeSpan.FromMilliseconds(450));
            app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center, Button = PointerButton.Left, IsFromProgram = isFromProgram });
            Assert.IsGreaterThan(1, acts.Count);
            Assert.IsTrue(acts.TrueForAll(act => act == isFromProgram));
            acts.Clear();
        }
    }

    [TestMethod]
    public void TextOfAProgram_LeftByAPerson_IsNoActOfThePerson()
    {
        var acts = new List<bool>();
        using var app = TestApplication.Show(new VStack(new TextBox { Name = "Name" }.OnCommitted(e => acts.Add(e.IsFromProgram)), new Button("Next")));
        app.PressKey(Key.Tab);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "a", IsFromProgram = true });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.Type("b");
        app.PressKey(Key.Tab);
        Assert.AreEqual("True, False", string.Join(", ", acts));
    }

    [TestMethod]
    public void NumberBox_UndoAfterEnter_BringsBackTheTextBefore()
    {
        var box = new NumberBox<double> { Value = 10, Format = "0.00" };
        using var app = TestApplication.Show(box);
        app.PressKey(Key.Tab);
        app.Type("10+10");
        app.PressKey(Key.Enter);
        Assert.AreEqual(20, box.Value);
        app.PressKey(Key.Z, KeyModifiers.Control);
        for (var i = 0; i < 10 && box.Value != 10; i++)
        {
            app.PressKey(Key.Z, KeyModifiers.Control);
        }

        Assert.AreEqual((10, "10.00"), (box.Value, app.Find(Role.NumberBox).Node.Value));
    }

    [TestMethod]
    public void NumberBox_HeldArrow_IsOneStepForUndo()
    {
        var box = new NumberBox<int> { Value = 50 };
        using var app = TestApplication.Show(box);
        app.PressKey(Key.Tab);
        for (var i = 0; i < 5; i++)
        {
            app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up, IsRepeat = i > 0 });
        }

        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Up });
        app.PressKey(Key.Up);
        Assert.AreEqual(56, box.Value);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(55, box.Value);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(50, box.Value);
    }

    [TestMethod]
    public void NumberBox_WithTheKeyboardFromCode_SelectsWithTheHand()
    {
        var box = new NumberBox<int> { Value = 5000, Width = 160 };
        using var app = TestApplication.Show(box);
        app.Run(() => box.Focus());
        var center = app.Find<NumberBox<int>>().Bounds.Center;
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = center + new SizeF64(40, 0), HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center + new SizeF64(40, 0), Button = PointerButton.Left });
        Assert.AreEqual(5000, box.Value);
    }

    [TestMethod]
    public void NumberReader_SpaceInAnExponent_IsNoNumber()
    {
        Assert.IsFalse(NumberReader.TryRead<double>("1e + 2", null, CultureInfo.InvariantCulture, out _));
        Assert.IsTrue(NumberReader.TryRead<double>("1e+2", null, CultureInfo.InvariantCulture, out var value) && value == 100);
    }

    [TestMethod]
    public void TypeToFind_ManyLetters_GoOn()
    {
        var (typed, list, current) = (new TypeToFind(), new Items("Kappa", "Kilo", "Alpha"), -1);
        for (var i = 0; i < 200; i++)
        {
            current = typed.OnText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "k", Time = TimeSpan.FromMilliseconds(i * 100) }, list, current);
            Assert.AreEqual(i % 2, current, $"{i}");
        }

        // A clock that goes back begins again.
        Assert.AreEqual(2, typed.OnText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "a", Time = TimeSpan.FromSeconds(1) }, list, 0));
    }

    [TestMethod]
    public void Menu_ThatComesBelowARestingPointer_LeavesTheChoice()
    {
        // The menu is at a place of the page, and goes with it.
        var viewer = new ScrollViewer(new Plate { Height = 1000 }.ContextMenu(new Menu(new MenuItem("One"), new MenuItem("Two"), new MenuItem("Three"))));
        var options = new TestOptions();
        using var app = new TestApplication(() => new Window("Menu") { Width = 300, Height = 400, Content = viewer }, options with { Features = options.Features & ~PlatformFeatures.Popups });
        var window = app.Application.Windows[0];
        app.MovePointer(new PointF64(50, 200));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(50, 200), Button = PointerButton.Right, HeldButtons = PointerButtons.Right });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(50, 200), Button = PointerButton.Right });
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsInstanceOfType<Menu>(window.FocusedVisual);

        app.MovePointer(new PointF64(70, 170));
        viewer.ScrollTo(new PointF64(0, 50), Motion.Eighth);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsInstanceOfType<Menu>(window.FocusedVisual);

        app.MovePointer(new PointF64(71, 170));
        Assert.IsInstanceOfType<MenuItem>(window.FocusedVisual);
    }

    private sealed class Items(params string[] names) : IItemList
    {
        public CultureInfo Language => CultureInfo.InvariantCulture;

        public int ItemCount => names.Length;

        public bool CanUse(int index) => true;

        public string GetText(int index) => names[index];
    }
}
