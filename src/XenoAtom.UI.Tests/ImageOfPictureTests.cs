// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>An <see cref="Image"/> with a <see cref="PictureImage"/>, such as one of an SVG file: it is drawn with the pixels that it has on the screen.</summary>
[TestClass]
public sealed class ImageOfPictureTests
{
    // While a window is pulled, its size changes in each frame.
    private static readonly TimeSpan s_frame = TimeSpan.FromMilliseconds(16);
    private static readonly TimeSpan s_rest = TimeSpan.FromMilliseconds(120);

    [TestMethod]
    public void Image_KeepsTheContract()
    {
        // To move it needs no new pixels. Another picture does.
        var picture = CreateLine(10, 10);
        ControlContract.Verify(
            () => new Image(picture) { Name = "Line", Width = 40, Height = 40 },
            new ContractOptions { Change = static image => image.Margin = new InsetsF64(image.Margin.Left == 0 ? 4 : 0) });
    }

    /// <summary>The picture has 10 pixels for a place of 40 units. Enlarged pixels would have a soft edge beside the line.</summary>
    [TestMethod]
    [DataRow(1, false)]
    [DataRow(1.25, false)]
    [DataRow(2, false)]
    [DataRow(1.25, true)]
    public void ItIsSharp_AtEachScale(double scale, bool isRightToLeft)
    {
        var image = new Image(CreateLine(10, 10)) { Width = 40, Height = 40 };
        using var app = Show(image, scale);
        if (isRightToLeft)
        {
            app.Run(() => app.Window.FlowDirection = FlowDirection.RightToLeft);
            app.Turn();
        }

        Assert.AreEqual(new Size32((int)(40 * scale), (int)(40 * scale)), image.Shown!.Size);

        // A picture is never mirrored: the line is right of the middle in both directions.
        AssertLine(app, image, scale, 20, 24);
    }

    [TestMethod]
    public void AnotherScale_IsSharpInTheSameFrame()
    {
        var image = new Image(CreateLine(10, 10)) { Width = 40, Height = 40 };
        using var app = Show(image, 1);
        app.SetScale(2);
        app.Turn();
        Assert.AreEqual(new Size32(80, 80), image.Shown!.Size);
        AssertLine(app, image, 2, 20, 24);
    }

    [TestMethod]
    public void AnotherSource_IsSharpInTheSameFrame()
    {
        var (first, second) = (CreateLine(10, 10), CreateLine(10, 10, line: 2));
        var image = new Image(first) { Width = 40, Height = 40 };
        using var app = Show(image, 2);
        app.Run(() => image.Source = second);
        app.Turn();
        AssertLine(app, image, 2, 8, 12);
        var shown = (PictureImage)image.Shown!;
        Assert.AreSame(second.Picture, shown.Picture);
        Assert.AreEqual(new Size32(80, 80), shown.Size);

        // The part of the picture is new, and the picture is the same. An app zooms in this way.
        app.Run(() => image.Source = new PictureImage(second.Picture, new RectF64(0, 0, 5, 5), new Size32(10, 10)));
        app.Turn();
        AssertLine(app, image, 2, 16, 24);
    }

    /// <summary>Only a place that changes can do so in each frame. All other changes are seen at once.</summary>
    [TestMethod]
    public void AnotherFitOrShape_IsSharpInTheSameFrame()
    {
        var image = new Image(CreateLine(20, 10)) { Width = 40, Height = 40 };
        using var app = Show(image, 1);
        app.Run(() => image.Fit = ImageFit.Cover);
        app.Turn();
        Assert.AreEqual(new Size32(80, 40), image.Shown!.Size);
        app.Run(() =>
        {
            var source = (PictureImage)image.Source!;
            image.Source = new PictureImage(source.Picture, source.Area, new Size32(30, 10)) { BlendSpace = source.BlendSpace };
        });
        app.Turn();
        Assert.AreEqual(new Size32(120, 40), image.Shown!.Size);
    }

    [TestMethod]
    public void WhileNothingChanges_ItIsTheSameImage()
    {
        var (image, other) = (new Image(CreateLine(10, 10)) { Width = 40, Height = 40 }, new TextBlock("One"));
        using var app = TestApplication.Show(new HStack(image, other));
        app.FinishMotion();
        var shown = image.Shown;
        app.Run(() => other.Text = "Two");
        app.Turn();
        app.Run(() => image.Margin = new InsetsF64(8));
        app.Turn();
        Assert.AreSame(shown, image.Shown);
        Assert.AreNotSame(image.Source, shown);
    }

    [TestMethod]
    public void AnImageWithTheRightPixels_IsShownItself()
    {
        var image = new Image(CreateLine(10, 10)) { Width = 10, Height = 10 };
        using var app = Show(image, 1);
        Assert.AreSame(image.Source, image.Shown);
    }

    /// <summary>A wide picture in a square place. With <see cref="ImageFit.Cover"/> its left and right sides are cut off, and its pixels are still those of the screen.</summary>
    [TestMethod]
    [DataRow(1.25)]
    [DataRow(2)]
    public void Cover_CutsOff_AndIsSharp(double scale)
    {
        var image = new Image(CreateLine(20, 10, line: 10)) { Width = 40, Height = 40, Fit = ImageFit.Cover };
        using var app = Show(image, scale);
        Assert.AreEqual(new Size32((int)(80 * scale), (int)(40 * scale)), image.Shown!.Size);
        AssertLine(app, image, scale, 20, 24);
    }

    [TestMethod]
    public void ItsShape_IsKept()
    {
        var image = new Image(CreateLine(20, 10)) { Width = 40, Height = 40 };
        using var app = Show(image, 1);
        Assert.AreEqual(new Size32(40, 20), image.Shown!.Size);
        var picture = app.Capture();
        var rows = Enumerable.Range(0, 40).Where(y => picture.GetRow(y)[4 * 2] > 250).ToArray();
        CollectionAssert.AreEqual(Enumerable.Range(10, 20).ToArray(), rows);
    }

    /// <summary>In the middle of a place it begins with a whole pixel too.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void InTheMiddle_ItIsOnWholePixels(double scale)
    {
        for (var width = 40d; width < 46; width += 1 / scale)
        {
            var image = new Image(CreateLine(10, 10)) { Width = width, Height = 40 };
            using var app = Show(image, scale);
            var pixels = image.Shown!.Size.Width;
            var row = app.Capture().GetRow((int)(20 * scale));
            var start = (int)Math.Floor((Math.Round(width * scale) - pixels) / 2);
            Assert.AreEqual(255, row[4 * start], 1, $"{width} units");
            Assert.AreEqual(255, row[4 * (start + pixels - 1)], 1, $"{width} units");
            Assert.IsLessThan(100, row[4 * (start + pixels)], $"{width} units");
        }
    }

    [TestMethod]
    public void ItsBlendSpace_IsKept()
    {
        var recorder = new PictureRecorder();
        recorder.FillRect(new RectF64(0, 0, 10, 10), Colors.White);
        recorder.FillRect(new RectF64(0, 0, 10, 10), Colors.Black.WithAlpha(.5));
        var picture = recorder.Finish();
        foreach (var (space, expected) in new[] { (BlendSpace.EncodedSrgb, 128), (BlendSpace.Linear, 188) })
        {
            using var app = Show(new Image(new PictureImage(picture, new RectF64(0, 0, 10, 10), new Size32(10, 10)) { BlendSpace = space }) { Width = 40, Height = 40 }, 1);
            Assert.AreEqual(expected, app.Capture().GetRow(20)[80], 1);
        }
    }

    /// <summary>To draw a file with filters can take 50 ms with the CPU. So the last pixels are stretched while an edge is pulled, and the sharp ones come when it rests.</summary>
    [TestMethod]
    public void WhileTheSizeChanges_TheLastPixelsStay()
    {
        var image = new Image(CreateLine(10, 10)) { Width = 40, Height = 40 };
        using var app = Show(image, 1);
        var shown = image.Shown;
        for (var side = 41; side <= 80; side++)
        {
            app.Run(() => (image.Width, image.Height) = (side, side));
            app.Advance(s_frame);
            Assert.AreSame(shown, image.Shown, $"{side} units");
        }

        // It fills the new place also until then.
        Assert.IsGreaterThan(250, app.Capture().GetRow(78)[4 * 2]);
        app.Advance(s_rest);
        Assert.AreEqual(new Size32(80, 80), image.Shown!.Size);
        AssertLine(app, image, 1, 40, 48);

        // Now nothing waits any more.
        var frames = app.FrameCount;
        app.Advance(TimeSpan.FromSeconds(5));
        Assert.AreEqual(frames, app.FrameCount);
    }

    /// <summary>Only another number of pixels is a change. A place that gets wider and narrower beside the picture must not keep it soft for ever.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhileOnlyTheRoomAroundItChanges_ItGetsSharp(bool isNewSource)
    {
        var image = new Image(CreateLine(10, 10)) { Width = 100, Height = 40 };
        using var app = Show(image, 1);
        app.Run(() => image.Height = 80);
        for (var i = 0; i < 12; i++)
        {
            app.Run(() =>
            {
                image.Width = 100 + (i % 2);
                if (isNewSource)
                {
                    var source = (PictureImage)image.Source!;
                    image.Source = new PictureImage(source.Picture, source.Area, source.Size) { BlendSpace = source.BlendSpace };
                }
            });
            app.Advance(s_frame);
        }

        Assert.AreEqual(new Size32(80, 80), image.Shown!.Size);
    }

    /// <summary>A picture has at least one pixel, but a place without a width or a height shows nothing of it.</summary>
    [TestMethod]
    [DataRow(ImageFit.Contain, 0, 40)]
    [DataRow(ImageFit.Cover, 0, 40)]
    [DataRow(ImageFit.Fill, 0, 40)]
    [DataRow(ImageFit.Contain, 40, 0)]
    [DataRow(ImageFit.Cover, 40, 0)]
    [DataRow(ImageFit.Fill, 40, 0)]
    public void APlaceWithoutRoom_ShowsNothing(ImageFit fit, double width, double height)
    {
        var image = new Image(CreateLine(10, 10)) { Width = width, Height = height, Fit = fit, Margin = new InsetsF64(10) };
        using var app = Show(image, 1);
        var picture = app.Capture();
        for (var y = 0; y < 60; y++)
        {
            var row = picture.GetRow(y);
            for (var x = 0; x < 60; x++)
            {
                Assert.IsLessThan(100, row[4 * x], $"{x}, {y}");
            }
        }
    }

    [TestMethod]
    public void ASizeThatComesBack_NeedsNoNewPixels()
    {
        var image = new Image(CreateLine(10, 10)) { Width = 40, Height = 40 };
        using var app = Show(image, 1);
        var shown = image.Shown;
        foreach (var side in new[] { 50, 60, 40 })
        {
            app.Run(() => (image.Width, image.Height) = (side, side));
            app.Advance(s_frame);
        }

        app.Advance(s_rest);
        Assert.AreSame(shown, image.Shown);
    }

    [TestMethod]
    public void AHiddenImage_IsNotDrawn_AndIsSharpWhenItComes()
    {
        var image = new Image(CreateLine(10, 10)) { Width = 40, Height = 40 };
        using var app = Show(image, 1);
        var shown = image.Shown;
        app.Run(() => image.IsVisible = false);
        app.Turn();
        app.Run(() => (image.Width, image.Height) = (80, 80));
        app.Advance(s_rest);
        Assert.AreSame(shown, image.Shown);
        app.Run(() => image.IsVisible = true);
        app.Turn();
        Assert.AreEqual(new Size32(80, 80), image.Shown!.Size);
    }

    [TestMethod]
    public void AHiddenImage_ThatComesBackWithTheSameSize_NeedsNoNewPixels()
    {
        var image = new Image(CreateLine(10, 10)) { Width = 40, Height = 40 };
        using var app = Show(image, 1);
        var shown = image.Shown;
        app.Run(() => image.IsVisible = false);
        app.Turn();
        app.Run(() => image.IsVisible = true);
        app.Turn();
        Assert.AreSame(shown, image.Shown);
    }

    /// <summary>The timer of an image that has left the window does nothing any more, and the window shows it sharp when it comes back.</summary>
    [TestMethod]
    public void AnImageThatLeaves_CanComeBack()
    {
        var image = new Image(CreateLine(10, 10)) { Width = 40, Height = 40 };
        var stack = new VStack(image);
        using var app = TestApplication.Show(stack);
        app.Run(() => (image.Width, image.Height) = (60, 60));
        app.Advance(s_frame);
        app.Run(() => stack.Remove(image));
        app.Advance(s_rest);
        app.Run(() => stack.Add(image));
        app.Turn();
        Assert.AreEqual(new Size32(60, 60), image.Shown!.Size);
    }

    /// <summary>A place of any size works. The renderer takes fewer pixels when these are too many.</summary>
    [TestMethod]
    public void AHugePlace_IsNoError()
    {
        using var app = Show(new Image(CreateLine(10, 10)) { Width = 100_000, Height = 100_000 }, 2);
        Assert.AreEqual(1, app.Window.Content!.Children.Length);
    }

    /// <summary>Creates a white picture with a black line of one unit, and one pixel for each unit.</summary>
    private static PictureImage CreateLine(int width, int height, int line = 5)
    {
        var recorder = new PictureRecorder();
        recorder.FillRect(new RectF64(0, 0, width, height), Colors.White);
        recorder.FillRect(new RectF64(line, 0, line + 1, height), Colors.Black);
        return new PictureImage(recorder.Finish(), new RectF64(0, 0, width, height), new Size32(width, height));
    }

    /// <summary>Each pixel of the middle row is black in the line and white beside it, and none is gray.</summary>
    private static void AssertLine(TestApplication app, Image image, double scale, double from, double to)
    {
        var row = app.Capture().GetRow((int)(image.Size.Height * scale / 2));
        var start = (int)Math.Round(image.GetPositionInWindow().X * scale);
        for (var x = 0; x < image.Size.Width * scale; x++)
        {
            Assert.AreEqual(x >= from * scale && x < to * scale ? 0 : 255, row[4 * (start + x)], 1, $"pixel {x}");
        }
    }

    private static TestApplication Show(Image image, double scale)
    {
        image.HorizontalAlignment = HorizontalAlignment.Start;
        var app = new TestApplication(() => new Window("Image") { Content = new VStack(image) }, scale);
        app.FinishMotion();
        return app;
    }
}
