// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Gallery.Looks;
using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The logo and the name at the top of the gallery.</summary>
[TestClass]
public sealed class GalleryBannerTests
{
    /// <summary>The code has the shapes and the colors of the logo once more. Who changes the file changes the code too.</summary>
    [TestMethod]
    public void Logo_IsTheOneOfTheFile() => VerifyLogo();

    [TestMethod]
    [DataRow("Wide", 1100, "", false)]
    [DataRow("Narrow", 420, "--theme Aubade", false)]
    [DataRow("Contrast", 1100, "--theme Marcato --rtl", false)]
    [DataRow("Draft", 900, "--skin Draft --accent Rose", false)]
    [DataRow("Pointer", 1100, "", true)]
    public void Banner_LooksRight(string name, double width, string args, bool hasPointer)
    {
        using var app = Show(width, args);
        var banner = app.Find(Role.Image, "XenoAtom.UI");
        if (hasPointer)
        {
            banner.Hover();
            app.Advance(TimeSpan.FromMilliseconds(300));
        }

        app.Capture(banner.Bounds).Verify(name);
    }

    [TestMethod]
    public void ItMoves_OnlyWhileThePointerIsOverIt()
    {
        using var app = Show(1100, "");
        Assert.IsNull(app.Platform.NextFrame);
        app.Find(Role.Image, "XenoAtom.UI").Hover();
        app.Turn();
        Assert.IsNotNull(app.Platform.NextFrame);
        app.MovePointer(new PointF64(1, 1));
        app.FinishMotion();
        Assert.IsNull(app.Platform.NextFrame);
    }

    [TestMethod]
    public void WithLessMotion_ItNeverMoves()
    {
        using var app = Show(1100, "");
        app.Run(() => app.Application.ReducesMotion = true);
        app.Find(Role.Image, "XenoAtom.UI").Hover();
        app.FinishMotion();
        Assert.IsNull(app.Platform.NextFrame);
    }

    /// <summary>At each width and scale everything is inside, nothing covers the name, and its pixels are whole ones of the screen.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(2)]
    public void Places_FitAtEachWidth(double scale)
    {
        foreach (var isRightToLeft in new[] { false, true })
        {
            for (var width = 200d; width <= 2000; width += 3 / scale)
            {
                var places = Banner.Places.Find(width, scale, isRightToLeft);
                var message = string.Create(CultureInfo.InvariantCulture, $"{width} units, {places}");
                var all = RectF64.FromSize(0, 0, width, places.Height);
                var logo = RectF64.FromSize(places.Logo.X, places.Logo.Y, places.LogoSize, places.LogoSize);
                var name = RectF64.FromSize(places.Name.X, places.Name.Y, places.NameWidth, places.Pixel * PixelText.Rows);
                var prompt = RectF64.FromSize(places.Prompt.X, places.Prompt.Y, places.PromptWidth, places.SmallPixel * PixelText.Rows);
                foreach (var part in new[] { logo, name, prompt })
                {
                    Assert.IsTrue(part.Left >= all.Left && part.Top >= all.Top && part.Right <= all.Right && part.Bottom <= all.Bottom, message);
                }

                Assert.IsFalse(Overlap(logo, name) || Overlap(logo, prompt) || Overlap(name, prompt), message);
                foreach (var value in new[] { places.Pixel, places.SmallPixel, places.Stripe, places.Stripes, places.Name.Y, places.Prompt.Y, places.Height })
                {
                    Assert.AreEqual(Math.Round(value * scale), value * scale, 1e-6, message);
                }
            }
        }

        static bool Overlap(RectF64 a, RectF64 b) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;
    }

    private static TestApplication Show(double width, string args)
    {
        Assert.IsTrue(GalleryOptions.TryParse(args.Split(' ', StringSplitOptions.RemoveEmptyEntries), out var options, out var error), error);
        var app = new TestApplication(() => MainWindow.Create(options));
        app.Resize(new SizeF64(width, 700));
        app.FinishMotion();
        if (app.Exists(Role.RadioButton, "Touch"))
        {
            app.Find(Role.ToggleButton, "Look").Press();
            app.FinishMotion();
        }

        return app;
    }

    private static void VerifyLogo([CallerFilePath] string file = "")
    {
        var image = XDocument.Load(Path.Combine(Path.GetDirectoryName(file)!, "..", "..", "img", "XenoAtom.UI.svg"));
        var name = image.Root!.Name.Namespace;
        var gradients = image.Descendants(name + "linearGradient").ToDictionary(static gradient => $"url(#{gradient.Attribute("id")!.Value})");
        var paths = image.Descendants(name + "path").ToArray();
        Assert.HasCount(paths.Length, Logo.Parts);
        foreach (var (path, (shape, colors)) in paths.Zip(Logo.Parts))
        {
            Assert.AreEqual(GeometryPath.Parse(path.Attribute("d")!.Value).ToSvgString(), shape.ToSvgString());
            var gradient = gradients[path.Attribute("fill")!.Value];
            Assert.AreEqual(new PointF64(Read(gradient, "x1"), Read(gradient, "y1")), colors.Start);
            Assert.AreEqual(new PointF64(Read(gradient, "x2"), Read(gradient, "y2")), colors.End);
            var stops = gradient.Elements().Select(static stop => new GradientStop(Read(stop, "offset"), Color.Parse(stop.Attribute("stop-color")!.Value))).ToArray();
            CollectionAssert.AreEqual(stops, colors.Stops.ToArray());
        }

        static double Read(XElement element, string attribute) => double.Parse(element.Attribute(attribute)!.Value, CultureInfo.InvariantCulture);
    }
}
