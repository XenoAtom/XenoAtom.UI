// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;

namespace XenoAtom.UI.Tests;

/// <summary>The command line of the package XenoAtom.UI.Demo.Gallery has more options than the sample.</summary>
[TestClass]
public sealed class GalleryPackageTests
{
    [TestMethod]
    [DataRow("--agent")]
    [DataRow("--version")]
    public void OnlyThePackage_HasTheOption(string option)
    {
        Assert.IsTrue(GalleryOptions.CreateCommandApp().Parse([option]).HasErrors);
        Assert.IsFalse(GalleryOptions.CreateCommandApp(tool: "xenoatom-ui-demo-gallery").Parse([option]).HasErrors);
    }

    [TestMethod]
    public void ThePackageAndTheSample_CanKeepTheTerminal()
    {
        Assert.IsFalse(GalleryOptions.CreateCommandApp().Parse(["--wait"]).HasErrors);
        Assert.IsFalse(GalleryOptions.CreateCommandApp(tool: "xenoatom-ui-demo-gallery").Parse(["--wait"]).HasErrors);
    }

    [TestMethod]
    public void WithAFileOfSettings_TheOptionsOfThePackageStay()
        => Assert.AreEqual(new GalleryOptions { Theme = ThemeChoice.Aubade, HasAgent = true, Waits = true }, GallerySettings.Combine("""{ "theme": "Aubade" }""", ["--agent", "--wait"]));

    [TestMethod]
    [DataRow("--agent")]
    [DataRow("--wait")]
    [DataRow("--right-to-left")]
    [DataRow("--no-control-motion")]
    [DataRow("--soft-scroll")]
    public void OptionThatIsTurnedOff_IsOff(string option)
    {
        foreach (var off in new[] { $"{option}-", $"{option}=false" })
        {
            Assert.IsTrue(GalleryOptions.TryParse([off], out var options, out _));
            Assert.AreEqual(new GalleryOptions(), options);
            Assert.IsTrue(GalleryOptions.TryParse([option, off], out options, out _));
            Assert.AreEqual(new GalleryOptions(), options);
        }
    }

    [TestMethod]
    public void WithoutTheOption_NoAgentSeesIt() => Assert.IsFalse(new GalleryOptions().HasAgent);
}
