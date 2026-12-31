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

/// <summary>What the user drags in an application.</summary>
[TestClass]
public sealed class DragDropTests
{
    private readonly List<string> _said = [];

    [TestMethod]
    public void ADrag_BeginsAfterASmallWay_AndTheButtonDoesNotClick()
    {
        var clicks = 0;
        var source = new Button("Source").Click(() => clicks++).Drag(() => new DragData("text") { Ended = effect => _said.Add($"ended {effect}") });
        using var app = Show(source, Target("Target"));
        var from = Get(app, source).Node.Bounds.Center;
        Press(app, from);
        Move(app, new PointF64(from.X + 2, from.Y));
        Assert.IsNull(FindOverlay(app));
        Move(app, new PointF64(from.X + 6, from.Y));
        Assert.IsNotNull(FindOverlay(app));
        Release(app, new PointF64(from.X + 6, from.Y));
        Assert.IsNull(FindOverlay(app));
        Assert.AreEqual(0, clicks);
        AssertSaid("ended None");

        Get(app, source).Click();
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void ADrop_TellsTheTarget_AndThenTheSource()
    {
        var source = Source();
        var target = Target("Target");
        using var app = Show(source, target);
        Get(app, source).DragTo(Get(app, target));
        AssertSaid("Target drop text Move", "ended Move");
        Assert.IsNull(FindOverlay(app));
    }

    [TestMethod]
    [DataRow(KeyboardStyle.Windows, KeyModifiers.Control, DropEffect.Copy)]
    [DataRow(KeyboardStyle.Windows, KeyModifiers.Shift, DropEffect.Move)]
    [DataRow(KeyboardStyle.Windows, KeyModifiers.Control | KeyModifiers.Shift, DropEffect.Link)]
    [DataRow(KeyboardStyle.Mac, KeyModifiers.Alt, DropEffect.Copy)]
    [DataRow(KeyboardStyle.Mac, KeyModifiers.System, DropEffect.Move)]
    [DataRow(KeyboardStyle.Mac, KeyModifiers.Alt | KeyModifiers.System, DropEffect.Link)]
    public void AKey_ChoosesTheEffect_WithoutAMove(KeyboardStyle style, KeyModifiers modifiers, DropEffect expected)
    {
        var source = Source(DropEffect.Copy | DropEffect.Move | DropEffect.Link);
        var target = Target("Target");
        using var app = Show(new TestOptions { KeyboardStyle = style }, source, target);
        var to = Begin(app, source, target);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.None, Modifiers = modifiers });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = to, Button = PointerButton.Left, Modifiers = modifiers });
        AssertSaid($"Target drop text {expected}", $"ended {expected}");
    }

    [TestMethod]
    public void WhatTheSourceDoesNotAllow_IsNotDone()
    {
        var source = Source(DropEffect.Copy);
        var target = Target("Target");
        using var app = Show(source, target);
        Get(app, source).DragTo(Get(app, target));
        AssertSaid("Target drop text Copy", "ended Copy");
    }

    [TestMethod]
    public void ATargetThatRefuses_LeavesItToTheOneAround()
    {
        var source = Source();
        var inner = new Plate(new TextBlock("Inner")).Drop((DropEvent e, string? _) => e.Effect = DropEffect.None, (DropEvent _, string text) => _said.Add($"inner {text}"));
        var outer = Target("Outer", inner);
        using var app = Show(source, outer);
        Get(app, source).DragTo(Get(app, inner));
        AssertSaid("Outer drop text Move", "ended Move");
    }

    [TestMethod]
    public void AnotherType_IsNotOffered()
    {
        var source = Source();
        var target = new Plate(new TextBlock("Files")).Drop((DropEvent _, FileList _) => _said.Add("files"));
        using var app = Show(source, target);
        Get(app, source).DragTo(Get(app, target));
        AssertSaid("ended None");
    }

    [TestMethod]
    public void Escape_AnotherButton_AndALostPointer_CancelIt()
    {
        var source = Source();
        var target = Target("Target");
        using var app = Show(source, target);
        foreach (var cancel in new[]
        {
            new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Escape },
            new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Right, HeldButtons = PointerButtons.Left | PointerButtons.Right },
            new InputEvent { Kind = InputEventKind.PointerCanceled },
        })
        {
            var to = Begin(app, source, target);
            app.Send(cancel with { Position = to });
            Assert.IsNull(FindOverlay(app));
            Move(app, to);
            Release(app, to);
            AssertSaid("ended None");
            _said.Clear();
        }

        Get(app, source).DragTo(Get(app, target));
        AssertSaid("Target drop text Move", "ended Move");
    }

    [TestMethod]
    public void NoData_NoDrag_AndTheButtonClicks()
    {
        var clicks = 0;
        var source = new Button("Source").Click(() => clicks++).Drag(() => null);
        using var app = Show(source, Target("Target"));
        var from = Get(app, source).Node.Bounds.Center;
        Press(app, from);
        Move(app, new PointF64(from.X + 6, from.Y));
        Assert.IsNull(FindOverlay(app));
        Release(app, new PointF64(from.X + 6, from.Y));
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void AnException_EndsTheDrag()
    {
        var source = Source();
        var target = new Plate(new TextBlock("Target")).Drop((DropEvent _, string _) => throw new InvalidOperationException("Broken"));
        using var app = Show(source, target);
        var failure = Assert.Throws<InvalidOperationException>(() => Get(app, source).DragTo(Get(app, target)));
        Assert.AreEqual("Broken", failure.Message);
        AssertSaid("ended None");
    }

    [TestMethod]
    public void ASliderInASource_KeepsThePointer()
    {
        var slider = new Slider { Maximum = 100, Width = 200 };
        var source = new Plate(slider).Drag(() => new DragData("text") { Ended = effect => _said.Add($"ended {effect}") });
        using var app = Show(source, Target("Target"));
        var bounds = Get(app, slider).Node.Bounds;
        Get(app, slider).DragTo(new PointF64(bounds.Width - 2, bounds.Height / 2));
        Assert.IsGreaterThan(80, slider.Value);
        AssertSaid();
    }

    [TestMethod]
    public void ThePicture_IsAtTheNewestPlace_InTheNextFrame()
    {
        var source = Source();
        var target = Target("Target");
        using var app = Show(source, target);
        var to = Begin(app, source, target);
        for (var i = 0; i < 5; i++)
        {
            to = new PointF64(to.X + 3, to.Y + 1);
            var frames = app.FrameCount;
            Move(app, to);
            Assert.AreEqual(to, FindOverlay(app)!.Place);
            app.Advance(TimeSpan.FromSeconds(1) / 60);
            Assert.AreEqual(frames + 1, app.FrameCount);
        }

        Release(app, to);
    }

    [TestMethod]
    public void AWindow_TakesWhatComesFromAnotherOne()
    {
        var source = Source();
        var target = Target("Target");
        using var app = Show(source);
        var other = new Window("Other") { Width = 200, Height = 100, Content = target };
        app.Run(() => app.Application.Show(other));
        Get(app, source).DragTo(Get(app, target));
        AssertSaid("Target drop text Move", "ended Move");
        Assert.IsNull(FindOverlay(app));
        Assert.IsNull(FindOverlay(other));
    }

    [TestMethod]
    public void TheOtherWindow_Closes_AndTheDragGoesOn()
    {
        var source = Source();
        var target = Target("Target");
        using var app = Show(source, Target("Here"));
        var other = new Window("Other") { Width = 200, Height = 100, Content = target };
        app.Run(() => app.Application.Show(other));
        var from = Get(app, source).Node.Bounds.Center;
        Press(app, from);
        Move(app, new PointF64(from.X + 10, from.Y));
        Move(app, new PointF64(10_000 + Get(app, target).Node.Bounds.Center.X, Get(app, target).Node.Bounds.Center.Y));
        Assert.IsNotNull(FindOverlay(other));
        app.Run(other.Close);
        AssertSaid();
        var here = app.Find<TextBlock>(static text => text.Text == "Here").Node.Bounds.Center;
        Move(app, here);
        Release(app, here);
        AssertSaid("Here drop text Move", "ended Move");
    }

    [TestMethod]
    public void TheWindowOfTheSource_Closes_AndTheDragEnds()
    {
        var source = Source();
        using var app = Show(Target("Target"));
        var other = new Window("Other") { Width = 200, Height = 100, Content = source };
        app.Run(() => app.Application.Show(other));
        Get(app, source).Hover();
        var from = Get(app, source).Node.Bounds.Center;
        app.Platform.Send(app.Platform.Windows[1], new InputEvent { Kind = InputEventKind.PointerPressed, Position = from, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Platform.Send(app.Platform.Windows[1], new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(from.X + 10, from.Y), HeldButtons = PointerButtons.Left });
        app.Turn();
        AssertSaid();
        app.Run(other.Close);
        AssertSaid("ended None");
    }

    [TestMethod]
    public void NearAnEdge_AListScrolls_AndTheTargetIsTheOneUnderThePointer()
    {
        var source = Source();
        var rows = Enumerable.Range(0, 100).Select(i => (Visual)Target($"Row {i}")).ToArray();
        var viewer = new ScrollViewer { Height = 200, Content = new VStack(rows) };
        using var app = Show(source, viewer);
        var bounds = Get(app, viewer).Node.Bounds;
        var from = Get(app, source).Node.Bounds.Center;
        Press(app, from);
        var middle = bounds.Center;
        Move(app, middle);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(0, viewer.Offset.Y);

        var edge = new PointF64(middle.X, bounds.Bottom - 4);
        Move(app, edge);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsInRange(300, 1200, viewer.Offset.Y);

        var offset = viewer.Offset.Y;
        Move(app, middle);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(offset, viewer.Offset.Y);
        Move(app, edge);
        app.Advance(TimeSpan.FromSeconds(30));
        Assert.AreEqual(viewer.MaxOffset.Y, viewer.Offset.Y);
        Release(app, edge);
        AssertSaid("Row 99 drop text Move", "ended Move");
        Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(10))).Frames);
    }

    [TestMethod]
    public void ATab_OpensUnderThePointer()
    {
        var source = Source();
        var target = Target("Target");
        var tabs = new TabView(new Tab("First", new TextBlock("One")), new Tab("Second", target)) { Height = 200 };
        using var app = Show(source, tabs);
        var from = Get(app, source).Node.Bounds.Center;
        var second = app.Find(Role.Tab, "Second").Node.Bounds.Center;
        Press(app, from);
        Move(app, second);
        app.Advance(TimeSpan.FromMilliseconds(600));
        Assert.AreEqual("First", tabs.SelectedTab!.Text);
        app.Advance(TimeSpan.FromMilliseconds(200));
        Assert.AreEqual("Second", tabs.SelectedTab!.Text);
        var to = Get(app, target).Node.Bounds.Center;
        Move(app, to);
        Release(app, to);
        AssertSaid("Target drop text Move", "ended Move");
    }

    [TestMethod]
    public void AFinger_RestsFirst()
    {
        var source = Source();
        var target = Target("Target");
        using var app = Show(source, target);
        var from = Get(app, source).Node.Bounds.Center;
        var to = Get(app, target).Node.Bounds.Center;
        var touch = new InputEvent { PointerKind = PointerKind.Touch, PointerId = 7, Position = from, HeldButtons = PointerButtons.Left };
        app.Send(touch with { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left });
        app.Send(touch with { Kind = InputEventKind.PointerMoved, Position = to });
        Assert.IsNull(FindOverlay(app));
        app.Send(touch with { Kind = InputEventKind.PointerReleased, Position = to, Button = PointerButton.Left, HeldButtons = PointerButtons.None });
        AssertSaid();

        app.Send(touch with { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left });
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsNotNull(FindOverlay(app));
        app.Send(touch with { Kind = InputEventKind.PointerMoved, Position = to });
        app.Send(touch with { Kind = InputEventKind.PointerReleased, Position = to, Button = PointerButton.Left, HeldButtons = PointerButtons.None });
        AssertSaid("Target drop text Move", "ended Move");
    }

    [TestMethod]
    public void AFingerThatOnlyRests_WantsTheMenu()
    {
        var source = Source();
        source.ContextRequested += (_, e) => _said.Add("menu");
        using var app = Show(source, Target("Target"));
        var place = Get(app, source).Node.Bounds.Center;
        var touch = new InputEvent { PointerKind = PointerKind.Touch, PointerId = 7, Position = place, HeldButtons = PointerButtons.Left };
        app.Send(touch with { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left });
        app.Advance(TimeSpan.FromSeconds(1));
        app.Send(touch with { Kind = InputEventKind.PointerMoved, Position = new PointF64(place.X + 3, place.Y) });
        AssertSaid();
        app.Send(touch with { Kind = InputEventKind.PointerReleased, Button = PointerButton.Left, HeldButtons = PointerButtons.None });
        AssertSaid("ended None", "menu");
    }

    [TestMethod]
    public void ATextThatCanBeSelected_KeepsThePointer()
    {
        var text = new TextBlock("Source of a drag") { IsSelectable = true };
        using var app = Show(new Plate(text).Drag(() => new DragData("text") { Ended = effect => _said.Add($"ended {effect}") }), Target("Target"));
        var bounds = Get(app, text).Node.Bounds;
        Press(app, new PointF64(bounds.Left + 1, bounds.Center.Y));
        Move(app, new PointF64(bounds.Right - 1, bounds.Center.Y));
        Assert.IsNull(FindOverlay(app));
        AssertSaid();
    }

    [TestMethod]
    [DataRow("text", false)]
    [DataRow("copy", false)]
    [DataRow("line", false)]
    [DataRow("nobody", false)]
    [DataRow("corner", false)]
    [DataRow("line", true)]
    [DataRow("files", false)]
    public void ThePicture(string kind, bool isRightToLeft)
    {
        object content = kind == "files" ? new FileList(["/tmp/a.txt", "/tmp/b.txt"]) : "Quarterly report";
        var source = new Plate(new TextBlock("Quarterly report")).Drag(() => new DragData(content) { Allowed = kind == "copy" ? DropEffect.Copy : DropEffect.Copy | DropEffect.Move });
        var rows = new VStack([.. Enumerable.Range(1, 3).Select(static i => new TextBlock($"Item {i}") { Height = 24 })]);
        var target = new Plate(rows) { Width = 200 };
        if (kind != "nobody")
        {
            target.Drop((DropEvent e, object? _) => e.Mark = kind == "line" ? RectF64.FromSize(16, 16 + 24, target.Size.Width - 32, 0) : null, (DropEvent _, object _) => { });
        }

        using var app = new TestApplication(
            () => new Window("Test") { Width = 320, Height = 240, FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Content = new VStack(source, target) { Spacing = 20, Padding = new InsetsF64(20) } },
            new TestOptions { KeyboardStyle = KeyboardStyle.Windows, Scale = 2 });
        var to = Begin(app, source, target);
        if (kind == "corner")
        {
            Move(app, new PointF64(310, 232));
        }

        app.Capture().Verify($"{kind}{(isRightToLeft ? "-rtl" : "")}");
        Release(app, to);
    }

    [TestMethod]
    public void FromOutside_NobodyKnowsWhatItIs_UntilTheDrop()
    {
        var target = new Plate(new TextBlock("Files")) { Padding = new InsetsF64(20) }.Drop(
            (DropEvent e, FileList? files) => _said.Add($"over {files?.ToString() ?? "unknown"} {e.Effect} {e.IsFromOutside}"),
            (DropEvent e, FileList files) => _said.Add($"drop {files.Count} {files[0].Name} {e.Effect}"));
        using var app = Show(target);
        app.System.Drag.MoveTo(Get(app, target));
        Assert.AreEqual(target, FindOverlayTarget(app));
        app.System.Drag.Drop("/tmp/a.txt", "/tmp/b.txt");
        Assert.IsNull(FindOverlay(app));
        Assert.AreEqual("over unknown Copy True", _said[0]);
        Assert.AreEqual("drop 2 a.txt Copy", _said[^1]);
        _said.Clear();

        app.System.Drag.MoveTo(Get(app, target));
        app.System.Drag.Leave();
        Assert.IsNull(FindOverlay(app));
        app.System.Drag.MoveTo(Get(app, target));
        app.System.Drag.Drop(new DropContent { Text = "text" });
        Assert.IsFalse(_said.Exists(static text => text.StartsWith("drop", StringComparison.Ordinal)));
        Assert.IsNull(FindOverlay(app));
    }

    [TestMethod]
    public void AWindowWithoutATarget_IsNotOffered()
    {
        using var app = Show(new TextBlock("Text"));
        Assert.Throws<TestFailedException>(() => app.System.Drag.MoveTo(app.Find<TextBlock>(static text => text.Text == "Text")));
        app.Run(() => ((VStack)app.Window.Content!).Add(Target("Late")));
        app.System.Drag.MoveTo(app.Find<TextBlock>(static text => text.Text == "Late"));
        app.System.Drag.Drop(new DropContent { Text = "text" });
        AssertSaid("Late drop text Copy");
    }

    [TestMethod]
    public void AnEmptyPanel_TakesIt()
    {
        var panel = new ZStack { Width = 100, Height = 100 }.Drop((DropEvent _, string text) => _said.Add(text));
        using var app = TestApplication.Show(panel);
        app.System.Drag.MoveTo(Get(app, panel));
        app.System.Drag.Drop(new DropContent { Text = "text" });
        AssertSaid("text");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindow_TakesItWhereNothingElseIs(bool isLate)
    {
        var window = new Window("Test") { Width = 300, Height = 200, Content = new TextBlock("Text") };
        if (!isLate)
        {
            Take();
        }

        using var app = new TestApplication(() => window);
        if (isLate)
        {
            app.Run(Take);
        }

        app.System.Drag.MoveTo(app.FindWindow("Test"), new PointF64(290, 190));
        Assert.AreEqual(window, FindOverlayTarget(app));
        app.System.Drag.Drop(new DropContent { Text = "text" });
        AssertSaid("text");

        void Take() => window.Drop((DropEvent _, string text) => _said.Add(text));
    }

    [TestMethod]
    public void BehindADialog_NobodyTakesIt()
    {
        using var app = Show(Target("Target"));
        var place = app.Find<TextBlock>(static text => text.Text == "Target").Node.Bounds.Center;
        app.Run(() => _ = new Dialog("Wait", new TextBlock("Now")).ShowAsync(app.Window));
        app.System.Drag.MoveTo(app.FindWindow("Test"), place);
        app.System.Drag.Drop(new DropContent { Text = "text" });
        AssertSaid();
    }

    [TestMethod]
    [DoNotParallelize]
    public void AMove_AllocatesNothing()
    {
        var source = Source();
        var target = new Plate(new TextBlock("Target")) { Width = 300, Height = 100 }.Drop((DropEvent _, string? _) => { }, (DropEvent _, string _) => { });
        using var app = Show(source, target);
        var place = Begin(app, source, target);
        var i = 0;
        var allocations = app.Allocations(() =>
        {
            i++;
            Move(app, new PointF64(place.X + (i % 7), place.Y + (i % 5)));
            app.Advance(TimeSpan.FromSeconds(1) / 60);
        });
        Assert.AreEqual(0, allocations);
        Release(app, place);
    }

    private static TestNode Get(TestApplication app, Visual visual) => app.Find<Visual>(other => other == visual);

    private static TestApplication Show(params Visual[] content) => Show(new TestOptions(), content);

    private static TestApplication Show(TestOptions options, params Visual[] content)
        => new(() => new Window("Test") { Width = 400, Height = 400, Content = new VStack(content) { Spacing = 20, Padding = new InsetsF64(20) } }, options);

    private Plate Source(DropEffect allowed = DropEffect.Copy | DropEffect.Move)
        => new Plate(new TextBlock("Source")).Drag(() => new DragData("text") { Allowed = allowed, Ended = effect => _said.Add($"ended {effect}") });

    private Plate Target(string name, Visual? content = null)
        => new Plate(content ?? new TextBlock(name)).Drop((DropEvent e, string text) => _said.Add($"{name} drop {text} {e.Effect}"));

    private void AssertSaid(params string[] expected) => Assert.AreEqual(string.Join("\n", expected), string.Join("\n", _said));

    private static PointF64 Begin(TestApplication app, Visual source, Visual target)
    {
        var from = Get(app, source).Node.Bounds.Center;
        var to = Get(app, target).Node.Bounds.Center;
        Press(app, from);
        Move(app, to);
        Assert.IsNotNull(FindOverlay(app));
        return to;
    }

    private static void Press(TestApplication app, PointF64 place)
    {
        Send(app, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place });
        Send(app, new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
    }

    private static void Move(TestApplication app, PointF64 place) => Send(app, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place, HeldButtons = PointerButtons.Left });

    private static void Release(TestApplication app, PointF64 place) => Send(app, new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });

    /// <summary>The events go to the first window also when there is another one.</summary>
    private static void Send(TestApplication app, in InputEvent input) => app.Send(app.Inspector.GetNode(app.Window), input);

    private static DragOverlay? FindOverlay(TestApplication app) => FindOverlay(app.Window);

    private static DragOverlay? FindOverlay(Window window) => window.Layers.Select(static layer => layer.Content).OfType<DragOverlay>().SingleOrDefault();

    private static Visual? FindOverlayTarget(TestApplication app) => FindOverlay(app)?.Target;
}
