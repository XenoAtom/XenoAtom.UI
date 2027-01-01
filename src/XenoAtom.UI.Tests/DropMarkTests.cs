// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The marks of a drag, the room between rows and the picture in the hand are where a person sees them, whatever the shape of the window and of the rows.</summary>
[TestClass]
public sealed class DropMarkTests
{
    [TestMethod]
    public void InADialog_TheTargetsOfferThemselves()
    {
        var zone = new DropZone("Drop here") { Width = 200, Height = 160 }.Take(static (string _) => { });
        var behind = new DropZone("Behind") { Width = 200, Height = 160 }.Take(static (string _) => { });
        var source = Source();
        using var app = Show(behind);
        app.Run(() => _ = new Dialog("Add", new HStack(source, zone), DialogButton.Ok).ShowAsync(behind));
        app.Turn();
        Start(app, app.Find(Role.Text, "new").Node.Bounds.Center);
        Assert.AreEqual(DropZoneState.Offered, zone.State);
        Assert.AreEqual(DropZoneState.Rest, behind.State);
        app.PressKey(Key.Escape);
        app.PointerUp();
        Assert.AreEqual(DropZoneState.Rest, zone.State);
    }

    [TestMethod]
    public void WhatNobodySees_HasNoMark()
    {
        var target = new Plate(new TextBlock("Target")) { Width = 200, Height = 60 }.Drop(static (DropEvent _, string _) => { });
        var far = new Plate(new TextBlock("Far")) { Width = 60, Height = 60 }.Drop(static (DropEvent _, string _) => { });
        var pane = new ZStack(new HStack(target, far)) { Width = 100, Height = 60, ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Start };
        using var app = Show(Source(), pane);
        Start(app, app.Find(Role.Text, "new").Node.Bounds.Center);
        var overlay = Overlay(app);
        CollectionAssert.IsSubsetOf(new[] { target, far }, overlay.Offers.ToArray());

        // Of one that is cut off only the part in the pane has an edge.
        var origin = pane.GetPositionInWindow();
        Assert.AreEqual(RectF64.FromSize(origin.X, origin.Y, 100, 60), overlay.Find(target, null)!.Value.Area);
        Assert.IsNull(overlay.Find(far, null));

        // What goes away during the drag takes its edge along.
        app.Run(() => pane.IsVisible = false);
        app.Turn();
        Assert.IsNull(overlay.Find(target, null));
    }

    /// <summary>A line between two rows has no height. What cuts it off takes only its ends.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ALineBetweenTwoRows_IsSeen_InAPageThatCutsOrScrolls(bool scrolls)
    {
        var target = new Plate(new TextBlock("Target")) { Width = 200, Height = 60 }.Drop(static (DropEvent _, string _) => { });
        Visual page = scrolls ? new ScrollViewer(target) { Width = 100, Height = 40, HorizontalAlignment = HorizontalAlignment.Start } : new ZStack(target) { Width = 100, Height = 40, ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Start };
        using var app = Show(Source(), page);
        Start(app, app.Find(Role.Text, "new").Node.Bounds.Center);
        var (overlay, origin) = (Overlay(app), target.GetPositionInWindow());
        var width = (page as ScrollViewer)?.Viewport.Width ?? 100;
        Assert.AreEqual(new RectF64(origin.X + 20, origin.Y + 30, page.GetPositionInWindow().X + width, origin.Y + 30), overlay.Find(target, new RectF64(20, 30, 200, 30))?.Area);
        Assert.AreEqual(new RectF64(origin.X + 30, origin.Y, origin.X + 30, page.GetPositionInWindow().Y + 40), overlay.Find(target, new RectF64(30, 0, 30, 60))?.Area);
        Assert.IsNull(overlay.Find(target, new RectF64(20, 50, 200, 50)));
    }

    /// <summary>An object of the app has no words of its own. The person still sees that something is in the hand.</summary>
    [TestMethod]
    [DataRow(null)]
    [DataRow(" ")]
    public void WhatHasNoWords_ShowsASign(string? text)
    {
        var source = new TextBlock("new").Drag(() => new DragData(new object()) { Text = text });
        using var app = Show(source, new Plate(new TextBlock("Target")) { Width = 200, Height = 60 });
        Start(app, app.Find(Role.Text, "new").Node.Bounds.Center);
        var content = Overlay(app).UntrackedChildren.ToArray().OfType<DragCard>().Single().Content;
        Assert.IsInstanceOfType<Icon>(content);
        Assert.IsTrue(content.Size is { Width: > 0, Height: > 0 });
    }

    [TestMethod]
    public void BelowTheLastLineOfTiles_ItGoesToTheEnd()
    {
        BindableList<string> items = [.. "abcdef".Select(static c => $"{c}")];
        var tiles = new TileView<string, string>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value) { Height = 30 }, TileWidth = 60, Width = 270, Height = 260, ItemText = static item => item }.CanMoveItems();
        using var app = Show(tiles);
        var (first, last) = (tiles.Rows.GetBounds(4), tiles.Rows.GetBounds(5));
        Assert.AreEqual(first.Top, last.Top);
        var origin = tiles.Rows.GetPositionInWindow();
        Start(app, app.Find(Role.ListItem, "a").Node.Bounds.Center);
        app.MovePointer(new PointF64(origin.X + first.Left + 10, origin.Y + first.Bottom + 60));
        app.PointerUp();
        Assert.AreEqual("b c d e f a", string.Join(' ', items));
    }

    [TestMethod]
    public void AltWithAnArrow_MarksAllRowsThatHaveMoved()
    {
        BindableList<string> items = [.. "abcdef".Select(static c => $"{c}")];
        var list = CreateList(items, static _ => 24).CanMoveItems();
        list.SelectionMode = SelectionMode.Several;
        using var app = Show(list);
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        Assert.AreEqual("d a b c e f", string.Join(' ', items));
        app.Turn();
        var slot = Slot(list);
        Assert.AreEqual((list.Rows.GetPlace(1).Top, 3 * list.Rows.GetPlace(1).Height), (slot.Position.Y, slot.Size.Height));
    }

    [TestMethod]
    public void UnderAHeaderThatStays_TheMarkEndsAtIt()
    {
        var list = CreateList([.. Enumerable.Range(0, 30).Select(static i => $"{(char)('a' + (i / 10))}{i % 10}")], static _ => 40).GroupBy(static item => item[..1]).DropOnItems<string>(static (_, _, _) => { }, static (_, _, _) => { });
        using var app = Show(list, Source());
        app.Run(() => list.ScrollPart.ScrollTo(new PointF64(0, 100), Motion.None));
        app.Turn();
        var covered = list.Rows.CoveredTop;
        Assert.IsGreaterThan(0, covered);
        var top = list.ScrollPart.GetPositionInWindow().Y + covered;
        Start(app, app.Find(Role.Text, "new").Node.Bounds.Center);

        // One of these places is over a row that begins below the header.
        var hasFound = false;
        for (var y = top + 1; y < top + 41; y += 4)
        {
            app.MovePointer(new PointF64(list.GetPositionInWindow().X + 40, y));
            if (Overlay(app).Target is { } target)
            {
                var mark = Overlay(app).Find(target, Overlay(app).Mark)!.Value.Area;
                Assert.IsGreaterThanOrEqualTo(top - .01, mark.Top);
                hasFound |= mark.Height < 39;
            }
        }

        Assert.IsTrue(hasFound);
    }

    [TestMethod]
    public void ATallRow_LeavesItsPlaceToo()
    {
        BindableList<string> items = [.. "abcdefgh".Select(static c => $"{c}")];
        var list = CreateList(items, static item => item == "b" ? 140 : 40).CanMoveItems();
        using var app = Show(list);
        var origin = list.Rows.GetPositionInWindow();
        var total = list.ScrollPart.Extent.Height;
        Start(app, app.Find(Role.ListItem, "b").Node.Bounds.Center);
        app.MovePointer(new PointF64(origin.X + 40, origin.Y + 210));

        // It goes behind c, which is in its place now, and the list is not higher than before.
        Assert.AreEqual((40d, 80d, 140d), (Top("c"), Slot(list).Position.Y - list.Rows.GetPlace(0).Top, Slot(list).Size.Height));
        Assert.AreEqual(total, list.ScrollPart.Extent.Height);

        // Each place in the viewport has a row.
        Assert.AreEqual(220, Top("d"));

        // When it goes away, nothing is left that could land.
        app.Run(() => items.Remove("b"));
        app.Turn();
        Assert.IsFalse(Slot(list).IsOpen);

        double Top(string item) => list.Rows.Find(items.IndexOf(item))!.Position.Y - list.Rows.GetPlace(0).Top;
    }

    [TestMethod]
    public void RowsOfDifferentHeights_StayInTheirRoom()
    {
        BindableList<string> items = [.. "abcdefgh".Select(static c => $"{c}")];
        var list = CreateList(items, static item => item == "d" ? 80 : 24).CanMoveItems();
        list.SelectionMode = SelectionMode.Several;
        using var app = Show(list);
        app.Run(() => list.Selection.Add(["a", "b", "c", "d"]));
        var origin = list.Rows.GetPositionInWindow();
        Start(app, app.Find(Role.ListItem, "a").Node.Bounds.Center);
        app.MovePointer(new PointF64(origin.X + 40, origin.Y + list.Rows.GetBounds(4).Bottom - 4));
        var slot = Slot(list);
        for (var i = 0; i < 4; i++)
        {
            Assert.IsGreaterThanOrEqualTo(slot.Position.Y, list.Rows.Find(i)!.Position.Y);
        }

        app.PointerUp();
        Assert.AreEqual("e a b c d f g h", string.Join(' ', items));
    }

    [TestMethod]
    public void ARowOfAGrid_HasAllItsCellsInTheHand()
    {
        BindableList<string> items = ["a", "b", "c"];
        var grid = new DataGrid<string, string>(items, static item => item) { Width = 400, Height = 200, FrozenColumns = 1 }.CanMoveItems();
        grid.Columns.Add(new TextColumn<string>("Name", static item => item) { Width = Track.Fixed(100) });
        grid.Columns.Add(new VisualColumn<string>("Bar", static item => new TextBlock(() => $"bar {item.Value}"), static item => item) { Width = Track.Fixed(100) });
        using var app = Show(grid);
        var row = grid.Rows.Find(1)!;
        var place = row.GetPositionInWindow();
        Start(app, new PointF64(place.X + 20, place.Y + (row.Size.Height / 2)));
        var held = (DataGridRow)((DragCard)Overlay(app).Children[0]).Content!;
        Assert.IsNotNull(held.FrozenPart);
        Assert.HasCount(1, held.ScrolledPart.Children.ToArray());
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void TheNumberInTheHand_HasRoomForLargeTexts(double scale)
    {
        BindableList<string> items = [.. "abc".Select(static c => $"{c}")];
        var list = CreateList(items, static _ => 40).CanMoveItems();
        list.SelectionMode = SelectionMode.Several;
        using var app = Show(list);
        app.Run(() => app.Window.Use(Theme.Nocturne with { TextScale = scale }));
        app.Run(() => list.Selection.Add(["a", "b"]));
        Start(app, app.Find(Role.ListItem, "a").Node.Bounds.Center);
        var number = Overlay(app).Children[0].Children.ToArray().OfType<TextBlock>().Single();
        Assert.AreEqual("2", number.Text);
        Assert.AreEqual(18 * scale, number.Size.Height, .5);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWideRow_GoesBackToWhereItBegins(bool isRightToLeft)
    {
        var list = new ListView<string, string>(["a", "b"], static item => item) { ItemContent = static (item, _) => new HStack(new Plate(new TextBlock(() => item.Value)) { Width = 500, Height = 20 }), RowHeight = 24, Width = 520, Height = 200, ItemText = static item => item }.CanMoveItems();
        using var app = new TestApplication(
            () => new Window("Test") { Width = 560, Height = 300, FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Content = list }, new TestOptions { HasMotion = true });
        var row = list.Rows.Find(0)!;
        var place = new RectF64(row.GetPositionInWindow(), row.Size);
        Start(app, place.Center);
        var overlay = Overlay(app);
        var card = (DragCard)overlay.Children[0];
        Assert.IsLessThan(1, card.Zoom);
        Assert.IsTrue(card.Content!.ClipToBounds);
        app.PressKey(Key.Escape);
        app.Turn();
        var landed = new RectF64(card.Position, card.Size);
        Assert.AreEqual(isRightToLeft ? place.Right : place.Left, isRightToLeft ? landed.Right : landed.Left, .5);
        app.PointerUp();
    }

    private static TextBlock Source() => new TextBlock("new").Drag(static () => new DragData("new"));

    // A row has 3 above and below its content.
    private static ListView<string, string> CreateList(BindableList<string> items, Func<string, double> getHeight)
        => new(items, static item => item) { ItemContent = (item, _) => new TextBlock(() => item.Value) { Height = getHeight(item.Peek()) - 6 }, Width = 160, Height = 240, ItemText = static item => item };

    private static TestApplication Show(params Visual[] visuals)
        => new(() => new Window("Test") { Width = 560, Height = 300, Content = new HStack(visuals) { Spacing = 16 } });

    private static void Start(TestApplication app, PointF64 place)
    {
        app.MovePointer(place);
        app.PointerDown();
        app.MovePointer(new PointF64(place.X + 8, place.Y));
    }

    private static DragOverlay Overlay(TestApplication app) => app.Window.Layers.Select(static layer => layer.Content).OfType<DragOverlay>().Single();

    private static RowSlot Slot(ItemsView view) => view.Rows.Children.ToArray().OfType<RowSlot>().Single();
}
