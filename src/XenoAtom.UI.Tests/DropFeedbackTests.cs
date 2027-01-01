// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a drag shows is there at once and costs nothing while nothing changes. Tiles go aside, a tree shows the depth, and a screen reader says where something has landed.</summary>
[TestClass]
public sealed class DropFeedbackTests
{
    private static readonly TimeSpan s_frame = TimeSpan.FromSeconds(1 / 60d);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Tiles_GoAsideForAnotherTile(bool isRightToLeft)
    {
        BindableList<string> items = [.. "abcdefgh".Select(static c => $"{c}")];
        var tiles = CreateTiles(items);
        using var app = Show(false, isRightToLeft, tiles);
        var places = items.Select((_, i) => GetPlace(tiles, i)).ToArray();
        Start(app, Center(tiles, 1));

        // The end half of a tile: it lands behind this one, and the one there goes to the line above.
        var side = isRightToLeft ? -10 : 10;
        app.MovePointer(new PointF64(Center(tiles, 5).X + side, Center(tiles, 5).Y));
        CollectionAssert.AreEqual(new[] { 0, 5, 1, 2, 3, 4, 6, 7 }.Select(i => places[i]).ToArray(), items.Select((_, i) => GetPlace(tiles, i)).ToArray());
        Assert.AreEqual(places[5], GetSlot(tiles));
        app.PointerUp();
        Assert.AreEqual("a c d e f b g h", string.Join(' ', items));
        CollectionAssert.AreEqual(places, items.Select((_, i) => GetPlace(tiles, i)).ToArray());
    }

    [TestMethod]
    public void Tiles_GoAsideForSomethingElse_AlsoIntoANewLine()
    {
        BindableList<string> items = [.. "abcdefgh".Select(static c => $"{c}")];
        var (tiles, source) = (CreateTiles(items), new TextBlock("new").Drag(static () => new DragData("new")));
        using var app = Show(false, false, tiles, source);
        var places = items.Select((_, i) => GetPlace(tiles, i)).ToArray();
        var height = tiles.Rows.Size.Height;
        Start(app, app.Find(Role.Text, "new").Node.Bounds.Center);
        app.MovePointer(new PointF64(Center(tiles, 6).X - 10, Center(tiles, 6).Y));
        Assert.AreEqual(places[6], GetSlot(tiles));
        Assert.AreEqual(places[5], GetPlace(tiles, 5));
        Assert.AreEqual(places[7], GetPlace(tiles, 6));
        Assert.AreEqual(places[0].Left, GetPlace(tiles, 7).Left);
        Assert.IsGreaterThan(places[7].Bottom, GetPlace(tiles, 7).Top);
        Assert.AreEqual(height + places[4].Top - places[0].Top, tiles.Rows.Size.Height);
        app.PointerUp();
        Assert.AreEqual("a b c d e f new g h", string.Join(' ', items));
    }

    [TestMethod]
    public void SeveralTiles_LandBesideEachOther()
    {
        BindableList<string> items = [.. "abcdefgh".Select(static c => $"{c}")];
        var tiles = CreateTiles(items);
        tiles.SelectionMode = SelectionMode.Several;
        using var app = Show(false, false, tiles);
        var places = items.Select((_, i) => GetPlace(tiles, i)).ToArray();
        app.Run(() => tiles.Selection.Add(["b", "e"]));
        Start(app, Center(tiles, 4));
        app.MovePointer(new PointF64(Center(tiles, 7).X - 10, Center(tiles, 7).Y));
        CollectionAssert.AreEqual(new[] { 0, 5, 1, 2, 6, 3, 4, 7 }.Select(i => places[i]).ToArray(), items.Select((_, i) => GetPlace(tiles, i)).ToArray());
        Assert.AreEqual(new RectF64(places[5].Left, places[5].Top, places[6].Right, places[6].Bottom), GetSlot(tiles));
        app.PointerUp();
        Assert.AreEqual("a c d f g b e h", string.Join(' ', items));
    }

    [TestMethod]
    public void WhereTilesHaveTheirOwnShapes_ALineShowsThePlace()
    {
        BindableList<string> items = [.. "abcdefgh".Select(static c => $"{c}")];
        var tiles = CreateTiles(items);
        tiles.ItemShape = static item => item[0] % 2 + 1;
        using var app = Show(false, false, tiles);
        var places = items.Select((_, i) => GetPlace(tiles, i)).ToArray();
        Start(app, Center(tiles, 0));
        app.MovePointer(Center(tiles, 3));
        CollectionAssert.AreEqual(places, items.Select((_, i) => GetPlace(tiles, i)).ToArray());
        Assert.IsEmpty(tiles.Rows.Children.ToArray().OfType<RowSlot>());
    }

    [TestMethod]
    public void ATree_MarksTheRowFromItsDepthOn()
    {
        BindableList<string> roots = ["a"];
        var tree = new TreeView<string, string>(roots, static item => item, static item => item.Length < 3 ? new BindableList<string>([item + "b"]) : null) { Width = 200, Height = 120, ItemText = static item => item }
            .DragItems(static items => new DragData(items[0])).DropOnItems<string>(static (_, _, _) => { }, static (_, _, _) => { });
        tree.Expanded.Add(["a", "ab"]);
        var source = new TextBlock("new").Drag(static () => new DragData("new"));
        using var app = Show(false, false, tree, source);
        Start(app, app.Find(Role.Text, "new").Node.Bounds.Center);
        var lefts = new List<double>();
        for (var row = 0; row < 3; row++)
        {
            app.MovePointer(app.Find(Role.TreeItem, "a" + new string('b', row)).Node.Bounds.Center);
            lefts.Add(tree.Rows.GetSeenBounds(row).Left);
        }

        Assert.IsTrue(lefts[0] < lefts[1] && lefts[1] < lefts[2], string.Join(' ', lefts));
    }

    [TestMethod]
    public void WhereItHasLanded_IsSaid()
    {
        BindableList<string> items = [.. "abcd".Select(static c => $"{c}")];
        var (list, bridge, source) = (CreateList(items), new Bridge(), new TextBlock("new").Drag(static () => new DragData("new")));
        using var app = new TestApplication(() => new Window("Test") { Width = 500, Height = 300, Content = new HStack(list, source) { Spacing = 16 } }, new TestOptions { ScreenReaders = bridge });
        using var reading = bridge.Read();
        app.Turn();
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.Down, KeyModifiers.Alt);
        Assert.AreEqual("b a c d", string.Join(' ', items));
        AssertSaid("Moved to place 2");
        Assert.IsTrue(GetSlotOf(list).IsOpen);
        app.PressKey(Key.X, KeyModifiers.Control);
        app.PressKey(Key.End);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("b c d a", string.Join(' ', items));
        AssertSaid("Moved to place 4");
        app.Find(Role.Text, "new").DragTo(app.Find(Role.ListItem, "b"));
        AssertSaid("Added");

        void AssertSaid(string expected)
        {
            app.Turn();
            Assert.AreEqual(expected, string.Join('|', bridge.Said));
            bridge.Said.Clear();
        }
    }

    [TestMethod]
    public void TheFirstFrame_HasAllOfIt()
    {
        var (list, zone, source) = (CreateList([.. "abcd".Select(static c => $"{c}")]), new DropZone("Drop here") { Width = 200, Height = 160 }.Take(static (string _) => { }), new TextBlock("new").Drag(static () => new DragData("new")));
        using var app = Show(true, false, list, zone, source);
        app.MovePointer(app.Find(Role.Text, "new").Node.Bounds.Center);
        app.PointerDown();

        // The first move that is far enough. The clock stands still, so what glides has only begun.
        app.MovePointer(app.Find(Role.ListItem, "b").Node.Bounds.Center);
        Assert.IsTrue(GetSlotOf(list).IsOpen);
        Assert.AreEqual(DropZoneState.Offered, zone.State);
        Assert.IsNotNull(app.Window.Layers.Select(static layer => layer.Content).OfType<DragOverlay>().Single().Target);
        app.MovePointer(app.Find<DropZone>().Node.Bounds.Center);
        Assert.AreEqual(DropZoneState.Over, zone.State);
        app.PressKey(Key.Escape);
        app.PointerUp();
        app.FinishMotion();
        Assert.AreEqual(DropZoneState.Rest, zone.State);
        Assert.IsEmpty(app.Window.Layers.Select(static layer => layer.Content).OfType<DragOverlay>());
    }

    [TestMethod]
    public void WhileTheHandRests_NoFrameComes()
    {
        var (list, source) = (CreateList([.. "abcd".Select(static c => $"{c}")]), new TextBlock("new").Drag(static () => new DragData("new")));
        using var app = Show(true, false, list, source);
        Start(app, app.Find(Role.Text, "new").Node.Bounds.Center);
        app.MovePointer(app.Find(Role.ListItem, "b").Node.Bounds.Center);
        app.FinishMotion();
        app.Advance(TimeSpan.FromSeconds(1));
        var frames = app.FrameCount;
        for (var i = 0; i < 60; i++)
        {
            app.Advance(s_frame);
        }

        Assert.AreEqual(frames, app.FrameCount);
        app.PressKey(Key.Escape);
        app.PointerUp();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMove_AllocatesNothing(bool isOwn)
    {
        BindableList<string> items = [.. "abcd".Select(static c => $"{c}")];
        var (list, source, clock) = (CreateList(items), new TextBlock("new").Drag(static () => new DragData("new")), new TestClock());
        clock.MoveTo(TimeSpan.FromSeconds(1));
        var window = new Window("Test") { Width = 500, Height = 300, Content = new HStack(list, source) { Spacing = 16 } };
        using var run = new ScriptedRun(new ScriptedPlatform(), window, clock);
        run.Turn();
        var screen = run.Platform.Windows[0];
        var from = isOwn ? list.Rows.GetPositionInWindow() : source.GetPositionInWindow();
        Send(InputEventKind.PointerPressed, from.X + 5, from.Y + 5);
        var to = list.Rows.GetPositionInWindow();
        for (var i = 0; i < 60; i++)
        {
            Move(i);
        }

        Assert.IsTrue(GetSlotOf(list).IsOpen);
        screen.Frames.Clear();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 20; i++)
        {
            Move(i);
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Move(int i)
        {
            // Over one half of a row: the rows stay where they are.
            Send(InputEventKind.PointerMoved, to.X + 20 + (i % 10), to.Y + 50);
            if (screen.IsFrameWanted)
            {
                clock.MoveTo(clock.Now + s_frame);
                screen.TellFrame(clock.Now.TotalMilliseconds);
            }

            run.Turn();
        }

        void Send(InputEventKind kind, double x, double y) => screen.Sink.Input(new InputEvent
        {
            Kind = kind, Position = new PointF64(x, y), Time = clock.Now, HeldButtons = PointerButtons.Left, Button = kind == InputEventKind.PointerPressed ? PointerButton.Left : PointerButton.None,
        });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhenTheItemsChangeBelowTheHand_TheRoomIsAtTheNewPlace(bool isOwn)
    {
        BindableList<string> items = [.. "abcdefgh".Select(static c => $"{c}")];
        var (list, source) = (CreateList(items), new TextBlock("new").Drag(static () => new DragData("new")));
        using var app = Show(false, false, list, source);
        Start(app, app.Find(isOwn ? Role.ListItem : Role.Text, isOwn ? "h" : "new").Node.Bounds.Center);
        app.MovePointer(new PointF64(Center(list, 6).X, Center(list, 6).Y - 6));
        Assert.IsTrue(GetSlotOf(list).IsOpen);

        // Most of them go, and the pointer rests.
        app.Run(() => items.RemoveRange(1, 5));
        app.Turn();
        Assert.AreEqual(GetPlace(list, isOwn ? 1 : 2).Bottom, GetSlot(list).Top + (isOwn ? 24 : 0), 24.5);
        Assert.IsLessThanOrEqualTo(list.Rows.Size.Height, GetSlot(list).Bottom);
        app.Run(items.Clear);
        app.Turn();
        app.PointerUp();
        Assert.AreEqual(isOwn ? "" : "new", string.Join(' ', items));
    }

    [TestMethod]
    public void WhatIsInTheHand_IsNoSecondRowForAScreenReader()
    {
        var list = CreateList([.. "abcd".Select(static c => $"{c}")]);
        using var app = Show(false, false, list);
        Start(app, Center(list, 0));
        app.MovePointer(Center(list, 2));
        Assert.HasCount(1, app.FindAll(Role.ListItem, "a"));
        Assert.HasCount(4, app.FindAll(Role.ListItem));
        app.PressKey(Key.Escape);
        app.PointerUp();
    }

    [TestMethod]
    public void AGrid_MakesRoomUnderItsTitles()
    {
        var items = GridSample.CreateItems(6);
        var grid = GridSample.Create(items).CanMoveItems();
        using var app = new TestApplication(() => new Window("Test") { Width = 620, Height = 260, Content = grid }, new TestOptions { Scale = 2 });
        var name = items[1].Name;
        Start(app, new PointF64(grid.Rows.GetPositionInWindow().X + 40, Center(grid, 1).Y));
        app.MovePointer(new PointF64(grid.Rows.GetPositionInWindow().X + 60, Center(grid, 4).Y - 6));
        app.Capture().Verify();
        app.PointerUp();
        Assert.AreEqual(3, items.Select(static item => item.Name).ToList().IndexOf(name));
    }

    private static TileView<string, string> CreateTiles(BindableList<string> items)
        => new TileView<string, string>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value) { Height = 30 }, TileWidth = 60, Width = 300, Height = 260, ItemText = static item => item }
            .CanMoveItems().DropBetweenItems((DropEvent _, int index, string text) => items.Insert(index, text));

    private static ListView<string, string> CreateList(BindableList<string> items)
        => new ListView<string, string>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), RowHeight = 24, Width = 160, Height = 200, ItemText = static item => item }
            .CanMoveItems().DropBetweenItems((DropEvent _, int index, string text) => items.Insert(index, text));

    private static TestApplication Show(bool hasMotion, bool isRightToLeft, params Visual[] visuals)
        => new(() => new Window("Test") { Width = 560, Height = 300, FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Content = new HStack(visuals) { Spacing = 16 } }, new TestOptions { HasMotion = hasMotion });

    private static void Start(TestApplication app, PointF64 place)
    {
        app.MovePointer(place);
        app.PointerDown();
        app.MovePointer(new PointF64(place.X + 8, place.Y));
    }

    /// <summary>Gets where the layout has put a tile.</summary>
    private static RectF64 GetPlace(ItemsView view, int index) => view.Rows.Find(index) is { } row ? new RectF64(row.Position, row.Size) : default;

    private static PointF64 Center(ItemsView view, int index)
    {
        var (origin, place) = (view.Rows.GetPositionInWindow(), view.Rows.GetBounds(index).Center);
        return new PointF64(origin.X + place.X, origin.Y + place.Y);
    }

    private static RowSlot GetSlotOf(ItemsView view) => view.Rows.Children.ToArray().OfType<RowSlot>().Single();

    private static RectF64 GetSlot(ItemsView view)
    {
        var slot = GetSlotOf(view);
        Assert.IsTrue(slot.IsOpen);
        return new RectF64(slot.Position, slot.Size);
    }

    /// <summary>A screen reader that remembers what it was told to say.</summary>
    private sealed class Bridge : IScreenReaderBridge, IScreenReaderWindow
    {
        private IWindowSemantics _semantics = null!;

        public List<string> Said { get; } = [];

        public IScreenReaderWindow Connect(in NativeWindow window, IWindowSemantics semantics)
        {
            _semantics = semantics;
            return this;
        }

        public IDisposable Read() => _semantics.Read(update => Said.AddRange(update.Announcements.Select(static said => said.Text)));

        public void SetActive(bool isActive)
        {
        }

        public void SetPlace(RectF64 frame, RectF64 content)
        {
        }

        public void Dispose()
        {
        }
    }
}
