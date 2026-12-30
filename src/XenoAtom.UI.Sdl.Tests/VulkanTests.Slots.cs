// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Graphics;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Vulkan;

namespace XenoAtom.UI.Sdl.Tests;

public sealed partial class VulkanTests
{
    /// <summary>The same as for the CPU in <see cref="SoftwareSurfacesTests"/>.</summary>
    [TestMethod]
    public void AnImageSlotThatChangesMeanwhile_IsShownWithTheNextFrame()
    {
        using var graphics = CreateGraphics();
        FakeSwapchain swapchain = null!;
        using var copy = graphics.Device.CreateTexture(TextureDescription.Texture2D(16, 16, 1, 1, PixelFormat.R8_G8_B8_A8_UNorm_SRgb, TextureUsage.Staging));
        using var presenter = new VulkanPresenter(graphics, (device, _) => swapchain = new FakeSwapchain(device) { Copy = copy });
        var slot = new ImageSlot(new Size32(10, 10));
        slot.SetContent(Fill(255, 0, 0));
        var picture = new PictureRecorder();
        Present(hasMark: true);

        // The place of the mark is drawn again. Another thread has loaded the image after the frame was compared.
        swapchain.Acquiring = () => slot.SetContent(Fill(0, 0, 255));
        Present(hasMark: false);
        Assert.AreEqual((255, 0, 0), Read(3, 3), "It is still the image of the rest of the slot.");
        Assert.AreEqual((255, 0, 0), Read(8, 8));

        swapchain.Acquiring = null;
        Present(hasMark: false);
        Assert.AreEqual((0, 0, 255), Read(3, 3));
        Assert.AreEqual((0, 0, 255), Read(8, 8));

        void Present(bool hasMark)
        {
            picture.Clear();
            picture.DrawImage(slot, RectF64.FromSize(0, 0, 10, 10));
            if (hasMark)
            {
                picture.FillRect(RectF64.FromSize(2, 2, 3, 3), Colors.White);
            }

            Assert.AreEqual(PresentResult.Shown, presenter.Present(new WindowFrame { Picture = picture, Metrics = s_metrics }, s_metrics));
        }

        unsafe (int Red, int Green, int Blue) Read(int x, int y)
        {
            var mapped = graphics.Device.Map(copy, MapMode.Read, 0);
            var pixel = (byte*)mapped.Data + (y * mapped.RowPitch) + (x * 4);
            var color = (pixel[0], pixel[1], pixel[2]);
            graphics.Device.Unmap(copy, 0);
            return color;
        }

        static Bitmap Fill(byte red, byte green, byte blue)
        {
            var bytes = new byte[400];
            for (var i = 0; i < bytes.Length; i += 4)
            {
                (bytes[i], bytes[i + 1], bytes[i + 2], bytes[i + 3]) = (red, green, blue, 255);
            }

            return new Bitmap(new Size32(10, 10), BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, bytes);
        }
    }
}
