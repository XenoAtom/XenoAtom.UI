// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The text of a color, and its place in OKLCH.</summary>
[TestClass]
public sealed class ColorTextTests
{
    [TestMethod]
    [DataRow("#4BB6FF", "#4BB6FF")]
    [DataRow("  #4bb6ff ", "#4BB6FF")]
    [DataRow("4bb6ff", "#4BB6FF")]
    [DataRow("4BB6FF80", "#4BB6FF80")]
    [DataRow("#4BF", "#44BBFF")]
    [DataRow("#4BF8", "#44BBFF88")]
    [DataRow("#4BB6FFFF", "#4BB6FF")]
    [DataRow("red", "#FF0000")]
    [DataRow("RebeccaPurple", "#663399")]
    [DataRow("transparent", "#00000000")]
    [DataRow("rgb(75 182 255)", "#4BB6FF")]
    [DataRow("rgb(75, 182, 255)", "#4BB6FF")]
    [DataRow("RGB( 75 ,182,255 )", "#4BB6FF")]
    [DataRow("rgba(75, 182, 255, .5)", "#4BB6FF80")]
    [DataRow("rgb(75 182 255 / 50%)", "#4BB6FF80")]
    [DataRow("rgb(100% 0% 50%)", "#FF0080")]
    [DataRow("rgb(300 -5 0)", "#FF0000")]
    [DataRow("oklch(0 0 0)", "#000000")]
    [DataRow("oklch(1 0 0)", "#FFFFFF")]
    [DataRow("oklch(62.8% 0.2577 29.23)", "#FF0000")]
    [DataRow("oklch(62.8% 0.2577 29.23deg / 0.5)", "#FF000080")]
    [DataRow("oklch(0.628 0.2577 389.23)", "#FF0000")]
    [DataRow("oklch(0.628 0.2577 -330.77)", "#FF0000")]
    public void AColor_IsRead(string text, string expected)
    {
        Assert.IsTrue(ColorText.TryRead(text, 0, out var point));
        Assert.AreEqual(expected, Write(point));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("#")]
    [DataRow("#4B")]
    [DataRow("#4BB6F")]
    [DataRow("#4BB6FG")]
    [DataRow("4BF")]
    [DataRow("reddish")]
    [DataRow("rgb(1 2)")]
    [DataRow("rgb(1 2 3")]
    [DataRow("rgb 1 2 3)")]
    [DataRow("rgb(1,,2,3)")]
    [DataRow("rgb(1 2 3 4)")]
    [DataRow("rgb(1 2 3 / )")]
    [DataRow("rgb(1 2 3 / 1 1)")]
    [DataRow("rgb(1e999 2 3)")]
    [DataRow("hsl(1 2 3)")]
    [DataRow("oklch(0.5 0.1)")]
    [DataRow("oklch(0.5 0.1 10%)")]
    [DataRow("oklch(0,5 0,1 10)")]
    [DataRow(")")]
    public void WhatIsNoColor_IsRefused(string text) => Assert.IsFalse(ColorText.TryRead(text, 0, out _));

    [TestMethod]
    public void AColorThatNoScreenShows_KeepsItsPlace()
    {
        Assert.IsTrue(ColorText.TryRead("oklch(0.7 0.4 150)", 0, out var point));
        Assert.AreEqual((.7, .4, 150d, 1d), (point.Lightness, point.Chroma, point.Hue, point.Alpha));

        // The nearest one has about the same hue and lightness, and less chroma.
        var (lightness, chroma, hue) = point.Color.ToOklch();
        Assert.AreEqual(.7, lightness, .02);
        Assert.AreEqual(150, hue, 5);
        Assert.IsLessThan(.25, chroma);
    }

    [TestMethod]
    public void AGray_TakesTheHueFromBefore()
    {
        for (var light = 0; light < 256; light++)
        {
            var point = ColorPoint.Of(Color.FromSrgb((byte)light, (byte)light, (byte)light), 242);
            Assert.AreEqual((0d, 242d), (point.Chroma, point.Hue), $"{light}");
        }
    }

    /// <summary>The place of each color leads back to it, so a fader that comes back to its place does too.</summary>
    [TestMethod]
    public void EachColorOfSrgb_ComesBack()
    {
        for (var i = 0; i < 1 << 24; i += 4099)
        {
            var color = Color.FromSrgb((byte)(i >> 16), (byte)(i >> 8), (byte)i);
            var place = ColorPoint.Of(color, 0);
            Assert.AreEqual(color, ColorPoint.At(place.Lightness, place.Chroma, place.Hue, 1).Color, i.ToString("X6", CultureInfo.InvariantCulture));
            Assert.IsTrue(ColorPoint.TryGetColor(place.Lightness, place.Chroma, place.Hue, out _), i.ToString("X6", CultureInfo.InvariantCulture));
        }
    }

    private static string Write(in ColorPoint point)
    {
        Span<char> text = stackalloc char[ColorText.MaxLength];
        return new string(text[..ColorText.Write(point.Rgba, text)]);
    }
}
