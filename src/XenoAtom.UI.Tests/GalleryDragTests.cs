// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The page of the gallery for drag and drop does what it says.</summary>
[TestClass]
public sealed class GalleryDragTests
{
    [TestMethod]
    public void ARow_GoesToTheOtherList_AndAFileComesFromOutside()
    {
        using var app = new TestApplication(static () => MainWindow.Create(new GalleryOptions { Page = "Drag and drop" }));
        Song(app, "Harbor Lights").DragTo(app.Find(Role.List, "Another day"));
        Assert.AreEqual("Glass Rooms|Summer Static|Moss|Harbor Lights", Names(app, "Another day"));
        Assert.AreEqual("Paper Kites|Slow Tide|Copper Wire|Northbound", Names(app, "Tonight"));

        // In its own list it only goes to another place.
        Song(app, "Northbound").DragTo(Song(app, "Paper Kites"));
        Assert.AreEqual("Northbound|Paper Kites|Slow Tide|Copper Wire", Names(app, "Tonight"));

        app.System.Drag.MoveTo(app.Find(Role.Text, "Nothing has come yet"));
        app.System.Drag.Drop("/tmp/a.wav", "/tmp/b.wav");
        app.Find(Role.Text, "a.wav, b.wav");
    }

    [TestMethod]
    public void ARow_GoesToTheOtherList_WithCutAndPaste()
    {
        using var app = new TestApplication(static () => MainWindow.Create(new GalleryOptions { Page = "Drag and drop" }));
        Song(app, "Paper Kites").Click();
        app.PressKey(Key.X, KeyModifiers.Control);
        Song(app, "Glass Rooms").Click();
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("Glass Rooms|Paper Kites|Summer Static|Moss", Names(app, "Another day"));
        Assert.AreEqual("Harbor Lights|Slow Tide|Copper Wire|Northbound", Names(app, "Tonight"));
    }

    // A row is read with all its texts: the song, who plays it, and how long it is.
    private static TestNode Song(TestApplication app, string name) => app.FindAll(Role.ListItem).Single(item => item.Name!.StartsWith(name, StringComparison.Ordinal));

    private static string Names(TestApplication app, string list)
    {
        string[] songs = ["Harbor Lights", "Paper Kites", "Slow Tide", "Copper Wire", "Northbound", "Glass Rooms", "Summer Static", "Moss"];
        return string.Join('|', app.Find(Role.List, list).FindAll(Role.ListItem).Select(item => songs.Single(song => item.Name!.StartsWith(song, StringComparison.Ordinal))));
    }
}
