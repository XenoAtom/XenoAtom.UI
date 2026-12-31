// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using Gallery.Pages;
using Gallery.Shell;
using Pictures;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class GalleryPhotoTests
{
    [TestMethod]
    [DataRow("Image")]
    [DataRow("Tiles")]
    public void TheCode_FitsBesideTheExample(string page)
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = page }));
        app.Resize(new SizeF64(1500, 900));
        app.FinishMotion();
        var code = app.Find<ScrollViewer>(static viewer => viewer.Directions == ScrollDirections.Horizontal && viewer.Content is TextBlock { Kind: TextKind.Code }).Visual;
        Assert.AreEqual(0, code.MaxOffset.X);
    }

    [TestMethod]
    public void TheWall_KnowsTheShapeOfEachFile()
    {
        var readme = File.ReadAllText(Readme());
        foreach (var photo in SamplePhoto.All)
        {
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, photo.Path));
            var size = BitmapInfo.Read(file).Size;
            Assert.AreEqual(photo.Shape, (double)size.Width / size.Height, photo.Name);
            Assert.Contains($"[{photo.Name}]({Path.GetFileName(photo.Path)}) — {photo.Description}", readme);
        }

        static string Readme([CallerFilePath] string file = "") => Path.Combine(Path.GetDirectoryName(file)!, "..", "..", "samples", "Pictures", "readme.md");
    }

    [TestMethod]
    public void TheFrame_StaysInPlaceWhenThePhotoChanges()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Image" }), GalleryTests.WithPhotos);
        var poppy = SamplePhoto.All.Single(static p => p.Name == "Poppy");
        var image = app.Find(Role.Image, poppy.Description).As<Image>().Visual;
        Assert.IsNotNull(image.Shown);
        app.Resize(new SizeF64(1500, 900));
        app.WaitForImages();
        var size = image.Size;
        Assert.IsGreaterThan(300d, size.Width);
        Assert.IsGreaterThan(1.7, size.Width / size.Height);
        var examples = app.FindAll<Image>().Select(static node => node.Visual).Where(i => i != image && i.Path == image.Path).ToArray();
        CollectionAssert.AreEquivalent(Enum.GetValues<ImageFit>(), examples.Select(static i => i.Fit).ToArray());
        foreach (var example in examples)
        {
            Assert.IsGreaterThan(1.7, example.Size.Width / example.Size.Height);
        }

        app.Find(Role.ComboBox, "Photo").Click();
        app.Find(Role.ListItem, "Red dunes").Select();
        app.WaitForImages();
        Assert.IsTrue(image.NaturalSize.Height > image.NaturalSize.Width);
        Assert.AreEqual(size, image.Size);
        Assert.IsTrue(examples.All(i => i.Path == image.Path && i.Shown is not null));
        Assert.AreEqual(SamplePhoto.All.Single(static p => p.Name == "Red dunes").Description, image.Name);
    }

    [TestMethod]
    public void ScrollingThroughTheTiles_KeepsOnlyThumbnails()
    {
        var wall = new State<bool>(false);
        var tiles = DataPages.CreatePhotos(wall);
        tiles.Height = 288;
        using var app = new TestApplication(() => new Window("Photos") { Content = tiles, Width = 700, Height = 300 });
        app.Find(Role.List, "Photos").Focus();
        foreach (var value in new[] { false, true })
        {
            app.Run(() => wall.Value = value);
            app.PressKey(Key.Home);
            app.WaitForImages();
            for (var i = 0; i < tiles.ItemCount && tiles.Rows.GetLine(tiles.CurrentIndex).Last < tiles.ItemCount - 1; i++)
            {
                app.PressKey(Key.PageDown);
                app.FinishMotion();
                app.WaitForImages();
            }

            Assert.AreEqual(tiles.ItemCount - 1, tiles.Rows.GetLine(tiles.CurrentIndex).Last);
            Assert.AreEqual(SamplePhoto.All.Length, app.Application.Images.Count);
            Assert.IsLessThan(16L << 20, app.Application.Images.ByteCount);
        }
    }
}
