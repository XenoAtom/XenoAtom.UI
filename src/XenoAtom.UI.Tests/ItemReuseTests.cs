// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A row gives its visuals to another item when it is scrolled away. What a person has begun belongs to the item, so the other one never gets it.</summary>
[TestClass]
public sealed class ItemReuseTests
{
    private const double RowHeight = 28;

    [TestMethod]
    public void Rows_AreReused_WhenNobodyHasUsedThem()
    {
        var made = 0;
        var list = Create(item =>
        {
            made++;
            return new TextBlock(() => $"Item {item.Value}");
        });
        using var app = Show(list);
        var rows = list.Rows.Rows.ToArray();
        Jump(app, list, 100);
        Assert.IsLessThan(2.2 * rows.Length, made, "Two viewports of rows at most, and those before the size was known.");
        var before = made;
        for (var i = 200; i < 900; i += 100)
        {
            Jump(app, list, i);
        }

        Assert.AreEqual(before, made);
        Assert.AreEqual("Item 800", app.Find(Role.ListItem, "Item 800").Name);
    }

    [TestMethod]
    public void Focus_StaysWithItsItem_AndSoDoesWhatIsWritten()
    {
        var list = Create(static item => new TextBox { Placeholder = $"{item.Peek()}" });
        using var app = Show(list);
        var box = (TextBox)list.Rows.Find(2)!.Content!;
        app.Run(() => box.Focus());
        app.Type("two");
        Jump(app, list, 500);
        Assert.AreSame(box, app.Window.FocusedVisual, "The keyboard is still there.");
        app.Type("!");
        Assert.AreEqual("two!", box.Text);
        AssertAllEmpty(list, except: 2);
        app.Capture();

        // The keyboard goes to the list, and nobody else gets the field with its undo.
        app.Run(() => list.Focus());
        for (var i = 100; i < 900; i += 50)
        {
            Jump(app, list, i);
            AssertAllEmpty(list, except: 2);
            foreach (var row in list.Rows.Rows)
            {
                Assert.AreEqual(row.Index == 2, ReferenceEquals(box, row.Content), "The row of the current item stays.");
            }
        }
    }

    [TestMethod]
    public void Undo_OfAnItem_DoesNotReachAnotherOne()
    {
        var list = Create(static _ => new TextBox());
        using var app = Show(list);
        app.Run(() => list.Rows.Find(1)!.Content!.Focus());
        app.Type("secret");
        app.Run(() => list.Focus());
        for (var i = 100; i < 900; i += 100)
        {
            Jump(app, list, i);
            AssertAllEmpty(list, except: 1);
            app.Run(() => list.Rows.Rows[2].Content!.Focus());
            app.PressKey(Key.Z, KeyModifiers.Control);
            app.PressKey(Key.Z, KeyModifiers.Control | KeyModifiers.Shift);
            AssertAllEmpty(list, except: 1);
            app.Run(() => list.Focus());
        }
    }

    [TestMethod]
    public void Press_ThatHasBegun_IsForItsItemOnly()
    {
        var pressed = new List<int>();
        var list = Create(item => new Button(new TextBlock(() => $"Item {item.Value}")).Click(() => pressed.Add(item.Value)));
        using var app = Show(list);
        app.MovePointer(new PointF64(40, 4 + (2.5 * RowHeight)));
        Send(app, InputEventKind.PointerPressed);
        Jump(app, list, 300);
        Send(app, InputEventKind.PointerReleased);
        app.Turn();
        Assert.IsEmpty(pressed, "The pointer is over another item now.");
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(40, 4 + (3.5 * RowHeight)) });
        Send(app, InputEventKind.PointerPressed);
        Send(app, InputEventKind.PointerReleased);
        Assert.HasCount(1, pressed);
        Assert.IsGreaterThan(290, pressed[0]);
    }

    [TestMethod]
    public void Drag_OfASlider_GoesOnInItsItem()
    {
        var values = Enumerable.Range(0, 1000).Select(static _ => new State<double>(0)).ToArray();
        var list = Create(item => new Slider(values[item.Peek()]) { Name = $"{item.Peek()}" });

        // The function reads the item once, so this list makes each row anew: what is captured must not move to another one.
        using var app = Show(list);
        app.MovePointer(new PointF64(20, 4 + (1.5 * RowHeight)));
        Send(app, InputEventKind.PointerPressed);
        Jump(app, list, 300);
        app.MovePointer(new PointF64(150, 60));
        Send(app, InputEventKind.PointerReleased);
        Assert.IsGreaterThan(0, values[1].Value);
        Assert.AreEqual(1, values.Count(static value => value.Value != 0));
    }

    [TestMethod]
    public void TextInWork_StaysWithItsItem()
    {
        var list = Create(static _ => new TextBox());
        using var app = Show(list);
        var box = (TextBox)list.Rows.Find(0)!.Content!;
        app.Run(() => box.Focus());
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "かな", Caret = 2 });
        Jump(app, list, 700);
        AssertAllEmpty(list, except: 0);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "仮名" });
        Assert.AreEqual("仮名", box.Text);
        AssertAllEmpty(list, except: 0);
    }

    [TestMethod]
    public void OpenChoices_CloseWhenTheItemGoes_AndStayWhileItIsScrolled()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 1000));
        var chosen = new List<(int Item, string Choice)>();
        var list = new ListView<int, int>(items, static i => i) { ItemContent = (item, _) => new Select<string>("A", "A", "B", "C").OnChosen(e => chosen.Add((item.Value, e.Value))) };
        using var app = Show(list);
        var select = (Select<string>)list.Rows.Find(1)!.Content!;
        app.Run(() => Assert.IsTrue(app.Inspector.Perform(app.Inspector.GetNode(select), SemanticActions.Expand, default)));
        app.Turn();
        Assert.IsTrue(select.IsOpen);
        Jump(app, list, 400);
        if (select.IsOpen)
        {
            app.PressKey(Key.Down);
            app.PressKey(Key.Enter);
            Assert.AreEqual((1, "B"), chosen.Single());
        }

        app.Run(() => app.Inspector.Perform(app.Inspector.GetNode(select), SemanticActions.Expand, default));
        app.Turn();
        items.RemoveAt(1);
        app.Turn();
        app.FinishMotion();
        Assert.IsEmpty(app.Window.Layers.ToArray());
        foreach (var row in list.Rows.Rows)
        {
            Assert.AreEqual("A", ((Select<string>)row.Content!).Value);
        }
    }

    [TestMethod]
    public void Hint_GoesWithItsItem()
    {
        var list = Create(static item => new Button(new TextBlock(() => $"{item.Value}")).Tooltip(() => $"About {item.Value}"));
        using var app = Show(list);
        app.MovePointer(new PointF64(20, 4 + (1.5 * RowHeight)));
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.IsNotEmpty(app.Window.Layers.ToArray(), "The hint is there.");
        Jump(app, list, 500);
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.IsFalse(app.Inspector.Capture(new SnapshotOptions()).ToString()!.Contains("Tooltip \"About 1\"", StringComparison.Ordinal), "The pointer is over another item.");
    }

    [TestMethod]
    public void Hover_BelongsToTheRowUnderThePointer()
    {
        var list = Create(static item => new TextBlock(() => $"{item.Value}"));
        using var app = Show(list);
        app.MovePointer(new PointF64(20, 4 + (1.5 * RowHeight)));
        Assert.AreEqual(1, GetHovered());
        Jump(app, list, 300);
        app.Turn();
        Assert.IsGreaterThan(290, GetHovered());
        app.LeavePointer();
        Assert.AreEqual(-1, GetHovered());

        int GetHovered()
        {
            var hovered = list.Rows.Rows.ToArray().Where(static row => row.IsHovered).ToArray();
            Assert.IsLessThanOrEqualTo(1, hovered.Length);
            return hovered.Length == 0 ? -1 : hovered[0].Index;
        }
    }

    [TestMethod]
    public void SelectedText_BelongsToItsItem()
    {
        var list = Create(static item => new TextBlock(() => $"Some words of {item.Value}") { IsSelectable = true });
        using var app = Show(list);
        app.MovePointer(new PointF64(14, 4 + (1.5 * RowHeight)));
        Send(app, InputEventKind.PointerPressed);
        app.MovePointer(new PointF64(80, 4 + (1.5 * RowHeight)));
        Send(app, InputEventKind.PointerReleased);
        var text = (TextBlock)list.Rows.Find(1)!.Content!;
        Assert.IsGreaterThan(0, text.Selection!.Range.Length);
        app.LeavePointer();
        app.Run(() => list.Focus());
        for (var i = 100; i < 900; i += 100)
        {
            Jump(app, list, i);
            foreach (var row in list.Rows.Rows)
            {
                Assert.AreEqual(0, ((TextBlock)row.Content!).Selection?.Range.Length ?? 0);
            }
        }
    }

    [TestMethod]
    public void Action_ForTheItemBefore_IsRefused()
    {
        var pressed = new List<int>();
        var list = Create(item => new Button(new TextBlock(() => $"Item {item.Value}")).Click(() => pressed.Add(item.Value)));
        using var app = Show(list);
        var (row, button) = (list.Rows.Find(3)!, list.Rows.Find(3)!.Content!);
        var (rowNode, buttonNode) = (app.Inspector.GetNode(row), app.Inspector.GetNode(button));
        Jump(app, list, 500);
        Assert.IsTrue(row.Index != 3 || !row.IsVisible, "It shows another item now, or none.");
        Assert.IsNull(app.Inspector.GetVisual(rowNode));
        Assert.IsNull(app.Inspector.GetVisual(buttonNode));
        app.Run(() =>
        {
            Assert.IsFalse(app.Inspector.Perform(rowNode, SemanticActions.Select, default));
            Assert.IsFalse(app.Inspector.Perform(buttonNode, SemanticActions.Press, default));
        });
        Assert.IsEmpty(pressed);
        Assert.IsTrue(list.Selection.IsEmpty);
    }

    [TestMethod]
    public void NothingOfTheItemBefore_IsSeenOrMoves()
    {
        // Whatever fades or glides when it changes: what the next item shows is there at once.
        var list = Create(static item => new HStack(
            new Switch().IsOn(() => item.Value % 2 == 0),
            new Button(new TextBlock(() => $"{item.Value}")).Animate(Motion.Quarter),
            new CheckBox("Check").IsOn(() => item.Value % 3 == 0),
            new Lamp().State(() => (LampState)(item.Value % 5)),
            new Slider().Value(() => item.Value % 10 / 10d)) { Spacing = 6 });
        using var app = Show(list);
        app.MovePointer(new PointF64(60, 4 + (1.5 * RowHeight)));
        app.LeavePointer();

        // Each time by another number, so that the rows get all kinds of items.
        foreach (var index in (int[])[101, 303, 508, 27, 850])
        {
            app.Run(() => list.ScrollPart.Offset = new PointF64(0, index * RowHeight));
            app.Turn();
            var first = app.Capture();
            app.FinishMotion();
            var comparison = BitmapComparison.Compare(app.Capture(), first);
            Assert.IsTrue(comparison.IsEqual, $"{index}: {comparison}");
        }
    }

    [TestMethod]
    public void ScrollInARow_BelongsToItsItem()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 1000)), static i => i) { ItemContent = static (item, _) => new ScrollViewer(new TextBlock(() => string.Join('\n', Enumerable.Repeat($"Line of {item.Value}", 20)))) { Height = 50 } };
        using var app = Show(list);
        app.MovePointer(new PointF64(20, 30));
        app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(20, 30), Scroll = new ScrollDelta(0, 1) });
        app.FinishMotion();
        Assert.IsGreaterThan(0, ((ScrollViewer)list.Rows.Find(0)!.Content!).Offset.Y);
        app.LeavePointer();

        // One that the app has scrolled, too.
        app.Run(() => ((ScrollViewer)list.Rows.Find(1)!.Content!).Offset = new PointF64(0, 30));
        app.Turn();
        for (var i = 100; i < 900; i += 100)
        {
            app.Run(() => list.ScrollTo(i, Motion.None));
            app.Turn();
            app.FinishMotion();
            foreach (var row in list.Rows.Rows)
            {
                Assert.AreEqual(0, ((ScrollViewer)row.Content!).Offset.Y, $"Row {row.Index}");
            }
        }
    }

    private static ListView<int, int> Create(Func<State<int>, Visual> create)
        => new(new BindableList<int>(Enumerable.Range(0, 1000)), static i => i) { ItemContent = (item, _) => create(item), RowHeight = RowHeight, RowMotion = Motion.None };

    private static TestApplication Show(Visual list) => new(() => new Window("Test") { Width = 320, Height = 240, Content = list });

    private static void Jump<T, TKey>(TestApplication app, ListView<T, TKey> list, int index)
        where TKey : notnull
    {
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, index * RowHeight));
        app.Turn();
        app.FinishMotion();
    }

    private static void Send(TestApplication app, InputEventKind kind)
        => app.Send(new InputEvent { Kind = kind, Position = app.Window.PointerPosition!.Value, Button = PointerButton.Left, HeldButtons = kind == InputEventKind.PointerPressed ? PointerButtons.Left : PointerButtons.None });

    private static void AssertAllEmpty(ListView<int, int> list, int except)
    {
        foreach (var row in list.Rows.Rows)
        {
            Assert.IsTrue(row.Index == except || ((TextBox)row.Content!).Text == "", $"Row {row.Index} has a text of another one.");
        }
    }
}
