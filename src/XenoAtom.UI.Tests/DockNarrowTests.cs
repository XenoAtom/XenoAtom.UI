// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Panes in so little room that the rows leave out tabs: what a drag shows must not change where the drag would go.</summary>
[TestClass]
public sealed class DockNarrowTests
{
    private static readonly DockLayout s_few = new DockLayout(new DockGroup("doc 1", "doc 2")).WithTools(DockSide.Left, DockSplit.Column("files", "far"), 90).WithTools(DockSide.Bottom, new DockGroup("log", "find"), 80);

    private static readonly DockLayout s_many = new DockLayout(DockSplit.Row(new DockGroup("doc 1", "doc 2", "doc 3", "doc 4"), new DockGroup("doc 5", "doc 6")))
        .WithTools(DockSide.Right, new DockGroup("files", "a longer name", "find", "log"), 140);

    // Each row has one tab.
    private static readonly DockLayout s_single = new DockLayout(new DockGroup("doc 1 with a long name")).WithTools(DockSide.Left, DockSplit.Column("files", "a longer name"), 90);

    /// <summary>The only tab gets narrower for the gap, and no list stands for it. This does not move the gap either.</summary>
    [TestMethod]
    [DataRow(200, false, true)]
    [DataRow(210, true, false)]
    [DataRow(240, false, false)]
    [DataRow(300, true, true)]
    public void ADragOverTheOnlyTab_ComesToRest(int width, bool isRightToLeft, bool hasOneWindow)
        => Parallel.ForEach(s_single.Items.Select(item => item.Key.Name).Append(null), name => Assert.IsTrue(DragOverAll(s_single, name, width, 230, isRightToLeft, hasOneWindow), $"{name} has no tab."));

    [TestMethod]
    [DataRow(180, 230, false, false)]
    [DataRow(240, 260, false, true)]
    [DataRow(300, 230, false, false)]
    [DataRow(380, 300, false, true)]
    [DataRow(300, 200, true, false)]
    [DataRow(420, 200, true, true)]
    [DataRow(560, 200, true, false)]
    public void ADragOverEachPlace_ComesToRest(int width, int height, bool hasMany, bool isRightToLeft)
    {
        var layout = hasMany ? s_many : s_few;
        Parallel.ForEach(layout.Items.Select(item => item.Key.Name).Append(null), name => DragOverAll(layout, name, width, height, isRightToLeft, hasOneWindow: false));
    }

    /// <summary>A side whose last tool is at the pointer has no icon any more, and one that gets its first tool has one.</summary>
    [TestMethod]
    [DataRow(DockStripMode.Always, 300, false)]
    [DataRow(DockStripMode.Always, 420, true)]
    [DataRow(DockStripMode.Folded, 300, true)]
    [DataRow(DockStripMode.Folded, 420, false)]
    public void ADragBesideStrips_ComesToRest(DockStripMode strips, int width, bool isRightToLeft)
    {
        var layout = new DockLayout(new DockGroup("doc 1", "doc 2")).WithTools(DockSide.Left, new DockGroup("files"), 90).WithTools(DockSide.Right, new DockGroup("log", "far"), 100).WithTools(DockSide.Bottom, new DockGroup("find"), 80);
        var folded = layout.Fold(DockSide.Right, true);

        // No strip is at the right edge until a tool comes there.
        var open = new DockLayout(new DockGroup("doc 1", "doc 2")).WithTools(DockSide.Left, DockSplit.Column("files", "far"), 90).WithTools(DockSide.Bottom, new DockGroup("log", "find"), 80);
        Parallel.ForEach(
            from start in (DockLayout[])[layout, folded, open, open.Fold(DockSide.Left, true)] from item in start.Items select (start, item.Key.Name),
            drag => DragOverAll(drag.start, drag.Name, width, 230, isRightToLeft, hasOneWindow: false, strips));
    }

    // Without a name it is a whole group. The result is whether there was a tab to take.
    private static bool DragOverAll(DockLayout layout, string? name, int width, int height, bool isRightToLeft, bool hasOneWindow, DockStripMode strips = DockStripMode.Folded)
    {
        DockView dock = null!;
        using var app = new TestApplication(() => new Window("Narrow")
        {
            Width = width,
            Height = height,
            FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Content = dock = new DockView(key => new DockPane(key.Name, () => new VStack(new TextBox(), new Button("More"))) { IsDocument = key.Name.StartsWith("doc", StringComparison.Ordinal) }) { Layout = layout, Strips = strips },
        }, new TestOptions { Features = hasOneWindow ? PlatformFeatures.None : new TestOptions().Features });
        app.Turn();
        if (dock.Find(name ?? "files")?.Tab is not { IsPresent: true, Size.Width: > 0 } tab)
        {
            return false;
        }

        // The free part of a row is behind its last tab.
        var row = tab.View!.TabsPart;
        var start = name is null
            ? row.GetPositionInWindow() + new SizeF64(isRightToLeft ? 2 : row.Size.Width - 2, tab.Size.Height / 2)
            : tab.GetPositionInWindow() + (tab.Size / 2);
        app.MovePointer(start);
        app.PointerDown();
        app.MovePointer(start + new SizeF64(4, 20));
        app.MovePointer(start + new SizeF64(8, 40));
        Assert.IsTrue(dock.Lifted is not null, $"{name ?? "the group"} is not at the pointer.");
        for (var y = 2; y < height; y += y < 40 ? 7 : 11)
        {
            for (var x = 2; x < width; x += 5)
            {
                try
                {
                    app.MovePointer(new PointF64(x, y));
                }
                catch (TestFailedException exception)
                {
                    Assert.Fail($"{name ?? "the group"} at {x}, {y}: {exception.Message}");
                }
            }
        }

        app.PointerUp();
        app.Turn();
        return true;
    }

    [TestMethod]
    public void AFullRow_TakesATabAtTheSamePlace_WhateverItsGapLeavesOut()
    {
        // There is room for both tabs, but not for a third one beside them.
        DockView dock = null!;
        using var app = new TestApplication(() => new Window("Narrow")
        {
            Width = 300,
            Height = 230,
            Content = dock = new DockView(key => new DockPane(key.Name, () => new Button("More"))) { Layout = s_few },
        });
        app.Turn();
        var (first, tab) = (dock.Find("doc 1")!.Tab!, dock.Find("files")!.Tab!);
        var place = new RectF64(first.GetPositionInWindow(), first.Size);
        var start = tab.GetPositionInWindow() + (tab.Size / 2);
        app.MovePointer(start);
        app.PointerDown();
        app.MovePointer(start + new SizeF64(4, 40));

        // The hand holds the tab in its middle, so this says on which side of the other one it is.
        app.MovePointer(place.Center - new SizeF64(place.Width / 4, 0));
        app.PointerUp();
        app.Turn();
        Assert.AreEqual("files", dock.Layout.GroupOf("doc 1")!.Items[0].Key.Name);
    }
}
