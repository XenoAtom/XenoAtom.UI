// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A page of the gallery leads to the website. <c>XenoAtom.UI.Site.Tests</c> checks that the pages are there.</summary>
[TestClass]
public sealed class GalleryLinksTests
{
    [TestMethod]
    public void Links_OpenTheWebsite()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "ComboBox" }));

        app.Find(Role.Link, "Combo box on the website").Click();
        app.Find(Role.Link, "Guide: Buttons, check boxes and sliders").Click();

        CollectionAssert.AreEqual(
            new[] { "https://xenoatom.github.io/ui/controls/combo-box/", "https://xenoatom.github.io/ui/docs/buttons/" },
            app.System.Launcher.Links.Select(static link => link.AbsoluteUri).ToArray());
    }

    [TestMethod]
    public void APageAboutNoControl_LinksOnlyToTheGuide()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Colors" }));

        Assert.AreEqual("Guide: Colors, density and text size", app.Find(Role.Link).Name);
    }
}
