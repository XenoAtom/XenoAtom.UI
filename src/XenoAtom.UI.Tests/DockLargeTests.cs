// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A layout with very many panes settles as fast as a small one: what one pane says of itself does not begin all again for each of them.</summary>
[TestClass]
public sealed class DockLargeTests
{
    private const int Count = 300;

    [TestMethod]
    public void ManyTabsInOneGroup_SettleInOneFrame()
    {
        var notices = new List<string?>();
        using var app = Start(notices, out var dock, out var panes);
        Assert.IsEmpty(notices, string.Join('\n', notices));

        // Only the open pane has a place for its tools, and all of them can change at once.
        var tools = panes.Select(static pane => new Button(pane.Title)).ToArray();
        app.Run(() =>
        {
            for (var i = 0; i < Count; i++)
            {
                panes[i].Tools = tools[i];
            }
        });
        Assert.IsEmpty(notices, string.Join('\n', notices));
        Assert.IsNotNull(tools[0].Window);
        Assert.IsNull(tools[1].Window);

        app.Run(() => dock.Show("pane 1"));
        app.Turn();
        Assert.IsNull(tools[0].Window);
        Assert.IsNotNull(tools[1].Window);
        app.Run(() => panes[1].Tools = null);
        Assert.IsNull(tools[1].Window);
    }

    private static TestApplication Start(List<string?> notices, out DockView dock, out DockPane[] panes)
    {
        var all = panes = [.. Enumerable.Range(0, Count).Select(static i => new DockPane($"pane {i}", static () => new TextBlock("x")) { IsDocument = true })];
        var view = dock = new DockView(key => all[int.Parse(key.Name.AsSpan(5), System.Globalization.CultureInfo.InvariantCulture)])
        {
            Layout = new DockLayout(new DockGroup([.. all.Select(static pane => new DockItem(pane.Title))])),
        };
        var app = new TestApplication(static () => new Window("Large") { Width = 1000, Height = 600 });
        app.Application.Noticed += (message, _) => notices.Add(message);
        app.Run(() => app.Window.Content = view);
        app.Turn();
        return app;
    }
}
