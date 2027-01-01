// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a list tells about its frames and its work.</summary>
[TestClass]
public sealed class ListFrameTests
{
    [TestMethod]
    [DataRow(1, false)]
    [DataRow(50, true)]
    public void FramesWithoutRows_AreThoseBeyondTheRowsThatAreThere(double lines, bool isExpected)
    {
        var list = Create(1000);
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 150, Content = list }, new TestOptions { Threads = TestThreads.Two });
        var frames = app.Inspector.Frames;
        using var listening = frames.Listen();
        app.Turn();
        app.Run(() =>
        {
            // The app is busy as long as this runs, so only the window thread knows of the scroll.
            app.Platform.Send(app.Platform.Windows[0], new InputEvent
            {
                Kind = InputEventKind.PointerScrolled,
                Position = new PointF64(20, 10),
                Scroll = new ScrollDelta(0, lines) { Source = ScrollSource.Fingers, Phase = ScrollPhase.Touching },
            });
            Assert.IsTrue(app.Platform.CanLook(TimeSpan.FromSeconds(30)));
            Assert.AreEqual(isExpected, GetCount() > 0);
        });

        // As soon as the app has time, there is nothing empty any more.
        app.Turn();
        var count = GetCount();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(count, GetCount());
        Assert.IsNotNull(list.Rows.Find(list.Rows.FindIndex(list.ScrollPart.Offset.Y)));
        Assert.IsGreaterThan(0, list.ScrollPart.Offset.Y);

        int GetCount() => frames.GetStatistics(app.Window, TimeSpan.FromMinutes(1)).FramesWithoutRows;
    }

    [TestMethod]
    [DataRow(1_000)]
    [DataRow(1_000_000)]
    public void Work_IsTheSameForEachNumberOfItems(int count)
    {
        var items = new BindableList<int>(Enumerable.Range(0, count));
        var list = Create(items);
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 150, Content = list });
        list.ScrollTo(count / 2, Motion.None);
        app.FinishMotion();

        // Above what is seen: no row gets another item.
        var above = app.CountWork(() => items.Insert(0, -1));
        Assert.AreEqual((2, 8, 3), (above.Rounds, above.Measured, above.RecordedGroups));
        var inView = app.CountWork(() => items.Insert(list.Rows.Rows[6].Bind.Index.Peek(), -1));
        Assert.AreEqual((1, 6, 3), (inView.Rounds, inView.Measured, inView.RecordedGroups));
        var work = app.CountWork(() => items[list.Rows.Rows[6].Bind.Index.Peek()] = -2);
        Assert.AreEqual(1, work.Rounds);
        Assert.IsLessThanOrEqualTo(4, work.Measured);
    }

    [TestMethod]
    public void Inspector_FindsNoRowOutsideOfTheView()
    {
        var list = Create(1000);
        list.Height = 100;
        list.VerticalAlignment = VerticalAlignment.Top;
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 300, Content = list });

        // The rows go on behind the end of the list, where nobody can see them.
        Assert.IsGreaterThan(110, list.Rows.Rows[^1].GetPositionInWindow().Y);
        Assert.IsTrue(IsInRow(90));
        Assert.IsFalse(IsInRow(110));

        bool IsInRow(double y)
        {
            var visual = SnapshotBuilder.FindVisual(app.Window, new PointF64(20, y));
            while (visual is not (null or ItemRow))
            {
                visual = visual.Parent;
            }

            return visual is not null;
        }
    }

    private static ListView<int, int> Create(int count) => Create(new BindableList<int>(Enumerable.Range(0, count)));

    private static ListView<int, int> Create(BindableList<int> items) => new(items, static number => number) { ItemContent = static (number, _) => new TextBlock(() => $"{number.Value}"), RowHeight = 28 };
}
