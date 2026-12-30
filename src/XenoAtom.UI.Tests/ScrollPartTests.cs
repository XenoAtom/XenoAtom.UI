// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

/// <summary>A scroll viewer together with a title bar that the application draws.</summary>
[TestClass]
public sealed class ScrollPartTests
{
    [TestMethod]
    public void TitleOverTheBar_StaysTheTitle()
    {
        var viewer = ScrollTests.CreateRows(40);
        (viewer.Height, viewer.HorizontalAlignment) = (200, HorizontalAlignment.Stretch);
        using var test = Start(new ZStack(viewer, new Title { VerticalAlignment = VerticalAlignment.Top }) { HorizontalAlignment = HorizontalAlignment.Stretch });
        CollectionAssert.AreEqual(new[] { new WindowPartArea(RectF64.FromSize(0, 0, 300, 30), WindowPart.Title) }, test.Window.Parts);

        // The thumb begins below the title. The title takes the press there, and the thumb goes nowhere.
        Send(test, InputEventKind.PointerPressed, 10);
        Send(test, InputEventKind.PointerMoved, 60);
        Send(test, InputEventKind.PointerReleased, 60);
        Assert.AreEqual(default, viewer.Offset);

        // Where the title does not cover the thumb, it can be dragged.
        Send(test, InputEventKind.PointerPressed, 35);
        Send(test, InputEventKind.PointerMoved, 60);
        Send(test, InputEventKind.PointerReleased, 60);
        Assert.IsGreaterThan(0, viewer.Offset.Y);
    }

    [TestMethod]
    public void BarOverTheTitle_IsContent()
    {
        var viewer = ScrollTests.CreateRows(40);
        (viewer.Height, viewer.Width, viewer.HorizontalAlignment) = (200, 100, HorizontalAlignment.End);
        using var test = Start(new ZStack(new Title { VerticalAlignment = VerticalAlignment.Top }, viewer) { HorizontalAlignment = HorizontalAlignment.Stretch });
        Assert.AreEqual(new WindowPartArea(RectF64.FromSize(0, 0, 300, 30), WindowPart.Title), test.Window.Parts[0]);
        CollectionAssert.Contains(test.Window.Parts, new WindowPartArea(RectF64.FromSize(200, 0, 100, 200), WindowPart.Content));
        CollectionAssert.Contains(test.Window.Parts, new WindowPartArea(RectF64.FromSize(288, 0, 12, 200), WindowPart.Content));
        Send(test, InputEventKind.PointerPressed, 10);
        Send(test, InputEventKind.PointerMoved, 60);
        Send(test, InputEventKind.PointerReleased, 60);
        Assert.IsGreaterThan(0, viewer.Offset.Y);
    }

    [TestMethod]
    public void TitleInTheContent_ScrollsAway()
    {
        var viewer = new ScrollViewer(new VStack(new Title(), new Probe(50, 600)) { HorizontalAlignment = HorizontalAlignment.Stretch }) { Height = 200 };
        using var test = Start(viewer);
        Assert.AreEqual(RectF64.FromSize(0, 0, 288, 30), test.Window.Parts[0].Bounds);
        viewer.Offset = new PointF64(0, 20);
        ShowFrame(test);
        Assert.AreEqual(RectF64.FromSize(0, 0, 288, 10), test.Window.Parts[0].Bounds, "The part ends at the viewport.");
        viewer.Offset = new PointF64(0, 40);
        ShowFrame(test);
        Assert.IsEmpty(test.Window.Parts);
    }

    private static ScriptedRun Start(Visual content)
    {
        var window = new Window("Test") { Width = 300, Height = 200, FrameKind = WindowFrameKind.Content, Content = content };
        var test = new ScriptedRun(new ScriptedPlatform(), window, new ManualTime());
        ShowFrame(test);
        return test;
    }

    private static void ShowFrame(ScriptedRun test)
    {
        test.Turn();
        for (var i = 0; test.Window.IsFrameWanted && i < 100; i++)
        {
            test.Window.TellFrame(i * 8);
            test.Turn();
        }
    }

    private static void Send(ScriptedRun test, InputEventKind kind, double y)
    {
        test.Window.Sink.Input(new InputEvent { Kind = kind, Position = new PointF64(294, y), Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left });
        ShowFrame(test);
    }

    private sealed class Title : Visual
    {
        public Title() => (Height, HorizontalAlignment) = (30, HorizontalAlignment.Stretch);

        protected internal override bool IsPointerTarget => true;

        protected internal override WindowPart? WindowPart => Hosting.WindowPart.Title;
    }
}
