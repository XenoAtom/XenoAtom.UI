// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A number that somebody writes, or changes by steps.</summary>
[TestClass]
public sealed class NumberBoxTests
{
    [TestMethod]
    public void NumberBox_KeepsTheContract()
    {
        ControlContract.Verify(static probe => new NumberBox<int> { Name = "Memory", Value = 256, Unit = "MiB", Step = 64 }.OnCommitted(probe.Acted));
        ControlContract.Verify(static probe => new NumberBox<double> { Name = "Gain", Value = .5, Minimum = 0, Maximum = 1, Step = .1, Format = "0.00" }.OnCommitted(probe.Acted));
        ControlContract.Verify(static () => new NumberBox<int> { Name = "Fixed", Value = 5, IsReadOnly = true });
    }

    [TestMethod]
    public void NumberBox_LooksLikeTimbre() => StateSheet.Capture(static () => new NumberBox<int> { Name = "Memory", Value = 256, Unit = "MiB", Width = 96 }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States = [ControlState.Normal, ControlState.Hovered, ControlState.Focused, ControlState.Disabled],
    }).Verify();

    [TestMethod]
    public void Kinds_LookLikeTimbre() => StateSheet.Capture(
        static () => new VStack(
            new NumberBox<int> { Value = 48, Unit = "kHz" },
            new NumberBox<int> { Value = 70000, Minimum = 1, Maximum = 65535 },
            new NumberBox<double> { Value = -1234.5, Format = "N2", Prefix = new Icon(Icons.Calculator) },
            new NumberBox<int> { Value = 10, Maximum = 10, Suffix = new Icon(Icons.Info), Unit = "%" },
            new NumberBox<int> { Value = 14, IsReadOnly = true }) { Spacing = 8 },
        new StateSheetOptions
        {
            Scale = 2,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Nocturne with { TextScale = 2 }],
            States =
            [
                ControlState.Normal,
                new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
            ],
        }).Verify();

    [TestMethod]
    public void Text_ChangesTheValue_OnlyWhileItIsANumberOfTheRange()
    {
        var (port, seen) = (new State<int>(5432), new List<int>());
        using var app = TestApplication.Show(new NumberBox<int>(port) { Name = "Port", Minimum = 1, Maximum = 65535 });
        app.PressKey(Key.Tab);
        var box = app.Find<NumberBox<int>>();
        foreach (var letter in "70000/2")
        {
            app.Type($"{letter}");
            seen.Add(port.Value);
        }

        // 70000 and 70000/ are none, and the last good value stays.
        CollectionAssert.AreEqual(new[] { 7, 70, 700, 7000, 7000, 7000, 35000 }, seen);
        Assert.IsNull(box.Visual.Error);
        app.PressKey(Key.Enter);
        Assert.AreEqual("35000", box.Node.Value);

        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("1/0");
        Assert.AreEqual("Use a number from 1 to 65535.", box.Visual.Error);
        app.PressKey(Key.Enter);
        Assert.AreEqual(1, port.Value);
        Assert.AreEqual("1/0", box.Node.Value);

        // The app writes another one, and the wrong text is gone.
        port.Value = 80;
        app.Turn();
        Assert.IsNull(box.Visual.Error);
        Assert.AreEqual("80", box.Node.Value);
    }

    [TestMethod]
    public void TheError_SaysWhatWorks()
    {
        Assert.AreEqual("Use a number.", GetError(new NumberBox<int>()));
        Assert.AreEqual("Use 0 or more.", GetError(new NumberBox<uint>()));
        Assert.AreEqual("Use 9.5 or less.", GetError(new NumberBox<double> { Maximum = 9.5 }));
        Assert.AreEqual("Use a number from 0 to 1,000.", GetError(new NumberBox<int> { Minimum = 0, Maximum = 1000, Format = "N0" }));
        Assert.AreEqual("Even numbers, please.", GetError(new NumberBox<int> { InvalidText = "Even numbers, please." }));
        Assert.AreEqual("Zahl!", GetError(new NumberBox<int>().Use(new GermanStrings())));

        var even = new NumberBox<int> { Value = 3 }.Validate(static value => value % 2 == 0 ? null : "Use an even number.");
        Assert.AreEqual("Use an even number.", even.Error);
        Assert.AreEqual("Use a number from 0 to 5.", new NumberBox<int> { Value = 7, Minimum = 0, Maximum = 5 }.Error);

        static string? GetError(TextField field)
        {
            using var app = TestApplication.Show(field.Name("Number"));
            app.Find(Role.NumberBox).Fill("x");
            return app.Find(Role.NumberBox).Node.Error;
        }
    }

    [TestMethod]
    public void TheCultureOfTheApp_WritesAndReads()
    {
        var gain = new State<double>(1234.5);
        using var app = new TestApplication(() => new Window("Test") { Content = new NumberBox<double>(gain) { Name = "Gain", Step = .1, Format = "N1" } }, new TestOptions { Culture = CultureInfo.GetCultureInfo("de-DE") });
        var box = app.Find(Role.NumberBox);
        Assert.AreEqual("1.234,5", box.Node.Value);
        app.PressKey(Key.Tab);
        app.Type("1,5");
        Assert.AreEqual(1.5, gain.Value);
        app.PressKey(Key.Up);
        Assert.AreEqual("1,6", box.Node.Value);

        // A point is for groups here, and this is none.
        box.Fill("2.5");
        Assert.AreEqual(1.6, gain.Value);
        Assert.IsNotNull(box.Node.Error);
    }

    [TestMethod]
    public void Keys_GoByStep_AndCommitOnce()
    {
        var (value, commits) = (new State<double>(.2), 0);
        using var app = TestApplication.Show(new NumberBox<double>(value) { Name = "Mix", Minimum = 0, Maximum = 1, Step = .1 }.OnCommitted(e => commits += e.IsFromProgram ? 100 : 1));
        app.PressKey(Key.Tab);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up });
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up, IsRepeat = true });
        Assert.AreEqual((.4, 0), (value.Value, commits));
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Up });
        Assert.AreEqual(1, commits);
        app.PressKey(Key.PageUp);
        Assert.AreEqual((1d, 2), (value.Value, commits));

        // At the end nothing changes, and nobody hears of it.
        app.PressKey(Key.Up);
        Assert.AreEqual((1d, 2), (value.Value, commits));
        app.PressKey(Key.PageDown);
        Assert.AreEqual((0d, 3), (value.Value, commits));
        ((ITestDriver)app).Perform(app.Find(Role.NumberBox).Target, SemanticActions.Increase, value: null);
        Assert.AreEqual((.1, 103), (value.Value, commits));
    }

    [TestMethod]
    public void AStep_CanBeUndone_AndTheNextLetterWritesANewNumber()
    {
        using var app = TestApplication.Show(new NumberBox<int> { Name = "Count", Value = 5 });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        app.PressKey(Key.Up);
        var box = app.Find<NumberBox<int>>();
        Assert.AreEqual(7, box.Visual.Value);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(6, box.Visual.Value);
        app.PressKey(Key.Up);
        app.Type("42");
        Assert.AreEqual(42, box.Visual.Value);
    }

    /// <summary>The format shows less than the value has, and a step keeps the rest.</summary>
    [TestMethod]
    public void AStep_KeepsWhatTheFormatHides()
    {
        using var app = TestApplication.Show(new NumberBox<double> { Name = "Mix", Value = .125, Format = "0.0" });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        var box = app.Find<NumberBox<double>>();
        Assert.AreEqual(1.125, box.Visual.Value);
        Assert.AreEqual("1.1", box.Node.Value);
        app.Run(() => box.Visual.Format = "0.000");
        app.Turn();
        Assert.AreEqual("1.125", box.Node.Value);
    }

    [TestMethod]
    public void AStep_BeginsAtTheLastGoodValue()
    {
        using var app = TestApplication.Show(new NumberBox<int> { Name = "Count", Value = 5 });
        app.PressKey(Key.Tab);
        app.Type("abc");
        app.PressKey(Key.Up);
        var box = app.Find<NumberBox<int>>();
        Assert.AreEqual(6, box.Visual.Value);
        Assert.AreEqual("6", box.Node.Value);
        Assert.IsNull(box.Visual.Error);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheHand_DragsTheNumber_WhileNobodyWrites(bool isRightToLeft)
    {
        var (value, commits) = (new State<int>(50), 0);
        using var app = TestApplication.Show(new NumberBox<int>(value) { Name = "Mix", Maximum = 100, Margin = new InsetsF64(200, 40) }.OnCommitted(_ => commits++));
        app.Run(() => app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        app.Turn();
        var center = app.Find<NumberBox<int>>().Bounds.Center;
        var way = isRightToLeft ? -1 : 1;
        app.MovePointer(center);
        Send(InputEventKind.PointerPressed, 0);
        Send(InputEventKind.PointerMoved, 40);
        Assert.AreEqual((60, 0), (value.Value, commits));
        Send(InputEventKind.PointerMoved, 41, KeyModifiers.Shift);
        Send(InputEventKind.PointerMoved, 42, KeyModifiers.Shift);
        Assert.AreEqual(65, value.Value);
        Send(InputEventKind.PointerMoved, -400);
        Assert.AreEqual(-45, value.Value);
        Send(InputEventKind.PointerReleased, -400);
        Assert.AreEqual(1, commits);

        // Now it has the keyboard, and the same way selects.
        Send(InputEventKind.PointerPressed, 0);
        Send(InputEventKind.PointerMoved, 40);
        Send(InputEventKind.PointerReleased, 40);
        Assert.AreEqual(-45, value.Value);

        void Send(InputEventKind kind, double x, KeyModifiers modifiers = KeyModifiers.None) => app.Send(new InputEvent
        {
            Kind = kind,
            Position = center + new SizeF64(way * x, 0),
            Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left,
            HeldButtons = kind == InputEventKind.PointerReleased ? PointerButtons.None : PointerButtons.Left,
            Modifiers = modifiers,
        });
    }

    [TestMethod]
    public void Escape_BringsBackTheNumberBeforeTheDrag()
    {
        var (value, commits) = (new State<int>(50), 0);
        using var app = TestApplication.Show(new VStack(new NumberBox<int>(value) { Name = "Mix" }.OnCommitted(_ => commits++), new Button("Next")));
        var center = app.Find<NumberBox<int>>().Bounds.Center;
        app.MovePointer(center);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = center + new SizeF64(20, 0), HeldButtons = PointerButtons.Left });
        Assert.AreEqual(55, value.Value);
        app.PressKey(Key.Escape);
        Assert.AreEqual(50, value.Value);
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center + new SizeF64(20, 0), Button = PointerButton.Left });
        app.PressKey(Key.Tab);
        Assert.AreEqual((50, 0), (value.Value, commits));
    }

    [TestMethod]
    public void AClick_SelectsTheNumber()
    {
        using var app = TestApplication.Show(new NumberBox<int> { Name = "Count", Value = 512 });
        var box = app.Find<NumberBox<int>>();
        box.Click();
        app.Type("7");
        Assert.AreEqual(7, box.Visual.Value);
    }

    [TestMethod]
    public void TheArrows_GoOnWhileTheyAreHeld()
    {
        var (value, commits) = (new State<int>(5), 0);
        using var app = TestApplication.Show(new NumberBox<int>(value) { Name = "Count", Unit = "s" }.OnCommitted(_ => commits++));
        var arrows = app.Find<StepButtons>().Bounds;
        var (up, down) = (new PointF64(arrows.Center.X, arrows.Top + 4), new PointF64(arrows.Center.X, arrows.Bottom - 4));
        app.MovePointer(up);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = up, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        Assert.AreEqual(6, value.Value);
        app.Advance(TimeSpan.FromMilliseconds(400));
        app.Advance(TimeSpan.FromMilliseconds(60));
        Assert.AreEqual((8, 0), (value.Value, commits));

        // The pointer goes to the other arrow, and that is none.
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = down, HeldButtons = PointerButtons.Left });
        app.Advance(TimeSpan.FromMilliseconds(60));
        Assert.AreEqual(8, value.Value);
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = down, Button = PointerButton.Left });
        Assert.AreEqual((8, 1), (value.Value, commits));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = down, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = down, Button = PointerButton.Left });
        Assert.AreEqual((7, 2), (value.Value, commits));
    }

    [TestMethod]
    public void TheWheel_ChangesTheNumber_OnlyWithTheKeyboard()
    {
        var value = new State<int>(5);
        using var app = TestApplication.Show(new ScrollViewer(new VStack(new NumberBox<int>(value) { Name = "Count" }, new Button("Tall") { Height = 2000 })) { Height = 200 });
        var center = app.Find<NumberBox<int>>().Bounds.Center;
        app.MovePointer(center);
        Scroll(new ScrollDelta(0, 1) { Source = ScrollSource.Wheel });
        Assert.AreEqual(5, value.Value);
        app.Find<ScrollViewer>().Visual.ScrollTo(new PointF64(0, 0), Motion.None);
        app.FinishMotion();
        app.PressKey(Key.Tab);
        app.FinishMotion();
        Scroll(new ScrollDelta(0, -1) { Source = ScrollSource.Wheel });
        Scroll(new ScrollDelta(0, -1) { Source = ScrollSource.Wheel });
        Assert.AreEqual(7, value.Value);

        // A wheel can go finer than its steps.
        Scroll(new ScrollDelta(0, .5) { Source = ScrollSource.Wheel });
        Assert.AreEqual(7, value.Value);
        Scroll(new ScrollDelta(0, .5) { Source = ScrollSource.Wheel });
        Assert.AreEqual(6, value.Value);

        // Fingers scroll.
        Scroll(new ScrollDelta(0, 1) { Source = ScrollSource.Fingers, Phase = ScrollPhase.Touching });
        Assert.AreEqual(6, value.Value);
        app.FinishMotion();
        Assert.IsGreaterThan(0, app.Find<ScrollViewer>().Visual.Offset.Y);

        void Scroll(ScrollDelta delta) => app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = center, Scroll = delta });
    }

    [TestMethod]
    public void AValueOfAFunction_CannotBeChanged()
    {
        var count = new State<int>(5);
        using var app = TestApplication.Show(new NumberBox<int> { Name = "Twice" }.Value(() => count.Value * 2));
        var box = app.Find(Role.NumberBox);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        app.PressKey(Key.Backspace);
        Assert.AreEqual("10", box.Node.Value);
        Assert.AreNotEqual(SemanticStates.None, box.Node.States & SemanticStates.ReadOnly);
        Assert.AreEqual(SemanticActions.None, box.Node.Actions & SemanticActions.Increase);
        count.Value = 6;
        app.Turn();
        Assert.AreEqual("12", box.Node.Value);
    }

    /// <summary>-1234 must not look like 234. The minus is seen as long as nobody writes.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ALongNumber_IsSeenFromItsStart(bool isRightToLeft)
    {
        using var app = TestApplication.Show(new NumberBox<int> { Name = "Balance", Value = -123456789, Width = 80 });
        app.Run(() => app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        app.Turn();
        var view = app.Find<TextView>().Visual;
        Assert.AreEqual(0, view.Bind.Shown.Peek().Left);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Right);
        Assert.IsLessThan(0, view.Bind.Shown.Peek().Left);
    }

    [TestMethod]
    public void WithoutAStep_SomebodyCanOnlyWrite()
    {
        using var app = TestApplication.Show(new NumberBox<int> { Name = "Port", Value = 80, Step = 0 });
        var box = app.Find(Role.NumberBox);
        Assert.AreEqual(SemanticActions.None, box.Node.Actions & SemanticActions.Increase);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        Assert.AreEqual("80", box.Node.Value);
        app.Type("81");
        Assert.AreEqual("81", box.Node.Value);
    }

    private sealed class GermanStrings : UIStrings
    {
        public override string InvalidNumber => "Zahl!";
    }
}
