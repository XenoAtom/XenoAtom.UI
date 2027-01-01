// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The scroll bar of a long list goes much further in one frame than the list has rows.</summary>
[TestClass]
public sealed class ListDragTests
{
    [TestMethod]
    [DataRow(100, 1)]
    [DataRow(100, 1.5)]
    [DataRow(-60, 1)]
    public void BusyApp_ShowsTheLastRows_AndTheThumbFollowsTheHand(double way, double scale)
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 100_000)), item => item) { ItemContent = (item, _) => new TextBlock(item.ToString()), Name = "Numbers", RowHeight = 24 };
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 240, Content = list }, new TestOptions { Threads = TestThreads.Two, Scale = scale });
        using var listening = app.Inspector.Frames.Listen();
        list.ScrollTo(50_000, Motion.None);
        app.FinishMotion();
        app.Turn();

        var bar = list.ScrollPart.VerticalBar!;
        var origin = bar.GetPositionInWindow();

        // The property has the thumb at the start of its way.
        var part = list.ScrollPart.Offset.Y / list.ScrollPart.MaxOffset.Y;
        var from = new PointF64(origin.X + (bar.Size.Width / 2), origin.Y + bar.Thumb.Top + (bar.Thumb.Height / 2) + (part * (bar.Size.Height - bar.Thumb.Height - (2 * bar.Thumb.Top))));
        var to = new PointF64(from.X, from.Y + way);
        var before = list.ScrollPart.Offset.Y;
        app.Run(() =>
        {
            // The app is busy as long as this runs, so only the window thread knows of the hand.
            Send(InputEventKind.PointerPressed, from);
            Send(InputEventKind.PointerMoved, to);
            Assert.IsTrue(app.Platform.CanLook(TimeSpan.FromSeconds(30)));
            AssertIsFull();
            Assert.AreEqual(bar.Number, Hit(to));
            Assert.IsGreaterThan(0, app.Inspector.Frames.GetStatistics(app.Window, TimeSpan.FromMinutes(1)).FramesWithoutRows);
        });

        // As soon as the app has time, the list is where the hand is.
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsGreaterThan(100_000, Math.Abs(list.ScrollPart.Offset.Y - before));
        app.Run(AssertIsFull);
        var row = list.Rows.Find(list.Rows.FindIndex(list.ScrollPart.Offset.Y))!;
        Assert.AreEqual(0, row.GetPositionInWindow().Y - list.ScrollPart.GetPositionInWindow().Y, 24.1);

        int Hit(PointF64 place)
        {
            var number = 0;
            using var isDone = new ManualResetEventSlim();
            app.Platform.Do(() =>
            {
                number = app.Window.View!.Scenes.Shown.HitTest(place, isFinger: false, out _);
                isDone.Set();
            });
            Assert.IsTrue(isDone.Wait(TimeSpan.FromSeconds(30)));
            return number;
        }

        void AssertIsFull()
        {
            var place = list.ScrollPart.GetPositionInWindow();
            for (var y = place.Y + 1; y < place.Y + list.ScrollPart.Size.Height - 1; y += 4)
            {
                var hit = Hit(new PointF64(place.X + 20, y));
                Assert.IsTrue(list.Rows.Rows.ToArray().Any(row => row.Number == hit), $"No row at {y}: {hit}");
            }
        }

        void Send(InputEventKind kind, PointF64 place) => app.Platform.Send(app.Platform.Windows[0], new InputEvent
        {
            Kind = kind,
            Position = place,
            Button = kind == InputEventKind.PointerPressed ? PointerButton.Left : PointerButton.None,
        });
    }
}
