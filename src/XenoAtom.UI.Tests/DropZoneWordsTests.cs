// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>When a place for files says something, what it says, and where its words are.</summary>
[TestClass]
[DoNotParallelize]
public sealed class DropZoneWordsTests
{
    private static readonly FileDialogFilter s_pictures = new("Pictures", ["png", ".jpg", "tar.gz"]);

    [TestMethod]
    public void OverAContent_ItsWordsAreThereOnlyDuringADrag()
    {
        var zone = new DropZone("Let go to open it") { Hint = "A folder", IsOverlay = true, Content = new Button("In the window") }.TakeFiles(static (FileList _) => throw new IOException("Broken"));
        using var app = Show(zone);
        AssertWords(false);
        Assert.IsNull(app.Find<DropZone>().Node.Name);
        app.System.Drag.MoveTo(app.Find<DropZone>());
        AssertWords(true);
        app.System.Drag.Leave();
        AssertWords(false);

        // A fault does not cover the content for ever.
        app.System.Drag.MoveTo(app.Find<DropZone>());
        app.System.Drag.Drop("/tmp/a");
        Assert.AreEqual(DropZoneState.Failed, zone.State);
        app.Find(Role.Text, "Broken");
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.AreEqual(DropZoneState.Failed, zone.State);
        app.Advance(TimeSpan.FromSeconds(4));
        Assert.AreEqual(DropZoneState.Rest, zone.State);
        AssertWords(false);

        void AssertWords(bool areThere)
        {
            app.Turn();
            Assert.AreEqual(areThere, app.Exists(Role.Text, "Let go to open it"));
            Assert.AreEqual(areThere, app.Exists(Role.Text, "A folder"));
        }
    }

    [TestMethod]
    public void WithAContent_TheHintIsNotThere()
    {
        var zone = new DropZone("Drop here") { Hint = "A folder", Content = new TextBlock("Content") }.TakeFiles(static (FileList _) => { });
        using var app = Show(zone);
        Assert.IsTrue(app.Exists(Role.Text, "A folder"));
        app.Run(() => zone.ShowsContent = true);
        app.Turn();
        Assert.IsFalse(app.Exists(Role.Text, "A folder"));
        Assert.IsTrue(app.Exists(Role.Text, "Drop here"));
    }

    [TestMethod]
    public void WhatItRefuses_ItDoesNotAskFor()
    {
        var zone = new DropZone("Drop here").Take(static (Thing _) => { }, static thing => thing.IsOpen ? null : "It is closed").Take(static (string _) => { });
        var closed = new TextBlock("closed").Drag(static () => new DragData(new Thing(false), "its text"));
        var open = new TextBlock("open").Drag(static () => new DragData(new Thing(true), "its text"));
        using var app = Show(closed, open, zone);
        AssertState("closed", DropZoneState.Rest);
        AssertState("open", DropZoneState.Offered);

        void AssertState(string source, DropZoneState expected)
        {
            var place = app.Find(Role.Text, source).Node.Bounds.Center;
            app.MovePointer(place);
            app.PointerDown();
            app.MovePointer(new PointF64(place.X + 8, place.Y));
            Assert.AreEqual(expected, zone.State);
            app.PressKey(Key.Escape);
            app.PointerUp();
        }
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(" ")]
    public void ARefusalWithoutWords_HasThoseOfTheZone(string reason)
    {
        var zone = new DropZone("Drop here").Take((string _) => { }, _ => reason);
        using var app = Show(new TextBlock("new").Drag(static () => new DragData("new")), zone);
        app.MovePointer(app.Find(Role.Text, "new").Node.Bounds.Center);
        app.PointerDown();
        app.MovePointer(app.Find<DropZone>().Node.Bounds.Center);
        Assert.AreEqual(DropZoneState.Refused, zone.State);
        app.Find(Role.Text, "This does not go here");
        app.PressKey(Key.Escape);
        app.PointerUp();
    }

    [TestMethod]
    public void AFilterThatIsNull_IsAFault()
    {
        Assert.ThrowsExactly<ArgumentException>(static () => new DropZone().TakeFiles(static (FileList _) => { }, s_pictures, null!));
        Assert.ThrowsExactly<ArgumentException>(static () => new DropZone().TakeFiles(static (FileList _) => Task.CompletedTask, null!, s_pictures));
    }

    [TestMethod]
    [DataRow("a.png b.JPG c.tar.gz", 3)]
    [DataRow("a.png png .png a.pngx a.gz tar.gz", 2)]
    [DataRow("a.txt", 0)]
    public void TheEndOfAName_SaysWhatFits(string names, int expected)
    {
        var taken = 0;
        var zone = new DropZone("Drop here").TakeFiles((FileList files) => taken = files.Count, s_pictures);
        using var app = Show(zone);
        app.System.Drag.MoveTo(app.Find<DropZone>());
        app.System.Drag.Drop([.. names.Split(' ').Select(static name => $"/tmp/{name}")]);
        Assert.AreEqual(expected, taken);
    }

    [TestMethod]
    [DataRow(false, "a.txt")]
    [DataRow(false, "a.png b.txt")]
    [DataRow(true, "a.txt")]
    [DataRow(true, "a.png b.txt")]
    public void AMove_AllocatesNothing(bool isOver, string names)
    {
        var files = new FileList(names.Split(' ').Select(static name => $"/tmp/{name}"));
        var zone = new DropZone("Drop here") { Width = 200, Height = 200 }.TakeFiles(static (FileList _) => { }, s_pictures);
        var (source, clock) = (new TextBlock("new").Drag(() => new DragData(files)), new TestClock());
        clock.MoveTo(TimeSpan.FromSeconds(1));
        var window = new Window("Test") { Width = 500, Height = 300, Content = new HStack(source, zone) { Spacing = 60 } };
        using var run = new ScriptedRun(new ScriptedPlatform(), window, clock);
        run.Turn();
        var screen = run.Platform.Windows[0];
        var from = source.GetPositionInWindow();
        Send(InputEventKind.PointerPressed, from.X + 5, from.Y + 5);
        var to = isOver ? zone.GetPositionInWindow() : from;
        for (var i = 0; i < 60; i++)
        {
            Move(i);
        }

        Assert.AreEqual(names == "a.txt" ? isOver ? DropZoneState.Refused : DropZoneState.Rest : isOver ? DropZoneState.Over : DropZoneState.Offered, zone.State);
        screen.Frames.Clear();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 20; i++)
        {
            Move(i);
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Move(int i)
        {
            Send(InputEventKind.PointerMoved, to.X + 20 + (i % 10), to.Y + 50);
            if (screen.IsFrameWanted)
            {
                clock.MoveTo(clock.Now + TimeSpan.FromMilliseconds(16));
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
    [DataRow("drag")]
    [DataRow("another app")]
    [DataRow("paste")]
    public void WhatHasLandedInIt_IsMarked_AlsoWithoutAWay(string from)
    {
        var items = new BindableList<string>(["a", "b"]);
        var list = new ListView<string, string>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), ItemText = static item => item };
        var zone = new DropZone("Drop here") { ShowsContent = true, Content = list }.Take((string text) => items.Insert(1, text)).TakeFiles((FileList files) => items.Insert(1, files[0].Name));
        using var app = Show(new TextBlock("new").Drag(static () => new DragData("new")), zone);
        if (from == "paste")
        {
            app.Find(Role.ListItem, "a").Click();
            app.System.Clipboard.Data = new ClipboardData { Text = "new" };
            app.PressKey(Key.V, KeyModifiers.Control);
        }
        else if (from == "another app")
        {
            app.System.Drag.MoveTo(app.Find<DropZone>());
            app.System.Drag.Drop("/tmp/a.png");
        }
        else
        {
            app.Find(Role.Text, "new").DragTo(app.Find<DropZone>());
        }

        app.Turn();
        var slot = list.Rows.Children.ToArray().OfType<RowSlot>().Single();
        Assert.IsTrue(slot.IsOpen);
        Assert.AreEqual(list.Rows.Find(1)!.Position.Y, slot.Position.Y);
    }

    [TestMethod]
    public void WhileItWorks_ItsLineBelowStaysAsHighAsBefore()
    {
        var work = new TaskCompletionSource();
        var zone = new DropZone("Drop here") { ShowsContent = true, Content = new TextBlock("Content"), HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Top }.TakeFiles(_ => work.Task);
        using var app = Show(zone);
        var height = zone.Size.Height;
        app.System.Drag.MoveTo(app.Find<DropZone>());
        app.System.Drag.Drop("/tmp/a.png");
        app.Turn();
        Assert.AreEqual(DropZoneState.Working, zone.State);
        Assert.AreEqual(height, zone.Size.Height);
        work.SetResult();
        app.WaitUntil(() => zone.State == DropZoneState.Done);
    }

    private static TestApplication Show(params Visual[] visuals)
        => new(() => new Window("Test") { Width = 480, Height = 320, Content = new HStack(visuals) { Spacing = 16 } });

    private sealed record Thing(bool IsOpen);
}
