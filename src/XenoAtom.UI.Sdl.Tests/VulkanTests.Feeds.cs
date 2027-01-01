// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Graphics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Vulkan;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>An engine with a device of its own, whose textures a window shows that Vulkan draws.</summary>
public sealed partial class VulkanTests
{
    [TestMethod]
    public void AFeed_ShowsWhatIsFinished()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed(CreateOther());
        FeedChecks.ShowsWhatIsFinished(feed, screen.Options, screen.Read, () => screen.FrameCount);
    }

    [TestMethod]
    public void AFeed_FollowsTheSize()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed(CreateOther());
        FeedChecks.FollowsTheSize(feed, screen.Options, screen.Read);
    }

    [TestMethod]
    public void AFeedThatNeverFinishes_StopsNobody()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed(CreateOther());
        FeedChecks.ALostImage_StopsNobody(feed, screen.Options);
    }

    [TestMethod]
    public void AnErrorInTheThreadOfAFeed_CostsItsView()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed(CreateOther());
        FeedChecks.AnErrorOfItsThread_CostsTheView(feed, screen.Options, screen.Read);
    }

    [TestMethod]
    public void TheLossOfTheDeviceOfAFeed_CostsItsView()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed(CreateOther());
        FeedChecks.TheLossOfItsDevice_CostsTheView(feed, screen.Options, () => screen.Graphics.Device);
    }

    [TestMethod]
    public void ALateSecondEndOfAnImage_IsRefused()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed(CreateOther());
        FeedChecks.ALateSecondEnd_IsRefused(feed, screen.Options);
    }

    [TestMethod]
    public void AToolGetsTheImageOfAFeed()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed(CreateOther());
        FeedChecks.AToolGetsTheImage(feed, screen.Options);
    }

    [TestMethod]
    [DoNotParallelize]
    public void AFeedThatRuns_AllocatesNothing()
    {
        using var screen = new Screen();
        using var feed = new PlayedFeed(CreateOther());
        FeedChecks.WhileItRuns_NothingIsAllocated(feed, screen.Options, () => screen.Allocated);
    }

    [TestMethod]
    public void TheValidationOfVulkan_FindsNothingInAFeed() => RunWithLayers(static screen =>
    {
        using var feed = new PlayedFeed(CreateOther());
        RunThroughChanges(feed.Engine, screen, () =>
        {
            if (feed.IsBegun)
            {
                feed.Finish();
            }
        });
        Assert.IsGreaterThan(20, feed.Asked);
        Assert.AreEqual(feed.Images.Created, feed.Images.Released);
    });

    private static OtherVulkan CreateOther()
    {
        try
        {
            return new OtherVulkan();
        }
        catch (NotSupportedException exception)
        {
            Assert.Inconclusive(exception.Message);
            throw;
        }
    }

    private sealed class PlayedFeed(OtherVulkan other) : VulkanSceneFeed<(int Red, int Green, int Blue), VulkanSceneImage>, IPlayedFeed, IDisposable
    {
        private int _asked;
        private int _images;
        private int _releasedImages;
        private int _created;
        private int _released;
        private VulkanFeedFrame<VulkanSceneImage> _begun;

        public SceneEngine<(int, int, int)> Engine => this;

        public int Asked => _asked;

        public ((int, int, int) Color, Size32 Size) Last { get; private set; }

        public (int Created, int Released) Images => (_images, _releasedImages);

        public (int Created, int Released) Lives => (_created, _released);

        public bool IsBegun { get; private set; }

        public bool IsQuick { get; set; }

        public (int, int, int) StateOfOpaque { get; private set; }

        public Exception CreateLoss() => new GraphicsDeviceLostException();

        public void Break(Exception exception) => Fail(exception);

        public OtherVulkan Other => other;

        public bool Finish()
        {
            var image = (Image)_begun.Image;
            IsBegun = false;
            if (Lives.Created > Lives.Released)
            {
                other.Fill(image.Theirs.Texture, image.Theirs.Framebuffer, Last.Color);
            }

            return EndRender(_begun);
        }

        public bool EndAgain(Action meanwhile)
        {
            var first = _begun;
            meanwhile();
            return EndRender(first);
        }

        public void Dispose() => other.Dispose();

        protected override bool IsOpaque
        {
            get
            {
                StateOfOpaque = State;
                return true;
            }
        }

        protected override void Create(GraphicsDevice device) => _created++;

        protected override VulkanSceneImage CreateImage(Size32 size)
        {
            _images++;
            return new Image(this, other.CreateTexture(size), size);
        }

        protected override void BeginRender(VulkanFeedFrame<VulkanSceneImage> frame)
        {
            _asked++;
            (_begun, Last, IsBegun) = (frame, (State, frame.Image.Size), true);
            if (IsQuick)
            {
                Finish();
            }
        }

        protected override void Release() => _released++;

        private sealed class Image(PlayedFeed feed, (Texture Texture, Framebuffer Framebuffer, nint Handle, TextureImportDescription Memory) theirs, Size32 size)
            : VulkanSceneImage(OtherVulkan.Describe(size), theirs.Memory)
        {
            public (Texture Texture, Framebuffer Framebuffer, nint Handle, TextureImportDescription Memory) Theirs => theirs;

            protected override void Release()
            {
                feed._releasedImages++;
                theirs.Framebuffer.Dispose();
                theirs.Texture.Dispose();
                feed.Other.Close(theirs.Handle);
            }
        }
    }
}
