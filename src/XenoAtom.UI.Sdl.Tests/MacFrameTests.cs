// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>The three buttons that macOS draws over the title. The numbers are those of AppKit for a window of 500 points.</summary>
[TestClass]
public sealed class MacFrameTests
{
    [TestMethod]
    [DataRow(9, 55, 0)]
    [DataRow(477, 431, 422)]
    public void Buttons_AreAtTheStartOfTheLanguageOfTheSystem(double close, double zoom, double left)
        => Assert.AreEqual((left, 78d), MacFrame.GetRoom(close, zoom, 14, 500));

    [TestMethod]
    [DataRow(9, 0)]
    [DataRow(477, 468)]
    public void TheOnlyButtonOfATool_IsThereToo(double close, double left)
        => Assert.AreEqual((left, 32d), MacFrame.GetRoom(close, close, 14, 500));
}
