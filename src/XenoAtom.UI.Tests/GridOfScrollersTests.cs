// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A grid asks its visuals how large they want to be with endless room. What scrolls must not keep something of that answer when it gets its real width.</summary>
[TestClass]
public sealed class GridOfScrollersTests
{
    [TestMethod]
    [DataRow(460)]
    [DataRow(1000)]
    public void TilesInAGrid_AreAsHighAsWithoutIt(int width)
    {
        var isWide = new State<bool>(false);
        var items = new BindableList<string>();
        TileView<string, string> list = null!;
        using var app = new TestApplication(() =>
        {
            list = new TileView<string, string>(items, static item => item) { ItemContent = static (_, _) => new Shape(.66), TileWidth = 100, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
            return new Window("Test") { Width = width, Height = 300, Content = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }.Columns(Track.Share(1), Track.Auto).Rows(Track.Share(1)).Cell(0, 0, list).Cell(0, 1, new If(() => !isWide.Value, static () => new TextBlock("") { Width = 120 })) };
        });
        app.FinishMotion();
        app.Run(() => items.Add("a"));
        app.FinishMotion();
        AssertShape();
        app.Run(() => items.AddRange(Enumerable.Range(0, 30).Select(static i => $"{i}")));
        app.FinishMotion();
        AssertShape();
        app.Run(() => isWide.Value = true);
        app.FinishMotion();
        AssertShape();
        app.Run(() => isWide.Value = false);
        app.FinishMotion();
        AssertShape();

        // Another folder: all items are other ones, and in groups.
        app.Run(() =>
        {
            list.GroupBy(static item => item[..1]);
            items.Clear();
            items.AddRange(Enumerable.Range(100, 300).Select(static i => $"{i}"));
        });
        app.FinishMotion();
        AssertShape();

        void AssertShape()
        {
            var tile = app.FindAll(Role.ListItem).First().Bounds;
            Assert.AreEqual(tile.Width * .66, tile.Height, 12, $"{tile}");
        }
    }

    [TestMethod]
    [DataRow(300)]
    [DataRow(900)]
    public void AScrolledPicture_InAGrid_HasTheHeightForItsWidth(int height)
    {
        var picture = new Shape(.625);
        using var app = new TestApplication(() => new Window("Test")
        {
            Width = 420,
            Height = height,
            Content = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }.Columns(Track.Share(1), Track.Auto).Rows(Track.Share(1))
                .Cell(0, 0, new ScrollViewer(new VStack(picture, new TextBlock("Text") { Height = 200 }) { HorizontalAlignment = HorizontalAlignment.Stretch }) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }),
        });
        app.FinishMotion();
        Assert.AreEqual(picture.Size.Width * .625, picture.Size.Height, 1.5, $"{picture.Size}");
    }

    /// <summary>Something whose height follows from its width, such as a picture.</summary>
    private sealed class Shape(double ratio) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context)
        {
            // An answer for endless room counts for less room too when it fits. So it asks for more than any place has.
            var width = double.IsFinite(context.Constraints.MaxWidth) ? context.Constraints.MaxWidth : 10_000;
            return new SizeHints(context.RoundUp(new SizeF64(width, width * ratio))) { GrowX = 1, ShrinkX = 1 };
        }
    }
}
