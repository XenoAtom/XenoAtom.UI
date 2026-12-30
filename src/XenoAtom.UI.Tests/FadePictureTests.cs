// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Into how many pictures the controls with a state cut the group around them, and how much memory they keep.</summary>
[TestClass]
public sealed class FadePictureTests
{
    private const int Kilobyte = 1024;

    // During a fade the shadow around a control is there twice, so it changes too.
    private const int Shadow = 24;

    [TestMethod]
    public void OnlyTheControlThatFades_GetsAPictureOfItsOwn()
    {
        var buttons = CreateButtons(60);
        using var app = Show(buttons);
        var before = Count(app);
        app.MovePointer(GetMiddle(buttons[20]));
        Assert.IsLessThanOrEqualTo(before + 2, Count(app), "The one with the pointer.");
        app.MovePointer(GetMiddle(buttons[30]));
        Assert.IsLessThanOrEqualTo(before + 6, Count(app), "One with the pointer and one that fades, with its old look.");
        app.LeavePointer();
        app.FinishMotion();
        Assert.IsLessThanOrEqualTo(before + 6, Count(app), "Nothing has a state any more.");
        buttons[0].Content = new TextBlock("Other");
        app.Turn();
        Assert.AreEqual(before, Count(app), "The next recording puts all together again.");
    }

    [TestMethod]
    public void RoundOverManyButtons_KeepsLittleMemory()
    {
        var buttons = CreateButtons(200);
        using var app = Show(buttons);
        var pool = app.Window.Segments;
        PressAll(app, buttons, TimeSpan.FromMilliseconds(300));
        Assert.IsLessThan(500 * Kilobyte, pool.UsedSize + pool.FreeSize);
        PressAll(app, buttons, TimeSpan.FromMilliseconds(300));
        Assert.IsLessThan(500 * Kilobyte, pool.UsedSize + pool.FreeSize);
    }

    [TestMethod]
    public void PicturesWithoutAChange_AreSharedWithTheLastScene()
    {
        var buttons = CreateButtons(200);
        using var app = Show(buttons);
        for (var i = 100; i < 110; i++)
        {
            var before = GetPictures(app);
            app.MovePointer(GetMiddle(buttons[i]));
            app.FinishMotion();
            var after = GetPictures(app);
            Assert.IsGreaterThanOrEqualTo(3, after.Intersect(before).Count(), $"{i}: {before.Length} pictures, then {after.Length}. A cut comes after each 32 visuals.");
        }

        // Another place in the group is no change of the picture before it.
        var last = GetPictures(app);
        buttons[199].Content = new TextBlock("Other");
        app.Turn();
        Assert.IsTrue(last.Contains(GetPictures(app)[0]));

        static Segment[] GetPictures(TestApplication app)
        {
            var nodes = app.Window.View!.Scenes.Front.Nodes;
            var pictures = new Segment[nodes.Length];
            for (var i = 0; i < pictures.Length; i++)
            {
                pictures[i] = nodes[i].Segment;
            }

            return pictures;
        }
    }

    [TestMethod]
    public void AllFadeAtOnce_AndTheMemoryIsGivenBack()
    {
        var buttons = CreateButtons(200);
        using var app = Show(buttons);
        var pool = app.Window.Segments;
        PressAll(app, buttons, TimeSpan.Zero);
        var peak = pool.UsedSize + pool.FreeSize;
        Assert.IsLessThan(5000 * Kilobyte, peak);
        app.LeavePointer();
        app.FinishMotion();
        for (var i = 0; i < 130; i++)
        {
            app.MovePointer(GetMiddle(buttons[i]));
            app.FinishMotion();
        }

        Assert.IsLessThan(peak / 2, pool.UsedSize + pool.FreeSize);
    }

    [TestMethod]
    public void NestedControls_FadeAlone()
    {
        var inner = new Button("Inner") { Kind = ButtonKind.Primary };
        var outer = new Button(new HStack(new TextBlock("Outer"), inner).Spacing(20)) { Height = 60, Width = 200 };
        using var app = Show([outer]);
        var rest = app.Capture();
        app.MovePointer(new PointF64(4, 4));
        var hovered = app.Capture();
        app.MovePointer(GetMiddle(inner));
        Assert.IsFalse(BitmapComparison.Compare(hovered, app.Capture()).IsEqual);
        Assert.IsFalse(BitmapComparison.Compare(rest, hovered).IsEqual);

        // The inner one fades, and the outer one keeps its state.
        app.MovePointer(new PointF64(4, 4));
        app.Advance(TimeSpan.FromMilliseconds(40));
        var changed = BitmapComparison.Compare(hovered, app.Capture()).Bounds;
        var place = inner.GetPositionInWindow();
        Assert.IsTrue(changed.Width > 0 && changed.Left >= place.X - Shadow && changed.Right <= place.X + inner.Size.Width + Shadow, $"{changed} {place}");
        app.FinishMotion();
        Assert.IsTrue(BitmapComparison.Compare(hovered, app.Capture()).IsEqual);

        // The outer one fades with the inner one in it.
        app.LeavePointer();
        app.Advance(TimeSpan.FromMilliseconds(40));
        Assert.IsFalse(BitmapComparison.Compare(rest, app.Capture()).IsEqual);
        app.FinishMotion();
        Assert.IsTrue(BitmapComparison.Compare(rest, app.Capture()).IsEqual);
    }

    [TestMethod]
    public void OneFadeEndsInTheFrameInWhichAnotherStarts()
    {
        var buttons = CreateButtons(3);
        using var app = Show(buttons);
        var rest = app.Capture();
        app.MovePointer(GetMiddle(buttons[0]));
        app.MovePointer(GetMiddle(buttons[1]));
        app.Advance(TimeSpan.FromSeconds(1));
        var second = BitmapComparison.Compare(rest, app.Capture()).Bounds;
        app.MovePointer(GetMiddle(buttons[2]));
        app.Advance(TimeSpan.FromMilliseconds(40));
        var changed = BitmapComparison.Compare(rest, app.Capture()).Bounds;
        Assert.IsTrue(changed.Left >= second.Left - 4, $"{changed} {second}, the first one is as before.");
        Assert.IsTrue(changed.Right > second.Right);
        app.LeavePointer();
        app.FinishMotion();
        Assert.IsTrue(BitmapComparison.Compare(rest, app.Capture()).IsEqual);
    }

    [TestMethod]
    public void ControlThatLeavesWhileItFades_LeavesNothingBehind()
    {
        var (expected, count) = (default(Bitmap), 0);
        using (var other = Show(CreateButtons(2)))
        {
            (expected, count) = (other.Capture(), Count(other));
        }

        var buttons = CreateButtons(3);
        var panel = new WrapStack([.. buttons]);
        using var app = Show(panel);
        app.MovePointer(GetMiddle(buttons[2]));
        app.LeavePointer();
        app.Advance(TimeSpan.FromMilliseconds(40));
        panel.Remove(buttons[2]);
        app.Turn();
        Assert.IsTrue(BitmapComparison.Compare(expected, app.Capture()).IsEqual);
        app.FinishMotion();
        Assert.IsTrue(BitmapComparison.Compare(expected, app.Capture()).IsEqual);
        Assert.AreEqual(count, Count(app));
    }

    [TestMethod]
    [DoNotParallelize] // It counts allocations.
    public void PointerOverManyButtons_AllocatesNothing()
    {
        var buttons = CreateButtons(100);
        using var app = Show(buttons);
        var places = buttons.Select(GetMiddle).ToArray();
        Assert.AreEqual(0, app.Allocations(() =>
        {
            foreach (var place in places)
            {
                app.MovePointer(place);
                app.Advance(TimeSpan.FromMilliseconds(30));
            }
        }));
    }

    [TestMethod]
    public void SmallPicture_DoesNotKeepALargeRecorder()
    {
        var pool = new SegmentPool();
        var large = pool.Rent();
        Fill(large, 2000);
        Assert.AreSame(large, pool.Fit(large));
        var size = pool.UsedSize;
        large.Release();
        Assert.AreEqual(0, pool.UsedSize);
        SegmentPoolTests.EndScenes(pool);
        Assert.AreEqual(0, pool.FreeSize, "Nothing else is in use, and nothing was in the last scenes.");

        var other = pool.Rent();
        Fill(other, 2000);
        other = pool.Fit(other);
        var second = pool.Rent();
        Fill(second, 2000);
        second = pool.Fit(second);
        second.Release();
        Assert.AreEqual(size, pool.FreeSize, "It can be needed again.");
        var small = pool.Rent();
        Assert.AreSame(second, small, "What is recorded goes into the largest one.");
        Fill(small, 3);
        var bounds = small.GetBounds();
        small = pool.Fit(small);
        Assert.AreNotSame(second, small);
        Assert.AreEqual(bounds, small.GetBounds());
        Assert.AreEqual(3, small.Areas.Count);
        Assert.AreEqual(size, pool.FreeSize);
        Assert.IsLessThan(size + (8 * Kilobyte), pool.UsedSize);
        small.Release();
        other.Release();
        Assert.AreEqual(0, pool.UsedSize);
        SegmentPoolTests.EndScenes(pool);
        Assert.IsLessThanOrEqualTo(64 * Kilobyte, pool.FreeSize);

        static void Fill(Segment segment, int count)
        {
            for (var i = 0; i < count; i++)
            {
                segment.Recorder.FillRect(RectF64.FromSize(i, 0, 1, 1), Colors.Black);
                segment.Areas.Add(new PointerArea(RectF64.FromSize(i, 0, 1, 1), i + 1));
            }
        }
    }

    private static Button[] CreateButtons(int count) => [.. Enumerable.Range(0, count).Select(static _ => new Button("Stop"))];

    private static TestApplication Show(Visual[] visuals) => Show(new WrapStack([.. visuals]));

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 1200, Height = 900, Content = content }.WithAnimatedControls(), scale: 1);

    private static int Count(TestApplication app) => app.Window.View!.Scenes.Front.Nodes.Length;

    private static PointF64 GetMiddle(Visual visual) => visual.GetPositionInWindow() + (visual.Size * .5);

    private static void PressAll(TestApplication app, Button[] buttons, TimeSpan pause)
    {
        foreach (var button in buttons)
        {
            var place = GetMiddle(button);
            app.MovePointer(place);
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left });
            app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });
            if (pause > TimeSpan.Zero)
            {
                app.Advance(pause);
            }
        }
    }
}
