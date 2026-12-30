// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class ScaleTests
{
    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(1.75)]
    [DataRow(2.0)]
    public void Pointer_HitsWhatItShows(double scale)
    {
        // Sizes that end inside of a pixel.
        var targets = new[] { new Target(33.3, 21.7), new Target(17.9, 30.1), new Target(41.1, 11.3) };
        using var app = new TestApplication(() => new Window("Test") { Width = 120, Height = 90, Content = new VStack(targets).Spacing(3.3).Padding(5.1) }, scale);
        var picture = app.Capture();
        var background = picture.GetRow(0)[..4].ToArray();
        var differences = 0;
        for (var y = 0; y < picture.Size.Height; y++)
        {
            for (var x = 0; x < picture.Size.Width; x += 3)
            {
                app.MovePointer(new PointF64((x + .5) / scale, (y + .5) / scale));
                var isShown = !picture.GetRow(y).Slice(x * 4, 4).SequenceEqual(background);
                if (isShown != targets.Any(static target => target.IsHovered))
                {
                    differences++;
                }
            }
        }

        Assert.AreEqual(0, differences);
    }

    [TestMethod]
    public void WindowOnAnotherDisplay_KeepsItsSize()
    {
        var window = new Window("Test") { Width = 300, Height = 200, Content = new TextBlock("Text") };
        using var app = new TestApplication(() => window);
        foreach (var scale in new[] { 1.25, 2, 1.5, 1 })
        {
            app.FindWindow("Test").SetScale(scale);
            app.Turn();
            Assert.AreEqual((new SizeF64(300, 200), scale), (window.Size, window.Scale));
            Assert.AreEqual(new Size32((int)(300 * scale), (int)(200 * scale)), app.Capture().Size);
        }
    }

    private sealed class Target(double width, double height) : Visual
    {
        protected internal override bool IsPointerTarget => true;

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(width, height));

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, ThemeColor.Accent);
    }
}
