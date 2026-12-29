// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Visuals share pictures. Whoever looks at the window must not see how.</summary>
[TestClass]
public sealed class GroupTests
{
    [TestMethod]
    public void ManyVisuals_HaveSeveralGroups()
    {
        var rows = Enumerable.Range(0, 100).Select(static _ => new HStack([.. Enumerable.Range(0, 30).Select(static _ => new Probe(3, 3))])).ToArray();
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 400, Content = new VStack([.. rows]) });
        Assert.IsTrue(rows.All(static row => row.StartsGroup));

        var probes = rows.SelectMany(static row => row.Children.ToArray()).Cast<Probe>().ToArray();
        Array.ForEach(probes, static probe => probe.Take());
        ((Probe)rows[7].Children[3]).Fill = ThemeColor.Signal;
        app.Turn();
        Assert.AreEqual(30, probes.Sum(static probe => probe.Take().Rendered), "One group is recorded again.");
    }

    [TestMethod]
    public void Groups_KeepTheOrderOfDrawing()
    {
        // The second visual has a group of its own, and lies between the first and the third one.
        var middle = new Pile([.. Enumerable.Range(0, 30).Select(static _ => new Probe(20, 20) { Fill = ThemeColor.Signal })]);
        var (below, above) = (new Probe(30, 30), new Probe(10, 10) { Fill = ThemeColor.Fault });
        using var app = new TestApplication(() => new Window("Test") { Width = 40, Height = 40, Content = new Pile(below, middle, above) });
        Assert.IsTrue(middle.StartsGroup);
        var picture = app.Capture();
        var theme = app.Application.Theme;
        AssertColor(theme[ThemeColor.Fault], picture, 5);
        AssertColor(theme[ThemeColor.Signal], picture, 15);
        AssertColor(theme[ThemeColor.Accent], picture, 25);
        AssertColor(theme[ThemeColor.Plate], picture, 35);

        static void AssertColor(Color expected, Bitmap picture, int position)
        {
            var pixel = new PictureRecorder().ToBitmap(new Size32(1, 1), new RenderOptions { Background = expected });
            Assert.AreEqual(Convert.ToHexString(pixel.Pixels), Convert.ToHexString(picture.GetRow(position).Slice(position * pixel.Pixels.Length, pixel.Pixels.Length)), $"{position}");
        }
    }

    /// <summary>All visuals in the same place, the last one on top.</summary>
    private sealed class Pile(params ReadOnlySpan<Visual> children) : Panel(children);
}
