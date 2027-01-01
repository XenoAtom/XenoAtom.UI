// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Shots;

namespace XenoAtom.UI.Site.Tests;

/// <summary>The row of screens on the front page.</summary>
[TestClass]
public class ScreenTests
{
    [TestMethod]
    public void Screens_HaveOneShape()
    {
        // The page cuts off what is higher, and a wide one would show its sides cut
        const double Tolerance = .01;
        var shots = ShotList.All.ToDictionary(static shot => shot.Name);
        foreach (var screen in ScreenShots.Screens)
        {
            var size = shots[screen.Shot].Size;
            Assert.AreEqual(ScreenShots.Shape, size.Width / size.Height, Tolerance, $"The window of {screen.Shot} has {size.Width} x {size.Height}.");
        }
    }

    [TestMethod]
    public void Screens_LeadToAPageOrASample()
    {
        var site = ShotFolder.Find();
        foreach (var screen in ScreenShots.Screens)
        {
            var path = Path.Join(site, screen.Link.StartsWith("samples/", StringComparison.Ordinal) ? ".." : "", screen.Link);
            Assert.IsTrue(File.Exists(path) || Directory.Exists(path) || File.Exists(path.TrimEnd('/') + ".md"), $"{screen.Name} leads to {screen.Link}, which is not there.");
        }
    }

    [TestMethod]
    public void Screens_HaveNamesOfTheirOwn()
        => Assert.AreEqual(ScreenShots.Screens.Length, ScreenShots.Screens.Select(static screen => screen.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "The address of a screen is made from its name.");
}
