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

/// <summary>What a drag has changed goes back, also when code of the app fails or something changes meanwhile. And what it shows is what happens.</summary>
[TestClass]
public sealed class DropFaultTests
{
    private readonly List<string> _said = [];

    [TestMethod]
    [DataRow(false, DropEffect.Copy)]
    [DataRow(true, DropEffect.None)]
    public void AfterADragToAnotherApp_TheSourceIsAtItsPlace(bool isRow, DropEffect effect)
    {
        var plate = new Plate(new TextBlock("Source")) { Width = 120, Height = 80 }.Drag(static () => new DragData("text"));
        var list = CreateList(["a", "b"]).DragItems(static items => new DragData(items[0]));
        using var app = Show(plate, list);
        var from = isRow ? app.Find(Role.ListItem, "a").Node.Bounds.Center : app.Find(Role.Text, "Source").Node.Bounds.Center;
        Start(app, from);
        Assert.IsTrue(IsLifted());
        app.MovePointer(new PointF64(-200, 40));
        Assert.IsNotNull(app.System.Drag.Out);
        app.System.Drag.EndOut(effect);
        Assert.IsFalse(IsLifted());

        bool IsLifted() => isRow ? list.Rows.Find(0)!.IsLifted : plate.GetEffects().IsLifted;
    }

    [TestMethod]
    public void WhenATargetFails_TheRowsOfTheLastOneCloseUp()
    {
        var items = new BindableList<string>(["a", "b", "c"]);
        var list = CreateList(items).DropBetweenItems((DropEvent _, int index, string text) => items.Insert(index, text));
        var broken = new Plate(new TextBlock("Broken")) { Width = 100, Height = 60 }.Drop(static (DropEvent _, string? _) => throw new InvalidOperationException("Broken"), static (DropEvent _, string _) => { });
        using var app = Show(list, broken, Source());
        Start(app, app.Find(Role.Text, "new").Node.Bounds.Center);
        app.MovePointer(app.Find(Role.ListItem, "b").Node.Bounds.Center);
        Assert.IsTrue(Slot(list).IsOpen);
        Assert.Throws<InvalidOperationException>(() => app.MovePointer(app.Find(Role.Text, "Broken").Node.Bounds.Center));
        Assert.IsFalse(Slot(list).IsOpen);
        Assert.AreEqual("ended None", string.Join('|', _said));
    }

    [TestMethod]
    public void WhenAKeyFails_TheDragEndsAllTheSame()
    {
        var isBroken = false;
        var list = new ListView<string, string>(["a", "b", "c"], item => isBroken ? throw new InvalidOperationException("Broken") : item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), RowHeight = 24, Width = 160, Height = 200, ItemText = static item => item }
            .DragItems(items => new DragData(items[0]) { Ended = effect => _said.Add($"ended {effect}") });
        using var app = Show(list);
        Start(app, app.Find(Role.ListItem, "a").Node.Bounds.Center);
        Assert.IsTrue(list.Rows.Find(0)!.IsLifted);
        isBroken = true;
        Assert.Throws<InvalidOperationException>(() => app.PressKey(Key.Escape));
        isBroken = false;
        Assert.AreEqual("ended None", string.Join('|', _said));
        Assert.IsFalse(list.Rows.Find(0)!.IsLifted);
        Assert.IsEmpty(app.Window.Layers.Select(static layer => layer.Content).OfType<DragOverlay>());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatARowRefuses_TheListDoesNotTakeAsAText(bool byKeys)
    {
        var document = new Document();
        var list = CreateList(["a", "b"]).DropOnItems<Document>(static (e, _, _) => e.Refuse("Locked"), static (_, _, _) => { });
        list.Drop((DropEvent _, string text) => _said.Add(text));
        var source = new Button("Document").Drag(() => new DragData(document, "its text"));
        using var app = Show(source, list);
        if (byKeys)
        {
            app.Find(Role.Button, "Document").Focus();
            app.PressKey(Key.C, KeyModifiers.Control);
            app.Find(Role.ListItem, "a").Click();
            app.PressKey(Key.V, KeyModifiers.Control);
        }
        else
        {
            app.Find(Role.Button, "Document").DragTo(app.Find(Role.ListItem, "a"));
        }

        Assert.IsEmpty(_said);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AZoneThatNobodyHasFoundBefore_ShowsTheDrag(bool isInRow)
    {
        var zone = new DropZone("Drop here") { Width = 200, Height = 160 }.Take((string text) => _said.Add(text));
        Visual around = isInRow
            ? new ListView<string, string>(["a"], static item => item) { ItemContent = (_, _) => zone, Width = 220, Height = 200 }
            : new TabView(new Tab("One", static () => new TextBlock("First")), new Tab("Two", () => zone)) { Width = 220, Height = 220 };
        using var app = Show(around, Source());
        var place = app.Find(Role.Text, "new").Node.Bounds.Center;
        Start(app, place);
        if (!isInRow)
        {
            app.MovePointer(app.Find(Role.Tab, "Two").Node.Bounds.Center);
            app.Advance(TimeSpan.FromSeconds(1));
        }

        app.MovePointer(app.Find<DropZone>().Node.Bounds.Center);
        Assert.AreEqual(DropZoneState.Over, zone.State);
        app.MovePointer(place);
        Assert.AreEqual(isInRow ? DropZoneState.Rest : DropZoneState.Offered, zone.State);
        app.PressKey(Key.Escape);
        app.PointerUp();
        Assert.AreEqual(DropZoneState.Rest, zone.State);
    }

    [TestMethod]
    [DataRow(KeyModifiers.None, 48)]
    [DataRow(KeyModifiers.Control, 72)]
    public void ACopyInItsOwnList_LeavesTheRowWhereItIs(KeyModifiers keys, double top)
    {
        var items = new BindableList<string>(["a", "b", "c", "d"]);
        var list = CreateList(items).CanMoveItems().DragItems(static items => new DragData(items[0])).DropBetweenItems((DropEvent _, int index, string text) => items.Insert(index, text + text));
        using var app = Show(list);
        Start(app, app.Find(Role.ListItem, "a").Node.Bounds.Center);
        var origin = list.Rows.GetPositionInWindow();
        app.HoldKeys(keys);
        app.MovePointer(new PointF64(origin.X + 40, origin.Y + 66));
        Assert.AreEqual(top, Slot(list).Position.Y - list.Rows.Find(1)!.Position.Y + (keys == KeyModifiers.None ? 0 : 24), .5);
        app.PointerUp();
        app.HoldKeys(KeyModifiers.None);
        Assert.AreEqual(keys == KeyModifiers.None ? "b c a d" : "a b c aa d", string.Join(' ', items));
    }

    [TestMethod]
    public void ARowThatIsMadeDuringADrag_IsLiftedToo()
    {
        var items = new BindableList<string>([.. Enumerable.Range(10, 80).Select(static i => $"{i}")]);
        var list = CreateList(items).CanMoveItems();
        list.SelectionMode = SelectionMode.Several;
        using var app = Show(list);
        app.Run(() => list.Selection.Add(["10", "60"]));
        Assert.IsNull(list.Rows.Find(50));
        Start(app, app.Find(Role.ListItem, "10").Node.Bounds.Center);

        // More rows than before, so that new ones are made.
        app.Resize(new SizeF64(560, 1800));
        app.Run(() => list.Height = 1700);
        app.Turn();
        Assert.IsTrue(list.Rows.Find(50)!.IsLifted);
        Assert.IsFalse(list.Rows.Find(49)!.IsLifted);
        app.PressKey(Key.Escape);
        app.PointerUp();
        Assert.IsFalse(list.Rows.Find(50)!.IsLifted);
    }

    [TestMethod]
    public void AFilterThatComesWithThePaste_MovesNothing()
    {
        var items = new BindableList<string>(["a", "b", "c"]);
        var list = CreateList(items).CanMoveItems();
        using var app = Show(list);
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.X, KeyModifiers.Control);
        app.Find(Role.ListItem, "c").Click();
        app.Run(() =>
        {
            list.ItemFilter = static item => item != "b";
            list.PasteFromClipboard();
        });
        Assert.AreEqual("a b c", string.Join(' ', items));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheMarkOfWhatHasLanded_IsAtItsTile(bool isRightToLeft)
    {
        var items = new BindableList<string>(["a", "b", "c"]);
        var tiles = new TileView<string, string>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value) { Height = 30 }, TileWidth = 60, Width = 300, Height = 200, ItemText = static item => item }
            .DropBetweenItems((DropEvent _, int _, string text) => items.Insert(0, text));
        using var app = Show(isRightToLeft, tiles, Source());
        app.Find(Role.Text, "new").DragTo(app.Find(Role.ListItem, "b"));
        Assert.AreEqual("new", items[0]);
        var (slot, tile) = (Slot(tiles), tiles.Rows.Find(0)!);
        Assert.IsTrue(slot.IsOpen);
        Assert.AreEqual(new RectF64(tile.Position, tile.Size), new RectF64(slot.Position, slot.Size));
    }

    private TextBlock Source() => new TextBlock("new").Drag(() => new DragData("new") { Ended = effect => _said.Add($"ended {effect}") });

    private static ListView<string, string> CreateList(BindableList<string> items)
        => new(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), RowHeight = 24, Width = 160, Height = 200, ItemText = static item => item };

    private static TestApplication Show(params Visual[] visuals) => Show(false, visuals);

    private static TestApplication Show(bool isRightToLeft, params Visual[] visuals)
        => new(() => new Window("Test") { Width = 560, Height = 300, FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Content = new HStack(visuals) { Spacing = 16 } }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });

    private static void Start(TestApplication app, PointF64 place)
    {
        app.MovePointer(place);
        app.PointerDown();
        app.MovePointer(new PointF64(place.X + 8, place.Y));
    }

    private static RowSlot Slot(ItemsView view) => view.Rows.Children.ToArray().OfType<RowSlot>().Single();

    private sealed class Document;
}
