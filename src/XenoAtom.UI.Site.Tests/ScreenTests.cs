// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using Shots;

namespace XenoAtom.UI.Site.Tests;

/// <summary>The row of screens on the front page.</summary>
[TestClass]
public class ScreenTests
{
    private static readonly string s_site = ShotFolder.Find();

    [TestMethod]
    public void Pictures_HaveOneShape_AndTheWidthsOfTheRow()
    {
        // The page cuts off what is higher, and a wide one would show its sides cut
        const double Tolerance = .01;
        var list = new ShotFolder(s_site).ReadList();
        foreach (var screen in ScreenShots.Screens)
        {
            foreach (var mode in (string[])["dark", "light"])
            {
                Assert.IsTrue(list.TryGetValue($"{screen.Shot}-{mode}", out var entry), $"{screen.Name} has no picture {screen.Shot}-{mode}.");
                Assert.AreEqual(ScreenShots.Shape, entry.Width / (double)entry.Height, Tolerance, $"{screen.Shot}-{mode} has {entry.Width} x {entry.Height}.");
                CollectionAssert.AreEqual(ScreenShots.Widths, entry.Files, $"{screen.Shot}-{mode} has files for another place.");
            }
        }
    }

    [TestMethod]
    public void Links_LeadToAPageOrASample()
    {
        foreach (var screen in ScreenShots.Screens)
        {
            var path = Path.Join(s_site, "..", screen.Link);
            var isThere = screen.Link.StartsWith("samples/", StringComparison.Ordinal) ? File.Exists(path) || Directory.Exists(path) : GalleryLinkTests.FindFile(new Uri(Website.Home, screen.Link)) is not null;
            Assert.IsTrue(isThere, $"{screen.Name} leads to {screen.Link}, which is not there. A page has the address controls/tree/.");
        }
    }

    [TestMethod]
    public void EachScreen_IsThereOnce()
    {
        Assert.AreEqual(ScreenShots.Screens.Length, ScreenShots.Screens.Select(static screen => screen.Shot).Distinct().Count(), "Two screens have the same picture.");
        Assert.AreEqual(ScreenShots.Screens.Length, ScreenShots.Screens.Select(static screen => screen.Id).Distinct().Count(), "Two screens have the same address on the page.");
        foreach (var screen in ScreenShots.Screens)
        {
            Assert.IsTrue(screen.Id.All(static letter => char.IsAsciiLetterOrDigit(letter) || letter == '-'), $"The name {screen.Name} makes the address {screen.Id}. Use letters, digits and spaces.");
        }
    }
}
