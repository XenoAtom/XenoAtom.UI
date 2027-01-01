// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Pages;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The tree of the Gallery with millions of rows of a slow server.</summary>
[TestClass]
public sealed class StationArchiveTests
{
    [TestMethod]
    public void Everything_IsOpen_AndEachPlaceIsFound()
    {
        using var app = new TestApplication(static () => new Window("Test") { Width = 560, Height = 420, Content = new Plate(StationArchive.Create()) { Padding = new InsetsF64(12) } });
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.Contains("January 1, 00:00", app.FindAll(Role.TreeItem)[2].Name!);

        app.Find(Role.Button, "Go to Lyon, August 12, 2003, 15:00")!.Click();
        app.Advance(TimeSpan.FromSeconds(1));
        app.Advance(TimeSpan.FromSeconds(1));
        var selected = app.FindAll(Role.TreeItem).Single(static row => row.IsSelected);
        Assert.Contains("August 12, 15:00", selected.Name!);

        app.Find(Role.Button, "Open everything")!.Click();
        app.Advance(TimeSpan.FromSeconds(1));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(app.FindAll(Role.TreeItem).Any(static row => row.IsSelected));
        app.Find(Role.Button, "Close everything")!.Click();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.HasCount(10, app.FindAll(Role.TreeItem));
    }
}
