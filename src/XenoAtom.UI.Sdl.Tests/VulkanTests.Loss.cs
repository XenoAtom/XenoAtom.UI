// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Graphics;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

public sealed partial class VulkanTests
{
    /// <summary>The platform destroys the window after its presenter. Only the end of the device takes it from Vulkan then.</summary>
    [TestMethod]
    public void WindowThatVulkanStillUses_GetsFreeWithTheDevice()
    {
        using var graphics = CreateGraphics();
        var first = new FakeWindow(graphics);
        using var second = new FakeWindow(graphics);
        first.Present();
        second.Present();
        var (device, restarts) = (graphics.Device, 0);
        graphics.Restarted += () => restarts++;
        first.Swapchain.KeepsWindow = true;
        first.Dispose();
        Assert.IsTrue(device.IsDisposed);
        Assert.AreEqual(1, restarts, "The other window needs its last frame again.");
        Assert.AreEqual(PresentResult.Shown, second.Present());
        Assert.AreEqual(2, second.Created);
    }

    [TestMethod]
    public void WindowThatClosesAsUsual_KeepsTheDevice()
    {
        using var graphics = CreateGraphics();
        var window = new FakeWindow(graphics);
        window.Present();
        var device = graphics.Device;
        window.Dispose();
        Assert.IsFalse(device.IsDisposed);
        Assert.AreSame(device, graphics.Device);
    }

    [TestMethod]
    public void SurfaceThatIsLostEachTime_IsAnError()
    {
        using var graphics = CreateGraphics();
        using var window = new FakeWindow(graphics) { StatusOfNew = SwapchainStatus.SurfaceLost };
        Assert.AreEqual(PresentResult.Again, window.Present());
        Assert.AreEqual(PresentResult.Again, window.Present());
        Assert.ThrowsExactly<GraphicsException>(() => window.Present());

        // Somebody tries it later, and the window system works again. Then the count begins anew.
        window.StatusOfNew = SwapchainStatus.Success;
        Assert.AreEqual(PresentResult.Shown, window.Present());
        window.Swapchain.AcquireStatus = SwapchainStatus.SurfaceLost;
        window.Color = Color.Parse("#ff0000");
        Assert.AreEqual(PresentResult.Again, window.Present());
        Assert.AreEqual(PresentResult.Shown, window.Present());
    }
}
