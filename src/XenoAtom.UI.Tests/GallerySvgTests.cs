// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using Gallery.Looks;
using Gallery.Pages;
using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.Drawing.Svg;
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
        foreach (var drawing in SvgPage.Drawings)
        {
            foreach (var omission in drawing.Picture.Omissions)
            {
                Assert.Contains("Noto Sans", omission.ToString(), drawing.File);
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
    public void Images_KeepTheContract()
    {
        ControlContract.Verify(static () => new Image { Name = "A clock" }.Use(new SvgSample.SvgRenderer(SvgSample.Load("clock.svg"))));
        ControlContract.Verify(static () => new Image { Name = "A bell" }.Use(new SvgSample.SvgIconRenderer(static ink => SvgSample.Load("bell.svg", ink))));
        ControlContract.Verify(static () => new Image { Name = "Tux" }.Use(new SvgPaper(SvgPage.Drawings[1])));
    }

    /// <summary>A line of one unit covers whole pixels at each scale of the screen, and nothing beside it. An enlarged image would have a soft edge.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void AFile_HasThePixelsOfTheScreen(double scale)
    {
        using var app = Show("<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'><rect width='10' height='10' fill='#fff'/><rect x='5' width='1' height='10' fill='#000'/></svg>", 40, scale);
        var row = app.Capture().GetRow((int)(20 * scale));
        for (var x = 0; x < 40 * scale; x++)
        {
            var isLine = x >= 20 * scale && x < 24 * scale;
            Assert.AreEqual(isLine ? 0 : 255, row[4 * x], 1, $"pixel {x}");
        }
    }

    /// <summary>Half black over white is 128 in a browser. A window that mixes light would make 188 of it.</summary>
    [TestMethod]
    public void Colors_AreMixedAsInABrowser()
    {
        using var app = Show("<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'><rect width='10' height='10' fill='#fff'/><rect width='10' height='10' fill='#000' fill-opacity='.5'/></svg>", 40, 1);
        Assert.AreEqual(128, app.Capture().GetRow(20)[80], 1);
    }

    [TestMethod]
    public void AWideFile_KeepsItsShape()
    {
        using var app = Show("<svg xmlns='http://www.w3.org/2000/svg' width='20' height='10'><rect width='20' height='10' fill='#fff'/></svg>", 40, 1);
        var picture = app.Capture();
        var white = Enumerable.Range(0, 40).Where(y => picture.GetRow(y)[80] > 250).ToArray();
        CollectionAssert.AreEqual(Enumerable.Range(10, 20).ToArray(), white);
    }

    /// <summary>The bell has the color of the text around it, also after the theme has changed.</summary>
    [TestMethod]
    public void AnIcon_FollowsTheInk()
    {
        const string File = "<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'><rect width='10' height='10' fill='currentColor'/></svg>";
        using var app = new TestApplication(() => new Window("Icon")
        {
            Content = new HStack(
                new Image { Width = 40, Height = 40 }.Use(new SvgSample.SvgIconRenderer(static ink => SvgPicture.Parse(File, new SvgOptions { CurrentColor = ink }), ThemeColor.Accent)),
                new AccentBox { Width = 40, Height = 40 }),
        });
        var colors = new HashSet<(byte, byte, byte)>();
        foreach (var color in new[] { Color.Parse("#d02060"), Color.Parse("#20a060") })
        {
            app.Run(() => app.Application.Use(Theme.Nocturne.WithAccent(color)));
            app.FinishMotion();
            var row = app.Capture().GetRow(20);
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(row[(4 * 60) + i], row[(4 * 20) + i], 1);
            }

            colors.Add((row[80], row[81], row[82]));
        }

        Assert.HasCount(2, colors);
    }

    /// <summary>A drawing is in the middle while all of it is seen. Enlarged, no paper shows beside a drawing that covers it.</summary>
    [TestMethod]
    public void AnEnlargedDrawing_StaysOnThePaper()
    {
        foreach (var drawing in SvgPage.Drawings)
        {
            var (size, paper) = (drawing.Picture.Size, new SizeF64(484, 276));
            var all = drawing.GetPart(paper, 1);
            Assert.IsTrue(all.Left <= 1e-9 && all.Top <= 1e-9 && all.Right >= size.Width - 1e-9 && all.Bottom >= size.Height - 1e-9, $"{drawing.File} is cut: {all}");
            Assert.AreEqual(size.Width / 2, all.Center.X, 1e-9);
            var before = all;
            for (var zoom = 1.25; zoom <= 8; zoom += .25)
            {
                var part = drawing.GetPart(paper, zoom);
                Assert.IsTrue(part.Left >= before.Left - 1e-9 && part.Top >= before.Top - 1e-9 && part.Right <= before.Right + 1e-9 && part.Bottom <= before.Bottom + 1e-9, $"{drawing.File} jumps at {zoom}");
                before = part;
            }
        }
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

    /// <summary>Enlarged shapes stay sharp, and enlarged pixels do not. At 100 % both are the same.</summary>
    [TestMethod]
    public void Zoom_ShowsWhatShapesAreGoodFor()
    {
        using var app = ShowPage();
        app.Find(Role.ToggleButton, "Clock").Press();
        var shapes = Capture("Shapes");
        Assert.AreEqual(shapes, Capture("Pixels"), 1e-9);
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

    private static TestApplication Show(string file, double size, double scale)
    {
        var app = new TestApplication(
            () => new Window("File") { Content = new VStack(new Image { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Start }.Use(new SvgSample.SvgRenderer(SvgPicture.Parse(file)))) },
            scale);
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
