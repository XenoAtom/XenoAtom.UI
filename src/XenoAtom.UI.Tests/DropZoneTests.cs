// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A place for things that somebody drops: what it takes, what it says, and what it shows.</summary>
[TestClass]
public sealed class DropZoneTests
{
    private static readonly FileDialogFilter s_pictures = new("Pictures", ["png", "jpg"]);

    private readonly List<string> _said = [];

    [TestMethod]
    public void DropZone_KeepsTheContract() => ControlContract.Verify(static () => new DropZone("Drop pictures here") { Hint = "PNG or JPG" }.TakeFiles(static _ => { }, s_pictures));

    [TestMethod]
    public void WithContent_ItKeepsTheContract() => ControlContract.Verify(
        static () => new DropZone("Drop more") { Content = new CheckBox("One"), ShowsContent = true }.TakeFiles(static _ => { }),
        new ContractOptions { Change = static control => ((DropZone)control).ShowsContent = !((DropZone)control).ShowsContent }.Skip(ContractCheck.Allocations, "The content comes into the tree and leaves it."));

    [TestMethod]
    public void ItLooksLikeTimbre() => StateSheet.Capture(static () => CreateForSheet(), CreateSheet([
        ControlState.Normal,
        new("Offered", static (app, zone) => Bring(app, zone, isOver: false, "a.png")),
        new("Over", static (app, zone) => Bring(app, zone, isOver: true, "a.png", "b.png", "c.png")),
        new("Refused", static (app, zone) => Bring(app, zone, isOver: true, "a.txt")),
        new("At work", static (app, zone) =>
        {
            app.Run(() => app.Find<DropZone>().Visual.Progress = .4);
            app.System.Drag.MoveTo(app.Find<DropZone>());
            app.System.Drag.Drop("a.png", "b.png");
        }),
        ControlState.Disabled,
        new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft)])).Verify();

    [TestMethod]
    public void WithContent_ItLooksLikeTimbre() => StateSheet.Capture(static () => CreateForSheet().With(static zone => (zone.Content, zone.ShowsContent) = (new TextBlock("a.png\nb.png"), true)), CreateSheet([
        ControlState.Normal,
        new("Over", static (app, zone) => Bring(app, zone, isOver: true, "c.png")),
        new("Refused", static (app, zone) => Bring(app, zone, isOver: true, "a.txt"))])).Verify();

    [TestMethod]
    public void AsAnOverlay_ItLooksLikeTimbre() => StateSheet.Capture(static () => CreateForSheet().With(static zone => (zone.Title, zone.Content, zone.IsOverlay) = ("Let go to open it", new Plate(new TextBlock("The content of a window, which is below the zone while somebody drags.")), true)), CreateSheet([
        ControlState.Normal,
        new("Offered", static (app, zone) => Bring(app, zone, isOver: false, "a.png")),
        new("Over", static (app, zone) => Bring(app, zone, isOver: true, "a.png")),
        new("Refused", static (app, zone) => Bring(app, zone, isOver: true, "a.txt"))])).Verify();

    [TestMethod]
    public void Files_ThatFit_AreTaken_AndTheOthersAreLeftOut()
    {
        var zone = CreateZone();
        using var app = Show(zone);
        app.System.Drag.Known = new DropContent { Files = new FileList(["/tmp/a.png", "/tmp/b.txt", "/tmp/C.JPG"]) };
        app.System.Drag.MoveTo(app.Find<DropZone>());
        Assert.AreEqual(DropZoneState.Over, zone.State);
        app.Find(Role.Text, "Let go to add 2");
        app.System.Drag.Drop("/tmp/a.png", "/tmp/b.txt", "/tmp/C.JPG");
        AssertSaid("a.png C.JPG");
        Assert.AreEqual(DropZoneState.Done, zone.State);
        app.Find(Role.Text, "2 added");
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.AreEqual(DropZoneState.Rest, zone.State);
        app.Find(Role.Text, "Drop pictures here");
    }

    [TestMethod]
    public void AFile_ThatDoesNotFit_IsRefusedWithAReason_AndTheZoneRestsAfterwards()
    {
        var zone = CreateZone();
        using var app = Show(zone);
        app.System.Drag.Known = new DropContent { Files = new FileList(["/tmp/b.txt"]) };
        app.System.Drag.MoveTo(app.Find<DropZone>());
        Assert.AreEqual(DropZoneState.Refused, zone.State);
        app.Find(Role.Text, "Only Pictures");
        app.System.Drag.Leave();
        Assert.AreEqual(DropZoneState.Rest, zone.State);
        AssertSaid();
    }

    [TestMethod]
    public void WhileNobodyKnowsWhatComes_ItAsksForIt()
    {
        var zone = CreateZone();
        using var app = Show(zone);
        app.System.Drag.MoveTo(app.Find<DropZone>());
        app.Find(Role.Text, "Let go to add it");

        // What the system tells only at the drop can still be the wrong kind.
        app.System.Drag.Drop("/tmp/b.txt");
        AssertSaid();
        Assert.AreEqual(DropZoneState.Refused, zone.State);
        app.Find(Role.Text, "Only Pictures");
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.AreEqual(DropZoneState.Rest, zone.State);
    }

    [TestMethod]
    public void TheButton_OpensTheDialog_WithTheSameFilters()
    {
        var zone = CreateZone();
        using var app = Show(zone);
        app.Find(Role.Button, "Choose files…").Click();
        var request = app.System.Dialogs.Open.Single();
        Assert.AreSame(s_pictures, request.Filters.Single());
        app.System.Dialogs.Answer("/tmp/a.png", "/tmp/b.txt");
        AssertSaid("a.png");

        app.Find(Role.Button, "Choose files…").Click();
        app.System.Dialogs.Cancel();
        AssertSaid("a.png");

        // The person has asked for it, so they hear when it does not work.
        app.Find(Role.Button, "Choose files…").Click();
        app.System.Dialogs.Fail("No dialogs here");
        app.WaitUntil(() => zone.State == DropZoneState.Failed);
    }

    [TestMethod]
    public void ItsWork_IsShownUntilItEnds()
    {
        var work = new TaskCompletionSource();
        var zone = new DropZone("Drop here").TakeFiles(_ => work.Task);
        using var app = Show(zone);
        app.System.Drag.MoveTo(app.Find<DropZone>());
        app.System.Drag.Drop("/tmp/a", "/tmp/b");
        Assert.AreEqual(DropZoneState.Working, zone.State);
        app.Find(Role.Text, "Adding 2");
        app.Run(() => zone.Progress = .25);
        Assert.AreEqual(.25, app.Find(Role.ProgressBar).Node.Range!.Value.Value);
        Assert.IsFalse(app.Exists(Role.Button, "Choose files…"));

        work.SetResult();
        app.WaitUntil(() => zone.State == DropZoneState.Done);
        Assert.IsFalse(app.Exists(Role.ProgressBar));
    }

    [TestMethod]
    [DataRow(false, DropZoneState.Failed)]
    [DataRow(true, DropZoneState.Rest)]
    public void WorkThatFails_SaysWhy_AndTheNextDropCounts(bool isCanceled, DropZoneState expected)
    {
        var works = new Queue<Task>([isCanceled ? Task.FromCanceled(new CancellationToken(true)) : Task.FromException(new IOException("The disk is full")), Task.CompletedTask]);
        var zone = new DropZone("Drop here").TakeFiles(_ => works.Dequeue());
        using var app = Show(zone);
        app.System.Drag.MoveTo(app.Find<DropZone>());
        app.System.Drag.Drop("/tmp/a");
        app.WaitUntil(() => zone.State == expected);
        Assert.AreEqual(!isCanceled, app.Exists(Role.Text, "The disk is full"));

        app.System.Drag.MoveTo(app.Find<DropZone>());
        app.System.Drag.Drop("/tmp/a");
        app.WaitUntil(() => zone.State == DropZoneState.Done);
    }

    [TestMethod]
    public void TwoDrops_AreDone_WhenBothAre()
    {
        var works = new[] { new TaskCompletionSource(), new TaskCompletionSource() };
        var next = 0;
        var zone = new DropZone("Drop here").TakeFiles(_ => works[next++].Task);
        using var app = Show(zone);
        for (var i = 0; i < 2; i++)
        {
            app.System.Drag.MoveTo(app.Find<DropZone>());
            app.System.Drag.Drop("/tmp/a");
        }

        works[0].SetResult();
        app.Advance(TimeSpan.FromMilliseconds(50));
        Assert.AreEqual(DropZoneState.Working, zone.State);
        works[1].SetResult();
        app.WaitUntil(() => zone.State == DropZoneState.Done);
    }

    [TestMethod]
    public void AThingOfTheApp_IsTakenOrRefused_AndOneThatIsRefusedIsNotAskedFor()
    {
        var zone = new DropZone("Drop here").Take((Fruit fruit) => _said.Add(fruit.Name), static fruit => fruit.Name == "stone" ? "No stones" : null);
        var (apple, stone) = (Source("apple"), Source("stone"));
        using var app = Show(new VStack(apple, stone), zone);
        app.MovePointer(app.Find(Role.Text, "apple").Node.Bounds.Center);
        app.PointerDown();
        app.MovePointer(app.Find(Role.Text, "stone").Node.Bounds.Center);
        Assert.AreEqual(DropZoneState.Offered, zone.State);
        app.PressKey(Key.Escape);
        app.PointerUp();
        Assert.AreEqual(DropZoneState.Rest, zone.State);

        app.MovePointer(app.Find(Role.Text, "stone").Node.Bounds.Center);
        app.PointerDown();
        app.MovePointer(app.Find(Role.Text, "apple").Node.Bounds.Center);
        Assert.AreEqual(DropZoneState.Rest, zone.State);
        app.MovePointer(app.Find<DropZone>().Node.Bounds.Center);
        Assert.AreEqual(DropZoneState.Refused, zone.State);
        app.Find(Role.Text, "No stones");
        app.PointerUp();
        Assert.AreEqual(DropZoneState.Rest, zone.State);

        app.Find(Role.Text, "apple").DragTo(app.Find<DropZone>());
        AssertSaid("apple");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatIsRefusedWithAReason_IsNotTakenAsAText(bool byKeys)
    {
        var zone = new DropZone("Drop here").Take((Fruit _) => _said.Add("fruit"), static _ => "No fruits").Take((string text) => _said.Add(text)).TakeFiles(static _ => { });
        var stone = new Button("stone").Drag(static () => new DragData(new Fruit("stone"), "stone"));
        using var app = Show(stone, zone);
        if (byKeys)
        {
            app.PressKey(Key.Tab);
            app.PressKey(Key.C, KeyModifiers.Control);
            app.PressKey(Key.Tab);
            app.PressKey(Key.V, KeyModifiers.Control);
        }
        else
        {
            app.MovePointer(app.Find(Role.Button, "stone").Node.Bounds.Center);
            app.PointerDown();
            app.MovePointer(app.Find<DropZone>().Node.Bounds.Center);
            Assert.AreEqual(DropZoneState.Refused, zone.State);
            app.PointerUp();
        }

        // With the keys, nobody has seen it before.
        AssertSaid();
        Assert.AreEqual(byKeys ? DropZoneState.Refused : DropZoneState.Rest, zone.State);
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.AreEqual(DropZoneState.Rest, zone.State);
    }

    [TestMethod]
    public void WhatIsInItAlready_IsNotTakenAgain()
    {
        var fruits = new BindableList<Fruit>([new("apple"), new("pear")]);
        var zone = new DropZone("Drop here") { ShowsContent = true }.Take((Fruit fruit) => _said.Add(fruit.Name));
        zone.Content = new ListView<Fruit, string>(fruits, static fruit => fruit.Name) { ItemContent = static (fruit, _) => new TextBlock(fruit.Value.Name), Height = 80, ItemText = static fruit => fruit.Name }.DragItems(static items => new DragData(items[0]));
        using var app = Show(zone);
        app.MovePointer(app.Find(Role.ListItem, "apple").Node.Bounds.Center);
        app.PointerDown();
        app.MovePointer(app.Find(Role.Text, "Drop here").Node.Bounds.Center);
        Assert.AreEqual(DropZoneState.Rest, zone.State);
        app.PointerUp();
        AssertSaid();
    }

    [TestMethod]
    public void AsAnOverlay_ItIsOnlyThereDuringADrag()
    {
        var clicks = 0;
        var zone = CreateZone();
        (zone.Title, zone.Content, zone.IsOverlay) = ("Let go to open it", new Button("In the window").Click(() => clicks++), true);
        using var app = Show(zone);
        Assert.IsFalse(app.Exists(Role.Button, "Choose files…"));
        app.Find(Role.Button, "In the window").Click();
        Assert.AreEqual(1, clicks);
        app.System.Drag.MoveTo(app.Find<DropZone>());
        Assert.AreEqual(DropZoneState.Over, zone.State);
        app.Find(Role.Text, "Let go to open it");
        app.System.Drag.Drop("/tmp/a.png");
        AssertSaid("a.png");
    }

    [TestMethod]
    public void Paste_DoesTheSame()
    {
        var zone = CreateZone();
        using var app = Show(zone);
        app.PressKey(Key.Tab);
        app.System.Clipboard.Data = new ClipboardData { Files = new FileList(["/tmp/a.png"]) };
        app.PressKey(Key.V, KeyModifiers.Control);
        AssertSaid("a.png");
        Assert.AreEqual(DropZoneState.Done, zone.State);
    }

    [TestMethod]
    public void ThePictureInTheHand_StaysOffTheWords()
    {
        var zone = new DropZone("Drop here") { Hint = "Fruits" }.Take(static (Fruit _) => { });
        using var app = Show(Source("apple"), zone);
        var title = app.Find(Role.Text, "Drop here").Node.Bounds;
        app.MovePointer(app.Find(Role.Text, "apple").Node.Bounds.Center);
        app.PointerDown();
        for (var y = title.Top - 60; y < title.Bottom + 60; y += 3)
        {
            // A second event at the same place: the size of the card is known only after its first frame.
            app.MovePointer(new PointF64(title.Center.X - 20, y));
            app.MovePointer(new PointF64(title.Center.X - 19, y));
            var words = app.Find<DropZone>().Visual.TitlePart;
            var (place, card) = (new RectF64(words.GetPositionInWindow(), words.Size), FindCard(app));
            Assert.IsFalse(RectF64.Intersect(place, card) is { Width: > 0, Height: > 0 }, $"{card} covers {place} with the pointer at {y}");
        }

        app.PressKey(Key.Escape);
        app.PointerUp();
    }

    private static RectF64 FindCard(TestApplication app)
    {
        var overlay = app.Window.Layers.Select(static layer => layer.Content).OfType<DragDrop.DragOverlay>().Single();
        var card = overlay.UntrackedChildren.ToArray().OfType<DragDrop.DragCard>().Single();
        return new RectF64(card.GetPositionInWindow(), card.Size);
    }

    private sealed record Fruit(string Name);

    private static TextBlock Source(string name) => new TextBlock(name).Drag(() => new DragData(new Fruit(name)));

    private DropZone CreateZone() => new DropZone("Drop pictures here").TakeFiles((FileList files) => _said.Add(string.Join(' ', files.Select(static file => file.Name))), s_pictures);

    private static DropZone CreateForSheet() => new DropZone("Drop pictures here") { Hint = "PNG or JPG, up to 20 MB", Icon = Icons.Image, Width = 280, Height = 210 }.TakeFiles(static _ => new TaskCompletionSource().Task, s_pictures);

    private static StateSheetOptions CreateSheet(ControlState[] states) => new() { Scale = 1, Skins = [Skin.Default, new DraftSkin()], Densities = [Density.Regular], States = [.. states] };

    private static void Bring(TestApplication app, TestNode zone, bool isOver, params string[] names)
    {
        app.System.Drag.Known = new DropContent { Files = new FileList(names) };
        app.System.Drag.MoveTo(app.FindWindow("Sheet"), isOver ? zone.Bounds.Center : new PointF64(1, 1));
    }

    private static TestApplication Show(params Visual[] visuals)
        => new(() => new Window("Test") { Width = 480, Height = 320, Content = new HStack(visuals) { Spacing = 16 } });

    private void AssertSaid(params string[] expected) => Assert.AreEqual(string.Join('\n', expected), string.Join('\n', _said));
}
