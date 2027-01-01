// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Somebody draws a rectangle from an empty place, and what it touches is selected.</summary>
[TestClass]
public sealed class SelectionBoxTests
{
    private const double Row = 20;

    // The space that the renderer leaves around all rows.
    private const double Around = 4;

    [TestMethod]
    public void ARectangle_SelectsWhatItTouches_AndTheKeysGoOnFromThere()
    {
        var list = CreateList(6);
        using var app = Show(list);
        Press(app, new PointF64(150, 200));
        Assert.IsNull(list.Rows.Frame, "It is there when the pointer has moved.");
        Move(app, new PointF64(140, At(4)));
        AssertSelected(list, 4, 5);
        Assert.IsNotNull(list.Rows.Frame);
        Move(app, new PointF64(20, At(1)));
        AssertSelected(list, 1, 2, 3, 4, 5);
        Move(app, new PointF64(20, At(3)));
        AssertSelected(list, 3, 4, 5);
        Release(app, new PointF64(20, At(3)));
        Assert.IsNull(list.Rows.Frame);
        AssertSelected(list, 3, 4, 5);
        Assert.AreEqual(3, list.CurrentIndex);

        // Shift goes on from the other end.
        app.PressKey(Key.Up, KeyModifiers.Shift);
        AssertSelected(list, 2, 3, 4, 5);
    }

    [TestMethod]
    public void APressAtAnEmptyPlace_SelectsNothing_AndWithAKeyLeavesAll()
    {
        var list = CreateList(6);
        list.Selection.Add([1, 2]);
        using var app = Show(list);
        var changes = 0;
        list.OnSelectionChanged(_ => changes++);
        foreach (var key in new[] { KeyModifiers.Shift, KeyModifiers.Control })
        {
            Press(app, new PointF64(50, 200), key);
            Release(app, new PointF64(50, 200), key);
            AssertSelected(list, 1, 2);
        }

        Assert.AreEqual(0, changes);
        Press(app, new PointF64(50, 200));
        AssertSelected(list);
        Release(app, new PointF64(50, 200));
        Assert.AreEqual(1, changes);
        Press(app, new PointF64(50, 200));
        Release(app, new PointF64(50, 200));
        Assert.AreEqual(1, changes, "Nothing was selected any more.");
    }

    [TestMethod]
    [DataRow(KeyModifiers.Control)]
    [DataRow(KeyModifiers.Shift)]
    public void WithAKey_WhatWasSelected_Stays(KeyModifiers key)
    {
        var list = CreateList(6);
        list.Selection.Add([0, 4]);
        using var app = Show(list);
        Press(app, new PointF64(50, 200), key);
        Move(app, new PointF64(60, At(3)), key);
        AssertSelected(list, 0, 3, 4, 5);

        // What was selected before stays also when the rectangle has touched it and goes away.
        Move(app, new PointF64(60, At(5)), key);
        AssertSelected(list, 0, 4, 5);
        Release(app, new PointF64(60, At(5)), key);
        AssertSelected(list, 0, 4, 5);
    }

    [TestMethod]
    public void WithAllSelected_AKeyKeepsAll()
    {
        var list = CreateList(6);
        list.Selection.SetAll();
        list.Selection.Remove(3);
        using var app = Show(list);
        Press(app, new PointF64(50, 200), KeyModifiers.Control);
        Move(app, new PointF64(60, At(2)), KeyModifiers.Control);
        AssertSelected(list, 0, 1, 2, 3, 4, 5);
        Move(app, new PointF64(60, At(5)), KeyModifiers.Control);
        AssertSelected(list, 0, 1, 2, 4, 5);
    }

    [TestMethod]
    [DataRow(KeyModifiers.None)]
    [DataRow(KeyModifiers.Control)]
    public void Escape_GoesBack_AndTheButtonDoesNothingUntilItIsUp(KeyModifiers key)
    {
        var list = CreateList(6);
        list.Selection.Add([1, 2]);
        using var app = Show(list);
        Press(app, new PointF64(50, 200), key);
        Move(app, new PointF64(60, At(3)), key);
        app.PressKey(Key.Escape);
        AssertSelected(list, 1, 2);
        Assert.IsNull(list.Rows.Frame);
        Move(app, new PointF64(60, At(0)), key);
        Release(app, new PointF64(60, At(0)), key);
        AssertSelected(list, 1, 2);

        // The next one is a new one.
        Draw(app, new PointF64(50, 200), new PointF64(60, At(5)));
        AssertSelected(list, 5);
    }

    [TestMethod]
    [DataRow(SelectionMode.One)]
    [DataRow(SelectionMode.None)]
    public void WhereOneCanBeSelected_NobodyDraws(SelectionMode mode)
    {
        var list = CreateList(6);
        list.SelectionMode = mode;
        using var app = Show(list);
        Draw(app, new PointF64(50, 200), new PointF64(60, At(1)), then: () => Assert.IsNull(list.Rows.Frame));
        AssertSelected(list);
    }

    [TestMethod]
    public void AFinger_ScrollsAndDrawsNothing()
    {
        var list = CreateList(100);
        using var app = Show(list);
        app.Run(() => list.ScrollTo(99, Motion.None));
        app.Turn();
        foreach (var (kind, y) in new[] { (InputEventKind.PointerPressed, 100d), (InputEventKind.PointerMoved, 150d), (InputEventKind.PointerMoved, 220d), (InputEventKind.PointerReleased, 220d) })
        {
            Send(app, new InputEvent { Kind = kind, Position = new PointF64(50, y), PointerKind = PointerKind.Touch, PointerId = 3, Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left, HeldButtons = kind == InputEventKind.PointerReleased ? PointerButtons.None : PointerButtons.Left });
            Assert.IsNull(list.Rows.Frame);
        }

        AssertSelected(list);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Tiles_AreTouchedBetweenTheSides_InEachDirectionOfReading(bool isRightToLeft)
    {
        var tiles = CreateTiles(12, 430, 300);
        using var app = Show(tiles);
        app.Run(() => app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        app.Turn();
        Assert.AreEqual(4, tiles.Rows.GetLine(0).Last + 1);
        var (first, second, sixth) = (tiles.Rows.GetBounds(0), tiles.Rows.GetBounds(1), tiles.Rows.GetBounds(5));
        var gap = isRightToLeft ? (second.Right + first.Left) / 2 : (first.Right + second.Left) / 2;
        var way = isRightToLeft ? -1 : 1;

        // From between the first two into the second one, then down, then over the third column.
        gap += tiles.Rows.GetPositionInWindow().X;
        Press(app, new PointF64(gap, 10));
        Move(app, new PointF64(gap + (way * 40), 12));
        AssertSelected(tiles, 1);
        Move(app, new PointF64(gap + (way * 40), sixth.Center.Y));
        AssertSelected(tiles, 1, 5);
        Move(app, new PointF64(gap + (way * 140), sixth.Center.Y));
        AssertSelected(tiles, 1, 2, 5, 6);
        Move(app, new PointF64(gap - (way * 40), sixth.Center.Y));
        AssertSelected(tiles, 0, 4);
        Release(app, new PointF64(gap - (way * 40), sixth.Center.Y));
        Assert.AreEqual(4, tiles.CurrentIndex);
    }

    [TestMethod]
    public void ADragThatBeginsOnATile_DragsIt_AndOneThatBeginsBesideItDraws()
    {
        var dragged = "";
        var tiles = CreateTiles(12, 430, 300).DragItems(items => new DragData(dragged = string.Join(' ', items)));
        using var app = Show(tiles);
        var (first, second) = (tiles.Rows.GetBounds(0), tiles.Rows.GetBounds(1));
        Draw(app, first.Center, second.Center, then: () => Assert.IsNull(tiles.Rows.Frame));
        Assert.AreEqual("0", dragged);
        dragged = "";
        Draw(app, new PointF64((first.Right + second.Left) / 2, first.Center.Y), second.Center, then: () => Assert.IsNotNull(tiles.Rows.Frame));
        Assert.AreEqual("", dragged);
        AssertSelected(tiles, 1);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void InAGrid_WhatARowShows_IsDragged_AndTheRestOfItIsFree(bool isRightToLeft)
    {
        var dragged = "";
        var grid = new DataGrid<string, string>(new BindableList<string>(["Alpha", "Beta", "Gamma", "Delta"]), static item => item)
        {
            Width = 420,
            Height = 240,
            SelectionMode = SelectionMode.Several,
            RowHeight = Row,
            Columns =
            {
                new TextColumn<string>("Name", static item => item) { Width = Track.Fixed(200) },
                new NumberColumn<string, int>("Length", static item => item.Length) { Width = Track.Fixed(120) },
            },
        }.DragItems(items => new DragData(dragged = string.Join(' ', items)));
        using var app = Show(grid);
        app.Run(() => app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        app.Turn();
        var top = grid.ScrollPart.GetPositionInWindow().Y;
        var left = grid.GetPositionInWindow().X;
        PointF64 Place(double x, int row) => new(left + (isRightToLeft ? 420 - x : x), top + At(row));

        // On the name, and on the number at the end of its cell.
        Draw(app, Place(24, 1), Place(24, 2), then: () => Assert.IsNull(grid.Rows.Frame));
        Assert.AreEqual("Beta", dragged);
        dragged = "";
        Draw(app, Place(309, 1), Place(309, 2), then: () => Assert.IsNull(grid.Rows.Frame));
        Assert.AreEqual("Beta", dragged);
        dragged = "";

        // Beside the name, before the number, and behind the last column.
        foreach (var x in new[] { 150d, 230, 390 })
        {
            grid.Selection.Clear();
            Draw(app, Place(x, 1), Place(x, 2), then: () => Assert.IsNotNull(grid.Rows.Frame, $"{x}"));
            Assert.AreEqual("", dragged, $"{x}");
            Assert.AreSequenceEqual(["Beta", "Gamma"], grid.Selection.Keys);
        }

        // What is selected is dragged from there too.
        Draw(app, Place(150, 2), Place(150, 3), then: () => Assert.IsNull(grid.Rows.Frame));
        Assert.AreEqual("Beta Gamma", dragged);
    }

    [TestMethod]
    public void WhereRowsCannotBeDragged_ARectangleBeginsOnOne()
    {
        var list = CreateList(100);
        using var app = Show(list);
        Draw(app, new PointF64(50, At(2)), new PointF64(50, At(5)));
        AssertSelected(list, 2, 3, 4, 5);

        // With Ctrl the press has taken the row out, and the rectangle takes it in again.
        Press(app, new PointF64(50, At(4)), KeyModifiers.Control);
        AssertSelected(list, 2, 3, 5);
        Move(app, new PointF64(50, At(7)), KeyModifiers.Control);
        AssertSelected(list, 2, 3, 4, 5, 6, 7);
    }

    [TestMethod]
    public void NearTheEdge_TheListScrolls_AndTheFirstCornerStaysWithItsItem()
    {
        var list = CreateList(1000);
        using var app = Show(list);
        Press(app, new PointF64(50, At(3)));
        Move(app, new PointF64(60, 239));
        Assert.AreEqual(0, list.ScrollPart.Offset.Y);
        for (var i = 0; i < 100; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(16.7));
        }

        var offset = list.ScrollPart.Offset.Y;
        Assert.IsGreaterThan(1000, offset);
        var last = list.Rows.FindIndex(offset + 239);
        AssertSelected(list, [.. Enumerable.Range(3, last - 2)]);

        // Away from the edge it stands still, and nothing runs.
        Move(app, new PointF64(60, 120));
        offset = list.ScrollPart.Offset.Y;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(offset, list.ScrollPart.Offset.Y);
        last = list.Rows.FindIndex(offset + 120);
        AssertSelected(list, [.. Enumerable.Range(3, last - 2)]);

        // And back beyond the start.
        Move(app, new PointF64(60, -300));
        for (var i = 0; i < 200 && list.ScrollPart.Offset.Y > 0; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(16.7));
        }

        AssertSelected(list, 0, 1, 2, 3);
        Release(app, new PointF64(60, -300));
        app.Advance(TimeSpan.FromSeconds(1));
        AssertSelected(list, 0, 1, 2, 3);
        Assert.AreEqual(0, list.CurrentIndex);
    }

    [TestMethod]
    public void ARectangleThatBeginsAtTheEdge_DoesNotScroll_BeforeItWasAwayFromIt()
    {
        var list = CreateList(1000);
        using var app = Show(list);
        Press(app, new PointF64(50, 214));
        Move(app, new PointF64(80, 212));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(0, list.ScrollPart.Offset.Y);
        Move(app, new PointF64(80, 120));
        Move(app, new PointF64(80, 230));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsGreaterThan(0, list.ScrollPart.Offset.Y);
    }

    [TestMethod]
    public void TheWheel_MovesTheItemsUnderThePointer_AndTheyAreSelected()
    {
        var list = CreateList(1000);
        using var app = Show(list);
        Press(app, new PointF64(50, At(3)));
        Move(app, new PointF64(60, 100));
        app.Run(() => list.ScrollPart.ScrollTo(new PointF64(0, 2000), Motion.None));
        app.FinishMotion();
        app.Turn();
        AssertSelected(list, [.. Enumerable.Range(3, list.Rows.FindIndex(2100) - 2)]);
        Assert.IsLessThan(2000, list.Rows.Frame!.Place.Height, "What nobody sees is not drawn.");
    }

    [TestMethod]
    public void HeadersOfGroups_AreAnEmptyPlace_AndAreNotSelected()
    {
        var tiles = CreateTiles(12, 450, 300).GroupBy(static item => $"Group {item / 6}");
        using var app = Show(tiles);
        var header = tiles.Rows.GetBounds(tiles.IndexOf(6) - 1);
        var (below, above) = (tiles.Rows.GetBounds(tiles.IndexOf(6)), tiles.Rows.GetBounds(tiles.IndexOf(5)));
        Press(app, new PointF64(20, header.Center.Y));
        Move(app, new PointF64(150, header.Center.Y + 5));
        AssertSelected(tiles);
        Move(app, new PointF64(150, below.Center.Y));
        AssertSelected(tiles, 6, 7);
        Move(app, new PointF64(150, above.Center.Y));
        AssertSelected(tiles, 4, 5);
        Release(app, new PointF64(150, above.Center.Y));
        Assert.AreEqual(tiles.IndexOf(5), tiles.CurrentIndex);
    }

    [TestMethod]
    public void ItemsThatComeAndGo_LeaveTheFirstCornerAtItsItem()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 50));
        var list = CreateList(items);
        using var app = Show(list);
        Press(app, new PointF64(50, At(3)));
        Move(app, new PointF64(60, At(6)));
        AssertSelected(list, 3, 4, 5, 6);

        // One comes before: the list keeps what is seen first, so the pointer is over the same items.
        app.Run(() => items.Insert(0, 101));
        app.Turn();
        app.Turn();
        var seen = list.ScrollPart.Offset.Y;
        var under = items[list.Rows.FindIndex(seen + At(6))];
        AssertSelected(list, [.. items.Where(item => items.IndexOf(item) >= items.IndexOf(3) && items.IndexOf(item) <= items.IndexOf(under))]);

        // One in the middle goes, and with it its place.
        app.Run(() => items.Remove(4));
        app.Turn();
        app.Turn();
        Assert.IsFalse(list.Selection.Contains(4));
        Move(app, new PointF64(60, At(6) + 1));
        Release(app, new PointF64(60, At(6) + 1));
        Assert.IsFalse(list.Selection.Contains(4));
        Assert.IsTrue(list.Selection.Contains(3));
    }

    [TestMethod]
    public void ItemsThatAreNotHere_AreSelectedWhenTheyCome_AndAfterTheEndWithOneRequest()
    {
        var server = PageServer.Create(1000);
        var list = new ListView<string, string>(new PagedItems<string>(server.Ask()) { PageSize = 10 }, static item => item)
            { ItemContent = static (item, _) => new TextBlock(() => item.Value), Width = 300, Height = 240, RowHeight = Row, SelectionMode = SelectionMode.Several };
        using var app = Show(list);
        server.AnswerAll(app);
        Press(app, new PointF64(50, At(3)));
        Move(app, new PointF64(60, 100));

        // Over pages that nobody has loaded.
        app.Run(() => list.ScrollPart.ScrollTo(new PointF64(0, 2000), Motion.None));
        app.Turn();
        app.Turn();
        var last = list.Rows.FindIndex(2100);
        Assert.IsFalse(list.Selection.Contains($"n{last}"));
        server.AnswerAll(app);
        Assert.IsTrue(list.Selection.Contains($"n{last}"), "It has come while the button is down.");
        Assert.IsFalse(list.Selection.Contains("n50"));
        Release(app, new PointF64(60, 100));
        server.AnswerAll(app);
        Assert.AreSequenceEqual(Enumerable.Range(3, last - 2).Select(static i => $"n{i}"), list.Selection.Keys.OrderBy(static name => int.Parse(name.AsSpan(1), CultureInfo.InvariantCulture)));
    }

    [TestMethod]
    public void InATree_TheArrowOfARow_OpensIt_AndItsTextBeginsARectangle()
    {
        var tree = new TreeView<string, string>(["A", "B", "C", "D"], static item => item, static item => item.Length == 1 ? new BindableList<string>([item + "1", item + "2"]) : null)
            { Width = 300, Height = 240, ItemText = static item => item, SelectionMode = SelectionMode.Several };
        using var app = Show(tree);
        app.Find(Role.TreeItem, "B").Expand();
        app.Turn();
        var (first, last) = (app.Find(Role.TreeItem, "B").Bounds, app.Find(Role.TreeItem, "C").Bounds);
        Draw(app, new PointF64(first.Left + 100, first.Center.Y), new PointF64(first.Left + 120, last.Center.Y));
        Assert.AreSequenceEqual(["B", "B1", "B2", "C"], tree.Selection.Keys.Order());
        tree.Selection.Clear();
        Draw(app, new PointF64(first.Left + 12, first.Center.Y), new PointF64(first.Left + 120, last.Center.Y), then: () => Assert.IsNull(tree.Rows.Frame));
        Assert.IsFalse(tree.Expanded.Contains("B"));
    }

    [TestMethod]
    public void AHandlerThatTakesTheListAway_EndsIt()
    {
        var list = CreateList(6);
        using var app = Show(list);
        list.OnSelectionChanged(_ => app.Window.Content = null);
        Draw(app, new PointF64(50, 200), new PointF64(60, At(3)));
        Assert.IsNull(list.Rows.Frame);
        app.Advance(TimeSpan.FromSeconds(1));
    }

    [TestMethod]
    public void AnotherButton_DoesNothing_WhileSomebodyDraws()
    {
        var list = CreateList(6);
        using var app = Show(list);
        Press(app, new PointF64(50, 200));
        Move(app, new PointF64(60, At(4)));
        Send(app, new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(60, At(4)), Button = PointerButton.Right, HeldButtons = PointerButtons.Left | PointerButtons.Right });
        Send(app, new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(60, At(4)), Button = PointerButton.Right, HeldButtons = PointerButtons.Left });
        AssertSelected(list, 4, 5);
        Move(app, new PointF64(60, At(3)));
        AssertSelected(list, 3, 4, 5);
    }

    [TestMethod]
    public void AHundredThousandItems_AreSelected_AndOnlyTheDifferenceCosts()
    {
        var list = CreateList(100_000);
        using var app = Show(list);
        Press(app, new PointF64(50, At(3)));
        Move(app, new PointF64(60, 100));
        app.Run(() => list.ScrollPart.ScrollTo(new PointF64(0, list.ScrollPart.MaxOffset.Y), Motion.None));
        app.Turn();
        app.Turn();
        Move(app, new PointF64(60, 200));
        Assert.HasCount(list.Rows.FindIndex(list.ScrollPart.Offset.Y + 200) - 2, list.Selection.Keys);
        Assert.IsTrue(list.Selection.Contains(99_990));
        app.PressKey(Key.Escape);
        AssertSelected(list);
    }

    [TestMethod]
    [DoNotParallelize]
    [DataRow("List")]
    [DataRow("Tiles")]
    [DataRow("Wall")]
    [DataRow("Grid")]
    public void AMove_AllocatesNothing(string kind)
    {
        ItemsView<int, int> list = kind switch
        {
            "List" => CreateList(1000),
            "Grid" => new DataGrid<int, int>(new BindableList<int>(Enumerable.Range(0, 1000)), static item => item)
            {
                Width = 430,
                Height = 300,
                SelectionMode = SelectionMode.Several,
                Columns = { new TextColumn<int>("Name", static item => "Name") { Width = Track.Fixed(200) } },
            },
            _ => CreateTiles(1000, 430, 300, isWall: kind == "Wall"),
        };
        using var app = Show(list);
        var top = list.ScrollPart.GetPositionInWindow().Y;
        PointF64[] way = [new(200, top + 60), new(420, top + 200), new(30, top + 180), new(400, top + 30), new(60, top + 12)];
        Press(app, new PointF64(108, top + 4));
        for (var i = 0; i < 20; i++)
        {
            Move(app, way[i % way.Length]);
        }

        Assert.IsNotNull(list.Rows.Frame);
        Assert.AreEqual(0, app.Allocations(() =>
        {
            foreach (var place in way)
            {
                Move(app, place);
            }
        }));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    public void RandomWays_SelectWhatAPlainSearchFinds(int seed)
    {
        var random = new Random(seed);
        var next = 300;
        var items = new BindableList<int>(Enumerable.Range(0, 200));
        var isTiles = seed % 3 != 0;
        ItemsView<int, int> list = isTiles
            ? CreateTiles(items, 430, 300, isWall: seed % 3 == 1)
            : new ListView<int, int>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}") { Height = 16 + (item.Value % 4 * 9) }, Width = 430, Height = 300, SelectionMode = SelectionMode.Several };
        if (seed > 3)
        {
            _ = list switch
            {
                TileView<int, int> tiles => (object)tiles.GroupBy(static item => $"Group {item % 5}"),
                ListView<int, int> rows => rows.GroupBy(static item => $"Group {item % 5}"),
                _ => throw new InvalidOperationException(),
            };
        }

        using var app = Show(list);
        for (var round = 0; round < 40; round++)
        {
            var key = random.Next(3) == 0 ? KeyModifiers.Control : KeyModifiers.None;
            var before = key == KeyModifiers.None ? [] : list.Selection.Keys.ToHashSet();
            var start = new PointF64(random.Next(5, 405), random.Next(5, 295)); // Beside the scroll bar.

            // The heights of rows above are learned while it scrolls, and the corner stays with its item.
            Send(app, new InputEvent { Kind = InputEventKind.PointerMoved, Position = start });
            var corner = ToContent(start);
            var index = list.Rows.FindIndex(corner.Y);
            corner = new PointF64(corner.X, corner.Y - list.Rows.GetPlace(index).Top);
            Press(app, start, key);
            var place = start;
            var hasMoved = false;
            for (var step = 0; step < 8; step++)
            {
                var isMove = true;
                switch (random.Next(6))
                {
                    case 0 when hasMoved:
                        app.Run(() => list.ScrollPart.ScrollBy(0, random.Next(-600, 600), Motion.None));
                        isMove = false;
                        break;
                    case 1 when hasMoved && list is TileView<int, int> tiles:
                        // The lines are others afterwards, and the first corner stays in its line.
                        app.Run(() => tiles.TileWidth = random.Next(70, 180));
                        isMove = false;
                        break;
                    default:
                        place = new PointF64(random.Next(-20, 450), random.Next(40, 260));
                        break;
                }

                app.Turn();
                if (isMove)
                {
                    Move(app, place, key);
                    hasMoved |= Math.Abs(place.X - start.X) + Math.Abs(place.Y - start.Y) > 8;
                }

                app.Turn();
                if (hasMoved)
                {
                    AssertIsRight($"Seed {seed}, round {round}, step {step}");
                }
            }

            if (random.Next(4) == 0)
            {
                app.PressKey(Key.Escape);
            }

            Release(app, place, key);
            app.Run(() =>
            {
                items.RemoveAt(random.Next(items.Count));
                items.Insert(random.Next(items.Count), next++);
                if (list is TileView<int, int> tiles)
                {
                    tiles.TileWidth = 100;
                }
            });
            app.Advance(TimeSpan.FromSeconds(1));

            void AssertIsRight(string at)
            {
                var from = new PointF64(corner.X, corner.Y + list.Rows.GetPlace(index).Top);
                var end = ToContent(new PointF64(Math.Clamp(place.X, 0, 430), place.Y));
                var area = new RectF64(Math.Min(from.X, end.X), Math.Min(from.Y, end.Y), Math.Max(from.X, end.X), Math.Max(from.Y, end.Y));
                var expected = new HashSet<int>(before);
                for (var i = 0; i < list.RowCount; i++)
                {
                    var bounds = list.Rows.GetBounds(i);
                    if (!list.IsHeader(i) && bounds.Left <= area.Right && bounds.Right > area.Left && bounds.Top <= area.Bottom && bounds.Bottom > area.Top)
                    {
                        expected.Add(list.GetKey(i));
                    }
                }

                CollectionAssert.AreEquivalent(expected.ToArray(), list.Selection.Keys.ToArray(), $"{at}: from {start} to {place} with {key}, area {area}, expected {string.Join(' ', expected.Order())}, selected {string.Join(' ', list.Selection.Keys.Order())}, offset {list.ScrollPart.Offset.Y}");
            }
        }

        PointF64 ToContent(PointF64 place)
        {
            var origin = list.Rows.GetPositionInWindow();
            return new PointF64(place.X - origin.X, place.Y - origin.Y);
        }
    }

    [TestMethod]
    [DataRow("Nocturne")]
    [DataRow("Aubade")]
    [DataRow("Marcato")]
    [DataRow("RightToLeft")]
    public void ItLooksLikeTimbre(string name)
    {
        var tiles = CreateTiles(12, 430, 200);
        using var app = Show(tiles);
        app.Window.Use(name switch { "Aubade" or "RightToLeft" => Theme.Aubade, "Marcato" => Theme.Marcato, _ => Theme.Nocturne });
        app.Window.FlowDirection = name == "RightToLeft" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        app.Resize(new SizeF64(430, 200));
        app.Turn();
        var last = tiles.Rows.GetBounds(6);
        Press(app, new PointF64(tiles.Rows.GetBounds(name == "RightToLeft" ? 1 : 0).Right + 6, 12));
        Move(app, new PointF64(last.Center.X, last.Center.Y));
        Assert.IsTrue(tiles.Selection.Contains(1) && tiles.Selection.Contains(6));
        app.Capture().Verify(name);
    }

    private static double At(int row) => Around + (row * Row) + (Row / 2);

    private static ListView<int, int> CreateList(int count) => CreateList(new BindableList<int>(Enumerable.Range(0, count)));

    private static ListView<int, int> CreateList(BindableList<int> items) => new(items, static item => item)
        { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}"), Width = 300, Height = 240, RowHeight = Row, SelectionMode = SelectionMode.Several };

    private static TileView<int, int> CreateTiles(int count, double width, double height, bool isWall = false) => CreateTiles(new BindableList<int>(Enumerable.Range(0, count)), width, height, isWall);

    private static TileView<int, int> CreateTiles(BindableList<int> items, double width, double height, bool isWall) => new(items, static item => item)
    {
        ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}") { Height = 30 },
        Width = width,
        Height = height,
        TileWidth = 95,
        Spacing = 12,
        ItemShape = isWall ? static item => .7 + (item % 7 * .2) : null,
        SelectionMode = SelectionMode.Several,
    };

    private static TestApplication Show(Visual list) => new(() =>
    {
        (list.HorizontalAlignment, list.VerticalAlignment) = (HorizontalAlignment.Start, VerticalAlignment.Top);
        return new Window("Test") { Width = 760, Height = 460, Content = new ZStack(list) };
    });

    private static void AssertSelected(ItemsView<int, int> list, params int[] items)
    {
        var selected = list.Selection.HasAll ? Enumerable.Range(0, list.RowCount).Where(list.Selection.Contains) : list.Selection.Keys.Order();
        Assert.AreSequenceEqual(items, selected);
    }

    private static void Draw(TestApplication app, PointF64 from, PointF64 to, Action? then = null)
    {
        Press(app, from);
        Move(app, to);
        then?.Invoke();
        Release(app, to);
        app.Advance(TimeSpan.FromSeconds(1));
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

    private static void Send(TestApplication app, in InputEvent input) => app.Send(input);
}
