// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The text of a color, and its place in each model.</summary>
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
    [DataRow("rgb(75,182,255)", "#4BB6FF")]
    [DataRow("rgb(75,182,255,0.5)", "#4BB6FF80")]
    [DataRow("rgba(75 182 255 / 0.5)", "#4BB6FF80")]
    [DataRow("hsl(120 100% 50%)", "#00FF00")]
    [DataRow("hsl(120, 100%, 50%)", "#00FF00")]
    [DataRow("hsl(120deg 100 50)", "#00FF00")]
    [DataRow("hsla(120, 100%, 50%, .5)", "#00FF0080")]
    [DataRow("hsl(-240 100% 50% / 50%)", "#00FF0080")]
    [DataRow("hsv(120 100% 50%)", "#008000")]
    [DataRow("hsb(120° 100% 50%)", "#008000")]
    [DataRow("HSVA(120, 100%, 50%, 50%)", "#00800080")]
    [DataRow("0x4BB6FF", "#4BB6FF")]
    [DataRow("0X4bb6ff", "#4BB6FF")]
    [DataRow("\r\n\t#4BB6FF\n", "#4BB6FF")]
    [DataRow("#4BB6FF;", "#4BB6FF")]
    [DataRow("'#4bb6ff'", "#4BB6FF")]
    [DataRow("\"#4BB6FF\",", "#4BB6FF")]
    [DataRow("color: #4bb6ff;", "#4BB6FF")]
    [DataRow("  background-color:rgb(75 182 255) ;\n", "#4BB6FF")]
    [DataRow("--accent: oklch(62.8% 0.2577 29.23);", "#FF0000")]
    [DataRow("\"accent\": \"#4BB6FF\",", "#4BB6FF")]
    [DataRow("oklch(0 0 0)", "#000000")]
    [DataRow("oklch(1 0 0)", "#FFFFFF")]
    [DataRow("oklch(62.8% 0.2577 29.23)", "#FF0000")]
    [DataRow("oklch(62.8% 0.2577 29.23deg / 0.5)", "#FF000080")]
    [DataRow("oklch(0.628 0.2577 389.23)", "#FF0000")]
    [DataRow("oklch(0.628 0.2577 -330.77)", "#FF0000")]
    public void AColor_IsRead(string text, string expected)
    {
        Assert.IsTrue(ColorText.TryRead(text, out var point));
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
    [DataRow("hsl(1 2)")]
    [DataRow("hwb(1 2 3)")]
    [DataRow("0x4BB6F")]
    [DataRow("color:")]
    [DataRow("color: blurple;")]
    [DataRow("a note: #4BB6FF")]
    [DataRow("#4BB6FF and more")]
    [DataRow("oklch(0.5 0.1)")]
    [DataRow("oklch(0.5 0.1 10%)")]
    [DataRow("oklch(0,5 0,1 10)")]
    [DataRow(")")]
    public void WhatIsNoColor_IsRefused(string text) => Assert.IsFalse(ColorText.TryRead(text, out _));

    [TestMethod]
    public void AColorThatNoScreenShows_KeepsItsPlace()
    {
        Assert.IsTrue(ColorText.TryRead("oklch(0.7 0.4 150)", out var point));
        Assert.AreEqual((ColorModel.Oklch, .7, .4, 150d, 100d), (point.Model, point.First, point.Second, point.Third, point.Alpha));

        // The nearest one has about the same hue and lightness, and less chroma.
        var (lightness, chroma, hue) = point.Color.ToOklch();
        Assert.AreEqual(.7, lightness, .02);
        Assert.AreEqual(150, hue, 5);
        Assert.IsLessThan(.25, chroma);
    }

    [TestMethod]
    [DataRow(ColorModel.Hsl)]
    [DataRow(ColorModel.Hsv)]
    [DataRow(ColorModel.Oklch)]
    public void AGray_TakesTheHueFromBefore(ColorModel model)
    {
        var hue = model == ColorModel.Oklch ? 242d : 204d;
        for (var light = 0; light < 256; light++)
        {
            var point = ColorPoint.Of(Color.FromSrgb((byte)light, (byte)light, (byte)light), model, new ColorHues(204, 242));
            Assert.AreEqual((0d, hue), (point.Second, point.Hue), $"{light}");
            Assert.AreEqual(new ColorHues(204, 242), ColorPoint.Of(point.Color, ColorModel.Rgb, default).GetHues(new ColorHues(204, 242), wasGray: false), $"{light}");
        }
    }

    /// <summary>The place of each color leads back to it, so a fader that comes back to its place does too.</summary>
    [TestMethod]
    [DataRow(ColorModel.Rgb)]
    [DataRow(ColorModel.Hsl)]
    [DataRow(ColorModel.Hsv)]
    [DataRow(ColorModel.Oklch)]
    public void EachColorOfSrgb_ComesBack(ColorModel model)
    {
        for (var i = 0; i < 1 << 24; i += 1021)
        {
            var (color, text) = (Color.FromSrgb((byte)(i >> 16), (byte)(i >> 8), (byte)i), i.ToString("X6", CultureInfo.InvariantCulture));
            var place = ColorPoint.Of(color, model, default);
            Assert.AreEqual((ColorRgba8)color, ColorPoint.At(model, place.First, place.Second, place.Third, 100).Rgba, text);
            Assert.IsTrue(ColorPoint.TryGetColor(model, place.First, place.Second, place.Third, out _), text);
        }
    }

    /// <summary>What is copied is the same color when it is pasted, in each form.</summary>
    [TestMethod]
    [DataRow(ColorModel.Rgb)]
    [DataRow(ColorModel.Hsl)]
    [DataRow(ColorModel.Hsv)]
    [DataRow(ColorModel.Oklch)]
    public void EachText_IsReadAsItsColor(ColorModel model)
    {
        var random = new Random(7);
        Span<char> text = stackalloc char[ColorText.MaxLength];
        for (var i = 0; i < 20_000; i++)
        {
            var value = random.Next();
            var alpha = i % 3 == 0 ? (byte)(value >> 24) : byte.MaxValue;
            var point = ColorPoint.Of(Color.FromSrgb((byte)(value >> 16), (byte)(value >> 8), (byte)value, alpha), model, default);
            var written = text[..ColorText.WriteModel(point, text)];
            Assert.IsTrue(ColorText.TryRead(written, out var read), written.ToString());
            Assert.AreEqual(point.Rgba, read.Rgba, written.ToString());
        }
    }

    [TestMethod]
    [DataRow("#4BB6FF", ColorModel.Rgb, "rgb(75 182 255)")]
    [DataRow("#4BB6FF80", ColorModel.Rgb, "rgb(75 182 255 / 0.5)")]
    [DataRow("#FF0000", ColorModel.Hsl, "hsl(0 100% 50%)")]
    [DataRow("#FF0000", ColorModel.Hsv, "hsv(0 100% 100%)")]
    [DataRow("#FF0000", ColorModel.Oklch, "oklch(0.62796 0.25768 29.23)")]
    [DataRow("#FFFFFF", ColorModel.Oklch, "oklch(1 0 0)")]
    public void AText_IsShort(string color, ColorModel model, string expected)
    {
        Assert.IsTrue(ColorText.TryRead(color, out var point));
        Span<char> text = stackalloc char[ColorText.MaxLength];
        Assert.AreEqual(expected, new string(text[..ColorText.WriteModel(ColorPoint.Of(point.Color, model, default), text)]));
    }

    /// <summary>HSL and HSV have the same colors with other numbers, also for black, white and a gray, where the color says less than the numbers.</summary>
    [TestMethod]
    public void HslAndHsv_LeadToEachOther()
    {
        for (var saturation = 0; saturation <= 100; saturation += 5)
        {
            for (var end = 0; end <= 100; end += 5)
            {
                var hsl = ColorPoint.At(ColorModel.Hsl, 30, saturation, end, 100);
                var back = hsl.ToOther().ToOther();
                Assert.AreEqual((30d, ColorModel.Hsl), (back.First, back.Model));
                Assert.AreEqual(end, back.Third, 1e-9);

                // White of HSL is one point of HSV, whatever its saturation was.
                Assert.AreEqual(end == 100 ? 0 : saturation, back.Second, 1e-9, $"{saturation} {end}");
                Assert.AreEqual(hsl.Rgba, ColorPoint.At(ColorModel.Hsv, 30, hsl.ToOther().Second, hsl.ToOther().Third, 100).Rgba);
            }
        }
    }

    private static string Write(in ColorPoint point)
    {
        Span<char> text = stackalloc char[ColorText.MaxLength];
        return new string(text[..ColorText.Write(point.Rgba, text)]);
    }
}
