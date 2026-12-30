// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class ThemeFontsTests
{
    private static readonly FontCollection s_collection = FontCollection.FromFaces(Load("Inter.ttf"), Load("NotoSansHebrew.ttf"));

    [TestMethod]
    public void Fonts_AreForTheirVoice()
    {
        var theme = Theme.Nocturne with { Fonts = new ThemeFonts { Text = "Inter", Collection = s_collection } };
        Assert.AreEqual("Inter", GetFamilies(theme, TextKind.Body, "0123"));
        Assert.AreEqual("Recursive", GetFamilies(theme, TextKind.Code, "0123"));
        theme = theme with { Fonts = theme.Fonts with { Text = null, Mono = "Inter" } };
        Assert.AreEqual("Recursive", GetFamilies(theme, TextKind.Body, "0123"));
        Assert.AreEqual("Inter", GetFamilies(theme, TextKind.Code, "0123"));
    }

    [TestMethod]
    public void MissingFamily_IsRecursive()
    {
        var theme = Theme.Nocturne with { Fonts = new ThemeFonts { Text = "There is no such font", Collection = s_collection } };
        Assert.AreEqual("Recursive", GetFamilies(theme, TextKind.Body, "0123"));
    }

    [TestMethod]
    public void MissingCharacters_ComeFromTheAppFirst()
    {
        var theme = Theme.Nocturne with { Fonts = new ThemeFonts { Collection = s_collection } };
        Assert.AreEqual("Recursive, Noto Sans Hebrew", GetFamilies(theme, TextKind.Body, "Text \u05E9\u05DC\u05D5\u05DD"));
    }

    [TestMethod]
    public void Digits_HaveTheSameWidth()
    {
        using var texts = new TextService();
        foreach (var fonts in (ThemeFonts[])[ThemeFonts.Default, new() { Text = "Inter", Collection = s_collection }])
        {
            var style = (Theme.Nocturne with { Fonts = fonts }).Sizes.GetText(TextKind.Body);
            var (ones, eights) = (GetWidth("1111"), GetWidth("8888"));
            Assert.AreEqual(eights, ones, .001);
            Assert.IsTrue(GetWidth("iiii") < ones, "The letters keep their widths.");

            double GetWidth(string text) => texts.Create(text, style).Width;
        }
    }

    [TestMethod]
    public void Sizes_BelongToTheDensityAndTheFonts()
    {
        var fonts = new ThemeFonts { Text = "Inter", Collection = s_collection };
        var touch = Theme.Nocturne with { Fonts = fonts, Density = Density.Touch };
        Assert.AreEqual(Density.Touch, touch.Density);
        Assert.AreEqual(40, touch.Sizes.Control);
        Assert.AreEqual(fonts, touch.Sizes.GetText(TextKind.Body).Fonts);
        Assert.AreEqual(touch, Theme.Nocturne with { Density = Density.Touch, Fonts = fonts with { } });
        Assert.AreSame(Theme.Aubade.Sizes, (touch with { Fonts = ThemeFonts.Default, Density = Density.Regular }).Sizes);
        Assert.AreEqual(fonts, touch.WithAccent(Colors.Red).Sizes.GetText(TextKind.Label).Fonts);
        Assert.ThrowsExactly<ArgumentNullException>(() => touch with { Fonts = null! });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => touch with { Density = (Density)17 });
    }

    /// <summary>A user who drags the size of the text leaves many sizes behind that nobody needs again.</summary>
    [TestMethod]
    public void OldSizes_AreForgotten()
    {
        using var app = TestApplication.Show(new TextBlock("Text"));
        var texts = app.Application.Texts;
        var first = Get(1);
        for (var i = 2; i < 600; i++)
        {
            Get(i);
        }

        app.ExpectCollected(first);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        WeakReference Get(int step) => new(texts.GetOptions(new ThemeText(10 + (step * .01), 18, 400, false), double.PositiveInfinity, default));
    }

    [TestMethod]
    public void NewFonts_MeasureAgain()
    {
        var text = new TextBlock("iiiiiiii 1111");
        using var app = new TestApplication(() => new Window("Test") { Content = text });
        var width = text.Size.Width;
        app.Application.Use(app.Application.Theme with { Fonts = new ThemeFonts { Text = "Inter", Collection = s_collection } });
        app.Turn();
        Assert.AreNotEqual(width, text.Size.Width);
        app.Application.Use(app.Application.Theme with { Fonts = ThemeFonts.Default });
        app.Turn();
        Assert.AreEqual(width, text.Size.Width);
    }

    private static string GetFamilies(Theme theme, TextKind kind, string text)
    {
        using var texts = new TextService();
        var layout = texts.Create(text, theme.Sizes.GetText(kind));
        return string.Join(", ", layout.Runs.ToArray().Select(static run => run.Font.Face.FamilyName).Distinct());
    }

    private static FontFace Load(string name)
    {
        using var stream = typeof(ThemeFontsTests).Assembly.GetManifestResourceStream(name)!;
        return FontFace.Load(stream);
    }
}
