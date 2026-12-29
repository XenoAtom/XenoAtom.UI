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

[TestClass]
public sealed class LayerTests
{
    private static readonly RectF64 s_room = new(0, 0, 200, 100);

    [TestMethod]
    [DataRow(PopupSide.Bottom, 10, 20)]
    [DataRow(PopupSide.Top, 10, 0)]
    [DataRow(PopupSide.Right, 40, 10)]
    public void Placement_HasRoom(PopupSide side, double x, double y)
    {
        var anchor = side == PopupSide.Top ? RectF64.FromSize(10, 30, 30, 10) : RectF64.FromSize(10, 10, 30, 10);
        Assert.AreEqual(RectF64.FromSize(x, y, 50, 30), new PopupPlacement(anchor, side, PopupChanges.None).Find(new SizeF64(50, 30), s_room));
    }

    [TestMethod]
    [DataRow(PopupChanges.None, 180, 90, 50, 30)]
    [DataRow(PopupChanges.Flip, 180, 50, 50, 30)]
    [DataRow(PopupChanges.Slide, 150, 90, 50, 30)]
    [DataRow(PopupChanges.Shrink, 180, 90, 20, 10)]
    [DataRow(PopupChanges.Flip | PopupChanges.Slide | PopupChanges.Shrink, 150, 50, 50, 30)]
    public void Placement_WithoutRoom_ChangesWhatItMay(PopupChanges changes, double x, double y, double width, double height)
        => Assert.AreEqual(RectF64.FromSize(x, y, width, height), new PopupPlacement(RectF64.FromSize(180, 80, 10, 10), PopupSide.Bottom, changes).Find(new SizeF64(50, 30), s_room));

    [TestMethod]
    public void Placement_LargerThanTheRoom_GetsTheLargerSide()
        => Assert.AreEqual(RectF64.FromSize(0, 0, 200, 60), new PopupPlacement(RectF64.FromSize(50, 60, 10, 10), PopupSide.Bottom, PopupChanges.Flip | PopupChanges.Slide | PopupChanges.Shrink).Find(new SizeF64(500, 500), s_room));

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    public void Layer_FollowsItsAnchor_AndLiesOnTop(double scale)
    {
        var before = new Probe(10, 10);
        var anchor = new Probe(30, 20);
        var content = new Probe(40, 40);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(before, anchor) }, scale);
        var layer = new Layer { Content = content, Anchor = anchor };
        layer.Open(anchor);
        app.Turn();
        Assert.AreEqual(new PointF64(0, 30), content.GetPositionInWindow());
        Assert.AreEqual(new SizeF64(40, 40), content.Size);
        before.Wanted = new SizeF64(10, 50);
        app.Turn();
        Assert.AreEqual(new PointF64(0, 70), content.GetPositionInWindow());
        before.Take();
        content.Take();
        content.Fill = ThemeColor.Ink;
        app.Turn();
        Assert.AreEqual((0, 0, 1), content.Take() with { Measured = 0, Arranged = 0 });
        Assert.AreEqual((0, 0, 0), before.Take(), "What is in a layer draws nothing else.");
        layer.Close();
        app.Turn();
        Assert.IsNull(content.Window);
        Assert.IsEmpty(app.Window.Layers);
    }

    [TestMethod]
    public void Layer_IsDrawnAboveTheContent()
    {
        using var app = new TestApplication(() => new Window("Test") { Width = 100, Height = 100, Content = new Probe(100, 100) });
        var before = app.Capture().GetRow(50).ToArray();
        var layer = new Layer { Content = new Probe(20, 20) { Fill = ThemeColor.Ink }, Scrim = Color.Parse("#00000080") };
        layer.Open(app.Window.Content!);
        app.Turn();
        var row = app.Capture().GetRow(50).ToArray();
        CollectionAssert.AreNotEqual(before[..4], row[..4], "The scrim is over everything.");
        CollectionAssert.AreNotEqual(row[..4], row[200..204], "The content is over the scrim.");
        layer.Close();
        app.Turn();
        CollectionAssert.AreEqual(before, app.Capture().GetRow(50).ToArray());
    }

    [TestMethod]
    public void PressOutside_ClosesTheChain_AndDoesNothingElse()
    {
        var clicks = 0;
        var button = new Button("Behind").Click(() => clicks++);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(button, new Probe(10, 10)) });
        var reasons = new List<string>();
        var first = new Layer { Content = new Probe(100, 60), IsDismissedOutside = true };
        var second = new Layer { Content = new Probe(20, 20), IsDismissedOutside = true, Anchor = first.Content, Side = PopupSide.Right };
        first.Closed += reason => reasons.Add($"first {reason}");
        second.Closed += reason => reasons.Add($"second {reason}");
        first.Open(app.Window.Content!);
        second.Open(first.Content);
        app.Turn();

        // On the first one: only the second one closes.
        Click(app, first.Content.GetPositionInWindow());
        CollectionAssert.AreEqual(new[] { "second Dismissed" }, reasons);
        second.Open(first.Content);
        app.Turn();
        reasons.Clear();
        Click(app, button.GetPositionInWindow());
        CollectionAssert.AreEqual(new[] { "second Dismissed", "first Dismissed" }, reasons);
        Assert.AreEqual(0, clicks);
        Click(app, button.GetPositionInWindow());
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void HintAboveAPopup_DoesNotKeepItOpen()
    {
        var clicks = 0;
        var button = new Button("Behind").Click(() => clicks++);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(button) });
        var popup = new Layer { Content = new Probe(40, 40), IsDismissedOutside = true };
        var hint = new Layer { Content = new Probe(20, 20) };
        popup.Open(app.Window);
        hint.Open(app.Window);
        app.Turn();
        Click(app, button.GetPositionInWindow());
        Assert.IsFalse(popup.IsOpen);
        Assert.IsTrue(hint.IsOpen);
        Click(app, button.GetPositionInWindow());
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void ModalLayer_GivesTheFocusToContentThatComesLater()
    {
        var button = new Button("In");
        using var app = new TestApplication(() => new Window("Test") { Content = new Button("Behind") });
        new Layer { Content = new ComputedVisual(() => button), IsModal = true }.Open(app.Window);
        app.Turn();
        Assert.IsTrue(button.IsFocused);
    }

    [TestMethod]
    public void Popup_GetsThePointer_AndLeavesTheKeysToItsOwner()
    {
        var (owned, inside) = (0, 0);
        var owner = new Button("Owner").Click(() => owned++);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(owner) });
        app.Find(Role.Button).Focus();
        var item = new ListeningProbe(() => inside++);
        var layer = new Layer { Content = item, Anchor = owner, IsDismissedOutside = true };
        layer.Open(owner);
        app.Turn();
        Click(app, item.GetPositionInWindow());
        Assert.AreEqual((0, 1), (owned, inside), "A click in the popup is none on its owner.");
        Assert.IsTrue(item.IsHovered);
        Assert.IsFalse(owner.IsHovered);
        Assert.IsTrue(owner.IsFocused);
        app.PressKey(Key.Enter);
        Assert.AreEqual(1, owned);
        Assert.IsTrue(layer.IsOpen);
    }

    [TestMethod]
    public void ModalLayer_KeepsTheFocus_AndGivesItBack()
    {
        var clicks = 0;
        var (behind, other) = (new Button("Behind").Click(() => clicks++), new Button("Other"));
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(behind, other) });
        other.Focus();
        var (yes, no) = (new Button("Yes"), new Button("No"));
        var layer = new Layer { Content = new HStack(yes, no), IsModal = true };
        layer.Open(app.Window);
        app.Turn();
        Assert.IsTrue(yes.IsFocused);
        app.PressKey(Key.Tab);
        Assert.IsTrue(no.IsFocused);
        app.PressKey(Key.Tab);
        Assert.IsTrue(yes.IsFocused);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.IsTrue(no.IsFocused);
        Assert.IsFalse(behind.Focus());
        Click(app, behind.GetPositionInWindow() is var position ? new PointF64(position.X + 2, position.Y + 2) : default);
        Assert.AreEqual(0, clicks);
        Assert.IsTrue(layer.IsOpen);
        Assert.AreEqual("Yes", app.Find(Role.Button, "Yes").Name);
        layer.Close();
        app.Turn();
        Assert.IsTrue(other.IsFocused);
    }

    [TestMethod]
    public void ModalLayerWithoutFocus_KeepsTheKeys()
    {
        var clicks = 0;
        var behind = new Button("Behind").Click(() => clicks++);
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(behind) });
        behind.Focus();
        new Layer { Content = new Probe(10, 10), IsModal = true }.Open(behind);
        app.Turn();
        app.PressKey(Key.Enter);
        app.PressKey(Key.Tab);
        Assert.AreEqual(0, clicks);
        Assert.IsNull(app.Window.FocusedVisual);
    }

    [TestMethod]
    public void OwnerThatLeaves_ClosesItsLayers()
    {
        var stack = new VStack();
        var inner = new VStack();
        var button = new Button("Go");
        inner.Add(button);
        stack.Add(inner);
        using var app = new TestApplication(() => new Window("Test") { Content = stack });
        button.Focus();
        var focused = new Button("In");
        var first = new Layer { Content = new VStack(focused), IsModal = true };
        var second = new Layer { Content = new Probe(10, 10) };
        var closed = new List<string>();
        first.Closed += _ => closed.Add("first");
        second.Closed += _ => closed.Add("second");

        // The owner closes while its popup opens.
        first.Open(button);
        second.Open(first.Content);
        stack.Remove(inner);
        app.Turn();
        CollectionAssert.AreEqual(new[] { "second", "first" }, closed);
        Assert.IsEmpty(app.Window.Layers);
        Assert.IsNull(app.Window.FocusedVisual);
        Assert.IsFalse(button.IsFocused);
    }

    [TestMethod]
    [DataRow(PopupSide.Bottom, 260, 20)]
    [DataRow(PopupSide.Right, 230, 0)]
    [DataRow(PopupSide.Left, 230, 0)]
    public void RightToLeft_OpensAtTheSameButton(PopupSide side, double x, double y)
    {
        // The anchor is at the right edge: from 270 to 300. PopupSide.Left is at its right, where is no room, so it flips.
        var anchor = new Probe(30, 20);
        var content = new Probe(40, 40);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, FlowDirection = FlowDirection.RightToLeft, Content = new VStack(anchor) });
        Assert.AreEqual(new PointF64(270, 0), anchor.GetPositionInWindow());
        new Layer { Content = content, Anchor = anchor, Side = side }.Open(anchor);
        app.Turn();
        Assert.AreEqual(new PointF64(x, y), content.GetPositionInWindow());
    }

    [TestMethod]
    public void Layer_StandsAtTheContentOfAStructure_AndClosesWithIt()
    {
        var isThere = new State<bool>(true);
        var isLarge = new State<bool>(false);
        var anchor = new Probe(30, 20);
        var structure = new If(() => isThere.Value, () => anchor);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = structure });
        var content = new If(() => isLarge.Value, () => new Probe(60, 60), () => new Probe(20, 20));
        var layer = new Layer { Content = content, Anchor = structure };
        layer.Open(app.Window);
        app.Turn();
        Assert.AreEqual(new PointF64(0, 20), content.GetPositionInWindow());
        Assert.AreEqual(new SizeF64(20, 20), content.Size);
        isLarge.Value = true;
        app.Turn();
        Assert.AreEqual(new SizeF64(60, 60), content.Size);

        // The visual at which another one stands goes away, and not its owner.
        var second = new Layer { Content = new Probe(10, 10), Anchor = anchor };
        second.Open(app.Window);
        app.Turn();
        isThere.Value = false;
        app.Turn();
        Assert.IsFalse(second.IsOpen);
        Assert.IsTrue(layer.IsOpen);
    }

    [TestMethod]
    public void Picture_ShowsWhatLiesOverIt()
    {
        var button = new Button("Behind");
        using var app = new TestApplication(() => new Window("Test") { Width = 100, Height = 100, Content = new VStack(button) });
        var before = Take(button);
        var layer = new Layer { Content = new Probe(100, 100) { Fill = ThemeColor.Ink }, IsModal = true };
        layer.Open(button);
        app.Turn();
        CollectionAssert.AreNotEqual(before, Take(button));
        CollectionAssert.AreEqual(app.Capture().Pixels.ToArray(), Take(app.Window));
        layer.Close();
        app.Turn();
        CollectionAssert.AreEqual(before, Take(button));

        byte[] Take(Visual visual) => app.Inspector.Render(new PictureRequest { Target = visual.GetNodeRef() }).Bitmap!.Pixels.ToArray();
    }

    [TestMethod]
    public void ContentOfALayer_IsVisibleOutsideOfAnOwnerThatClips()
    {
        var owner = new Button("Owner");
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 200, Content = new VStack(new VStack(owner) { ClipToBounds = true, Height = 20 }) });
        new Layer { Content = new Button("Item"), Anchor = owner }.Open(owner);
        app.Turn();
        Assert.IsTrue(app.Window.GetSemanticTree().Nodes.Single(static node => node.Name == "Item").IsVisible);
    }

    [TestMethod]
    public void OwnerThatIsHidden_ClosesItsLayers()
    {
        var button = new Button("Go");
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(button, new Button("Other")) });
        var layer = new Layer { Content = new Probe(10, 10), Anchor = button };
        layer.Open(button);
        app.Turn();
        button.IsVisible = false;
        app.Turn();
        Assert.IsFalse(layer.IsOpen);
    }

    [TestMethod]
    public void WindowThatLosesTheUser_ClosesPopupsAndKeepsDialogs()
    {
        using var app = new TestApplication(() => new Window("Test") { Content = new Probe(10, 10) });
        app.ChangeState(WindowState.Active);
        var dialog = new Layer { Content = new Probe(10, 10), IsModal = true };
        var popup = new Layer { Content = new Probe(10, 10), IsDismissedOutside = true };
        dialog.Open(app.Window);
        popup.Open(dialog.Content);
        app.ChangeState(WindowState.None);
        Assert.IsFalse(popup.IsOpen);
        Assert.IsTrue(dialog.IsOpen);
    }

    [TestMethod]
    public void WindowThatCloses_LetsItsLayersGo()
    {
        var other = new Window("Other") { Content = new Probe(10, 10) };
        using var app = new TestApplication(() => new Window("Test") { Content = new Probe(10, 10) });
        app.Application.Show(other);
        app.Turn();
        var layer = new Layer { Content = new Probe(10, 10) };
        layer.Open(other.Content!);
        other.Close();
        Assert.IsFalse(layer.IsOpen);
        layer.Open(app.Window);
        app.Turn();
        Assert.IsTrue(layer.IsOpen);
    }

    [TestMethod]
    [DoNotParallelize]
    public void HoverInALayer_AllocatesNothing()
    {
        using var app = new TestApplication(() => new Window("Test") { Content = new Probe(10, 10) });
        var layer = new Layer { Content = new VStack(new Button("One"), new Button("Two")), IsDismissedOutside = true };
        layer.Open(app.Window);
        app.Turn();
        var (one, two) = (app.Find(Role.Button, "One").Bounds.Center, app.Find(Role.Button, "Two").Bounds.Center);
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.MovePointer(one);
            app.MovePointer(two);
        }));
    }

    private static void Click(TestApplication app, PointF64 position)
    {
        app.MovePointer(position);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });
    }

    private sealed class ListeningProbe(Action pressed) : Visual
    {
        protected internal override bool IsPointerTarget => true;

        protected internal override void OnPointerPressed(ref PointerEvent e) => pressed();

        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => new(new SizeF64(20, 20));
    }
}
