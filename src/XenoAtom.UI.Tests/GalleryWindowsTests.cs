// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The page "Windows" of the gallery: the same windows on its desk and on the screen.</summary>
[TestClass]
public sealed class GalleryWindowsTests
{
    [TestMethod]
    public void TheWindows_GoToTheScreen_AndBack()
    {
        using var app = Start();
        app.Find(Role.SearchBox, "Search letters").Focus();
        app.Type("oak");
        var windows = app.Application.Windows.ToArray();
        Assert.HasCount(5, windows);
        var places = windows.Skip(1).Select(static window => window.GetPositionInWindow()).ToArray();
        app.Find(Role.RadioButton, "On the screen").Click();
        CollectionAssert.AreEquivalent(windows, app.Application.Windows.ToArray(), "None of them has closed.");
        Assert.HasCount(4, windows.Where(static window => window.Parent is null && window.Title != "Gallery"));
        app.Find(Role.RadioButton, "On this desk").Click();
        CollectionAssert.AreEquivalent(windows, app.Application.Windows.ToArray());
        Assert.HasCount(4, windows.Where(static window => window.Parent is not null));
        CollectionAssert.AreEqual(places, windows.Skip(1).Select(static window => window.GetPositionInWindow()).ToArray(), "Each is where it was.");
        Assert.AreEqual("oak", app.Find(Role.SearchBox, "Search letters").Node.Value);
    }

    [TestMethod]
    public void TheTool_ChangesThePicture_AndTheQuestionHasAnAnswer()
    {
        using var app = Start();
        Assert.IsTrue(app.Exists(Role.Window, "Harbor at dusk"));
        app.Find(Role.Window, "Photos").Find(Role.ToggleButton, "Poppy").Click();
        Assert.IsTrue(app.Find(Role.Window, "Poppy").Exists(Role.Image, "Sunlight shines through the crinkled red petals of a poppy."));
        app.Find(Role.Button, "Print…").Click();
        app.Find(Role.Window, "Print").Find(Role.Button, "Print").Click();
        Assert.IsFalse(app.Exists(Role.Window, "Print"));
        Assert.IsTrue(app.Exists(Role.Text, "1 copy is on its way"));
        app.Find(Role.Button, "Print…").Click();
        app.Find(Role.Window, "Print").Find(Role.Button, "Cancel").Click();
        Assert.IsTrue(app.Exists(Role.Text, "1 copy is on its way"));
    }

    [TestMethod]
    public void CloseAll_ClosesThem_AndEachOpensAgain()
    {
        using var app = Start();
        app.Find(Role.Button, "Close all").Click();
        Assert.HasCount(1, app.Application.Windows);
        foreach (var name in (ReadOnlySpan<string>)["Photos", "Letters", "Note", "Player", "Start"])
        {
            app.Find(Role.Button, name).Click();
        }

        Assert.HasCount(7, app.Application.Windows, "The tool brings its picture.");
        app.Find(Role.Button, "Note").Click();
        Assert.HasCount(7, app.Application.Windows, "One that is open comes to the front.");
    }

    [TestMethod]
    public void AnotherPage_ClosesThem()
    {
        using var app = Start();
        app.Find(Role.RadioButton, "On the screen").Click();
        Assert.HasCount(5, app.Application.Windows);
        app.Find(Role.ListItem, "Grid").Click();
        Assert.AreEqual("Gallery", string.Join(" ", app.Application.Windows.Select(static window => window.Title)));
    }

    private static TestApplication Start()
    {
        var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Windows" }));
        app.Resize(new SizeF64(1500, 1200));
        app.Activate();
        return app;
    }
}
