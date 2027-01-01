// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The examples on the page of the trees do what they say.</summary>
[TestClass]
public sealed class GalleryTreeTests
{
    [TestMethod]
    public void TheBoat_GoesBetweenTheWaves()
    {
        using var app = Open();
        Drag(app, "Boat", "Back wave", .1);
        Assert.AreEqual("Words|Lighthouse|Water|Front wave|Boat|Back wave|Sky|Moon|Stars|Hills|Night", Names(app, "Layers"));
    }

    [TestMethod]
    public void ALayerThatIsLocked_StaysAndTakesNothing()
    {
        using var app = Open();
        Drag(app, "Sky", "Words", .1);
        Drag(app, "Boat", "Sky", .5);
        Drag(app, "Boat", "Stars", .1);
        Assert.AreEqual("Words|Boat|Lighthouse|Water|Front wave|Back wave|Sky|Moon|Stars|Hills|Night", Names(app, "Layers"));
    }

    [TestMethod]
    public void AFinishedTask_HasNothingOpen_AndItsProjectCountsTheOthers()
    {
        using var app = Open();
        Press(app, "Draw the curve of a whole month", "Mark as done");
        app.Find(Role.Text, "Done");
        Assert.IsEmpty(app.FindAll(Role.Button, "Mark as done"));

        // The sixteen changes and five steps of before without the eight and two of this task.
        Row(app, "Projects", "Tide Tables").Click();
        app.Find(Role.Text, "8 changes");
        app.Find(Role.Text, "3 open steps");
    }

    [TestMethod]
    public void ANewTask_IsSelectedAndOpen_InAProjectThatWasClosed()
    {
        using var app = Open();
        Press(app, "Crew List", "New task");
        var row = Row(app, "Projects", "New task");
        Assert.IsTrue(row.IsSelected);
        app.Find(Role.Text, "Write here what has to be done.");

        // What is open goes, and the one around it opens.
        row.RightClick();
        app.Find(Role.MenuItem, "Delete").Click();
        Assert.DoesNotContain("New task", Names(app, "Projects"));
        app.Find(Role.Text, "Who is on board, from when, and in which cabin.");
    }

    [TestMethod]
    public void ShowMore_BringsTheOthersInItsPlace()
    {
        using var app = Open();
        app.Find(Role.Tree, "Projects").FindAll(Role.TreeItem).Single(static item => item.Name!.StartsWith("Show more", StringComparison.Ordinal)).Click();
        Row(app, "Projects", "Translate the months");
        Assert.DoesNotContain("Show more", Names(app, "Projects"));
    }

    /// <param name="depth">0 is the upper edge of the other row, and 1 its lower one.</param>
    private static void Drag(TestApplication app, string layer, string other, double depth)
    {
        var (from, to) = (Row(app, "Layers", layer), Row(app, "Layers", other).Bounds);
        from.DragTo(new PointF64(to.Left + 90 - from.Bounds.Left, to.Top + (to.Height * depth) - from.Bounds.Top));
        app.Advance(TimeSpan.FromSeconds(1));
    }

    private static void Press(TestApplication app, string row, string action)
    {
        Row(app, "Projects", row).Hover();
        app.Find(Role.Tree, "Projects").Find(Role.Button, action).Click();
        app.Turn();
    }

    // Large enough for all of the page: a drag does not scroll.
    private static TestApplication Open()
    {
        var app = new TestApplication(static () => MainWindow.Create(new GalleryOptions { Page = "Tree" }));
        app.Resize(new SizeF64(1900, 3000));
        return app;
    }

    // A row is read with all its texts.
    private static TestNode Row(TestApplication app, string tree, string name) => app.Find(Role.Tree, tree).FindAll(Role.TreeItem).First(item => item.Name!.StartsWith(name, StringComparison.Ordinal));

    private static string Names(TestApplication app, string tree) => string.Join('|', app.Find(Role.Tree, tree).FindAll(Role.TreeItem).Select(static item => item.Name));
}
