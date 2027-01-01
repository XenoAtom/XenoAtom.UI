// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>Parts of a text with a color of their own, and not with the one of a kind.</summary>
[TestClass]
public sealed class ColoredPartTests
{
    private static readonly Color s_red = Color.FromSrgb(255, 0, 0);

    [TestMethod]
    public void APart_HasTheColorThatItWasGiven()
    {
        var field = new TextArea { Text = "XXXXXXXX", Colorizer = new HalfColorizer(), Width = 200 };
        using var app = DocumentEditorTests.Start(field);
        var place = field.GetPlaceOf(4)!.Value;
        var (left, top) = (field.GetPositionInWindow().X, field.GetPositionInWindow().Y);
        Assert.IsTrue(HasRed(new RectF64(left, top, left + place.Left, top + field.Size.Height)), "The first half is red.");
        Assert.IsFalse(HasRed(new RectF64(left + place.Left + 1, top, left + field.Size.Width, top + field.Size.Height)));

        bool HasRed(RectF64 region)
        {
            var pixels = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ColorRgba8>(app.Capture(region).Pixels);
            foreach (var pixel in pixels)
            {
                if (pixel.R > pixel.G + 100)
                {
                    return true;
                }
            }

            return false;
        }
    }

    [TestMethod]
    public void EqualPartsBesideEachOther_BecomeOne_AndOthersStay()
    {
        var spans = new List<TextColorSpan>();
        var colors = new TextColorSpans(spans);
        colors.Add(0, 2, s_red);
        colors.Add(2, 2, s_red);
        colors.Add(4, 1, ThemeColor.Chart1);
        colors.Add(5, 1, TextColorKind.Number);
        colors.Add(6, 1, default(ThemeColor));
        CollectionAssert.AreEqual(
            new[]
            {
                new TextColorSpan(0, 4, TextColorKind.Plain) { Color = s_red },
                new TextColorSpan(4, 1, TextColorKind.Plain) { Color = ThemeColor.Chart1 },
                new TextColorSpan(5, 1, TextColorKind.Number),
            },
            spans);
    }

    private sealed class HalfColorizer : ITextColorizer
    {
        public bool IsQuick => true;

        public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors)
        {
            colors.Add(0, line.Length / 2, s_red);
            return state;
        }
    }
}
