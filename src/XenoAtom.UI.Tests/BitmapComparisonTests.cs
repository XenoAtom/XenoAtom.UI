// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class BitmapComparisonTests
{
    private static readonly ColorRgba8 s_gray = new(100, 100, 100);

    [TestMethod]
    public void OnePixel_IsFound_AndCanBeMasked()
    {
        var (expected, actual) = (Create(40, 30), Create(40, 30, (17, 9, new ColorRgba8(100, 101, 100))));
        var comparison = BitmapComparison.Compare(expected, actual);
        Assert.IsFalse(comparison.IsEqual);
        Assert.AreEqual((1, 1200), (comparison.DifferentPixels, comparison.ComparedPixels));
        Assert.AreEqual(Rect32.FromSize(17, 9, 1, 1), comparison.Bounds);
        CollectionAssert.AreEqual(new[] { comparison.Bounds }, comparison.Regions.ToArray());

        comparison = BitmapComparison.Compare(expected, actual, 0, Rect32.FromSize(17, 9, 1, 1));
        Assert.IsTrue(comparison.IsEqual);
        Assert.AreEqual((0, 1199), (comparison.DifferentPixels, comparison.ComparedPixels));
        Assert.IsTrue(comparison.Bounds.IsEmpty);
        Assert.IsEmpty(comparison.Regions);

        // The pixels beside it do not hide it.
        comparison = BitmapComparison.Compare(expected, actual, 0, Rect32.FromSize(16, 9, 1, 1), Rect32.FromSize(18, 9, 9, 1), Rect32.FromSize(0, 0, 40, 9), Rect32.FromSize(0, 10, 40, 20));
        Assert.AreEqual(1, comparison.DifferentPixels);
    }

    [TestMethod]
    public void SamePictures_AreEqual()
    {
        var bitmap = Create(40, 30);
        Assert.IsTrue(BitmapComparison.Compare(bitmap, bitmap).IsEqual);
        Assert.IsTrue(BitmapComparison.Compare(bitmap, Create(40, 30)).IsEqual);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void Tolerance_IsTheLargestDifferenceThatDoesNotCount(int channel)
    {
        foreach (var difference in (int[])[-5, 5])
        {
            var values = new byte[] { 100, 100, 100, 200 };
            var expected = Create(1, 1, (0, 0, new ColorRgba8(values[0], values[1], values[2], values[3])));
            values[channel] = (byte)(values[channel] + difference);
            var actual = Create(1, 1, (0, 0, new ColorRgba8(values[0], values[1], values[2], values[3])));
            Assert.IsFalse(BitmapComparison.Compare(expected, actual).IsEqual);
            Assert.IsFalse(BitmapComparison.Compare(expected, actual, 4).IsEqual);
            Assert.IsTrue(BitmapComparison.Compare(expected, actual, 5).IsEqual);
        }

        var (black, white) = (Create(1, 1, (0, 0, new ColorRgba8(0, 0, 0, 0))), Create(1, 1, (0, 0, new ColorRgba8(255, 255, 255))));
        Assert.IsFalse(BitmapComparison.Compare(black, white, 254).IsEqual);
        Assert.IsTrue(BitmapComparison.Compare(black, white, 255).IsEqual);
    }

    [TestMethod]
    public void ColorAtZeroAlpha_DoesNotCount()
    {
        var expected = Create(1, 1, (0, 0, new ColorRgba8(255, 0, 0, 0)));
        Assert.IsTrue(BitmapComparison.Compare(expected, Create(1, 1, (0, 0, new ColorRgba8(0, 255, 9, 0)))).IsEqual);

        // With an alpha on one side, the alpha alone decides.
        var actual = Create(1, 1, (0, 0, new ColorRgba8(0, 255, 9, 3)));
        Assert.IsFalse(BitmapComparison.Compare(expected, actual, 2).IsEqual);
        Assert.IsTrue(BitmapComparison.Compare(expected, actual, 3).IsEqual);
        Assert.IsTrue(BitmapComparison.Compare(actual, expected, 3).IsEqual);
    }

    [TestMethod]
    public void MaskWithoutPixels_HasNoEffect()
    {
        var (expected, actual) = (Create(10, 10), Create(10, 10, (0, 0, default), (9, 9, default)));
        var comparison = BitmapComparison.Compare(expected, actual, 0,
            default,
            new Rect32(5, 5, 5, 9),
            new Rect32(9, 9, 0, 0),
            Rect32.FromSize(-20, -20, 20, 20),
            Rect32.FromSize(10, 0, 5, 10),
            new Rect32(int.MinValue, 10, int.MaxValue, int.MaxValue));
        Assert.AreEqual((2, 100), (comparison.DifferentPixels, comparison.ComparedPixels));

        // A part of these is in the picture.
        comparison = BitmapComparison.Compare(expected, actual, 0, Rect32.FromSize(-5, -5, 6, 6), new Rect32(9, 9, int.MaxValue, int.MaxValue));
        Assert.IsTrue(comparison.IsEqual);
        Assert.AreEqual(98, comparison.ComparedPixels);

        // Two that overlap count once.
        comparison = BitmapComparison.Compare(expected, actual, 0, Rect32.FromSize(0, 0, 10, 6), Rect32.FromSize(0, 4, 10, 6));
        Assert.IsTrue(comparison.IsEqual);
        Assert.AreEqual(0, comparison.ComparedPixels);
    }

    [TestMethod]
    public void DifferentSizes_AreNotEqual()
    {
        var comparison = BitmapComparison.Compare(Create(10, 20), Create(20, 10), 255, Rect32.FromSize(0, 0, 20, 20));
        Assert.IsFalse(comparison.IsEqual);
        Assert.IsFalse(comparison.HasSameSize);
        Assert.AreEqual((new Size32(10, 20), new Size32(20, 10)), (comparison.ExpectedSize, comparison.ActualSize));
        Assert.AreEqual((0, 0), (comparison.DifferentPixels, comparison.ComparedPixels));
        Assert.IsEmpty(comparison.Regions);
        Assert.IsNull(comparison.CreateMarkedBitmap());
        Assert.AreEqual("The sizes differ: 10 × 20 and 20 × 10 pixels.", comparison.ToString());
    }

    [TestMethod]
    public void Regions_AreChangesThatAreCloseToEachOther()
    {
        // The first three are close to each other, over a corner too. The others are on their own.
        var actual = Create(100, 60, (3, 3, default), (11, 11, default), (4, 19, default), (60, 0, default), (99, 59, default));
        var comparison = BitmapComparison.Compare(Create(100, 60), actual);
        CollectionAssert.AreEqual(new[] { Rect32.FromSize(60, 0, 1, 1), new Rect32(3, 3, 12, 20), Rect32.FromSize(99, 59, 1, 1) }, comparison.Regions.ToArray());
        Assert.AreEqual(new Rect32(3, 0, 100, 60), comparison.Bounds);
        Assert.AreEqual(5, comparison.DifferentPixels);
    }

    [TestMethod]
    public void Regions_KeepTheirPromiseAtEachPlace()
    {
        for (var x = 0; x < 16; x++)
        {
            foreach (var (distance, count) in ((int, int)[])[(1, 1), (8, 1), (17, 2)])
            {
                var actual = Create(40, 1, (x, 0, default), (x + distance, 0, default));
                Assert.HasCount(count, BitmapComparison.Compare(Create(40, 1), actual).Regions, $"{x}, {distance}");
            }
        }
    }

    [TestMethod]
    [DataRow(BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight)]
    [DataRow(BitmapFormat.Bgra8Srgb, BitmapAlpha.Straight)]
    [DataRow(BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque)]
    [DataRow(BitmapFormat.Bgra8Srgb, BitmapAlpha.PremultipliedLinear)]
    [DataRow(BitmapFormat.Rgba8Srgb, BitmapAlpha.PremultipliedEncoded)]
    [DataRow(BitmapFormat.RgbaF16Linear, BitmapAlpha.PremultipliedLinear)]
    [DataRow(BitmapFormat.RgbaF16Linear, BitmapAlpha.Straight)]
    [DataRow(BitmapFormat.Gray8Srgb, BitmapAlpha.Opaque)]
    [DataRow(BitmapFormat.Rgb10Srgb, BitmapAlpha.Opaque)]
    [DataRow(BitmapFormat.Rgba8DisplayP3, BitmapAlpha.Straight)]
    public void EachFormat_IsDecoded(BitmapFormat format, BitmapAlpha alpha)
    {
        var expected = Create(9, 9);
        var actual = expected.ConvertTo(format, alpha);
        Assert.IsTrue(BitmapComparison.Compare(expected, actual).IsEqual);
        Assert.IsTrue(BitmapComparison.Compare(actual, expected).IsEqual);
        actual = Create(9, 9, (4, 5, new ColorRgba8(200, 200, 200))).ConvertTo(format, alpha);
        Assert.AreEqual(Rect32.FromSize(4, 5, 1, 1), BitmapComparison.Compare(expected, actual).Bounds);
    }

    [TestMethod]
    public void HalfTransparentPixels_AreComparedWithoutTheirProduct()
    {
        var expected = Create(1, 1, (0, 0, new ColorRgba8(255, 255, 255, 128)));
        foreach (var alpha in (BitmapAlpha[])[BitmapAlpha.PremultipliedEncoded, BitmapAlpha.PremultipliedLinear])
        {
            Assert.IsTrue(BitmapComparison.Compare(expected, expected.ConvertTo(BitmapFormat.Rgba8Srgb, alpha)).IsEqual);
        }
    }

    [TestMethod]
    public void MarkedBitmap_ShowsPixelsRegionsAndMask()
    {
        var comparison = BitmapComparison.Compare(Create(40, 30), Create(40, 30, (10, 10, default), (0, 29, default)), 0, Rect32.FromSize(30, 0, 10, 30));
        var marked = comparison.CreateMarkedBitmap()!;
        Assert.AreEqual((new Size32(40, 30), BitmapAlpha.Opaque), (marked.Size, marked.Alpha));
        var (different, frame, unchanged) = (GetPixel(marked, 10, 10), GetPixel(marked, 8, 8), GetPixel(marked, 20, 20));
        Assert.AreEqual(different, GetPixel(marked, 0, 29));
        Assert.AreEqual(frame, GetPixel(marked, 12, 12));
        Assert.AreEqual(unchanged, GetPixel(marked, 9, 9));
        Assert.AreEqual((unchanged.R, unchanged.R), (unchanged.G, unchanged.B));
        Assert.HasCount(4, new[] { different, frame, unchanged, GetPixel(marked, 35, 5) }.Distinct());
        Assert.IsTrue(BitmapComparison.Compare(marked, comparison.CreateMarkedBitmap()!).IsEqual);
    }

    /// <summary>The example of doc/testing.md.</summary>
    [TestMethod]
    public void Hover_ChangesOnlyTheButton()
    {
        using var app = new TestApplication(CounterTests.CreateCounter);
        var before = app.Capture();
        var button = app.Find(Role.Button, "Normal");
        button.Hover();
        var comparison = BitmapComparison.Compare(before, app.Capture());
        Assert.IsFalse(comparison.IsEqual, "The button shows that the pointer is over it.");
        Assert.HasCount(1, comparison.Regions);

        var bounds = button.Bounds;
        var mask = Rect32.FromSize((int)bounds.Left, (int)bounds.Top, (int)bounds.Width, (int)bounds.Height);
        Assert.IsTrue(BitmapComparison.Compare(before, app.Capture(), tolerance: 0, mask).IsEqual);
    }

    [TestMethod]
    public void Text_DoesNotDependOnTheCulture()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var actual = Create(100, 60, (3, 4, default), (90, 50, default));
            Assert.AreEqual("2 of 6,000 pixels differ, in 2 regions: 88 × 47 pixels at (3, 4).", BitmapComparison.Compare(Create(100, 60), actual).ToString());
            Assert.AreEqual("None of 6,000 pixels differs.", BitmapComparison.Compare(actual, actual).ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    public void WrongArguments_Throw()
    {
        var bitmap = Create(1, 1);
        Assert.ThrowsExactly<ArgumentNullException>(() => BitmapComparison.Compare(null!, bitmap));
        Assert.ThrowsExactly<ArgumentNullException>(() => BitmapComparison.Compare(bitmap, null!));
    }

    private static ColorRgba8 GetPixel(Bitmap bitmap, int x, int y)
    {
        var pixel = bitmap.GetRow(y).Slice(x * 4, 4);
        return new ColorRgba8(pixel[0], pixel[1], pixel[2], pixel[3]);
    }

    /// <summary>Creates a gray picture with some other pixels. A pixel with the default color is transparent.</summary>
    private static Bitmap Create(int width, int height, params (int X, int Y, ColorRgba8 Color)[] pixels)
        => Bitmap.Create(new Size32(width, height), BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, (width, pixels), static (bytes, state) =>
        {
            for (var i = 0; i < bytes.Length; i += 4)
            {
                Write(bytes[i..], s_gray);
            }

            foreach (var (x, y, color) in state.pixels)
            {
                Write(bytes[((y * state.width + x) * 4)..], color);
            }

            static void Write(Span<byte> bytes, ColorRgba8 color) => (bytes[0], bytes[1], bytes[2], bytes[3]) = (color.R, color.G, color.B, color.A);
        });
}
