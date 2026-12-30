// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>The CPU draws into images that the window system shows in turns, as on Wayland. Here the window system is played, and reads only what is told as changed.</summary>
[TestClass]
public sealed class SoftwareSurfacesTests
{
    private static readonly Color[] s_colors = [Colors.Red, Colors.Blue, Colors.Green, Colors.Yellow, Colors.White];

    [TestMethod]
    public void ImagesInTurns_ShowEachFrame()
    {
        var pixels = new PlayedPixels(); // The surface disposes it
        using var surfaces = new SoftwareSurfaces();
        using var surface = surfaces.Create(pixels);
        var random = new Random(5);
        var (picture, size) = (new PictureRecorder(), new Size32(60, 40));
        for (var i = 0; i < 400; i++)
        {
            if (random.Next(20) == 0)
            {
                size = new Size32(random.Next(30, 80), random.Next(30, 60));
            }

            picture.Clear();
            for (var part = 0; part < 3; part++)
            {
                picture.FillRect(RectF64.FromSize(random.Next(70), random.Next(50), 9, 7), s_colors[random.Next(s_colors.Length)]);
            }

            // Sometimes the window system still reads all images, and then the frame comes later.
            pixels.IsBusy = random.Next(6) == 0;
            pixels.Step = random.Next(1, 4);
            if (random.Next(15) == 0)
            {
                surface.Invalidate();
            }

            var result = Present(surface, picture, size);
            Assert.AreEqual(pixels.IsBusy ? PresentResult.Later : PresentResult.Shown, result);
            if (result == PresentResult.Shown)
            {
                pixels.Shows(picture, $"frame {i}");
            }
        }
    }

    [TestMethod]
    public void AnImageSlotThatChangesMeanwhile_IsShownWithTheNextFrame()
    {
        var pixels = new PlayedPixels(); // The surface disposes it
        using var surfaces = new SoftwareSurfaces();
        using var surface = surfaces.Create(pixels);
        var slot = new ImageSlot(new Size32(10, 10));
        slot.SetContent(Fill(Colors.Red));
        var picture = new PictureRecorder();
        for (var i = 0; i < 7; i++)
        {
            picture.Clear();
            picture.DrawImage(slot, RectF64.FromSize(0, 0, 10, 10));

            // At first over the slot, so an older image needs this place again.
            picture.FillRect(RectF64.FromSize(i < 3 ? 2 + i : 20 + i, 2, 5, 5), Colors.Green);

            // Another thread has loaded the image, after the frame was compared and before it is drawn.
            pixels.BeforeDrawing = i == 5 ? () => slot.SetContent(Fill(Colors.Blue)) : null;
            Assert.AreEqual(PresentResult.Shown, Present(surface, picture, new Size32(60, 40)));
        }

        pixels.Shows(picture, "the frame after it");
    }

    [TestMethod]
    public void TheSameFrame_NeedsNoImage()
    {
        var pixels = new PlayedPixels();
        using var surfaces = new SoftwareSurfaces();
        using var surface = surfaces.Create(pixels);
        var (picture, size) = (new PictureRecorder(), new Size32(60, 40));
        picture.FillRect(RectF64.FromSize(2, 2, 5, 5), Colors.Red);
        Assert.AreEqual(PresentResult.Shown, Present(surface, picture, size));
        Assert.AreEqual(PresentResult.Shown, Present(surface, picture, size));
        Assert.AreEqual(1, pixels.Asked);

        // The window has its frame, so nobody waits for an image.
        pixels.IsBusy = true;
        Assert.AreEqual(PresentResult.Shown, Present(surface, picture, size));
        surface.Invalidate();
        Assert.AreEqual(PresentResult.Later, Present(surface, picture, size));
    }

    private static Bitmap Fill(Color color)
    {
        var bytes = new byte[400];
        MemoryMarshal.Cast<byte, uint>(bytes.AsSpan()).Fill(color == Colors.Red ? 0xFF0000FF : 0xFFFF0000);
        return new Bitmap(new Size32(10, 10), BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, bytes);
    }

    private static PresentResult Present(WindowSurface surface, PictureRecorder picture, Size32 size)
    {
        var metrics = new WindowMetrics(new SizeF64(size.Width, size.Height), size, 1);
        return surface.Present(new WindowFrame { Picture = picture, Background = Colors.Black, Metrics = metrics }, metrics);
    }

    /// <summary>Four images, and a screen that copies only the changes.</summary>
    private sealed unsafe class PlayedPixels : WindowPixels
    {
        private const int Count = 4;
        private const int MaxBytes = 100 * 100 * 4;
        private readonly byte* _images = (byte*)NativeMemory.AllocZeroed(Count, MaxBytes);
        private readonly long[] _shown = new long[Count];
        private readonly Size32[] _sizes = new Size32[Count];
        private byte[] _screen = [];
        private Size32 _size;
        private long _frames;
        private int _next;

        public bool IsBusy { get; set; }

        /// <summary>Gets or sets how many images are left out for the next one.</summary>
        public int Step { get; set; } = 1;

        public Action? BeforeDrawing { get; set; }

        /// <summary>Gets how often somebody has asked for an image, which can take memory for a new one.</summary>
        public int Asked { get; private set; }

        public override Size32 GetSize(Size32 size, out bool hasLostFrame)
        {
            hasLostFrame = false;
            return size;
        }

        public override bool TryGet(Size32 size, out WindowImage image)
        {
            Asked++;
            BeforeDrawing?.Invoke();
            image = default;
            if (IsBusy)
            {
                return false;
            }

            _next = (_next + Step) % Count;
            if (_sizes[_next] != size)
            {
                (_sizes[_next], _shown[_next]) = (size, 0);
                new Span<byte>(_images + (_next * MaxBytes), MaxBytes).Fill(0x55);
            }

            var age = _shown[_next] == 0 ? 0 : (int)(_frames - _shown[_next] + 1);
            image = new WindowImage((nint)(_images + (_next * MaxBytes)), size.Width * 4, BitmapFormat.Bgra8Srgb, IsTransparent: false, age);
            return true;
        }

        public override void Show(in PixelArea changes)
        {
            var size = _sizes[_next];
            var image = new ReadOnlySpan<byte>(_images + (_next * MaxBytes), size.Width * size.Height * 4);
            if (changes.IsEverything || size != _size)
            {
                Assert.IsTrue(changes.IsEverything, "Another size changes everything.");
                (_screen, _size) = (image.ToArray(), size);
            }
            else
            {
                for (var i = 0; i < changes.Count; i++)
                {
                    var rect = changes[i];
                    for (var y = rect.Top; y < rect.Bottom; y++)
                    {
                        var start = ((y * size.Width) + rect.Left) * 4;
                        image.Slice(start, rect.Width * 4).CopyTo(_screen.AsSpan(start));
                    }
                }
            }

            Assert.IsTrue(image.SequenceEqual(_screen), "The image differs from the frame before at a place that was not told.");
            _shown[_next] = ++_frames;
        }

        public void Shows(PictureRecorder picture, string what)
        {
            var expected = new byte[_screen.Length];
            new BitmapRenderer().Render(new BitmapSpan(_size, BitmapFormat.Bgra8Srgb, BitmapAlpha.Opaque, expected), picture, new RenderOptions { Background = Colors.Black });
            Assert.IsTrue(expected.AsSpan().SequenceEqual(_screen), $"The screen has something else than {what}.");
        }

        public override void Dispose() => NativeMemory.Free(_images);
    }
}
