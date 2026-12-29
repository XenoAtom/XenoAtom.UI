// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Graphics;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Vulkan;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>Frames of a GPU without a window. On a computer without Vulkan these tests are skipped.</summary>
[TestClass]
public sealed class VulkanTests
{
    private static readonly WindowMetrics s_metrics = new(new SizeF64(16, 16), new Size32(16, 16), 1);

    [TestMethod]
    public void LostDevice_IsReplacedForAllWindows()
    {
        using var graphics = CreateGraphics();
        var first = new FakeWindow(graphics);
        var second = new FakeWindow(graphics);
        var restarts = 0;
        graphics.Restarted += () => restarts++;
        Assert.AreEqual(PresentResult.Shown, first.Present());
        Assert.AreEqual(PresentResult.Shown, second.Present());
        var device = graphics.Device;
        first.Swapchain.PresentError = new GraphicsDeviceLostException();
        first.Color = Color.Parse("#ff0000");
        Assert.AreEqual(PresentResult.Again, first.Present());
        Assert.AreEqual(1, restarts);
        Assert.AreEqual(PresentResult.Shown, first.Present());
        Assert.AreNotSame(device, graphics.Device);

        // It has the same frame as before, and all its pixels are gone.
        Assert.AreEqual(PresentResult.Shown, second.Present());
        Assert.AreEqual((2, 2), (first.Created, second.Created));
        Assert.AreEqual(1, second.Swapchain.Presents);

        // Later it can happen again.
        first.Swapchain.PresentError = new GraphicsDeviceLostException();
        first.Color = Color.Parse("#00ff00");
        Assert.AreEqual(PresentResult.Again, first.Present());
        Assert.AreEqual(PresentResult.Shown, first.Present());
        first.Dispose();
        second.Dispose();
    }

    [TestMethod]
    public void DeviceThatIsLostTwice_IsAnError()
    {
        using var graphics = CreateGraphics();
        using var window = new FakeWindow(graphics) { ErrorOfNew = new GraphicsDeviceLostException() };
        Assert.AreEqual(PresentResult.Again, window.Present());
        Assert.ThrowsExactly<GraphicsDeviceLostException>(() => window.Present());

        // Somebody tries it later, and the driver works again.
        window.ErrorOfNew = null;
        Assert.AreEqual(PresentResult.Shown, window.Present());
    }

    [TestMethod]
    public void DeviceOfSomebodyElse_IsNotReplaced()
    {
        using var owner = CreateGraphics();
        using var graphics = new VulkanGraphics(owner.Device);
        using var window = new FakeWindow(graphics) { ErrorOfNew = new GraphicsDeviceLostException() };
        Assert.ThrowsExactly<GraphicsDeviceLostException>(() => window.Present());
    }

    [TestMethod]
    public void SwapchainWithoutAnImage_AnswersLater()
    {
        using var graphics = CreateGraphics();
        using var window = new FakeWindow(graphics);
        Assert.AreEqual(PresentResult.Shown, window.Present());
        window.Swapchain.AcquireStatus = SwapchainStatus.Timeout;
        window.Color = Color.Parse("#ff0000");
        Assert.AreEqual(PresentResult.Later, window.Present());
        Assert.AreEqual(TimeSpan.Zero, window.Swapchain.LastTimeout);
        window.Swapchain.AcquireStatus = SwapchainStatus.Success;
        Assert.AreEqual(PresentResult.Shown, window.Present());
        Assert.AreEqual(2, window.Swapchain.Presents);
    }

    [TestMethod]
    public void SameFrame_IsPresentedOnlyWhenSomebodyWantsToKnow()
    {
        using var graphics = CreateGraphics();
        using var window = new FakeWindow(graphics);
        window.Present();
        Assert.AreEqual(PresentResult.Shown, window.Present());
        Assert.AreEqual(1, window.Swapchain.Presents);
        Assert.AreEqual(PresentResult.Shown, window.Present(wantsShown: true));
        Assert.AreEqual(2, window.Swapchain.Presents);
    }

    [TestMethod]
    public void NextFrameAfterTransientPresentError()
    {
        using var graphics = CreateGraphics();
        using var window = new FakeWindow(graphics) { ErrorOfNew = new InvalidOperationException("Temporary failure") };
        Assert.ThrowsExactly<InvalidOperationException>(() => window.Present());
        window.Swapchain.PresentError = null;
        window.ErrorOfNew = null;
        window.Color = Color.Parse("#ff0000");
        Assert.AreEqual(PresentResult.Shown, window.Present());
    }

    [TestMethod]
    public void SecondDeviceLossOfSameWindowWithAnotherWindowInBetween()
    {
        using var graphics = CreateGraphics();
        using var first = new FakeWindow(graphics) { ErrorOfNew = new GraphicsDeviceLostException() };
        using var second = new FakeWindow(graphics);
        var restarts = 0;
        graphics.Restarted += () => restarts++;
        for (var i = 0; i < 4; i++)
        {
            try
            {
                Assert.AreEqual(PresentResult.Again, first.Present());
            }
            catch (GraphicsDeviceLostException) when (i == 1)
            {
                return;
            }
            Assert.AreEqual(PresentResult.Shown, second.Present());
        }
        Assert.Fail($"The same frame failed four times, with {restarts} device restarts and no error.");
    }

    private static VulkanGraphics CreateGraphics()
    {
        try
        {
            return new VulkanGraphics();
        }
        catch (GraphicsException exception)
        {
            Assert.Inconclusive($"No GPU with Vulkan 1.3: {exception.Message}");
            throw;
        }
    }

    private sealed class FakeWindow : IDisposable
    {
        private readonly VulkanPresenter _presenter;
        private readonly PictureRecorder _picture = new();

        public FakeWindow(VulkanGraphics graphics) => _presenter = new VulkanPresenter(graphics, (device, _) =>
        {
            Created++;
            return Swapchain = new FakeSwapchain(device) { PresentError = ErrorOfNew };
        });

        public Color Color { get; set; } = Color.Parse("#0000ff");

        public Exception? ErrorOfNew { get; set; }

        public int Created { get; private set; }

        public FakeSwapchain Swapchain { get; private set; } = null!;

        public PresentResult Present(bool wantsShown = false)
        {
            _picture.Clear();
            _picture.FillRect(new RectF64(0, 0, 8, 8), Color);
            return _presenter.Present(new WindowFrame { Picture = _picture, Metrics = s_metrics, WantsShown = wantsShown }, s_metrics);
        }

        public void Dispose() => _presenter.Dispose();
    }

    private sealed class FakeSwapchain : Swapchain
    {
        public FakeSwapchain(GraphicsDevice device) : base(device) => Resize(16, 16);

        public SwapchainStatus AcquireStatus { get; set; }

        public Exception? PresentError { get; set; }

        public TimeSpan LastTimeout { get; private set; }

        public int Presents { get; private set; }

        protected override SwapchainStatus AcquireCore(TimeSpan timeout, out SwapchainAcquisition acquisition)
        {
            LastTimeout = timeout;
            acquisition = new SwapchainAcquisition(0) { IsContentKept = true };
            return AcquireStatus;
        }

        protected override SwapchainStatus PresentCore(int imageIndex, SubmissionToken submission)
        {
            if (PresentError is not null)
            {
                throw PresentError;
            }

            submission.Wait();
            Presents++;
            return SwapchainStatus.Success;
        }

        protected override void CancelAcquireCore(int imageIndex, SubmissionToken submission) => submission.Wait();

        protected override void ResizeCore(uint width, uint height)
        {
            LastSubmission.Wait();
            var texture = Device.CreateTexture(TextureDescription.Texture2D(width, height, 1, 1, PixelFormat.R8_G8_B8_A8_UNorm_SRgb, TextureUsage.RenderTarget));
            Device.Flush().Wait();
            SetImages([new SwapchainImage(texture)], PixelFormat.R32_Float, null);
        }

        protected override void DisposeCore()
        {
        }
    }
}
