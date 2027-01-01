// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Pomme;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Metal;
using XenoAtom.UI.Testing;
using static Pomme.CoreGraphics;
using static Pomme.Metal;
using static Pomme.ObjCRuntime;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>An engine with a queue of its own, whose textures or surfaces a window shows.</summary>
public sealed partial class MetalTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFeed_ShowsWhatIsFinished(bool isVulkan)
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed { IsVulkan = isVulkan };
        FeedChecks.ShowsWhatIsFinished(feed, screen.Options, screen.Read, () => screen.FrameCount);
    }

    [TestMethod]
    public void AnImageWithoutATexture_IsRefused()
    {
        Assert.Contains("There is no texture", Assert.ThrowsExactly<ArgumentException>(static () => new MetalSceneImage(default)).Message);
        Assert.ThrowsExactly<ArgumentException>(static () => new MetalSceneImage(default, new Size32(4, 4), MTLPixelFormat.MTLPixelFormatBGRA8Unorm));
    }

    [TestMethod]
    public void AFeed_FollowsTheSize()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed();
        FeedChecks.FollowsTheSize(feed, screen.Options, screen.Read);
    }

    [TestMethod]
    public void AFeedThatNeverFinishes_StopsNobody()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed();
        FeedChecks.ALostImage_StopsNobody(feed, screen.Options);
    }

    [TestMethod]
    public void AnErrorInTheThreadOfAFeed_CostsItsView()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed();
        FeedChecks.AnErrorOfItsThread_CostsTheView(feed, screen.Options, screen.Read);
    }

    [TestMethod]
    public void TheLossOfTheDeviceOfAFeed_CostsItsView()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed();
        FeedChecks.TheLossOfItsDevice_CostsTheView(feed, screen.Options, () => screen.Graphics.Device.Handle);
    }

    [TestMethod]
    public void ALateSecondEndOfAnImage_IsRefused()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed();
        FeedChecks.ALateSecondEnd_IsRefused(feed, screen.Options);
    }

    [TestMethod]
    public void AToolGetsTheImageOfAFeed()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed();
        FeedChecks.AToolGetsTheImage(feed, screen.Options);
    }

    [TestMethod]
    [DoNotParallelize]
    public void AFeedThatRuns_AllocatesNothing()
    {
        using var screen = new Screen { IsRead = false };
        using var feed = new PlayedFeed();
        FeedChecks.WhileItRuns_NothingIsAllocated(feed, screen.Options, () => screen.Allocated);
    }

    [TestMethod]
    public void AFeed_GoesOnAfterALateGpu()
    {
        using var screen = new Screen { IsRead = false };
        using var feed = new PlayedFeed();
        var view = new SceneView<(int, int, int)>(feed.Engine) { State = (200, 0, 0), IsRunning = true, Width = 200, Height = 100 };
        using var app = TestApplication.Show(new VStack(view), screen.Options);
        Advance(10);

        // The GPU of the window finishes nothing until the event comes. That of the engine goes on.
        using var pool = new AutoreleasePool();
        var gate = screen.Graphics.Device.NewSharedEvent();
        try
        {
            var commands = screen.Graphics.CurrentRenderer!.CommandQueue.CommandBuffer();
            commands.EncodeWaitForEventValue(gate.AsMTLEventProtocol, 1);
            commands.Commit();
            Advance(20);
            var asked = feed.Asked;
            Advance(50);
            Assert.AreEqual(asked, feed.Asked, "All images wait for their copy.");
            Assert.AreEqual(3, feed.Images.Created);
            gate.SetSignaledValue(1);
            app.WaitUntil(() =>
            {
                Advance(1);
                return feed.Asked > asked + 10;
            });
        }
        finally
        {
            gate.SetSignaledValue(1);
            objc_release(gate);
        }

        Assert.AreEqual(3, feed.Images.Created);
        Assert.AreEqual(SceneStatus.Shown, view.Status);

        void Advance(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                app.Advance(TimeSpan.FromSeconds(1) / 60);
                if (feed.IsBegun)
                {
                    feed.Finish();
                }
            }
        }
    }

    private sealed class PlayedFeed : MetalSceneFeed<(int Red, int Green, int Blue), MetalSceneImage>, IPlayedFeed, IDisposable
    {
        private MTLDeviceProtocol _device;
        private MTLCommandQueueProtocol _queue;
        private OtherVulkan? _vulkan;
        private int _asked;
        private int _images;
        private int _releasedImages;
        private int _created;
        private int _released;
        private MetalFeedFrame<MetalSceneImage> _begun;

        public SceneEngine<(int, int, int)> Engine => this;

        public int Asked => _asked;

        public ((int, int, int) Color, Size32 Size) Last { get; private set; }

        public (int Created, int Released) Images => (_images, _releasedImages);

        public (int Created, int Released) Lives => (_created, _released);

        public bool IsBegun { get; private set; }

        public bool IsQuick { get; set; }

        public void Break(Exception exception) => Fail(exception);

        /// <summary>Gets whether the engine uses Vulkan, which shares a surface with Metal.</summary>
        public bool IsVulkan { get; init; }

        public bool Finish()
        {
            var image = _begun.Image;
            IsBegun = false;
            if (image is Surface surface)
            {
                if (_queue.Handle != 0)
                {
                    _vulkan!.Fill(surface.Shared.Texture, surface.Shared.Framebuffer, Last.Color);
                }
            }
            else if (_queue.Handle != 0)
            {
                using var pool = new AutoreleasePool();
                var pass = MTLRenderPassDescriptor.RenderPassDescriptor();
                var color = pass.ColorAttachments().ObjectAtIndexedSubscript(0);
                color.AsMTLRenderPassAttachmentDescriptor.SetTexture(image.Texture);
                color.AsMTLRenderPassAttachmentDescriptor.SetLoadAction(MTLLoadAction.MTLLoadActionClear);
                color.AsMTLRenderPassAttachmentDescriptor.SetStoreAction(MTLStoreAction.MTLStoreActionStore);
                var (red, green, blue) = Last.Color;
                color.SetClearColor(new MTLClearColor { red = red / 255.0, green = green / 255.0, blue = blue / 255.0, alpha = 1 });
                var commands = _queue.CommandBuffer();
                commands.RenderCommandEncoderWithDescriptor(pass).AsMTLCommandEncoderProtocol.EndEncoding();
                commands.Commit();
                commands.WaitUntilCompleted();
            }

            return EndRender(_begun);
        }

        public bool EndAgain(Action meanwhile)
        {
            var first = _begun;
            meanwhile();
            return EndRender(first);
        }

        public void Dispose() => _vulkan?.Dispose();

        protected override bool IsOpaque
        {
            get
            {
                StateOfOpaque = State;
                return true;
            }
        }

        public (int, int, int) StateOfOpaque { get; private set; }

        public Exception CreateLoss() => new Drawing.Metal.MetalDeviceLostException("Theirs");

        protected override void Create(MTLDeviceProtocol device)
        {
            _created++;
            (_device, _queue) = (device, device.NewCommandQueue());
            if (IsVulkan)
            {
                _vulkan ??= new OtherVulkan();
            }
        }

        protected override MetalSceneImage CreateImage(Size32 size)
        {
            _images++;
            if (_vulkan is { } vulkan)
            {
                return new Surface(this, vulkan.CreateTexture(size), size);
            }

            using var pool = new AutoreleasePool();
            var description = MTLTextureDescriptor.Texture2DDescriptorWithPixelFormatWidthHeightMipmapped(MTLPixelFormat.MTLPixelFormatBGRA8Unorm, (nuint)size.Width, (nuint)size.Height, false);
            description.SetUsage(MTLTextureUsage.MTLTextureUsageRenderTarget);
            description.SetStorageMode(MTLStorageMode.MTLStorageModePrivate);
            var texture = _device.NewTextureWithDescriptor(description);
            try
            {
                return new Image(this, texture);
            }
            finally
            {
                // The image keeps it.
                objc_release(texture);
            }
        }

        protected override void BeginRender(MetalFeedFrame<MetalSceneImage> frame)
        {
            _asked++;
            (_begun, Last, IsBegun) = (frame, (State, frame.Image.Size), true);
            if (IsQuick)
            {
                Finish();
            }
        }

        protected override void Release()
        {
            _released++;
            objc_release(_queue);
            _queue = default;
        }

        private sealed class Image(PlayedFeed feed, MTLTextureProtocol texture) : MetalSceneImage(texture)
        {
            protected override void Release() => feed._releasedImages++;
        }

        private sealed class Surface(PlayedFeed feed, (Graphics.Texture Texture, Graphics.Framebuffer Framebuffer, nint Handle, Graphics.TextureImportDescription) shared, Size32 size)
            : MetalSceneImage(new IOSurfaceRef(shared.Handle), size, MTLPixelFormat.MTLPixelFormatBGRA8Unorm)
        {
            public new (Graphics.Texture Texture, Graphics.Framebuffer Framebuffer, nint Handle, Graphics.TextureImportDescription) Shared => shared;

            protected override void Release()
            {
                feed._releasedImages++;
                shared.Framebuffer.Dispose();
                shared.Texture.Dispose();
                feed._vulkan!.Close(shared.Handle);
            }
        }
    }
}
