// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>
/// The way back of the pipette of macOS: AppKit calls a block with a color of the display. The pipette itself needs a person, so no test shows it.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class MacColorSamplerTests
{
    [TestMethod]
    public void AColorOfTheDisplay_IsTheNearestOneOfSrgb()
    {
        if (!OperatingSystem.IsMacOS())
        {
            Assert.Inconclusive("Only macOS has it.");
            return;
        }

        // sRGB (75, 182, 255) has these numbers in Display P3.
        Assert.AreEqual(Color.FromSrgb(75, 182, 255), MacColorSampler.Answer(0.41129, 0.70462, 0.97569));
        Assert.AreEqual(Color.FromSrgb(0, 0, 0), MacColorSampler.Answer(0, 0, 0));
        Assert.AreEqual(Color.FromSrgb(255, 255, 255), MacColorSampler.Answer(1, 1, 1));

        // sRGB has no such red.
        Assert.AreEqual(Color.FromSrgb(255, 0, 0), MacColorSampler.Answer(1, 0, 0));
    }

    [TestMethod]
    public void APersonWhoCancels_GivesNoColor()
    {
        if (!OperatingSystem.IsMacOS())
        {
            Assert.Inconclusive("Only macOS has it.");
            return;
        }

        Assert.IsNull(MacColorSampler.Answer());
    }
}
