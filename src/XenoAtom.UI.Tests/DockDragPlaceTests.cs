// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// Where a drag goes depends on where the pointer is and on the layout before the drag, and never on what the drag shows now. Otherwise a preview can move what is below the pointer, which gives
/// another preview, and so on without an end.
/// </summary>
[TestClass]
public sealed class DockDragPlaceTests
{
    // Rows that are full, a tool alone at a side, a side that is folded, and documents beside each other.
    private static readonly DockLayout s_docks = new DockLayout(DockSplit.Row(new DockGroup("doc 1", "doc 2", "doc 3", "doc 4"), new DockGroup("doc 5", "doc 6")))
        .WithTools(DockSide.Left, new DockGroup("files"), 110)
        .WithTools(DockSide.Bottom, new DockGroup("log", "find", "a longer name"), 90);

    [TestMethod]
    [DataRow(420, DockStripMode.Folded, false, false)]
    [DataRow(420, DockStripMode.Always, false, true)]
    [DataRow(560, DockStripMode.Always, true, false)]
    [DataRow(560, DockStripMode.Folded, true, true)]
    [DataRow(800, DockStripMode.Always, false, false)]
    public void TheSamePoint_IsTheSamePlace_WhateverIsShown(int width, DockStripMode strips, bool isRightToLeft, bool hasOneWindow)
    {
        var starts = new List<DockLayout> { s_docks, s_docks.WithTools(DockSide.Right, new DockGroup("outline", "tasks"), 120).Fold(DockSide.Right, true) };
        if (hasOneWindow)
        {
            starts.Add(s_docks.Move("find", DockPlace.Floating(RectF64.FromSize(60, 60, 200, 130))));
        }

        Parallel.ForEach(from start in starts from item in start.Items select (start, item.Key.Name), drag => Jump(drag.start, drag.Name, width, strips, isRightToLeft, hasOneWindow));
    }

    private static void Jump(DockLayout layout, string name, int width, DockStripMode strips, bool isRightToLeft, bool hasOneWindow)
    {
        const int Height = 320;
        using var stage = Open(layout, width, Height, strips, isRightToLeft, hasOneWindow);
        var (app, dock) = (stage.App, stage.Dock);
        if (!stage.Lift(name))
        {
            return;
        }

        var random = new Random(20);
        var points = new List<PointF64>();
        for (var i = 0; i < 60; i++)
        {
            // Half of them are in the upper row, and some at the edges.
            points.Add(new PointF64(random.Next(width), i % 2 == 0 ? random.Next(4, 26) : random.Next(Height)));
        }

        points.AddRange([new(6, 150), new(width - 6, 150), new(width / 2, Height - 4), new(30, 150), new(width - 30, 150)]);
        // What the drag shows after each jump must not change the answer for any of the points.
        var known = new Dictionary<PointF64, DockPlace?>();
        var shown = "the start";
        for (var i = 0; i < 120; i++)
        {
            var point = points[random.Next(points.Count)];
            app.MovePointer(point);
            app.Run(() =>
            {
                if (dock.Drag is not { Ground: { WindowId: null } ground } drag)
                {
                    return;
                }

                foreach (var other in points)
                {
                    var place = ground.Hit(drag, other);
                    if (!known.TryAdd(other, place))
                    {
                        Assert.AreEqual(Describe(known[other]), Describe(place), $"{name} at {other}, while the drag shows {Describe(drag.Place)}. Before that it showed {shown}.");
                    }
                }

                shown = Describe(drag.Place);
            });
        }

        app.PointerUp();
        app.Turn();
    }

    /// <summary>With an icon for each tool, a strip comes with the first tool of a side and goes with the last one. The user sees both before the drop, and nothing moves by it.</summary>
    [TestMethod]
    [DataRow(DockStripMode.Always, false, true)]
    [DataRow(DockStripMode.Always, true, true)]
    [DataRow(DockStripMode.Always, false, false)]
    [DataRow(DockStripMode.Folded, false, true)]
    public void TheDrop_MovesNothingThatWasShown(DockStripMode strips, bool isRightToLeft, bool hasOneWindow)
    {
        PointF64[] ends = [new(6, 200), new(794, 200), new(400, 396), new(400, 4), new(60, 200), new(740, 200), new(300, 180), new(300, 14), new(620, 14), new(480, 120)];
        Parallel.ForEach(from item in s_docks.Items from end in ends select (item.Key.Name, end), drag => Compare(drag.Name, drag.end));

        void Compare(string name, PointF64 end)
        {
            using var stage = Open(s_docks, 800, 400, strips, isRightToLeft, hasOneWindow);
            if (!stage.Lift(name))
            {
                return;
            }

            stage.App.MovePointer(end);
            var shown = GetPlaces(stage.Dock, name);
            stage.App.PointerUp();
            stage.App.Turn();
            Assert.AreEqual(shown, GetPlaces(stage.Dock, name), $"{name} at {end}");
        }

        // The open tab of a row without the pane can be another one than before, so it is the rows that count, and the strips.
        static string GetPlaces(DockView dock, string name)
        {
            var places = dock.Layout.Items.Where(item => item.Key.Name != name).Select(item => (item.Key.Name, Row: dock.Find(item.Key)?.Tab?.View)).Where(item => item.Row is { Window: not null })
                .Select(item => $"{item.Name} {new RectF64(item.Row!.GetPositionInWindow(), item.Row.Size)}");
            return string.Join("; ", places.Concat(dock.Children.ToArray().OfType<DockStrip>().Select(strip => $"strip {strip.GetPositionInWindow()}")));
        }
    }

    /// <summary>The icons of a side are a part of it, so a tool that is dropped on them goes there.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AToolOnAStrip_GoesToItsSide(bool isRightToLeft)
    {
        using var stage = Open(s_docks, 800, 400, DockStripMode.Always, isRightToLeft, hasOneWindow: false);
        var strip = stage.Dock.Children.ToArray().OfType<DockStrip>().Single();
        Assert.IsTrue(stage.Lift("find"));
        stage.App.MovePointer(strip.GetPositionInWindow() + (strip.Size / 2));
        stage.App.PointerUp();
        stage.App.Turn();
        Assert.AreEqual(DockSide.Left, stage.Dock.Layout.SideOf("find"));

        // A document is no tool.
        Assert.IsTrue(stage.Lift("doc 1"));
        stage.App.MovePointer(strip.GetPositionInWindow() + (strip.Size / 2));
        stage.App.PointerUp();
        stage.App.Turn();
        Assert.IsNull(stage.Dock.Layout.SideOf("doc 1"));
    }

    /// <summary>On a Mac the buttons of the window stand before the tabs.</summary>
    [TestMethod]
    public void BehindTheButtonsOfTheSystem_ATabGoesWhereItIsSeen()
    {
        var layout = new DockLayout(new DockGroup("doc 1")).Show("doc 2", DockPlace.Window(new SizeF64(500, 300))).Show("doc 3", DockPlace.With("doc 2"));
        var dock = new DockView(static key => new DockPane(key.Name, () => new Button(key.Name)) { IsDocument = true }) { Layout = layout };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = PlatformFeatures.SeveralWindows | PlatformFeatures.WindowParts | PlatformFeatures.SystemButtons }, new Window("Test") { Width = 800, Height = 400, Content = dock });
        test.Turn();
        var own = test.Platform.Windows[1];
        own.Sink.Resized(own.Metrics!.Value with { SystemButtons = RectF64.FromSize(8, 6, 70, 16) });
        test.Turn();
        var (dragged, first) = (dock.Find("doc 1")!, dock.Find("doc 2")!.Tab!);
        var (ground, left) = ((DockGround)first.View!.Parent!, first.GetPositionInWindow().X);
        Assert.IsGreaterThanOrEqualTo(78, left);

        var tab = dragged.Tab!;
        var drag = new DockDrag(dock, [dragged], tab, new PointF64(tab.Size.Width / 2, 12), default) { Ground = ground, Rows = dock.GetRowPlaces(), WindowSize = new SizeF64(400, 300) };
        Assert.AreEqual(DockPlace.Before("doc 2"), ground.Hit(drag, new PointF64(left + (first.Size.Width / 2) - 5, 12)));
        Assert.AreEqual(DockPlace.Before("doc 3"), ground.Hit(drag, new PointF64(left + (first.Size.Width / 2) + 5, 12)));
    }

    private static Stage Open(DockLayout layout, int width, int height, DockStripMode strips, bool isRightToLeft, bool hasOneWindow)
    {
        DockView dock = null!;
        var app = new TestApplication(() => new Window("Places")
        {
            Width = width,
            Height = height,
            FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Content = dock = new DockView(key => new DockPane(key.Name, () => new Button("More")) { IsDocument = key.Name.StartsWith("doc", StringComparison.Ordinal) }) { Layout = layout, Strips = strips },
        }, new TestOptions { Features = hasOneWindow ? PlatformFeatures.None : new TestOptions().Features });
        app.Turn();
        return new Stage(app, dock);
    }

    private static string Describe(DockPlace? place) => place is { } there ? FormattableString.Invariant($"{there.Kind} {there.Key.Name} {there.Side} {there.Length} {there.Size}") : "back";

    private sealed record Stage(TestApplication App, DockView Dock) : IDisposable
    {
        public void Dispose() => App.Dispose();

        /// <summary>Takes a pane to the pointer.</summary>
        /// <returns>Whether it has a tab that is seen.</returns>
        public bool Lift(string name)
        {
            if (Dock.Find(name)?.Tab is not { IsPresent: true, Size.Width: > 0 } tab)
            {
                return false;
            }

            var start = tab.GetPositionInWindow() + (tab.Size / 2);
            App.MovePointer(start);
            App.PointerDown();
            App.MovePointer(start + new SizeF64(4, 20));
            App.MovePointer(start + new SizeF64(8, 40));
            Assert.IsTrue(Dock.Lifted is not null, $"{name} is not at the pointer.");
            return true;
        }
    }
}
