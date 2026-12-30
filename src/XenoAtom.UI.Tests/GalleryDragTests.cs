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
        app.Find(Role.ListItem, "Tune the drums").DragTo(app.Find(Role.List, "Done"));
        Assert.AreEqual("Book the studio|Buy strings|Tune the drums", Names(app, "Done"));
        Assert.AreEqual("Record the bass|Write the lyrics|Mix the chorus", Names(app, "To do"));

        // In its own list it only goes to another place.
        app.Find(Role.ListItem, "Mix the chorus").DragTo(app.Find(Role.ListItem, "Record the bass"));
        Assert.AreEqual("Mix the chorus|Record the bass|Write the lyrics", Names(app, "To do"));

        app.System.Drag.MoveTo(app.Find(Role.Text, "Nothing has come yet"));
        app.System.Drag.Drop("/tmp/a.wav", "/tmp/b.wav");
        app.Find(Role.Text, "a.wav, b.wav");
    }

    [TestMethod]
    public void ARow_GoesToTheOtherList_WithCutAndPaste()
    {
        using var app = new TestApplication(static () => MainWindow.Create(new GalleryOptions { Page = "Drag and drop" }));
        app.Find(Role.ListItem, "Write the lyrics").Click();
        app.PressKey(Key.X, KeyModifiers.Control);
        app.Find(Role.ListItem, "Book the studio").Click();
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("Book the studio|Write the lyrics|Buy strings", Names(app, "Done"));
        Assert.AreEqual("Tune the drums|Record the bass|Mix the chorus", Names(app, "To do"));
    }

    private static string Names(TestApplication app, string list)
        => string.Join('|', app.Find(Role.List, list).FindAll(Role.ListItem).Select(static item => item.Name));
}
