// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The page of the gallery for drag and drop does what it says.</summary>
[TestClass]
public sealed class GalleryDragTests
{
    [TestMethod]
    public void ARow_GoesToTheOtherList_AndToAnotherPlaceInItsOwn()
    {
        using var app = Open();
        Song(app, "Harbor Lights").DragTo(app.Find(Role.List, "Another day"));
        Assert.AreEqual("Glass Rooms|Summer Static|Moss|Harbor Lights", Names(app, "Another day"));
        Assert.AreEqual("Paper Kites|Slow Tide|Copper Wire|Northbound", Names(app, "Tonight"));

        // In its own list it only goes to another place.
        Song(app, "Northbound").DragTo(Song(app, "Paper Kites"));
        Assert.AreEqual("Northbound|Paper Kites|Slow Tide|Copper Wire", Names(app, "Tonight"));
    }

    [TestMethod]
    public void TheBoard_TakesWhatLiesBesideIt_AndRefusesTheDocument()
    {
        using var app = Open();
        var zone = app.Find<DropZone>();
        Thing("Red dunes").DragTo(zone);
        Thing("Coral").DragTo(zone);
        Thing("Meet at seven").DragTo(zone);
        Thing("Contract.pdf").DragTo(zone);
        AssertBoard("Red dunes JPG, 232 KB|Coral #FF6F59|Meet at seven Note");

        app.System.Drag.MoveTo(zone);
        app.System.Drag.Drop("/tmp/a.jpg", "/tmp/b.wav");
        AssertBoard("Red dunes JPG, 232 KB|Coral #FF6F59|Meet at seven Note|a.jpg File");
        app.Find(Role.Button, "Remove Coral").Click();
        AssertBoard("Red dunes JPG, 232 KB|Meet at seven Note|a.jpg File");

        TestNode Thing(string name) => app.Find(Role.List, "Things to drag").Find(Role.ListItem, name);
        void AssertBoard(string expected) => Assert.AreEqual(expected, string.Join('|', app.Find(Role.List, "Board").FindAll(Role.ListItem).Select(static item => item.Name)));
    }

    [TestMethod]
    public void APicture_GoesToAPerson_AndAFileIntoAFolder()
    {
        using var app = Open();
        app.Find(Role.List, "Things to drag").Find(Role.ListItem, "Red dunes").DragTo(app.FindAll(Role.ListItem).Single(static item => item.Name!.StartsWith("Ida Brandt", StringComparison.Ordinal)));
        app.Find(Role.ListItem, "Ida Brandt red-dunes.jpg");
        app.Find(Role.TreeItem, "Tickets.pdf").DragTo(app.Find(Role.TreeItem, "Garden"));
        app.Find(Role.TreeItem, "Garden").Expand();
        Assert.IsGreaterThan(app.Find(Role.TreeItem, "Garden").Node.Bounds.Top, app.Find(Role.TreeItem, "Tickets.pdf").Node.Bounds.Top);
        Assert.IsLessThan(app.Find(Role.TreeItem, "Packing list.txt").Node.Bounds.Top, app.Find(Role.TreeItem, "Tickets.pdf").Node.Bounds.Top);
    }

    [TestMethod]
    public void ARow_GoesToTheOtherList_WithCutAndPaste()
    {
        using var app = Open();
        Song(app, "Paper Kites").Click();
        app.PressKey(Key.X, KeyModifiers.Control);
        Song(app, "Glass Rooms").Click();
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("Glass Rooms|Paper Kites|Summer Static|Moss", Names(app, "Another day"));
        Assert.AreEqual("Harbor Lights|Slow Tide|Copper Wire|Northbound", Names(app, "Tonight"));
    }

    // Large enough for all of the page: a drag does not scroll.
    private static TestApplication Open()
    {
        var app = new TestApplication(static () => MainWindow.Create(new GalleryOptions { Page = "Drag and drop" }));
        app.Resize(new SizeF64(1900, 1900));
        return app;
    }

    // A row is read with all its texts: the song and who plays it.
    private static TestNode Song(TestApplication app, string name) => app.FindAll(Role.ListItem).Single(item => item.Name!.StartsWith(name, StringComparison.Ordinal));

    private static string Names(TestApplication app, string list)
    {
        string[] songs = ["Harbor Lights", "Paper Kites", "Slow Tide", "Copper Wire", "Northbound", "Glass Rooms", "Summer Static", "Moss"];
        return string.Join('|', app.Find(Role.List, list).FindAll(Role.ListItem).Select(item => songs.Single(song => item.Name!.StartsWith(song, StringComparison.Ordinal))));
    }
}
