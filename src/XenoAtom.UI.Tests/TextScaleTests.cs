// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A user who wants larger texts gets larger controls too.</summary>
[TestClass]
public sealed class TextScaleTests
{
    [TestMethod]
    [DataRow(Density.Compact)]
    [DataRow(Density.Regular)]
    [DataRow(Density.Touch)]
    public void Sizes_GrowWithTheirText(Density density)
    {
        var usual = (Theme.Nocturne with { Density = density }).Sizes;
        var large = (Theme.Nocturne with { TextScale = 2, Density = density }).Sizes;
        Assert.AreEqual(large, (Theme.Nocturne with { Density = density, TextScale = 2 }).Sizes);
        foreach (var kind in Enum.GetValues<TextKind>())
        {
            Assert.AreEqual(usual.GetText(kind).Size * 2, large.GetText(kind).Size, 1e-9);
            Assert.AreEqual(usual.GetText(kind).LetterSpacing * 2, large.GetText(kind).LetterSpacing, 1e-9);
        }

        // The space above and below the text stays.
        var line = usual.GetText(TextKind.Body).LineHeight;
        var largeLine = large.GetText(TextKind.Body).LineHeight;
        Assert.AreEqual(usual.Control - line, large.Control - largeLine);
        Assert.AreEqual(usual.Row - line, large.Row - largeLine);
        Assert.AreEqual(usual.MenuRow - line, large.MenuRow - largeLine);
        Assert.AreEqual(usual.SmallIcon * 2, large.SmallIcon);
        Assert.AreEqual(usual.ControlPadding, large.ControlPadding);
    }

    [TestMethod]
    public void Scale_ThatIsNone_IsRefused()
    {
        foreach (var scale in new[] { 0, -1, .4, 3.1, double.NaN, double.PositiveInfinity })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Theme.Nocturne with { TextScale = scale });
        }
    }

    [TestMethod]
    public void Button_GrowsWhileTheAppRuns()
    {
        var button = new Button("Save");
        using var app = TestApplication.Show(new VStack(button) { HorizontalAlignment = HorizontalAlignment.Start });
        var small = button.Size;
        app.Run(() => app.Window.Use(Theme.Nocturne with { TextScale = 2 }));
        app.Turn();
        Assert.AreEqual(28 + 18, button.Size.Height);
        Assert.IsGreaterThan(small.Width * 1.4, button.Size.Width);
    }
}
