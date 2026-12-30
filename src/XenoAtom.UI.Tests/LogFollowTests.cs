// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A log shows its newest line until somebody goes away from it. Everything is there in the next frame.</summary>
[TestClass]
public sealed class LogFollowTests
{
    private const long Least = 256 * 1024;
    private static readonly TimeSpan s_frame = TimeSpan.FromMilliseconds(17);

    [TestMethod]
    public void NewLines_AreSeenInTheNextFrame()
    {
        var view = new LogView(new LogDocument());
        using var app = Show(view);
        Assert.IsTrue(view.IsFollowing);
        for (var i = 0; i < 40; i++)
        {
            LogViewTests.AddLines(view.Document, 1 + (i % 3 * 10));
            app.Advance(s_frame);
            AssertAtEnd(view);
        }
    }

    [TestMethod]
    public void WhoScrollsAway_StaysThere_AndHearsHowManyLinesAreNew()
    {
        var view = Create(100);
        using var app = Show(view);
        Scroll(app, -3);
        Assert.IsFalse(view.IsFollowing);
        Assert.AreEqual(0, view.NewLineCount, "The lines below were seen before.");
        Assert.IsFalse(view.MorePart.IsVisible);
        var (first, top) = GetFirst(view);
        LogViewTests.AddLines(view.Document, 1);
        app.Advance(s_frame);
        Assert.AreEqual("1 new line", app.Find(Role.Button, "1 new line").Name);
        LogViewTests.AddLines(view.Document, 1233);
        app.Advance(s_frame);
        Assert.AreEqual(1234, view.NewLineCount);
        _ = app.Find(Role.Button, string.Create(CultureInfo.CurrentCulture, $"{1234:N0} new lines"));
        Assert.AreEqual((first, top), GetFirst(view), "Nothing moves below the eyes of the user.");

        // Some of them are seen on the way down.
        Scroll(app, 10);
        Assert.IsTrue(view.NewLineCount is < 1234 and > 1200, $"{view.NewLineCount}");
        var count = view.NewLineCount;
        Scroll(app, -10);
        Assert.AreEqual(count, view.NewLineCount, "What was seen is not new again.");
    }

    [TestMethod]
    public void TheBar_GoesToTheEndInTheNextFrame()
    {
        var view = Create(100);
        using var app = Show(view);
        app.Run(() => view.Focus());
        Scroll(app, -20);
        LogViewTests.AddLines(view.Document, 500);
        app.Advance(s_frame);
        var place = app.Find(Role.Button, "500 new lines").Bounds.Center;
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });
        app.Turn();
        AssertAtEnd(view);
        Assert.IsTrue(view.IsFocused, "The bar takes the keyboard from nobody.");

        // It goes on from there.
        LogViewTests.AddLines(view.Document, 5);
        app.Advance(s_frame);
        AssertAtEnd(view);
    }

    [TestMethod]
    public void WhoScrollsToTheEnd_FollowsAgain()
    {
        var view = Create(100);
        using var app = Show(view);
        Scroll(app, -3);
        LogViewTests.AddLines(view.Document, 3);
        app.Advance(s_frame);
        Assert.IsTrue(view.MorePart.IsVisible);
        Scroll(app, 20);
        AssertAtEnd(view);
        LogViewTests.AddLines(view.Document, 50);
        app.Advance(s_frame);
        AssertAtEnd(view);
    }

    [TestMethod]
    public void Keys_LeaveTheEnd_AndComeBack()
    {
        var view = Create(100);
        using var app = Show(view);
        app.Run(() => view.Focus());
        app.PressKey(Key.Up);
        Assert.AreEqual((98, false), (view.CurrentIndex, view.IsFollowing));
        app.PressKey(Key.Down);
        Assert.AreEqual((99, true), (view.CurrentIndex, view.IsFollowing));
        LogViewTests.AddLines(view.Document, 10);
        app.Advance(s_frame);
        Assert.AreEqual(109, view.CurrentIndex, "The current line goes with the end.");
        AssertAtEnd(view);
        app.PressKey(Key.Home);
        app.FinishMotion();
        Assert.AreEqual((0, false, 0.0), (view.CurrentIndex, view.IsFollowing, view.ScrollPart.Offset.Y));
        LogViewTests.AddLines(view.Document, 10);
        app.Advance(s_frame);
        app.PressKey(Key.End);
        app.Turn();
        Assert.AreEqual(119, view.CurrentIndex);
        AssertAtEnd(view);
    }

    [TestMethod]
    public void TheApplication_CanStopAndGoOn()
    {
        var view = Create(100);
        view.IsFollowing = false;
        using var app = Show(view);
        Assert.AreEqual(0, view.ScrollPart.Offset.Y);
        app.Run(() => view.IsFollowing = true);
        app.Turn();
        AssertAtEnd(view);
        app.Run(() => view.IsFollowing = false);
        var offset = view.ScrollPart.Offset;
        LogViewTests.AddLines(view.Document, 7);
        app.Advance(s_frame);
        Assert.AreEqual((offset, 7, false), (view.ScrollPart.Offset, view.NewLineCount, view.IsFollowing));
        app.Run(() => view.GoTo(50));
        app.Turn();
        Assert.IsFalse(view.IsFollowing);
        app.Run(() => view.ScrollTo(106, Motion.None));
        app.Turn();
        AssertAtEnd(view);
    }

    [TestMethod]
    public void AFullLog_LosesItsOldestLines_AndTheUserSeesTheSameOnes()
    {
        var document = new LogDocument { Limit = Least };
        LogViewTests.AddLines(document, 20_000);
        var view = new LogView(document);
        using var app = Show(view);
        AssertAtEnd(view);
        Scroll(app, -10);
        var (first, top) = GetFirst(view);
        for (var i = 0; i < 20; i++)
        {
            LogViewTests.AddLines(document, 10);
            app.Advance(s_frame);
            Assert.AreEqual((first, top), GetFirst(view));
        }

        // When even these have gone, the oldest ones are there.
        LogViewTests.AddLines(document, 20_000);
        app.Advance(s_frame);
        app.Advance(s_frame);
        Assert.IsFalse(view.IsFollowing);
        Assert.AreEqual(document[0].Number, GetFirst(view).Number);
    }

    [TestMethod]
    public void AWheelInAFloodOfLines_IsNotLost()
    {
        // The app is busy while the user scrolls, so only the window thread knows of it, and the next lines are there already.
        var document = new LogDocument { Limit = Least };
        LogViewTests.AddLines(document, 20_000);
        var view = new LogView(document);
        using var app = new TestApplication(() => new Window("Test") { Width = 600, Height = 300, Content = view }, new TestOptions { Threads = TestThreads.Two });
        for (var i = 0; i < 10; i++)
        {
            LogViewTests.AddLines(document, 1667);
            app.Advance(s_frame);
            AssertAtEnd(view);
        }

        app.Run(() =>
        {
            LogViewTests.AddLines(document, 1667);
            app.Platform.Send(app.Platform.Windows[0], new InputEvent
            {
                Kind = InputEventKind.PointerScrolled,
                Position = new PointF64(300, 100),
                Scroll = new ScrollDelta(0, -10) { Source = ScrollSource.Fingers, Phase = ScrollPhase.Touching },
            });
            Assert.IsTrue(app.Platform.CanLook(TimeSpan.FromSeconds(30)));
        });
        for (var i = 0; i < 3; i++)
        {
            LogViewTests.AddLines(document, 100);
            app.Advance(s_frame);
        }

        Assert.IsFalse(view.IsFollowing);
        Assert.IsGreaterThan(200, view.NewLineCount);
    }

    [TestMethod]
    public void AFilter_KeepsTheEnd_AndThePlaceWhereLinesAreMissing()
    {
        var least = new State<LogSeverity>(LogSeverity.Trace);
        var document = new LogDocument { QueueLimit = Least };
        var view = new LogView(document).Filter(() =>
        {
            var severity = least.Value;
            return line => line.Severity >= severity;
        });
        using var app = Show(view);
        app.Run(() =>
        {
            for (var i = 0; i < 20_000; i++)
            {
                document.Add(i % 10 == 0 ? LogSeverity.Error : LogSeverity.Info, LogViewTests.Start, "test", "A line that needs some room, so that not all of them can wait");
            }
        });
        app.Advance(s_frame);
        AssertAtEnd(view);
        Assert.AreEqual(1L, view.GetItem(0).DroppedCount > 0 ? 1 : 0);
        var all = view.ItemCount;
        app.Run(() => least.Value = LogSeverity.Error);
        app.Turn();
        AssertAtEnd(view);
        Assert.IsTrue(view.ItemCount > 10 && view.ItemCount < all / 5, $"{view.ItemCount} of {all}");
        Assert.IsGreaterThan(0, view.GetItem(0).DroppedCount);
        LogViewTests.AddLines(document, 30);
        document.Add(LogSeverity.Critical, "The last one");
        app.Advance(s_frame);
        AssertAtEnd(view);
        Assert.AreEqual("The last one", view.GetItem(view.ItemCount - 1).ToString());
        app.Run(() => view.IsFollowing = false);
        LogViewTests.AddLines(document, 30);
        document.Add(LogSeverity.Critical, "One more");
        app.Advance(s_frame);
        Assert.AreEqual(1, view.NewLineCount, "Only what the filter shows is new.");
        app.Run(() => view.GoTo(0));
        app.Turn();
        StringAssert.EndsWith(app.Find(Role.ListItem, string.Create(CultureInfo.CurrentCulture, $"{document.DroppedCount:N0} lines are missing. They came too fast.")).Name, "too fast.");
    }

    [TestMethod]
    public void AnotherSize_KeepsTheEnd()
    {
        var view = Create(100);
        using var app = Show(view);
        foreach (var height in new[] { 100, 500, 220, 3000, 300 })
        {
            app.Resize(new SizeF64(600, height));
            app.Turn();
            AssertAtEnd(view);
        }

        app.Run(() => view.Wrapping = Drawing.Text.TextWrapping.Wrap);
        view.Document.Add(new string('x', 2000));
        app.Resize(new SizeF64(300, 300));
        app.Advance(s_frame);
        AssertAtEnd(view);
    }

    [TestMethod]
    public void Clear_BeginsAnew()
    {
        var view = Create(100);
        using var app = Show(view);
        Scroll(app, -3);
        view.Document.Clear();
        app.Advance(s_frame);
        Assert.AreEqual((0, 0), (view.ItemCount, view.NewLineCount));
        LogViewTests.AddLines(view.Document, 200);
        app.Advance(s_frame);
        AssertAtEnd(view);
    }

    [TestMethod]
    public void WhileNothingChanges_NothingRuns()
    {
        var view = Create(100);
        using var app = Show(view);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual((0, 0), Count());
        Scroll(app, -3);
        LogViewTests.AddLines(view.Document, 3);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual((0, 0), Count(), "The bar neither moves nor blinks.");

        (int, int) Count()
        {
            var work = app.CountWork(() => app.Advance(TimeSpan.FromSeconds(10)));
            return (work.Frames, work.Measured);
        }
    }

    internal static TestApplication Show(LogView view) => new(() => new Window("Test") { Width = 600, Height = 300, Content = view });

    internal static LogView Create(int count)
    {
        var document = new LogDocument();
        LogViewTests.AddLines(document, count);
        return new LogView(document);
    }

    internal static void Scroll(TestApplication app, double lines)
    {
        app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(300, 100), Scroll = new ScrollDelta(0, lines) });
        app.FinishMotion();
    }

    /// <summary>Gets the number of the first line that is seen, and where it is.</summary>
    private static (long Number, double Top) GetFirst(LogView view)
    {
        var offset = view.ScrollPart.Offset.Y;
        var index = view.Rows.FindIndex(offset);
        return (view.GetItem(index).Number, view.Rows.GetPlace(index).Top - offset);
    }

    private static void AssertAtEnd(LogView view)
    {
        Assert.IsTrue(view.IsFollowing);
        Assert.AreEqual((0, false), (view.NewLineCount, view.MorePart.IsVisible));
        Assert.AreEqual(view.ScrollPart.MaxOffset, view.ScrollPart.Offset);
        var last = view.Rows.Find(view.ItemCount - 1);
        Assert.IsNotNull(last, "The last line has a row.");
        Assert.AreEqual(view.GetItem(view.ItemCount - 1), ((LogRow)last).Line);
        Assert.IsLessThanOrEqualTo(view.Size.Height, last.GetPositionInWindow().Y + last.Size.Height);
    }
}
