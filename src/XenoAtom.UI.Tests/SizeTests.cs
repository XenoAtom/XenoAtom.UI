// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Minimum, natural and maximum sizes, how stacks share their room, and what is not there or cut off.</summary>
[TestClass]
public sealed partial class SizeTests
{
    [TestMethod]
    public void Hints_HaveNoMaximumAndRefuseNaN()
    {
        Assert.AreEqual(double.PositiveInfinity, default(SizeHints).Max.Width);
        Assert.AreEqual(new SizeHints(new SizeF64(1, 2)), new SizeHints(new SizeF64(1, 2)) { Max = new SizeF64(double.PositiveInfinity, double.PositiveInfinity) });
        Assert.ThrowsExactly<ArgumentException>(() => new SizeHints(new SizeF64(double.NaN, 1)));
        Assert.ThrowsExactly<ArgumentException>(() => new SizeHints { Min = new SizeF64(1, double.NaN) });
        Assert.ThrowsExactly<ArgumentException>(() => new SizeHints { Max = new SizeF64(1, double.NaN) });
        Assert.ThrowsExactly<ArgumentException>(() => new SizeHints { Baseline = double.NaN });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SizeHints { GrowX = double.NaN });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SizeHints { ShrinkY = -1 });
    }

    [TestMethod]
    public void Grow_SharesTheRoomThatIsLeft()
    {
        var (fixedOne, one, three) = (new Probe(30, 10), new Probe(10, 10) { Grow = 1 }, new Probe(10, 10) { Grow = 3 });
        using var app = Show(new HStack(fixedOne, one, three) { Spacing = 5 });
        Assert.AreEqual(200, app.Window.Content!.Size.Width, "A stack with somebody who grows takes the room.");
        Assert.AreEqual(RectF64.FromSize(0, 0, 30, 10), GetBounds(fixedOne));
        Assert.AreEqual(RectF64.FromSize(35, 0, 45, 10), GetBounds(one));
        Assert.AreEqual(RectF64.FromSize(85, 0, 115, 10), GetBounds(three));

        three.MaxWidth = 50;
        app.Turn();
        Assert.AreEqual(110, one.Size.Width);
        Assert.AreEqual(50, three.Size.Width);

        one.Grow = 0;
        three.Grow = double.NaN;
        app.Turn();
        Assert.AreEqual(60, app.Window.Content!.Size.Width);
    }

    [TestMethod]
    public void Grow_InAColumn()
    {
        var (head, body) = (new Probe(30, 10), new Probe(10, 10) { Grow = 1, HorizontalAlignment = HorizontalAlignment.Stretch });
        using var app = Show(new VStack(head, body) { Padding = new InsetsF64(5) });
        Assert.AreEqual(RectF64.FromSize(5, 15, 30, 80), GetBounds(body));
        app.Resize(new SizeF64(200, 300));
        Assert.AreEqual(280, body.Size.Height);
    }

    [TestMethod]
    public void Shrink_TakesFromATextAndNotFromAButton()
    {
        var text = new TextBlock("A text that is too long for the narrow place beside a button.");
        var button = new Button("Go");
        using var app = Show(new HStack(text, button));
        Assert.IsTrue(text.Size.Height >= 36, $"{text.Size}");
        Assert.AreEqual(200, button.Position.X + button.Size.Width, "Both use the whole width.");
        Assert.AreEqual(text.Size.Height + 5, app.Window.Content!.Size.Height, "The first line stands beside the text of the button, which begins 5 below its edge.");
        app.Resize(new SizeF64(1000, 100));
        Assert.AreEqual(18, text.Size.Height);
        var width = button.Size.Width;
        app.Resize(new SizeF64(10, 100));
        Assert.AreEqual(width, button.Size.Width);
    }

    [TestMethod]
    public void MinAndMax_LimitTheContentAndTheWidth()
    {
        var (small, large, both) = (new Probe(10, 10) { MinWidth = 40, MinHeight = 20 }, new Probe(90, 50) { MaxWidth = 60, MaxHeight = 30 }, new Probe(10, 10) { MinWidth = 50, MaxWidth = 30 });
        var wide = new Probe(1, 1) { Width = 500, MaxWidth = 70, MinHeight = double.NaN, MaxHeight = double.NaN };
        using var app = Show(new VStack(small, large, both, wide));
        Assert.AreEqual(new SizeF64(40, 20), small.Size);
        Assert.AreEqual(new SizeF64(60, 30), large.Size);
        Assert.AreEqual(new SizeF64(50, 10), both.Size, "The minimum wins.");
        Assert.AreEqual(new SizeF64(70, 1), wide.Size);
        small.HorizontalAlignment = HorizontalAlignment.Stretch;
        small.MaxWidth = 45;
        app.Turn();
        Assert.AreEqual(45, small.Size.Width);
        app.Resize(new SizeF64(20, 100));
        Assert.AreEqual(40, small.Size.Width, "It is wider than the window.");
    }

    [TestMethod]
    public void WantingEverything_SaysHowToAsk()
    {
        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => Show(new VStack(new Probe(10, double.PositiveInfinity))).Dispose());
        Assert.Contains("Stretch", exception.Message);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EmptyStacks_HaveOnlyTheirPadding(bool isVertical)
    {
        Panel stack = isVertical ? new VStack { Padding = new InsetsF64(3), Spacing = 9 } : new HStack { Padding = new InsetsF64(3), Spacing = 9 };
        using var app = Show(stack);
        Assert.AreEqual(new SizeF64(6, 6), stack.Size);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(2)]
    public void StretchedNeighbors_HaveNoGap(double scale)
    {
        var probes = Enumerable.Range(0, 7).Select(static _ => new Probe(1, 5) { Grow = 1 }).ToArray();
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 50, Content = new HStack([.. probes]) }, scale);
        for (var width = 100; width < 140; width++)
        {
            app.Resize(new SizeF64(width, 50));
            for (var i = 1; i < probes.Length; i++)
            {
                Assert.AreEqual(probes[i - 1].Position.X + probes[i - 1].Size.Width, probes[i].Position.X, 1e-6);
            }
        }
    }

    [TestMethod]
    public void ZStack_PutsVisualsOnTopOfEachOther()
    {
        var (back, middle, corner) = (
            new Probe(10, 10) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch },
            new Probe(40, 20),
            new Probe(5, 5) { HorizontalAlignment = HorizontalAlignment.End, VerticalAlignment = VerticalAlignment.Bottom });
        using var app = Show(new ZStack(back, middle, corner) { Padding = new InsetsF64(2) });
        Assert.AreEqual(new SizeF64(44, 24), app.Window.Content!.Size);
        Assert.AreEqual(RectF64.FromSize(2, 2, 40, 20), GetBounds(back));
        Assert.AreEqual(RectF64.FromSize(37, 17, 5, 5), GetBounds(corner));
    }

    [TestMethod]
    public void IsVisible_TakesNoRoomAndNoSpacing()
    {
        var (first, second, third) = (new Probe(10, 10), new Probe(50, 10) { Margin = new InsetsF64(3) }, new Probe(10, 10));
        using var app = Show(new HStack(first, second, third) { Spacing = 5 });
        second.IsVisible = false;
        app.Turn();
        Assert.AreEqual(15, third.Position.X);
        Assert.AreEqual(25, app.Window.Content!.Size.Width);
        second.Take();
        second.Wanted = new SizeF64(60, 60);
        app.Turn();
        Assert.AreEqual((0, 0, 0), second.Take(), "What is not there does nothing.");
        second.IsVisible = true;
        app.Turn();
        Assert.AreEqual(new SizeF64(60, 60), second.Size);
        Assert.AreEqual(86, third.Position.X);
    }

    [TestMethod]
    public void HiddenFromTheStart_IsNeverMeasured()
    {
        var probe = new Probe(10, 10);
        var hidden = new VStack(probe) { IsVisible = false };
        using var app = Show(new VStack(new Probe(5, 5), hidden));
        Assert.AreEqual((0, 0, 0), probe.Take());
        hidden.IsVisible = true;
        app.Turn();
        Assert.AreEqual((1, 1, 1), probe.Take());
        Assert.AreEqual(new SizeF64(10, 10), probe.Size);
    }

    [TestMethod]
    public void HiddenGroup_IsNotDrawn()
    {
        var hidden = new VStack([.. Enumerable.Range(0, 40).Select(static _ => new Probe(10, 1))]);
        using var app = Show(new VStack(hidden, new Probe(1, 1)));
        Assert.IsTrue(hidden.StartsGroup);
        hidden.IsVisible = false;
        app.Turn();
        using var fresh = Restart(app, new VStack(new Probe(1, 1)), out var picture);
        Assert.IsTrue(fresh.Capture().Pixels.SequenceEqual(picture.Pixels));
    }

    [TestMethod]
    public void Hidden_LosesTheKeyboardThePointerAndItsNode()
    {
        var button = new Button("Go");
        var plate = new Plate(button);
        using var app = Show(plate);
        Assert.IsTrue(button.Focus());
        var center = app.Find(Role.Button).Bounds.Center;
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left });
        Assert.IsTrue(button.IsPressed);
        plate.IsVisible = false;
        app.Turn();
        Assert.IsFalse(button.IsPressed);
        Assert.IsFalse(button.IsHovered);
        Assert.IsNull(app.Window.FocusedVisual);
        Assert.IsFalse(button.Focus());
        app.PressKey(Key.Tab);
        Assert.IsNull(app.Window.FocusedVisual);
        Assert.ThrowsExactly<TestFailedException>(() => app.Find(Role.Button));
    }

    [TestMethod]
    public void ClipToBounds_CutsOffThePictureAndThePointer()
    {
        var button = new Button("Go") { Margin = new InsetsF64(0, 20, 0, 0), MinWidth = 80, MinHeight = 40 };
        var clip = new ZStack(button) { Width = 50, Height = 40, ClipToBounds = true };
        using var app = Show(clip);
        app.MovePointer(new PointF64(20, 30));
        Assert.IsTrue(button.IsHovered);
        app.MovePointer(new PointF64(20, 50));
        Assert.IsFalse(button.IsHovered, "Below the edge.");
        app.MovePointer(new PointF64(60, 30));
        Assert.IsFalse(button.IsHovered, "Right of the edge.");

        var picture = app.Capture();
        var pixel = picture.Pixels.Length / (200 * 100);
        var plate = picture.GetRow(99)[..pixel].ToArray();
        Assert.IsFalse(picture.GetRow(30).Slice(30 * pixel, pixel).SequenceEqual(plate));
        Assert.IsTrue(picture.GetRow(50).Slice(30 * pixel, pixel).SequenceEqual(plate));
        Assert.IsTrue(picture.GetRow(30).Slice(60 * pixel, pixel).SequenceEqual(plate));

        clip.ClipToBounds = false;
        app.Turn();
        app.MovePointer(new PointF64(60, 30));
        Assert.IsTrue(button.IsHovered);
    }

    [TestMethod]
    public void Clips_CutOffGroupsAndOtherClips()
    {
        var inner = new ZStack([.. Enumerable.Range(0, 30).Select(static _ => new Probe(100, 100))]) { ClipToBounds = true, Width = 60, Height = 60, Margin = new InsetsF64(20, 20, 0, 0) };
        using var app = Show(new ZStack(inner) { ClipToBounds = true, Width = 50, Height = 50 });
        Assert.IsTrue(inner.StartsGroup);
        var picture = app.Capture();
        var pixel = picture.Pixels.Length / (200 * 100);
        var painted = Enumerable.Range(0, 100).Where(y => !picture.GetRow(y).Slice(30 * pixel, pixel).SequenceEqual(picture.GetRow(y)[..pixel])).ToArray();
        Assert.AreEqual((20, 49, 30), (painted[0], painted[^1], painted.Length));
    }

    /// <summary>A panel that asks twice must hear of a value that was read for one of its questions only.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ValueForOneQuestionOnly_ReachesThePanel(bool isForFirst)
    {
        var child = new TwoAnswers();
        var panel = new AsksTwice(child);
        using var app = Show(panel);
        Assert.AreEqual(new SizeF64(10, 10), panel.Size);
        if (isForFirst)
        {
            child.Wide = 30;
        }
        else
        {
            child.Narrow = 30;
        }

        app.Turn();
        Assert.AreEqual(isForFirst ? new SizeF64(30, 10) : new SizeF64(10, 30), panel.Size);
    }

    /// <summary>The answer for a kind of text can be there from before. The text must not keep the lines of the other kind.</summary>
    [TestMethod]
    public void TextKindThatComesBack_IsDrawnAgain()
    {
        var stack = new VStack(new Button("words"));
        using var app = Show(stack);
        var before = app.Capture();
        stack.Use(new DraftSkin());
        app.Turn();
        Assert.IsFalse(app.Capture().Pixels.SequenceEqual(before.Pixels));
        stack.Use(new Skin());
        app.Turn();
        app.FinishMotion();
        Assert.IsTrue(app.Capture().Pixels.SequenceEqual(before.Pixels));
    }

    [TestMethod]
    public void Resizing_AsksOnlyThoseForWhomItCounts()
    {
        var (probe, text) = (new Probe(10, 10), new TextBlock("some words"));
        using var app = Show(new VStack(probe, text));
        probe.Take();
        for (var width = 300; width > 150; width -= 7)
        {
            app.Resize(new SizeF64(width, 100));
        }

        Assert.IsTrue(probe.Take().Measured <= 1, "An answer that fits is right for less room.");
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void SharingRoom_AllocatesNothing()
    {
        var probe = new Probe(10, 10) { Grow = 1 };
        using var app = Show(new VStack(new HStack(probe, new TextBlock("A text that is too long for this narrow place"), new Button("Go")) { Spacing = 3 }) { ClipToBounds = true });
        var height = 10;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            probe.Wanted = new SizeF64(10, ++height);
            app.Turn();
        }));
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 200, Height = 100, Content = content });

    private static TestApplication Restart(TestApplication app, Visual content, out Bitmap picture)
    {
        picture = app.Capture();
        app.Dispose();
        return Show(content);
    }

    private static RectF64 GetBounds(Visual visual) => visual.Bounds.Offset(new SizeF64(visual.GetPositionInWindow().X, visual.GetPositionInWindow().Y));

    private sealed partial class TwoAnswers : Visual
    {
        [Bindable]
        public partial double Wide { get; set; } = 10;

        [Bindable]
        public partial double Narrow { get; set; } = 10;

        protected override SizeHints OnMeasure(MeasureContext context)
            => new(double.IsPositiveInfinity(context.Constraints.MaxWidth) ? new SizeF64(Wide, 5) : new SizeF64(5, Narrow));
    }

    private sealed class AsksTwice(Visual child) : Panel(child)
    {
        protected override SizeHints OnMeasure(MeasureContext context)
        {
            var wide = context.Measure(Children[0], LayoutConstraints.Unbounded);
            var narrow = context.Measure(Children[0], new LayoutConstraints(7, 1000));
            return new SizeHints(new SizeF64(wide.Natural.Width, narrow.Natural.Height));
        }
    }
}
