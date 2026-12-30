// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using Gallery.Pages;
using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The page of the gallery with SVG files, and how its sample draws them.</summary>
[TestClass]
public sealed class GallerySvgTests
{
    /// <summary>The reader knows all that the drawings use. Only the font of the chart is another one, so that it looks the same on each computer.</summary>
    [TestMethod]
    public void Drawings_AreReadCompletely()
    {
        foreach (var file in SvgPage.Drawings.Select(static drawing => drawing.File).Append("bell.svg"))
        {
            foreach (var omission in SvgSample.Load(file, Colors.Black).Omissions)
            {
                Assert.Contains("Noto Sans", omission.ToString(), file);
            }
        }
    }

    /// <summary>Who adds a drawing says where it comes from, and what its license is.</summary>
    [TestMethod]
    public void EachFile_IsInTheReadme()
    {
        var folder = FindFolder();
        var readme = File.ReadAllText(Path.Combine(folder, "readme.md"));
        foreach (var file in Directory.EnumerateFiles(folder, "*.svg"))
        {
            Assert.Contains($"`{Path.GetFileName(file)}`", readme);
        }
    }

    [TestMethod]
    public void AnIcon_KeepsTheContract() => ControlContract.Verify(static () => new Image { Name = "A bell" }.Use(new SvgSample.SvgIcon("bell.svg")));

    /// <summary>The bell has the color of the text around it, also after the theme has changed.</summary>
    [TestMethod]
    public void AnIcon_FollowsTheInk()
    {
        using var app = new TestApplication(() => new Window("Icon")
        {
            Content = new HStack(
                new Image { Width = 40, Height = 40 }.Use(new SvgSample.SvgIcon("bell.svg", ThemeColor.Accent)),
                new AccentBox { Width = 40, Height = 40 }),
        });
        var colors = new HashSet<(byte, byte, byte)>();
        foreach (var color in new[] { Color.Parse("#d02060"), Color.Parse("#20a060") })
        {
            app.Run(() => app.Application.Use(Theme.Nocturne.WithAccent(color)));
            app.FinishMotion();

            // The lower edge of the bell.
            var row = app.Capture().GetRow(28);
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(row[(4 * 60) + i], row[(4 * 20) + i], 1);
            }

            colors.Add((row[80], row[81], row[82]));
        }

        Assert.HasCount(2, colors);
    }

    [TestMethod]
    public void AWallOfDrawings_ChoosesTheLargeOne()
    {
        using var app = ShowPage();
        Assert.IsTrue(app.Exists(Role.Image, "Lighthouse"));
        app.Find(Role.ToggleButton, "Tux").Press();
        app.FinishMotion();
        Assert.IsTrue(app.Exists(Role.Image, "Tux"));
        Assert.IsFalse(app.Exists(Role.Image, "Lighthouse"));
    }

    /// <summary>Enlarged shapes stay sharp, and enlarged pixels do not.</summary>
    [TestMethod]
    public void Zoom_ShowsWhatShapesAreGoodFor()
    {
        using var app = ShowPage();
        app.Find(Role.ToggleButton, "Clock").Press();
        app.Find(Role.Slider, "Zoom").Fill("400");
        Assert.IsGreaterThan(2 * Capture("Pixels"), Capture("Shapes"));

        // The largest step from one pixel to the next one beside it.
        double Capture(string way)
        {
            app.Find(Role.RadioButton, way).Select();
            app.FinishMotion();
            var picture = app.Capture(app.Find(Role.Image, "Clock").Bounds);
            var (largest, size) = (0, picture.Size);
            for (var y = 8; y < size.Height - 8; y++)
            {
                var row = picture.GetRow(y);
                for (var x = 8; x < size.Width - 8; x++)
                {
                    largest = Math.Max(largest, Math.Abs(row[4 * x] - row[(4 * x) + 4]));
                }
            }

            return largest;
        }
    }

    private static TestApplication ShowPage()
    {
        var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "SVG" }));
        app.Resize(new SizeF64(1200, 1000));
        app.FinishMotion();
        return app;
    }

    private sealed class AccentBox : Visual
    {
        protected override SizeHints OnMeasure(XenoAtom.UI.Rendering.MeasureContext context) => default;

        protected override void OnRender(XenoAtom.UI.Rendering.DrawContext context) => context.Fill(context.Bounds, ThemeColor.Accent);
    }

    private static string FindFolder([CallerFilePath] string file = "") => Path.Combine(Path.GetDirectoryName(file)!, "..", "..", "samples", "Gallery", "Svg");
}
