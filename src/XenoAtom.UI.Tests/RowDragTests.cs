// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The user drags rows of a list, and drops something on them or between them.</summary>
[TestClass]
public sealed class RowDragTests
{
    private const double Height = 24;

    private readonly List<string> _said = [];

    [TestMethod]
    [DataRow(3, "d")]
    [DataRow(1, "b c f")]
    [DataRow(5, "b c f")]
    public void ADrag_HasTheSelectedRowsInTheirOrder_OrThePressedOne(int row, string expected)
    {
        var list = Create().DragItems(items => new DragData(string.Join(' ', items)) { Ended = effect => _said.Add($"ended {effect}") });
        list.Selection.Add(["f", "b", "c"]);
        using var app = Show(list, Target());
        Drag(app, Place(list, row), Center(app));
        AssertSaid($"drop {expected} Move", "ended Move");
    }

    [TestMethod]
    public void AButtonInARow_TakesItsOwnRowAlong_AndNotTheOneThatWasPressedBefore()
    {
        var list = new ListView<string, string>(new BindableList<string>(["a", "b", "c"]), static item => item) { ItemContent = static (item, _) => new HStack(new Button(new TextBlock(() => $"Button {item.Value}")), new TextBlock("Text")), Width = 160 }
            .DragItems(items => new DragData(string.Join(' ', items)) { Ended = effect => _said.Add($"ended {effect}") });
        using var app = Show(list, Target());
        var first = app.Find(Role.Button, "Button a").Node.Bounds;
        Click(app, new PointF64(first.Right + 6, first.Center.Y));
        Assert.AreEqual("a", GetSelected(list));
        Drag(app, app.Find(Role.Button, "Button b").Node.Bounds.Center, Center(app));
        AssertSaid("drop b Move", "ended Move");

        static void Click(TestApplication app, PointF64 place)
        {
            Press(app, place);
            Release(app, place);
            app.Advance(TimeSpan.FromSeconds(1));
        }
    }

    [TestMethod]
    public void APressOnOneOfSeveralSelectedRows_KeepsThem_UntilItGoesUp()
    {
        var list = Create().DragItems(static items => new DragData(string.Join(' ', items)));
        list.Selection.Add(["b", "c"]);
        using var app = Show(list, Target());
        Press(app, Place(list, 1));
        Assert.AreEqual("b c", GetSelected(list));
        Release(app, Place(list, 1));
        Assert.AreEqual("b", GetSelected(list));

        // Another row, or the only one, has no reason to wait.
        Press(app, Place(list, 2));
        Assert.AreEqual("c", GetSelected(list));
        Release(app, Place(list, 2));
        Assert.AreEqual("c", GetSelected(list));
    }

    [TestMethod]
    public void WithoutADrag_APressCountsAtOnce()
    {
        var list = Create();
        list.Selection.Add(["b", "c"]);
        using var app = Show(list, Target());
        Press(app, Place(list, 1));
        Assert.AreEqual("b", GetSelected(list));
    }

    [TestMethod]
    public void TheKeyForACopy_TakesTheRowOutOnlyWhenItGoesUp()
    {
        var list = Create().DragItems(static items => new DragData(string.Join(' ', items)));
        list.Selection.Add(["b", "c"]);
        using var app = Show(list, Target());
        Press(app, Place(list, 1), KeyModifiers.Control);
        Assert.AreEqual("b c", GetSelected(list));
        Move(app, Center(app), KeyModifiers.Control);
        Release(app, Center(app), KeyModifiers.Control);
        AssertSaid("drop b c Copy");
        Assert.AreEqual("b c", GetSelected(list));

        Press(app, Place(list, 1), KeyModifiers.Control);
        Release(app, Place(list, 1), KeyModifiers.Control);
        Assert.AreEqual("c", GetSelected(list));
    }

    [TestMethod]
    [DataRow("a", 3.2, "b c a d e f")]
    [DataRow("a", 2.7, "b c a d e f")]
    [DataRow("a", 0.7, "a b c d e f")]
    [DataRow("e", 0.2, "e a b c d f")]
    [DataRow("b", 9, "a c d e f b")]
    [DataRow("a c f", 4.1, "b d a c f e")]
    [DataRow("b c d", 2.2, "a b c d e f")]
    [DataRow("d e f", 1.2, "a d e f b c")]
    public void Rows_GoToAnotherPlace(string rows, double to, string expected)
    {
        var items = CreateItems();
        var list = Create(items).CanMoveItems();
        var keys = rows.Split(' ');
        list.Selection.Add(keys);
        using var app = Show(list);
        Drag(app, Place(list, items.IndexOf(keys[^1])), Place(list, to));
        Assert.AreEqual(expected, string.Join(' ', items));
        Assert.AreEqual(rows, GetSelected(list));
        Assert.IsNull(FindOverlay(app));
    }

    [TestMethod]
    public void InTheirOwnList_TheRowsAreNotTakenByAnybodyElse()
    {
        // The app would take them out of the list after a move to somebody else.
        var items = CreateItems();
        var list = Create(items).CanMoveItems().DragItems(rows => new DragData(string.Join(' ', rows)) { Allowed = DropEffect.Copy, Ended = effect => _said.Add($"ended {effect}") });
        using var app = Show(list, Target());
        Drag(app, Place(list, 0), Place(list, 2.2));
        Assert.AreEqual("b a c d e f", string.Join(' ', items));
        AssertSaid("ended None");
        _said.Clear();
        Drag(app, Place(list, 0), Center(app));
        AssertSaid("drop b Copy", "ended Copy");
    }

    [TestMethod]
    public void TheKeyForACopy_MovesNoRow()
    {
        var items = CreateItems();
        var list = Create(items).CanMoveItems().DragItems(static rows => new DragData(string.Join(' ', rows)));
        using var app = Show(list);
        Press(app, Place(list, 0));
        Move(app, Place(list, 3.2));
        Assert.IsNotNull(FindOverlay(app)!.Target);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.None, Modifiers = KeyModifiers.Control });
        Assert.IsNull(FindOverlay(app)!.Target);
        Release(app, Place(list, 3.2), KeyModifiers.Control);
        Assert.AreEqual("a b c d e f", string.Join(' ', items));
    }

    [TestMethod]
    [DataRow("filter")]
    [DataRow("order")]
    [DataRow("group")]
    [DataRow("no")]
    public void WhereAPlaceSaysNothing_NoRowMoves(string kind)
    {
        var items = CreateItems();
        var list = Create(items).CanMoveItems(() => kind != "no").DropBetweenItems((DropEvent _, int index, string text) => _said.Add($"{text} at {index}"));
        _ = kind switch
        {
            "filter" => list.Filter(static item => item != "b"),
            "order" => list.Order(static (a, b) => string.CompareOrdinal(b, a)),
            "group" => list.GroupBy(static item => item is "a" or "b" ? "First" : "Second"),
            _ => list,
        };
        using var app = Show(list);
        Drag(app, Place(list, 1), Place(list, 3.2));
        app.PressKey(Key.Down, KeyModifiers.Alt);
        Assert.AreEqual("a b c d e f", string.Join(' ', items));
        Drop(app, Place(list, 2.2));
        AssertSaid(kind == "no" ? ["text at 2"] : []);
    }

    [TestMethod]
    [DataRow("b", 1, "a c b d e f")]
    [DataRow("b", -1, "b a c d e f")]
    [DataRow("a", -1, "a b c d e f")]
    [DataRow("f", 1, "a b c d e f")]
    [DataRow("b c", 1, "a d b c e f")]
    [DataRow("b c", -1, "b c a d e f")]
    [DataRow("b d", 1, "a c b d e f")]
    [DataRow("b d", -1, "a b d c e f")]
    public void AltWithAnArrow_MovesTheRows(string rows, int step, string expected)
    {
        var items = CreateItems();
        var list = Create(items).CanMoveItems();
        list.Selection.Add(rows.Split(' '));
        using var app = Show(list);
        app.Run(() =>
        {
            list.Focus();
            list.GoTo(items.IndexOf(rows[..1]));
        });
        app.PressKey(step < 0 ? Key.Up : Key.Down, KeyModifiers.Alt);
        Assert.AreEqual(expected, string.Join(' ', items));
        Assert.AreEqual(rows, GetSelected(list));
        Assert.AreEqual(items.IndexOf(rows[..1]), list.CurrentIndex);
    }

    [TestMethod]
    public void AltWithAnArrow_ShowsTheRow_AndMovesOnlyTheCurrentOneWhenItIsNotSelected()
    {
        var items = new BindableList<string>(Enumerable.Range(0, 100).Select(static i => i.ToString(CultureInfo.InvariantCulture)));
        var list = Create(items).CanMoveItems();
        list.Selection.Add("50");
        using var app = Show(list);
        app.Run(() =>
        {
            list.Focus();
            list.GoTo(0);
        });
        for (var i = 0; i < 20; i++)
        {
            app.PressKey(Key.Down, KeyModifiers.Alt);
        }

        Assert.AreEqual(20, items.IndexOf("0"));
        Assert.AreEqual(50, items.IndexOf("50"));
        Assert.AreEqual(20, list.CurrentIndex);
        var top = (20 * Height) - list.ScrollPart.Offset.Y;
        Assert.IsTrue(top >= 0 && top + Height <= list.ScrollPart.Viewport.Height, $"{top}");
    }

    [TestMethod]
    public void ARow_TakesWhatItWants_AndTheListTheRest()
    {
        var list = Create().DropOnItems(
            (DropEvent e, string item, string? _) => e.Effect = item is "b" or "d" ? e.Effect : DropEffect.None,
            (DropEvent e, string item, string text) => _said.Add($"{text} on {item} {e.Effect}"));
        list.Drop((DropEvent e, string text) => _said.Add($"{text} on the list"));
        using var app = Show(list);
        Drop(app, Place(list, 1.05));
        Drop(app, Place(list, 1.95));
        Drop(app, Place(list, 2.5));
        Drop(app, Place(list, 8));
        AssertSaid("text on b Copy", "text on b Copy", "text on the list", "text on the list");
    }

    [TestMethod]
    public void TheEdgesOfARow_AreForThePlaceBetweenTwo()
    {
        var list = Create()
            .DropBetweenItems((DropEvent e, int index, string text) => _said.Add($"{text} at {index}"))
            .DropOnItems((DropEvent e, string item, string? _) => e.Effect = item == "b" ? e.Effect : DropEffect.None, (DropEvent _, string item, string text) => _said.Add($"{text} on {item}"));
        using var app = Show(list);
        foreach (var place in new[] { 1.1, 1.3, 1.7, 1.9, 2.4, 2.6, 0, 9 })
        {
            Drop(app, Place(list, place));
        }

        AssertSaid("text at 1", "text on b", "text on b", "text at 2", "text at 2", "text at 3", "text at 0", "text at 6");
    }

    [TestMethod]
    [DataRow(30, "")]
    [DataRow(100, "text on c")]
    public void AHeaderThatStaysAtTheTop_CoversTheRowBelow_AndOneThatScrollsDoesNot(double header, string expected)
    {
        // Only a header that is at most half as high as the list stays.
        var list = new ListView<string, string>(CreateItems(), static item => item)
        {
            ItemContent = static (item, _) => new TextBlock(() => item.Value) { Height = 40 },
            ItemGroup = static _ => "All",
            GroupHeader = _ => new TextBlock("All") { Height = header },
            Width = 150,
            Height = 130,
        }.DropOnItems((DropEvent _, string _, string? _) => { }, (DropEvent _, string item, string text) => _said.Add($"{text} on {item}"));
        using var app = Show(list);
        app.Run(() => list.ScrollPart.ScrollTo(new PointF64(0, list.Rows.GetPlace(3).Top), Motion.None));
        app.FinishMotion();
        var origin = GetOrigin(list.ScrollPart);
        Drop(app, new PointF64(origin.X + 30, origin.Y + 12));
        Assert.AreEqual(expected, string.Join("\n", _said));
    }

    [TestMethod]
    public void AnEmptyList_TakesTheFirstItem()
    {
        var items = new BindableList<string>();
        var list = Create(items).DropBetweenItems((DropEvent _, int index, string text) => items.Insert(index, text));
        using var app = Show(list);
        Drop(app, new PointF64(100, 100));
        Assert.AreEqual("text", string.Join(' ', items));
    }

    [TestMethod]
    public void BetweenTwoLists_TheAppMovesTheItems()
    {
        var (left, right) = (CreateItems(), new BindableList<string>(["x", "y"]));
        var from = Create(left).DragItems(rows => new DragData(rows.ToArray())
        {
            Ended = effect =>
            {
                foreach (var row in effect == DropEffect.Move ? rows : [])
                {
                    left.Remove(row);
                }
            },
        });
        from.Selection.Add(["b", "e"]);
        var to = Create(right).DropBetweenItems((DropEvent _, int index, string[] rows) =>
        {
            foreach (var row in rows)
            {
                right.Insert(index++, row);
            }
        });
        using var app = Show(from, to);
        Drag(app, Place(from, 1), Place(to, 1.2));
        Assert.AreEqual("a c d f", string.Join(' ', left));
        Assert.AreEqual("x b e y", string.Join(' ', right));
    }

    [TestMethod]
    public void WhatWasPressed_IsDragged_AlsoWhenTheItemsHaveMoved()
    {
        var items = new BindableList<string>(Enumerable.Range(0, 1000).Select(static i => i.ToString(CultureInfo.InvariantCulture)));
        var list = Create(items).DragItems(static rows => new DragData(string.Join(' ', rows)));
        using var app = Show(list, Target());
        Press(app, Place(list, 2));
        app.Run(() => items.Insert(0, "new"));
        app.Turn();
        app.Run(() => list.ScrollTo(700, Motion.None));
        app.Turn();
        Move(app, Center(app));
        Release(app, Center(app));
        AssertSaid("drop 2 Move");
    }

    [TestMethod]
    public void TheRowsMove_ToWhereTheyAreDropped_AlsoWhenTheItemsChangeMeanwhile()
    {
        var items = CreateItems();
        var list = Create(items).CanMoveItems();
        using var app = Show(list);
        Press(app, Place(list, 0));
        Move(app, Place(list, 3.2));
        app.Run(() => items.Insert(0, "new"));
        Release(app, Place(list, 3.2));
        Assert.AreEqual("new b a c d e f", string.Join(' ', items));

        // An item that has gone does not come back.
        Press(app, Place(list, 0));
        Move(app, Place(list, 3.2));
        app.Run(() => items.Remove("new"));
        Release(app, Place(list, 3.2));
        Assert.AreEqual("b a c d e f", string.Join(' ', items));
    }

    [TestMethod]
    public void AFinger_RestsAndTakesTheRow()
    {
        var items = CreateItems();
        var list = Create(items).CanMoveItems();
        using var app = Show(list);
        var (from, to) = (Place(list, 0), Place(list, 2.7));
        Send(app, new InputEvent { Kind = InputEventKind.PointerPressed, PointerKind = PointerKind.Touch, PointerId = 1, Position = from, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Advance(TimeSpan.FromSeconds(1));
        Send(app, new InputEvent { Kind = InputEventKind.PointerMoved, PointerKind = PointerKind.Touch, PointerId = 1, Position = to, HeldButtons = PointerButtons.Left });
        Send(app, new InputEvent { Kind = InputEventKind.PointerReleased, PointerKind = PointerKind.Touch, PointerId = 1, Position = to, Button = PointerButton.Left });
        Assert.AreEqual("b c a d e f", string.Join(' ', items));
    }

    [TestMethod]
    public void WhileASelectedItemIsNotHere_NoDragBegins()
    {
        var server = PageServer.Create(1000);
        var list = new ListView<string, string>(new PagedItems<string>(server.Ask()) { PageSize = 10 }, static s => s) { ItemContent = static (s, _) => new TextBlock(() => s.Value), RowHeight = Height, SelectionMode = SelectionMode.Several, Width = 150 }
            .DragItems(static rows => new DragData(string.Join(' ', rows)));
        using var app = Show(list, Target());
        server.AnswerAll(app);
        app.Run(() => list.Selection.Add(["n1", "n2"]));
        Drag(app, Place(list, 1), Center(app));
        AssertSaid("drop n1 n2 Move");
        _said.Clear();
        app.Run(() => list.Selection.Add("n900"));
        Drag(app, Place(list, 1), Center(app));
        AssertSaid();
        app.Run(list.Selection.SetAll);
        Drag(app, Place(list, 1), Center(app));
        AssertSaid();
    }

    [TestMethod]
    public void AGrid_MovesItsRows_ButNotWithAToggle()
    {
        var items = CreateItems();
        var isOn = new HashSet<string>();
        var grid = new DataGrid<string, string>(items, static item => item) { RowHeight = Height, Width = 250 }.CanMoveItems();
        grid.Columns.Add(new CheckColumn<string>("On", isOn.Contains) { Width = Track.Fixed(80), Write = (item, value) => _ = value ? isOn.Add(item) : isOn.Remove(item) });
        grid.Columns.Add(new TextColumn<string>("Name", static item => item) { Width = Track.Fixed(120) });
        using var app = Show(grid);
        var onText = GetOrigin(grid.Rows) + new SizeF64(120, Height / 2);
        Drag(app, onText, onText + new SizeF64(0, Height * 2.3));
        Assert.AreEqual("b c a d e f", string.Join(' ', items));

        var onMark = GetOrigin(grid.Rows) + new SizeF64(40, Height / 2);
        Drag(app, onMark, onMark + new SizeF64(0, Height * 2.3));
        Assert.AreEqual("b c a d e f", string.Join(' ', items));
        Assert.AreEqual("b", isOn.Single());

        // Over the titles there is no place for a row.
        Drag(app, onText, GetOrigin(grid) + new SizeF64(120, 4));
        Assert.AreEqual("b c a d e f", string.Join(' ', items));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ThePicture(bool isOnRow)
    {
        var list = Create().CanMoveItems().DropOnItems((DropEvent e, string item, object? _) => e.Effect = item == "e" ? e.Effect : DropEffect.None, (DropEvent _, string _, object _) => { });
        list.Selection.Add(["b", "c"]);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 240, Content = list }, new TestOptions { Scale = 2 });
        Press(app, Place(list, 1));
        Move(app, Place(list, isOnRow ? 4.5 : 3.9));
        app.Capture().Verify(isOnRow ? "row" : "line");
    }

    private static BindableList<string> CreateItems() => new(["a", "b", "c", "d", "e", "f"]);

    private static ListView<string, string> Create(BindableList<string>? items = null)
        => new(items ?? CreateItems(), static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), RowHeight = Height, SelectionMode = SelectionMode.Several, Width = 150 };

    private Plate Target() => new Plate(new TextBlock("Target")).Drop((DropEvent e, string text) => _said.Add($"drop {text} {e.Effect}"));

    private static TestApplication Show(params Visual[] content)
        => new(() => new Window("Test") { Width = 400, Height = 300, Content = new HStack(content) { Spacing = 20, Padding = new InsetsF64(20) } }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });

    private static string GetSelected(ListView<string, string> list) => string.Join(' ', list.Selection.Keys.Order());

    private static PointF64 GetOrigin(Visual visual) => visual.GetPositionInWindow();

    /// <summary>Gets a place in the rows: 2.5 is the middle of the third one. A whole number is its middle too, but 0 with a part is not.</summary>
    private static PointF64 Place(ItemsView list, double row)
    {
        var origin = GetOrigin(list.Rows);
        return new PointF64(origin.X + 30, origin.Y + list.Rows.Padding.Top + (Height * (row == Math.Floor(row) ? row + .45 : row)));
    }

    /// <summary>Gets the middle of the target.</summary>
    private static PointF64 Center(TestApplication app) => app.Find<TextBlock>(static text => text.Text == "Target").Node.Bounds.Center;

    private void AssertSaid(params string[] expected) => Assert.AreEqual(string.Join("\n", expected), string.Join("\n", _said));

    private static void Drag(TestApplication app, PointF64 from, PointF64 to)
    {
        Press(app, from);
        Move(app, to);
        Release(app, to);

        // The next press is no double click.
        app.Advance(TimeSpan.FromSeconds(1));
    }

    private static void Drop(TestApplication app, PointF64 place)
    {
        app.System.Drag.MoveTo(app.FindWindow("Test"), place);
        app.System.Drag.Drop(new DropContent { Text = "text" });
    }

    private static void Press(TestApplication app, PointF64 place, KeyModifiers modifiers = KeyModifiers.None)
    {
        Send(app, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place, Modifiers = modifiers });
        Send(app, new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left, HeldButtons = PointerButtons.Left, Modifiers = modifiers });
    }

    private static void Move(TestApplication app, PointF64 place, KeyModifiers modifiers = KeyModifiers.None)
        => Send(app, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place, HeldButtons = PointerButtons.Left, Modifiers = modifiers });

    private static void Release(TestApplication app, PointF64 place, KeyModifiers modifiers = KeyModifiers.None)
        => Send(app, new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left, Modifiers = modifiers });

    private static void Send(TestApplication app, in InputEvent input) => app.Send(app.Inspector.GetNode(app.Window), input);

    private static DragOverlay? FindOverlay(TestApplication app) => app.Window.Layers.Select(static layer => layer.Content).OfType<DragOverlay>().SingleOrDefault();
}
