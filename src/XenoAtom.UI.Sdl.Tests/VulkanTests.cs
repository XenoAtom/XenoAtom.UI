// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Graphics;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Vulkan;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>Frames of a GPU without a window. On a computer without Vulkan these tests are skipped.</summary>
[TestClass]
public sealed partial class VulkanTests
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
        var frames = window.Presenter.FrameCount;
        Assert.AreEqual(PresentResult.Later, window.Present());
        Assert.AreEqual((TimeSpan.Zero, frames), (window.Swapchain.LastTimeout, window.Presenter.FrameCount));
        window.Presenter.Patience = TimeSpan.FromMilliseconds(50);
        Assert.AreEqual(PresentResult.Later, window.Present());
        Assert.AreEqual(TimeSpan.FromMilliseconds(50), window.Swapchain.LastTimeout);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => window.Presenter.Patience = TimeSpan.FromTicks(-1));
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
    public void LastChanges_AreThereWhenTheSwapchainPresents()
    {
        using var graphics = CreateGraphics();
        using var window = new FakeWindow(graphics);
        window.Present();
        Assert.AreEqual(PixelArea.Everything, Clip(window.Presenter.LastChanges), "Nothing was there before the first frame.");

        PixelArea? seen = null;
        window.Swapchain.Presenting = () => seen = window.Presenter.LastChanges;
        window.Color = Color.Parse("#ff0000");
        window.Present();
        Assert.IsTrue(seen is { IsEverything: false, Count: 1 } area && area[0] is { Left: 0, Top: 0, Width: >= 8 and < 16, Height: >= 8 and < 16 }, $"Only the color of a square of 8 by 8 pixels has changed: {seen}");

        window.Present(wantsShown: true);
        Assert.AreEqual(PixelArea.Empty, seen, "It is the same picture.");

        // The window system does not get this frame, so its change is still new in the next one.
        window.Swapchain.PresentStatus = SwapchainStatus.Timeout;
        window.Color = Color.Parse("#00ff00");
        window.Present();
        window.Swapchain.PresentStatus = SwapchainStatus.Success;
        window.Present(wantsShown: true);
        Assert.AreNotEqual(PixelArea.Empty, seen);

        window.Present(size: 32);
        Assert.AreEqual(PixelArea.Everything, Clip(seen!.Value), "The images are new.");

        PixelArea Clip(PixelArea area) => area == new PixelArea(new Rect32(0, 0, (int)window.Swapchain.Width, (int)window.Swapchain.Height)) ? PixelArea.Everything : area;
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

    [TestMethod]
    public void Frames_AllocateNothing()
    {
        using var graphics = CreateGraphics();
        graphics.Prepare();
        using var window = new FakeWindow(graphics);
        Color[] colors = [Color.Parse("#ff0000"), Color.Parse("#00ff00")];
        Run(200);
        var presents = window.Swapchain.Presents;
        var before = GC.GetAllocatedBytesForCurrentThread();
        Run(100);
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreEqual(100, window.Swapchain.Presents - presents, "Each frame is another one.");

        void Run(int count)
        {
            for (var i = 0; i < count; i++)
            {
                window.Color = colors[i % 2];
                window.Present();
            }
        }
    }

    [TestMethod]
    public void PipelineCache_IsWrittenOnce_AndAnErrorOfTheDiskIsNone()
    {
        CreateGraphics().Dispose();
        var folder = Path.Combine(Path.GetTempPath(), $"XenoAtom.UI.{Guid.NewGuid():N}");
        var file = Path.Combine(folder, "new", "pipelines");
        try
        {
            Run(file);
            var data = File.ReadAllBytes(file);
            Assert.IsNotEmpty(data);
            var time = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(file, time);
            Run(file);
            Assert.AreEqual(time, File.GetLastWriteTimeUtc(file), "Nothing is new.");

            // A file that is cut, or changed in the middle, is written again.
            File.WriteAllBytes(file, data[..(data.Length / 2)]);
            Run(file);
            var whole = File.ReadAllBytes(file);
            Assert.IsGreaterThan(data.Length * 9 / 10, whole.Length);
            whole[whole.Length / 2] ^= 1;
            File.WriteAllBytes(file, whole);
            File.SetLastWriteTimeUtc(file, time);
            Run(file);
            Assert.AreNotEqual(time, File.GetLastWriteTimeUtc(file));

            // Any bytes, and none.
            foreach (var length in new[] { 0, 1, 31, 32, 100, 100_000 })
            {
                var bytes = new byte[length];
                new Random(length).NextBytes(bytes);
                File.WriteAllBytes(file, bytes);
                Run(file);
                Assert.IsGreaterThan(data.Length * 9 / 10, (int)new FileInfo(file).Length);
            }
            Assert.HasCount(1, Directory.GetFiles(Path.GetDirectoryName(file)!), "No temporary file is left.");

            // The path is a folder, and then below a file.
            Run(folder);
            Run(Path.Combine(file, "below"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        static void Run(string path)
        {
            using var graphics = new VulkanGraphics(path);
            graphics.Prepare();
            using var window = new FakeWindow(graphics);
            Assert.AreEqual(PresentResult.Shown, window.Present());
        }
    }

    [TestMethod]
    public void PipelineCache_OfADeviceOfSomebodyElse_IsKept()
    {
        CreateGraphics().Dispose();
        var folder = Path.Combine(Path.GetTempPath(), $"XenoAtom.UI.{Guid.NewGuid():N}");
        var file = Path.Combine(folder, "new", "pipelines");
        try
        {
            Assert.AreEqual(0, Run(file), "There is no file yet.");
            var data = File.ReadAllBytes(file);
            Assert.IsNotEmpty(data);
            var time = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(file, time);
            Assert.AreEqual(data.Length, Run(file), "The device gets what the file has.");
            Assert.AreEqual(time, File.GetLastWriteTimeUtc(file), "Nothing is new.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        static int Run(string path)
        {
            var (count, length) = (0, -1);
            using var manager = GraphicsManager.Create();
            GraphicsDevice? device = null;
            try
            {
                using (var graphics = new VulkanGraphics(path, data =>
                {
                    (count, length) = (count + 1, data.Length);
                    return device = manager.GetBestAdapter().CreateDevice(new GraphicsDeviceOptions { PipelineCacheData = data });
                }))
                {
                    Assert.AreSame(device, graphics.Device);
                    graphics.Prepare();
                    using var window = new FakeWindow(graphics);
                    Assert.AreEqual(PresentResult.Shown, window.Present());

                    // A lost device is not replaced: it has another owner.
                    Assert.IsFalse(graphics.Restart());
                }

                Assert.AreEqual(1, count);
                Assert.IsNotEmpty(device!.GetPipelineCacheData(), "The device still lives.");
                return length;
            }
            finally
            {
                device?.Dispose();
            }
        }
    }

    [TestMethod]
    public void PipelineCache_OfADeviceOfSomebodyElse_ChecksItsArguments()
    {
        var path = Path.Combine(Path.GetTempPath(), $"XenoAtom.UI.{Guid.NewGuid():N}");
        Assert.ThrowsExactly<ArgumentNullException>(() => new VulkanGraphics(null!, static _ => null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new VulkanGraphics(path, null!));
        Assert.ThrowsExactly<ArgumentException>(() => new VulkanGraphics("", static _ => null!));
        Assert.ThrowsExactly<InvalidOperationException>(() => new VulkanGraphics(path, static _ => null!));
        Assert.IsFalse(File.Exists(path));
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

        public FakeWindow(VulkanGraphics graphics, Display? display = null) => _presenter = new VulkanPresenter(graphics, (device, _) =>
        {
            Created++;
            return Swapchain = new FakeSwapchain(device) { PresentError = ErrorOfNew, AcquireStatus = StatusOfNew, Retiring = display is null ? null : display.EndWaits };
        })
        {
            IsWindowInUse = static swapchain => ((FakeSwapchain)swapchain).KeepsWindow,
            GetWaitable = swapchain => display?.Ask((ulong)((FakeSwapchain)swapchain).Presents),
            WaitForShown = (_, id) => display!.Wait(id),
        };

        public Color Color { get; set; } = Color.Parse("#0000ff");

        public Exception? ErrorOfNew { get; set; }

        public SwapchainStatus StatusOfNew { get; set; }

        public int Created { get; private set; }

        public FakeSwapchain Swapchain { get; private set; } = null!;

        public VulkanPresenter Presenter => _presenter;

        public IFrameMeter Meter => _presenter.Meter;

        public long FrameId { get; private set; }

        public PresentResult Present(bool wantsShown = false, int size = 16)
        {
            var metrics = size == 16 ? s_metrics : new WindowMetrics(new SizeF64(size, size), new Size32(size, size), 1);
            _picture.Clear();
            _picture.FillRect(new RectF64(0, 0, 8, 8), Color);
            return _presenter.Present(new WindowFrame { Picture = _picture, Metrics = metrics, FrameId = ++FrameId, WantsShown = wantsShown }, metrics);
        }

        public void Dispose() => _presenter.Dispose();
    }

    private sealed class FakeSwapchain : Swapchain
    {
        public FakeSwapchain(GraphicsDevice device) : base(device) => Resize(16, 16);

        public SwapchainStatus AcquireStatus { get; set; }

        public Exception? PresentError { get; set; }

        /// <summary>Whether the window is in use after the disposal, as when the device was lost before it.</summary>
        public bool KeepsWindow { get; set; }

        /// <summary>What happens after a frame was compared with the one before, and before it is drawn.</summary>
        public Action? Acquiring { get; set; }

        /// <summary>What happens when a frame is given to the window system.</summary>
        public Action? Presenting { get; set; }

        /// <summary>What the window system says to a frame.</summary>
        public SwapchainStatus PresentStatus { get; set; }

        /// <summary>What happens before the images are replaced or gone.</summary>
        public Action? Retiring { get; set; }

        /// <summary>Gets or sets what gets a copy of each frame, so that a test can read it.</summary>
        public Texture? Copy { get; set; }

        /// <summary>Gets whether the swapchain makes this copy itself, with the size of its images.</summary>
        public bool HasCopy { get; init; }

        public TimeSpan LastTimeout { get; private set; }

        public int Presents { get; private set; }

        protected override SwapchainStatus AcquireCore(TimeSpan timeout, out SwapchainAcquisition acquisition)
        {
            LastTimeout = timeout;
            Acquiring?.Invoke();
            acquisition = new SwapchainAcquisition(0) { IsContentKept = true };
            return AcquireStatus;
        }

        protected override void RecordPresentCore(int imageIndex)
        {
            if (Copy is not null)
            {
                GetPresentCommandBuffer().CopyTexture(GetImage(imageIndex), Copy);
            }
        }

        protected override SwapchainStatus PresentCore(int imageIndex, SubmissionToken submission)
        {
            if (PresentError is not null)
            {
                throw PresentError;
            }

            submission.Wait();
            Presenting?.Invoke();
            Presents++;
            return PresentStatus;
        }

        protected override void CancelAcquireCore(int imageIndex, SubmissionToken submission) => submission.Wait();

        protected override void ResizeCore(uint width, uint height)
        {
            Retiring?.Invoke();
            LastSubmission.Wait();
            var texture = Device.CreateTexture(TextureDescription.Texture2D(width, height, 1, 1, PixelFormat.R8_G8_B8_A8_UNorm_SRgb, TextureUsage.RenderTarget | TextureUsage.TransferSource));
            Device.Flush().Wait();
            SetImages([new SwapchainImage(texture)], PixelFormat.R32_Float, null);
            if (HasCopy)
            {
                Copy?.Dispose();
                Copy = Device.CreateTexture(TextureDescription.Texture2D(width, height, 1, 1, PixelFormat.R8_G8_B8_A8_UNorm_SRgb, TextureUsage.Staging));
            }
        }

        protected override void DisposeCore()
        {
            Retiring?.Invoke();
            if (HasCopy)
            {
                Copy?.Dispose();
            }
        }
    }
}
