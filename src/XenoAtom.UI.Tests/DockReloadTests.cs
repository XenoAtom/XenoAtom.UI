// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The code around a dock changes while the app runs: the panes stay where the user has put them, also those in windows of their own.</summary>
[TestClass]
public sealed class DockReloadTests
{
    private DockView _dock = null!;
    private DockLayout _layout = new DockLayout(new DockGroup("code")).WithTools(DockSide.Left, DockSplit.Column("files", "outline"), 200);

    [TestMethod]
    public void WhatTheUserHasMoved_StaysThere()
    {
        using var app = Start(PlatformFeatures.None);
        app.Run(() => _dock.Layout = _dock.Layout.Move("outline", DockPlace.Edge(DockSide.Right)));
        app.Turn();
        var before = _dock;
        Reload(app);
        Assert.AreNotSame(before, _dock);
        Assert.AreEqual(DockSide.Right, _dock.Layout.SideOf("outline"));

        // The code says something new now, and this comes first.
        _layout = new DockLayout(new DockGroup("code")).WithTools(DockSide.Bottom, new DockGroup("files", "outline"), 150);
        Reload(app);
        Assert.AreEqual(DockSide.Bottom, _dock.Layout.SideOf("outline"));
    }

    [TestMethod]
    public void WhatIsWrittenInAPane_StaysThere()
    {
        using var app = Start(PlatformFeatures.None);
        app.Find(Role.TextBox, "files").Focus();
        app.Type("one");
        Reload(app);
        Assert.AreEqual("one", app.Find(Role.TextBox, "files").Value);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void APaneInAWindow_IsThereOnce(bool hasSeveralWindows)
    {
        using var app = Start(hasSeveralWindows ? new TestOptions().Features : PlatformFeatures.None);
        app.Run(() => _dock.Layout = _dock.Layout.Move("outline", hasSeveralWindows ? DockPlace.Window(new SizeF64(300, 200)) : DockPlace.Floating(RectF64.FromSize(300, 60, 300, 200))));
        app.Turn();
        var count = app.Application.Windows.Count;
        Reload(app);
        Assert.HasCount(count, app.Application.Windows);
        _ = app.Find(Role.TextBox, "outline").Value;
        Assert.HasCount(1, app.FindAll(Role.TextBox, "outline"));
        Assert.IsNotNull(_dock.Layout.WindowOf("outline"));
        Assert.AreSame(_dock.Find("outline")!.Tab!.Window, app.Application.Windows.Single(static window => window.Title == "outline"));

        // It belongs to the new dock: a change of the layout reaches it.
        app.Run(() => _dock.Layout = _dock.Layout.Move("outline", DockPlace.With("files")));
        app.Turn();
        Assert.HasCount(count - 1, app.Application.Windows);
        Assert.HasCount(1, app.FindAll(Role.TextBox, "outline"));
    }

    private TestApplication Start(PlatformFeatures features)
    {
        var app = new TestApplication(
            () => new Window("Main")
            {
                Width = 900, Height = 600,
                Content = _dock = new DockView(static key => new DockPane(key.Name, () => new TextBox { Name = key.Name }) { IsDocument = key.Name == "code" }) { Layout = _layout },
            },
            new TestOptions { Features = features });
        app.Turn();
        app.Activate();
        return app;
    }

    private static void Reload(TestApplication app)
    {
        app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
        app.Turn();
    }
}
