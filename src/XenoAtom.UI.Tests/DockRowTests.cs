// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The row of tabs of a narrow pane.</summary>
[TestClass]
public sealed class DockRowTests
{
    [TestMethod]
    public void OneTabWithoutRoom_GetsNarrower_AndNothingStandsForOthers()
    {
        using var app = Open(200, "A document with a very long name");
        Assert.IsEmpty(app.FindAll(Role.Button, static node => node.Name?.StartsWith('+') == true));
        Assert.HasCount(1, app.FindAll(Role.Tab));
    }

    [TestMethod]
    public void TheOpenTab_StaysInANarrowPane()
    {
        using var app = Open(130, "Files", "Search", "Outline");
        Assert.HasCount(1, app.FindAll(Role.Tab));
        Assert.AreEqual("Files", app.Find(Role.Tab).Name);
    }

    private static TestApplication Open(double width, params string[] names) => new(() => new Window("Test")
    {
        Width = width, Height = 300, MinWidth = 100,
        Content = new DockView(static key => new DockPane(key.Name, static () => new TextBlock("Content")) { IsDocument = true, Icon = Icons.Folder }) { Layout = new DockLayout(new DockGroup([.. names.Select(static name => (DockItem)name)])) },
    });
}
