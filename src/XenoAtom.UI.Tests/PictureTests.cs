// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class PictureTests
{
    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(2.0)]
    public void Window_IsAsOnTheDisplay(double scale)
    {
        using var app = Create(scale);
        var picture = app.Inspector.Render(default);
        Assert.IsTrue(picture.IsReady);
        AssertEqual(app.Capture(), picture.Bitmap);
        Assert.AreEqual(app.Inspector.GetNode(app.Window), picture.Window);
        Assert.AreEqual(app.Inspector.Capture(default).Windows[0].Scene, picture.Scene);
        Assert.AreEqual(scale, picture.Scale);
        Assert.AreEqual(default, picture.Origin);
        Assert.IsFalse(picture.IsCut);
    }

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(3.0)]
    public void Part_HasThePixelsOfTheWindow(double scale)
    {
        using var app = Create(scale: 1.25);
        app.Find(Role.Button, "Save").Focus();
        var whole = app.Inspector.Render(new PictureRequest { Scale = scale }).Bitmap!;
        AssertIsIn(whole, app.Inspector.Render(new PictureRequest { Target = app.Find(Role.Button, "Save").Target, Scale = scale }));
        var random = new Random(3);
        for (var i = 0; i < 20; i++)
        {
            var region = RectF64.FromSize(random.NextDouble() * 150, random.NextDouble() * 80, 1 + (random.NextDouble() * 80), 1 + (random.NextDouble() * 40));
            AssertIsIn(whole, app.Inspector.Render(new PictureRequest { Region = region, Scale = scale }));
        }

        static void AssertIsIn(Bitmap whole, PictureResult part)
        {
            var (x, y) = ((int)Math.Round(part.Origin.X * part.Scale), (int)Math.Round(part.Origin.Y * part.Scale));
            var expected = new Bitmap(part.Bitmap!.Size, whole.Format, whole.Alpha, whole.Pixels[((y * whole.Stride) + (x * 4))..], whole.Stride);

            // The renderer rounds a few pixels in another way when they have other coordinates.
            Assert.IsTrue(BitmapComparison.Compare(expected, part.Bitmap, tolerance: 1).IsEqual);
            Assert.IsLessThanOrEqualTo(part.Bitmap.Width * part.Bitmap.Height / 500, BitmapComparison.Compare(expected, part.Bitmap).DifferentPixels);
        }
    }

    [TestMethod]
    public void Edges_GoOutwardToWholePixels()
    {
        using var app = Create(scale: 1.25);
        var picture = app.Inspector.Render(new PictureRequest { Region = RectF64.FromSize(8.1, 8, 16, 16) });
        Assert.AreEqual(new Size32(21, 20), picture.Bitmap!.Size);
        Assert.AreEqual(new PointF64(8, 8), picture.Origin);
        picture = app.Inspector.Render(new PictureRequest { Region = RectF64.FromSize(8, 8, .001, .001) });
        Assert.AreEqual(new Size32(1, 1), picture.Bitmap!.Size);
    }

    [TestMethod]
    public void Focus_IsInThePictureOfAControl()
    {
        using var app = Create(scale: 1);
        var request = new PictureRequest { Target = app.Find(Role.Button, "Save").Target };
        var before = app.Inspector.Render(request).Bitmap!;
        app.PressKey(Input.Key.Tab);
        var after = app.Inspector.Render(request).Bitmap!;
        var comparison = BitmapComparison.Compare(before, after);
        Assert.IsGreaterThan(0, comparison.DifferentPixels);
        Assert.IsLessThan((int)PictureRequest.DefaultPadding, comparison.Bounds.Left, "The mark is around the button.");
        Assert.IsGreaterThan(0, comparison.Bounds.Left, "And all of it is in the picture.");
    }

    [TestMethod]
    public void WhatCannotBeSeen_IsTold()
    {
        var gone = new Button("gone");
        var stack = new VStack(gone, new Probe(100, 150) { Name = "half" }, new Probe(100, 50) { Name = "below" });
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = stack });
        var half = app.Inspector.Render(new PictureRequest { Target = app.Find(Role.Group, "half").Target, Padding = 0 });
        Assert.IsTrue(half.IsReady && half.IsCut);
        Assert.IsLessThan(100, half.Bitmap.Height);
        var below = app.Inspector.Render(new PictureRequest { Target = app.Find(Role.Group, "below").Target });
        Assert.AreEqual(PictureStatus.NotVisible, below.Status);
        Assert.IsFalse(below.IsReady);
        Assert.AreEqual(PictureStatus.NotVisible, app.Inspector.Render(new PictureRequest { Region = RectF64.FromSize(500, 0, 10, 10) }).Status);
        var target = app.Inspector.GetNode(gone);
        stack.Remove(gone);
        Assert.AreEqual(PictureStatus.Gone, app.Inspector.Render(new PictureRequest { Target = target }).Status);
    }

    [TestMethod]
    public void AClip_CutsThePictureToo()
    {
        var wide = new Probe(150, 40) { Name = "wide" };
        var hidden = new Probe(20, 20) { Name = "hidden", IsVisible = false };
        using var app = new TestApplication(() => new Window("Test")
        {
            Width = 200,
            Height = 100,
            Content = new VStack(new VStack(wide) { Width = 60, Height = 32, ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Start }, hidden),
        }, scale: 1.25);
        AssertEqual(app.Capture(), app.Inspector.Render(default).Bitmap!);
        var target = app.Inspector.GetNode(wide);
        var result = app.Inspector.Render(new PictureRequest { Target = target });
        Assert.IsTrue(result.IsCut);
        Assert.AreEqual(new SizeF64(60, 32), app.Inspector.GetDetails(target)!.VisibleBounds.Size);
        Assert.AreEqual(PictureStatus.NotVisible, app.Inspector.Render(new PictureRequest { Target = app.Inspector.GetNode(hidden) }).Status);
    }

    [TestMethod]
    public void BadRequests_Fail()
    {
        using var app = Create(scale: 1);
        Throws(new PictureRequest { Scale = -1 });
        Throws(new PictureRequest { Scale = double.NaN });
        Throws(new PictureRequest { Scale = double.PositiveInfinity });
        Throws(new PictureRequest { Scale = 1000 });
        Throws(new PictureRequest { Scale = double.MaxValue });
        Throws(new PictureRequest { Padding = -1 });
        Throws(new PictureRequest { Padding = double.NaN });
        Throws(new PictureRequest { Region = default(RectF64) });
        Throws(new PictureRequest { Region = RectF64.FromSize(0, 0, 10, double.PositiveInfinity) });
        Throws(new PictureRequest { Region = new RectF64(10, 10, 0, 0) });
        app.Application.Show(new Window("Other"));
        app.Turn();
        Throws(default);

        void Throws(PictureRequest request) => Assert.ThrowsExactly<ArgumentException>(() => app.Inspector.Render(request));
    }

    [TestMethod]
    public void AWindowWithoutAScene_IsNotReady()
    {
        using var app = Create(scale: 1);
        var other = new Window("Other");
        app.Application.Show(other);
        Assert.AreEqual(PictureStatus.NotReady, app.Inspector.Render(new PictureRequest { Target = app.Inspector.GetNode(other) }).Status);
        app.Turn();
        Assert.IsTrue(app.Inspector.Render(new PictureRequest { Target = app.Inspector.GetNode(other) }).IsReady);
    }

    [TestMethod]
    public void ACopy_DoesNotChangeWithTheScene()
    {
        var text = new State<string>("before");
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(new TextBlock(() => $"{text.Value}"), new Button("Go")) });
        var before = app.Inspector.Render(default).Bitmap!;
        var copy = PictureDrawing.Create(app.Window, default, scenes: null);
        for (var i = 0; i < 20; i++)
        {
            text.Value = $"after {i}";
            app.Turn();
        }

        AssertEqual(before, copy.Draw().Bitmap!);
        Assert.IsFalse(BitmapComparison.Compare(before, app.Inspector.Render(default).Bitmap!).IsEqual);
    }

    [TestMethod]
    public void Pictures_GiveTheirMemoryBack()
    {
        using var app = Create(scale: 1);
        var center = app.Find(Role.Button, "Save").Bounds.Center;
        for (var i = 0; i < 50; i++)
        {
            app.Inspector.Render(default);
        }

        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.MovePointer(center);
            app.LeavePointer();
        }));
    }

    [TestMethod]
    public void RenderAsync_HasWhatHasJustChanged()
    {
        var isWide = new State<bool>(false);
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(new TextBlock(() => isWide.Value ? $"a long text" : $"a")) });
        var before = app.Inspector.Render(default);
        isWide.Value = true;
        AssertEqual(before.Bitmap!, app.Inspector.Render(default).Bitmap!);
        var task = app.Inspector.RenderAsync(default);
        Assert.IsFalse(task.IsCompleted);
        app.Turn();
        var after = task.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
        Assert.AreEqual(before.Scene + 1, after.Scene);
        Assert.IsFalse(BitmapComparison.Compare(before.Bitmap!, after.Bitmap!).IsEqual);
    }

    [TestMethod]
    public void RenderAsync_UpdatesAHiddenWindow()
    {
        var probe = new Probe(50, 50);
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = probe });
        app.Inspector.Render(default);
        app.Window.View!.StateChanged(WindowState.Hidden);
        app.Turn();
        probe.Fill = ThemeColor.Signal;
        app.Turn();
        var frames = app.FrameCount;
        var old = app.Inspector.Render(default);
        var task = app.Inspector.RenderAsync(default);
        app.Turn();
        var hidden = task.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
        Assert.AreEqual(old.Scene + 1, hidden.Scene);
        Assert.IsFalse(BitmapComparison.Compare(old.Bitmap!, hidden.Bitmap!).IsEqual);
        Assert.AreEqual(frames, app.FrameCount, "Nobody sees it, so nothing is drawn on the display.");
        app.Window.View!.StateChanged(default);
        app.Turn();
        AssertEqual(hidden.Bitmap!, app.Inspector.Render(default).Bitmap!);
    }

    [TestMethod]
    public void RenderAsync_EndsWithItsErrorAndWithTheApp()
    {
        using var app = Create(scale: 1);
        Assert.IsTrue(app.Inspector.RenderAsync(new PictureRequest { Scale = -1 }).IsFaulted);
        var tooLarge = app.Inspector.RenderAsync(new PictureRequest { Scale = 1000 });
        app.Turn();
        Assert.ThrowsExactly<ArgumentException>(() => tooLarge.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult());
        using var cancellation = new CancellationTokenSource();
        var canceled = app.Inspector.RenderAsync(default, cancellation.Token);
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => canceled.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult());
        var last = app.Inspector.RenderAsync(default);
        app.Dispose();
        Assert.Throws<OperationCanceledException>(() => last.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult());
    }

    [TestMethod]
    public void Numbers_AreOnThePicture()
    {
        using var app = Create(scale: 1);
        var plain = app.Inspector.Render(default).Bitmap!;
        var marked = app.Inspector.Render(new PictureRequest { ShowNumbers = true }).Bitmap!;
        var differences = BitmapComparison.Compare(plain, marked);
        Assert.IsFalse(differences.IsEqual);
        AssertEqual(plain, app.Inspector.Render(default).Bitmap!);
    }

    private static TestApplication Create(double scale) => new(() => new Window("Test")
    {
        Width = 240,
        Height = 133,
        Content = new Plate(new VStack("A text", new Button("Save").Primary(), new HStack(new Button("Other"), "end").Spacing(7)).Spacing(9).Margin(11.3)),
    }, scale);

    private static void AssertEqual(Bitmap expected, Bitmap actual)
    {
        var comparison = BitmapComparison.Compare(expected, actual);
        Assert.IsTrue(comparison.IsEqual, comparison.ToString());
    }
}