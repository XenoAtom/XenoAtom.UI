// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Gallery.Looks;
using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The logo and the name at the top of the gallery.</summary>
[TestClass]
public sealed partial class GalleryBannerTests
{
    /// <summary>The code has the shapes and the colors of the logo once more. Who changes the file changes the code too.</summary>
    [TestMethod]
    public void Logo_IsTheOneOfTheFile() => VerifyLogo();

    /// <summary>The files in <c>img</c> show the banner with the shapes and the colors of the code. With <c>UPDATE_BANNER=1</c> this test writes them.</summary>
    [TestMethod]
    [DataRow("XenoAtom.UI.banner.svg", false)]
    [DataRow("XenoAtom.UI.banner.dark.svg", true)]
    public void Banner_IsTheOneOfTheFile(string name, bool isDark)
    {
        var file = Path.Combine(FindImages(), name);
        var expected = BannerSvg.Create(isDark ? BannerColors.Dark : BannerColors.Light);
        if (Environment.GetEnvironmentVariable("UPDATE_BANNER") == "1")
        {
            File.WriteAllText(file, expected);
        }

        // Another processor can round the last digit in another way.
        var actual = File.ReadAllText(file).ReplaceLineEndings("\n");
        Assert.AreEqual(Value.Replace(expected, "?"), Value.Replace(actual, "?"));
        foreach (var (a, b) in Value.Matches(expected).Zip(Value.Matches(actual)))
        {
            var isSame = a.Value[0] == '#'
                ? Enumerable.Range(0, 3).All(i => Math.Abs(ReadHex(a.Value, i) - ReadHex(b.Value, i)) <= 1)
                : Math.Abs(double.Parse(a.Value, CultureInfo.InvariantCulture) - double.Parse(b.Value, CultureInfo.InvariantCulture)) < .02;
            Assert.IsTrue(isSame, $"{a.Value} in the code is {b.Value} in {name}, at {b.Index}.");
        }

        static int ReadHex(string color, int part) => int.Parse(color.AsSpan(1 + (part * 2), 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    }

    [TestMethod]
    [DataRow("Wide", 1100, "")]
    [DataRow("Light", 1100, "--theme Aubade")]
    [DataRow("Narrow", 420, "")]
    [DataRow("Contrast", 1100, "--theme Marcato --right-to-left")]
    [DataRow("Draft", 900, "--skin Draft --accent Rose")]
    public void Banner_LooksRight(string name, double width, string args)
    {
        using var app = Show(width, args);
        app.Capture(app.Find(Role.Image, "XenoAtom.UI").Bounds).Verify(name);
    }

    [TestMethod]
    public void ItStandsStill_AlsoUnderThePointer()
    {
        using var app = Show(1100, "", hasMotion: true);
        Assert.IsNull(app.Platform.NextFrame);
        app.Find(Role.Image, "XenoAtom.UI").Hover();
        Assert.IsNull(app.Platform.NextFrame);
    }

    /// <summary>At each width everything is inside, and no band goes over the letters.</summary>
    [TestMethod]
    public void Shapes_FitAtEachWidth()
    {
        for (var width = 100d; width <= 2400; width += 3)
        {
            var shape = BannerShape.Find(width);
            var message = string.Create(CultureInfo.InvariantCulture, $"{width} units, {shape}");
            Assert.AreEqual(width, shape.Width * shape.Scale, 1e-6, message);
            var bands = shape.CreateLine(BannerShape.Bands.Length * shape.Band / 2).Build();
            var stroke = new Stroke(BannerShape.Bands.Length * shape.Band);
            foreach (var (path, start, at, size) in new[] { (Logo.Name, 0, shape.Name, shape.NameSize), (Logo.Suffix, Logo.NameLength, shape.Name, shape.NameSize), (Logo.Tagline, 0, shape.Tagline, shape.TaglineSize) })
            {
                var bounds = path.Bounds;
                var letters = RectF64.FromSize(at.X + ((start + bounds.Left) * size / 100), at.Y + (bounds.Top * size / 100), bounds.Width * size / 100, bounds.Height * size / 100);
                Assert.IsTrue(letters.Left >= 20 && letters.Top >= 20 && letters.Right <= shape.Width - 20 && letters.Bottom <= shape.Height - 10, message);
                for (var share = 0d; share <= 1; share += 1d / 32)
                {
                    var x = letters.Left + (letters.Width * share);
                    Assert.IsFalse(bands.StrokeContains(new(x, letters.Top), stroke) || bands.StrokeContains(new(x, letters.Bottom), stroke), message);
                }
            }
        }
    }

    /// <summary>The ground goes to the lower edge, also where the height is not a whole number of pixels.</summary>
    [TestMethod]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void TheGround_FillsAllPixels(double scale)
    {
        Image? banner = null;
        using var app = new TestApplication(() =>
        {
            var window = new Window("Banner");
            banner = Banner.Create(new GalleryLook(Application.Current, window, new GalleryOptions { Theme = ThemeChoice.Nocturne }));
            window.Content = new VStack(banner);
            return window;
        }, scale);
        for (var width = 80d; width < 120; width += 8 / scale)
        {
            app.Resize(new SizeF64(width, 200));
            var rows = new List<byte[]>();
            foreach (var background in new[] { ThemeColor.Plate, ThemeColor.Accent })
            {
                app.Run(() => app.Window.Background = background);
                app.FinishMotion();
                var picture = app.Capture();
                rows.Add(picture.GetRow((int)Math.Round(banner!.Size.Height * scale) - 1).Slice((int)(width * scale / 2) * 4, 40).ToArray());
            }

            CollectionAssert.AreEqual(rows[0], rows[1], $"The background shines through the last row at {width} units.");
        }
    }

    private static TestApplication Show(double width, string args, bool hasMotion = false)
    {
        Assert.IsTrue(GalleryOptions.TryParse(args.Split(' ', StringSplitOptions.RemoveEmptyEntries), out var options, out var error), error);
        var app = new TestApplication(() => MainWindow.Create(options), new TestOptions { HasMotion = hasMotion });
        app.Resize(new SizeF64(width, 700));
        app.FinishMotion();
        if (app.Exists(Role.RadioButton, "Touch"))
        {
            app.Find(Role.ToggleButton, "Look").Press();
            app.FinishMotion();
        }

        return app;
    }

    /// <summary>A number or a color.</summary>
    [GeneratedRegex(@"#[0-9A-F]{6}|-?[0-9]+(\.[0-9]+)?")]
    private static partial Regex Value { get; }

    private static string FindImages([CallerFilePath] string file = "") => Path.Combine(Path.GetDirectoryName(file)!, "..", "..", "img");

    private static void VerifyLogo()
    {
        var image = XDocument.Load(Path.Combine(FindImages(), "XenoAtom.UI.svg"));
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
