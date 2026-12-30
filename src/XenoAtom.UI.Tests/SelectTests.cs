// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>One choice out of many, in a list that lies over the control.</summary>
[TestClass]
public sealed class SelectTests
{
    private static readonly string[] s_rates = ["44.1 kHz", "48 kHz", "88.2 kHz", "96 kHz", "192 kHz"];

    [TestMethod]
    public void Select_KeepsTheContract()
        => ControlContract.Verify(
            static probe => new Select<string>("48 kHz", s_rates).OnChosen(probe.Acted).Name("Sample rate"),

            // Between two texts, because a text that is shown for the first time goes into a cache.
            new ContractOptions { Change = static control => ((Select<string>)control).Value = s_rates[1 - ((Select<string>)control).ChosenIndex] });

    [TestMethod]
    public void Select_LooksLikeTimbre() => StateSheet.Capture(static () => new Select<string>("48 kHz", s_rates) { Placeholder = "No choice" }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            ControlState.Hovered,
            ControlState.Focused,
            ControlState.Disabled,
            new("Nothing chosen", static (_, control) => control.As<Select<string>>().Visual.Value = ""),
            new("Narrow", static (_, control) => control.As<Select<string>>().Visual.Width = 60),
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    [TestMethod]
    [DataRow("Nocturne", 1, false, false)]
    [DataRow("Aubade", 1, false, false)]
    [DataRow("Marcato", 1, false, false)]
    [DataRow("Large", 2, false, false)]
    [DataRow("Draft", 1, false, true)]
    [DataRow("RightToLeft", 1, true, false)]
    public void Open_LooksLikeTimbre(string name, double textScale, bool isRightToLeft, bool isDraft)
    {
        var select = new Select<string>("88.2 kHz", s_rates) { Name = "Rate", Filter = static rate => rate != "96 kHz" };
        using var app = Show(select, new PointF64(60, 120), size: new SizeF64(320, 300));
        app.Window.Use(name switch { "Aubade" or "RightToLeft" => Theme.Aubade, "Marcato" => Theme.Marcato, _ => Theme.Nocturne } with { TextScale = textScale });
        app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        app.Window.Use(isDraft ? new DraftSkin() : Skin.Default);
        select.Focus();
        app.PressKey(Key.Enter);
        app.PressKey(Key.Up);
        app.FinishMotion();
        app.Capture().Verify(name);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(2)]
    [DataRow(4)]
    public void List_LiesOverTheControl_WithTheChosenTextInTheSamePlace(int chosen)
    {
        var select = new Select<string>(s_rates[chosen], s_rates);
        using var app = Show(select, new PointF64(100, 200));
        var label = Place(select.Label);
        app.Find<Select>().Click();
        app.FinishMotion();
        Assert.IsTrue(select.IsOpen);
        AssertNear(label, Place(Row(app, chosen).Label), "The text does not move.");
        var row = Place(Row(app, chosen));
        Assert.AreEqual(select.GetPositionInWindow().X + select.Size.Width, row.Right, .01, "Both end at the same place.");
    }

    [TestMethod]
    [DataRow(30, 30, 20, DisplayName = "At the upper edge")]
    [DataRow(30, 440, 20, DisplayName = "At the lower edge")]
    [DataRow(30, 200, 20, DisplayName = "In the middle")]
    [DataRow(30, 200, 0, DisplayName = "The first one")]
    [DataRow(30, 200, 39, DisplayName = "The last one")]
    public void LongList_AtTheEdge_IsCut_AndTheTextStays(double x, double y, int chosen)
    {
        // The system gives no window to a popup, so the edge of the window is the edge of all.
        var choices = Enumerable.Range(100, 40).ToArray();
        var select = new Select<int>(choices[chosen], choices);
        using var app = Show(select, new PointF64(x, y), TestPlatform_WithoutPopups);
        var label = Place(select.Label);
        app.Find<Select>().Click();
        app.FinishMotion();
        AssertNear(label, Place(Row(app, chosen).Label), "The text does not move.");
        var list = Place(app.Find(Role.List).As<Visual>().Visual);
        Assert.IsTrue(new RectF64(default, app.Window.Size).Contains(list), $"{list}");
        Assert.IsGreaterThanOrEqualTo(5 * 26, list.Height);
        Assert.IsLessThanOrEqualTo((12 * 26) + 8, list.Height);
    }

    [TestMethod]
    [DataRow(450, 0)]
    [DataRow(4, 39)]
    public void LongList_WithoutRoomForFiveRows_Moves(double y, int chosen)
    {
        var choices = Enumerable.Range(100, 40).ToArray();
        var select = new Select<int>(choices[chosen], choices);
        using var app = Show(select, new PointF64(30, y), TestPlatform_WithoutPopups);
        app.Find<Select>().Click();
        app.FinishMotion();
        var list = Place(app.Find(Role.List).As<Visual>().Visual);
        Assert.IsTrue(new RectF64(default, app.Window.Size).Contains(list), $"{list}");
        Assert.AreEqual((5 * 26) + 8, list.Height, .01);
        Assert.IsTrue(list.Contains(Place(Row(app, chosen).Label)), "The chosen one can be seen.");
    }

    [TestMethod]
    public void List_BeyondTheWindow_GetsAWindow_AndTheTextStays()
    {
        var choices = Enumerable.Range(100, 40).ToArray();
        var select = new Select<int>(choices[20], choices);
        using var app = Show(select, new PointF64(30, 4));
        var label = Place(select.Label);
        app.Find<Select>().Click();
        app.FinishMotion();
        AssertNear(label, Place(Row(app, 20).Label), "The text does not move.");
        Assert.IsLessThan(0, Place(app.Find(Role.List).As<Visual>().Visual).Top);
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        Assert.AreEqual(121, select.Value);
    }

    [TestMethod]
    public void Keys_GoAndChoose()
    {
        var (value, chosen) = (new State<string>("48 kHz"), 0);
        var select = new Select<string>(value, s_rates) { Filter = static rate => rate != "88.2 kHz" }.OnChosen(_ => chosen++);
        using var app = Show(select, new PointF64(100, 200));
        foreach (var key in new[] { Key.Enter, Key.Space, Key.Down, Key.Up })
        {
            select.Focus();
            app.PressKey(key);
            Assert.IsTrue(select.IsOpen, $"{key}");
            Assert.IsTrue(Row(app, 1).IsFocused, $"{key}");
            app.PressKey(Key.Down);
            Assert.IsTrue(Row(app, 3).IsFocused, "One is disabled.");
            app.PressKey(Key.Escape);
            Assert.IsFalse(select.IsOpen, $"{key}");
            Assert.IsTrue(select.IsFocused, $"{key}");
        }

        Assert.AreEqual((0, "48 kHz"), (chosen, value.Value));
        app.PressKey(Key.Enter);
        app.PressKey(Key.End);
        app.PressKey(Key.Space);
        Assert.AreEqual((1, "192 kHz", false), (chosen, value.Value, select.IsOpen));
        Assert.IsTrue(select.IsFocused);
        app.PressKey(Key.Enter);
        app.PressKey(Key.Enter);
        Assert.AreEqual((1, false), (chosen, select.IsOpen), "It is chosen already.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PointerThatRestsBelowTheList_LeavesTheRowToTheKeyboard(bool isKnown)
    {
        var select = new Select<string>("48 kHz", s_rates);
        using var app = Show(select, new PointF64(60, 120), size: new SizeF64(320, 300));
        select.Focus();
        app.PressKey(Key.Enter);
        app.FinishMotion();
        var row = Place(Row(app, 2)).Center;
        app.PressKey(Key.Escape);
        if (isKnown)
        {
            app.MovePointer(row);
        }

        app.PressKey(Key.Enter);
        app.PressKey(Key.End);

        // The window system tells where the pointer is when a popup opens or closes below it.
        app.MovePointer(row);
        Assert.IsTrue(Row(app, 4).IsFocused);
        app.MovePointer(new PointF64(row.X + 1, row.Y));
        Assert.IsTrue(Row(app, 2).IsFocused, "Now somebody moves it.");
    }

    [TestMethod]
    public void Letters_GoToAChoice()
    {
        var select = new Select<string>("Alpha", "Alpha", "New Jersey", "New York", "Москва", "Мурманск");
        using var app = Show(select, new PointF64(100, 200));
        select.Focus();
        app.PressKey(Key.N);
        Assert.IsFalse(select.IsOpen, "Nobody sees what a letter would change.");
        app.PressKey(Key.Enter);
        app.Type("new y");
        Assert.IsTrue(Row(app, 2).IsFocused);

        // The key has the name of a Latin letter.
        app.Advance(TimeSpan.FromSeconds(2));
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.V });
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "м" });
        Assert.IsTrue(Row(app, 3).IsFocused);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.E });
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "у" });
        Assert.IsTrue(Row(app, 4).IsFocused);
        app.Advance(TimeSpan.FromSeconds(2));
        app.PressKey(Key.Space);
        Assert.AreEqual("Мурманск", select.Value);
    }

    [TestMethod]
    public void Press_AndSlide_ChoosesWhereTheButtonGoesUp()
    {
        var select = new Select<string>("48 kHz", s_rates);
        using var app = Show(select, new PointF64(100, 200));
        var start = Place(select).Center;
        Press(app, start);
        Assert.IsTrue(select.IsOpen, "It opens when the button goes down.");
        Move(app, new PointF64(start.X + 3, start.Y + 2));
        Release(app, start);
        Assert.IsTrue(select.IsOpen, "This was a click.");
        app.PressKey(Key.Escape);

        app.Advance(TimeSpan.FromSeconds(2));
        Press(app, start);
        app.FinishMotion();
        var third = Place(Row(app, 3)).Center;
        Move(app, third);
        Assert.IsTrue(Row(app, 3).IsFocused);
        Release(app, third);
        Assert.AreEqual(("96 kHz", false), (select.Value, select.IsOpen));

        app.Advance(TimeSpan.FromSeconds(2));
        Press(app, start);
        app.FinishMotion();
        Move(app, new PointF64(500, 20));
        Release(app, new PointF64(500, 20));
        Assert.AreEqual(("96 kHz", false), (select.Value, select.IsOpen), "Beside the list, nothing is chosen.");
    }

    [TestMethod]
    public void Click_InTheList_Chooses_AndBesideItDoesNot()
    {
        var select = new Select<string>("48 kHz", s_rates) { Filter = static rate => rate != "88.2 kHz" };
        using var app = Show(select, new PointF64(100, 200));
        app.Find<Select>().Click();
        app.FinishMotion();
        Click(app, Place(Row(app, 2)).Center);
        Assert.AreEqual(("48 kHz", true), (select.Value, select.IsOpen), "This one is disabled.");
        Click(app, Place(Row(app, 0)).Center);
        Assert.AreEqual(("44.1 kHz", false), (select.Value, select.IsOpen));
        app.Advance(TimeSpan.FromSeconds(2));
        app.Find<Select>().Click();
        app.FinishMotion();
        Click(app, new PointF64(500, 20));
        Assert.AreEqual(("44.1 kHz", false), (select.Value, select.IsOpen));
    }

    [TestMethod]
    public void Finger_OpensItWhenItGoesUp_AndGetsNoKeyboard()
    {
        var select = new Select<string>("48 kHz", s_rates);
        using var app = Show(select, new PointF64(100, 200));
        var start = Place(select).Center;
        Touch(InputEventKind.PointerPressed, PointerButtons.Left);
        Assert.IsFalse(select.IsOpen, "The finger can still scroll.");
        Touch(InputEventKind.PointerReleased, PointerButtons.None);
        Assert.IsTrue(select.IsOpen);
        Assert.IsNull(app.TextInput, "No keyboard comes up on the screen.");

        // But there is a real one.
        app.PressKey(Key.D1);
        Assert.IsTrue(Row(app, 4).IsFocused);
        Assert.IsNotNull(app.TextInput);

        void Touch(InputEventKind kind, PointerButtons held)
            => app.Send(new InputEvent { Kind = kind, Position = start, Button = PointerButton.Left, HeldButtons = held, PointerKind = PointerKind.Touch, PointerId = 1 });
    }

    [TestMethod]
    public void Choices_CanChangeWhileItIsOpen()
    {
        var choices = new BindableList<string> { "B", "C", "D" };
        var select = new Select<string>("C") { Choices = choices };
        using var app = Show(select, new PointF64(100, 200));
        select.Focus();
        app.PressKey(Key.Enter);
        app.PressKey(Key.Down);
        app.Run(() => choices.Insert(0, "A"));
        Assert.AreEqual("D", Row(app, 3).Label.Text);
        Assert.IsTrue(Row(app, 3).IsFocused, "It goes with its value.");
        app.Run(() => choices.RemoveAt(1));
        Assert.HasCount(3, app.FindAll<SelectItem>());
        app.PressKey(Key.Enter);
        Assert.AreEqual("D", select.Value);
        app.Run(choices.Clear);
        app.PressKey(Key.Enter);
        Assert.IsFalse(select.IsOpen, "There is nothing to choose.");
    }

    [TestMethod]
    public void ValueOfAFunction_IsNotWritten()
    {
        string? chosen = null;
        var rate = new State<int>(48);
        var select = new Select<string>("", s_rates).Value(() => $"{rate.Value} kHz");
        select.OnChosen(_ => chosen = "heard");
        using var app = Show(select, new PointF64(100, 200));
        select.Focus();
        app.PressKey(Key.Enter);
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        Assert.AreEqual(("48 kHz", "heard"), (select.Value, chosen));
    }

    [TestMethod]
    public void Width_DoesNotChangeWithTheChoice()
    {
        var select = new Select<string>("A", "A", "A much longer text") { Placeholder = "None" };
        using var app = Show(select, new PointF64(100, 200));
        var width = select.Size.Width;
        select.Value = "A much longer text";
        app.Turn();
        Assert.AreEqual(width, select.Size.Width);
        Assert.IsGreaterThanOrEqualTo(select.Label.Size.Width, width);
        select.Value = "Not there";
        app.Turn();
        Assert.AreEqual(("None", -1), (select.Label.Text, select.ChosenIndex));
    }

    private static readonly TestOptions TestPlatform_WithoutPopups = new() { Features = new TestOptions().Features & ~PlatformFeatures.Popups };

    private static TestApplication Show(Select select, PointF64 place, TestOptions? options = null, SizeF64? size = null)
    {
        select.HorizontalAlignment = HorizontalAlignment.Start;
        var (width, height) = size is { } wanted ? (wanted.Width, wanted.Height) : (640, 480);
        return new TestApplication(() => new Window("Test") { Width = width, Height = height, Content = new VStack(select) { Padding = new InsetsF64(place.X, place.Y, 0, 0) } }, options ?? new TestOptions());
    }

    private static SelectItem Row(TestApplication app, int index) => app.FindAll<SelectItem>()[index].Visual;

    private static RectF64 Place(Visual visual) => new(visual.GetPositionInWindow(), visual.Size);

    private static void AssertNear(RectF64 expected, RectF64 actual, string message)
    {
        Assert.AreEqual(expected.Left, actual.Left, 1, message);
        Assert.AreEqual(expected.Center.Y, actual.Center.Y, 1, message);
    }

    private static void Click(TestApplication app, PointF64 position)
    {
        Move(app, position);
        Press(app, position);
        Release(app, position);
    }

    private static void Press(TestApplication app, PointF64 position)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });

    private static void Move(TestApplication app, PointF64 position) => app.MovePointer(position);

    private static void Release(TestApplication app, PointF64 position)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });
}
