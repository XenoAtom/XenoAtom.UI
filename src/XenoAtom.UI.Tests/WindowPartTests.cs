// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Tests;

/// <summary>What a window system learns of a title bar that the application draws.</summary>
[TestClass]
public sealed class WindowPartTests
{
    [TestMethod]
    [DataRow(WindowFrameKind.System)]
    [DataRow(WindowFrameKind.Content)]
    public void Title_IsAPart_AndAButtonInItIsNot(WindowFrameKind kind)
    {
        var button = new Button("Menu");
        var window = new Window("Test") { Width = 300, Height = 200, FrameKind = kind, Content = new VStack(new Title(button), new Button("Below")) { HorizontalAlignment = HorizontalAlignment.Stretch } };
        using var test = HostingTests.Start(new ScriptedPlatform(), window);
        test.Turn();
        Assert.AreEqual(kind, test.Window.Request.Frame);
        if (kind == WindowFrameKind.System)
        {
            Assert.IsEmpty(test.Window.Parts);
            return;
        }

        var bounds = new RectF64(button.GetPositionInWindow(), button.Size);
        CollectionAssert.AreEqual(
            new[] { new WindowPartArea(RectF64.FromSize(0, 0, 300, 30), WindowPart.Title), new WindowPartArea(bounds, WindowPart.Content) },
            test.Window.Parts);
    }

    [TestMethod]
    public void Parts_AreThoseOfTheFrameThatIsHandedOver()
    {
        // The title and the button have effects, so each is in a group with a place of its own.
        var isLow = new State<bool>(false);
        var button = new Button("Menu").Opacity(.9);
        var title = new Title(button).Animate(Motion.Eighth).Margin(() => new InsetsF64(0, isLow.Value ? 100 : 0, 0, 0));
        var window = new Window("Test") { Width = 300, Height = 200, FrameKind = WindowFrameKind.Content, Content = new VStack(title) { HorizontalAlignment = HorizontalAlignment.Stretch } };
        var time = new ManualTime();
        using var test = new ScriptedRun(new ScriptedPlatform(), window, time);
        test.Turn();
        Assert.HasCount(1, test.Window.Frames);
        var place = new RectF64(button.GetPositionInWindow(), button.Size);
        CollectionAssert.AreEqual(
            new[] { new WindowPartArea(RectF64.FromSize(0, 0, 300, 30), WindowPart.Title), new WindowPartArea(place, WindowPart.Content) },
            test.Window.Parts);

        var number = window.View!.Scenes.Shown.HitTest(new PointF64(2, 2));
        isLow.Value = true;
        test.Turn();
        var last = 0.0;
        for (var i = 1; test.Window.IsFrameWanted && i < 200; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(8));
            test.Window.TellFrame(time.GetTimestamp() / (double)TimeSpan.TicksPerMillisecond);
            test.Turn();

            // The view knows the places of the frame that was shown now, which are the ones that the parts must have.
            var shown = window.View.Scenes.Shown;
            var (titlePart, buttonPart) = (test.Window.Parts[0].Bounds, test.Window.Parts[1].Bounds);
            Assert.IsGreaterThanOrEqualTo(last, titlePart.Top);
            Assert.AreEqual(place.Top, buttonPart.Top - titlePart.Top, .001);
            Assert.AreEqual(number, shown.HitTest(new PointF64(2, titlePart.Top + .5)));
            Assert.AreNotEqual(number, shown.HitTest(new PointF64(2, titlePart.Top - .5)));
            last = titlePart.Top;
        }

        Assert.AreEqual(100, last);
    }

    [TestMethod]
    public void Dialog_LeavesTheTitleFree_ExceptWhereItsContentIs()
    {
        var window = new Window("Test") { Width = 300, Height = 200, FrameKind = WindowFrameKind.Content, Content = new VStack(new Title(new Probe(1, 1))) { HorizontalAlignment = HorizontalAlignment.Stretch } };
        using var test = HostingTests.Start(new ScriptedPlatform(), window);
        test.Turn();
        var layer = new Layer { Content = new Button("OK"), IsModal = true };
        layer.Open(window);
        test.Turn();
        Assert.HasCount(1, test.Window.Parts);
        layer.Close();
        new Layer { Content = new Button("Item") { Height = 190 }, IsDismissedOutside = true }.Open(window);
        test.Turn();
        Assert.AreEqual(WindowPart.Content, test.Window.Parts[^1].Part);
    }

    [TestMethod]
    public void SystemButtons_ComeWithTheSize()
    {
        var window = new Window("Test") { FrameKind = WindowFrameKind.Content };
        using var test = HostingTests.Start(new ScriptedPlatform(), window);
        test.Turn();
        Assert.AreEqual(default, window.SystemButtons);
        var place = RectF64.FromSize(0, 0, 70, 28);
        test.Window.Sink.Resized(test.Window.Metrics!.Value with { SystemButtons = place });
        test.Turn();
        Assert.AreEqual(place, window.SystemButtons);
        Assert.ThrowsExactly<InvalidOperationException>(() => window.FrameKind = WindowFrameKind.System);
    }

    private sealed class Title : Visual
    {
        public Title(Visual content)
        {
            (Height, HorizontalAlignment) = (30, HorizontalAlignment.Stretch);
            AddChild(content);
        }

        protected internal override bool IsPointerTarget => true;

        protected internal override WindowPart? WindowPart => Hosting.WindowPart.Title;

        protected override void OnArrange(ArrangeContext context)
        {
            foreach (var child in Children)
            {
                context.Arrange(child, context.Bounds.Deflate(new InsetsF64(40, 4, 0, 4)));
            }
        }
    }
}
