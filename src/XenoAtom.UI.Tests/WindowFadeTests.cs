// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A window goes from one theme or skin to the next one in a sixteenth.</summary>
[TestClass]
public sealed class WindowFadeTests
{
    private static readonly Theme s_light = Theme.Aubade;
    private static readonly Theme s_strong = Theme.Marcato;
    private static readonly TimeSpan s_half = Motion.Sixteenth.Duration / 2;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Theme_FadesIntoTheNextOne(bool isReduced)
    {
        using var app = Show();
        app.System.HasReducedMotion = isReduced;
        app.Turn();
        var old = GetBrightness(app);
        app.Application.Use(s_light);
        app.Turn();
        var start = GetBrightness(app);
        app.Advance(s_half);
        var middle = GetBrightness(app);
        app.Advance(Motion.Sixteenth.Duration);
        var end = GetBrightness(app);
        if (isReduced)
        {
            Assert.AreEqual(end, start, "Who wants less motion has the next look at once.");
        }
        else
        {
            Assert.IsTrue(old <= start && start < middle && middle < end, $"{old}, {start}, {middle}, {end}");
        }

        Assert.AreEqual(GetBrightness(Theme.Aubade), end);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsNull(app.Platform.NextFrame, "Nothing runs while nothing changes.");
    }

    [TestMethod]
    public void Part_FadesToo()
    {
        var plate = new Plate { Width = 100, Height = 100 };
        using var app = Show(plate);
        app.Advance(TimeSpan.FromSeconds(1));
        plate.Use(s_light);
        app.Turn();
        var start = GetBrightness(app, 50);
        app.FinishMotion();
        Assert.IsTrue(start < GetBrightness(app, 50));
    }

    [TestMethod]
    public void SameTheme_DoesNotFade()
    {
        var probe = new Probe(100, 100);
        using var app = Show(probe);
        app.Application.Use(s_light);
        app.FinishMotion();
        app.Application.Use(s_light);
        probe.Fill = ThemeColor.Ink;
        app.Turn();
        Assert.AreEqual(GetBrightness(Theme.Aubade, ThemeColor.Ink), GetBrightness(app, 50), "Only the color of a visual is another one.");
        Assert.IsNull(app.Platform.NextFrame);
    }

    [TestMethod]
    public void ManyThemesInTurn_FadeOnce()
    {
        using var app = Show();
        for (var i = 0; i < 100; i++)
        {
            app.Application.Use(i % 2 == 0 ? s_light : s_strong);
            app.Turn();
            app.Advance(TimeSpan.FromMilliseconds(20));
        }

        // The last change is there at once, because the ones before came right before it.
        Assert.AreEqual(GetBrightness(Theme.Marcato), GetBrightness(app));
        app.Advance(TimeSpan.FromSeconds(1));
        app.Application.Use(s_light);
        app.Turn();
        Assert.IsTrue(GetBrightness(app) < GetBrightness(Theme.Aubade), "After a rest it fades again.");
    }

    [TestMethod]
    public void FirstFrame_AndAnotherSize_DoNotFade()
    {
        using var app = Show();
        app.Application.Use(s_light);
        app.Resize(new SizeF64(200, 150));
        Assert.AreEqual(GetBrightness(Theme.Aubade), GetBrightness(app), "The old picture has another size.");
    }

    [TestMethod]
    public void HiddenWindow_HasForgottenTheOldTheme()
    {
        using var app = Show();
        app.ChangeState(WindowState.Hidden);
        app.Application.Use(s_light);
        app.Turn();
        app.ChangeState(WindowState.Active);
        app.Turn();
        Assert.AreEqual(GetBrightness(Theme.Aubade), GetBrightness(app));
    }

    [TestMethod]
    public void Picture_ForATool_HasOnlyTheNewTheme()
    {
        using var app = Show();
        app.Application.Use(s_light);
        app.Turn();
        var picture = app.Capture(new CaptureOptions { Region = RectF64.FromSize(0, 0, 50, 50) });
        Assert.AreEqual(GetBrightness(Theme.Aubade), GetBrightness(picture, 45));
    }

    private static TestApplication Show(Visual? content = null) => new(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(content ?? new TextBlock("Text")) }, Moving.Options);

    private static int GetBrightness(TestApplication app, int at = 190) => GetBrightness(app.Capture(), at);

    private static int GetBrightness(Bitmap bitmap, int at)
    {
        var row = bitmap.GetRow(Math.Min(at, bitmap.Size.Height - 1));
        var place = Math.Min(at, bitmap.Size.Width - 1) * 4;
        return row[place] + row[place + 1] + row[place + 2];
    }

    private static int GetBrightness(Theme theme, ThemeColor? color = null)
    {
        var bytes = (ColorRgba8)theme[color ?? ThemeColor.Plate];
        return bytes.R + bytes.G + bytes.B;
    }
}
