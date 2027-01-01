// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Graphics;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>What draws with <see cref="Desktop.Default"/>: the GPU while it works, and the CPU after that. The checks of the real windows have a real driver that is missing or fails.</summary>
[TestClass]
public sealed class DefaultSurfacesTests
{
    [TestMethod]
    public void WithoutADriver_TheCpuDraws()
    {
        var gpu = new PlayedGpu { CreateError = new PlatformNotSupportedException("For an app with only this one.", new GraphicsException("No driver.")) };
        using var test = new Setup(gpu);
        Assert.AreEqual(new GraphicsInfo("CPU", IsCpu: true) { FallbackReason = "No driver." }, test.Platform.Graphics);
        Assert.IsTrue(gpu.IsDisposed);
        var window = test.Open();
        Assert.AreEqual(PresentResult.Shown, test.Present(window));
        Assert.AreEqual(1, gpu.Created, "Nobody asks again.");
    }

    [TestMethod]
    public void WithADriver_TheGpuDraws()
    {
        var gpu = new PlayedGpu();
        using var test = new Setup(gpu);
        Assert.AreEqual(PresentResult.Shown, test.Present(test.First));
        Assert.AreEqual(new GraphicsInfo("Played", IsCpu: false), test.Platform.Graphics);
        Assert.AreEqual(1, gpu.Frames);
        Assert.IsFalse(gpu.IsDisposed);
        test.Platform.Dispose();
        Assert.IsTrue(gpu.IsDisposed);
    }

    [TestMethod]
    public void WhenTheDeviceIsLost_TheCpuGoesOnInAllWindows()
    {
        var gpu = new PlayedGpu();
        using var test = new Setup(gpu);
        var second = test.Open();
        Assert.AreEqual(PresentResult.Shown, test.Present(test.First));
        Assert.AreEqual(PresentResult.Shown, test.Present(second));
        var meter = test.First.Meter!;
        meter.IsOn = true;
        test.Exposed = 0;

        gpu.Errors.Enqueue(new GraphicsDeviceLostException());
        Assert.AreEqual(PresentResult.Again, test.Present(test.First));
        Assert.AreEqual((0, true), (gpu.Open, gpu.IsDisposed));
        Assert.AreEqual(2, test.Exposed, "Both windows need their last frame again.");
        Assert.IsTrue(test.Platform.Graphics is { IsCpu: true, FallbackReason.Length: > 0 });
        Assert.AreEqual(PresentResult.Shown, test.Present(test.First));
        Assert.AreEqual(PresentResult.Shown, test.Present(second));
        Assert.AreEqual(2, gpu.Frames);

        // Who measures the first window has asked for its meter only once.
        Assert.AreSame(meter, test.First.Meter);
        Assert.IsTrue(meter.IsOn);
        Assert.IsNotNull(meter.LastFrame);
        Assert.IsFalse(second.Meter!.IsOn);
        second.Dispose();
        Assert.AreEqual(PresentResult.Shown, test.Present(test.First));
    }

    [TestMethod]
    public void AFrameThatHasFailed_IsWantedAgainFromAllWindows()
    {
        var gpu = new PlayedGpu();
        using var test = new Setup(gpu);
        var second = test.Open();
        Assert.AreEqual(PresentResult.Shown, test.Present(test.First));
        Assert.AreEqual(PresentResult.Shown, test.Present(second));
        test.Platform.Wait(false);
        test.Exposed = 0;
        gpu.Fail();
        Assert.AreEqual(0, test.Exposed, "Only the window thread asks the windows.");
        test.Platform.Wait(true);
        Assert.AreEqual(2, test.Exposed);
        test.Platform.Wait(false);
        Assert.AreEqual(2, test.Exposed);
    }

    [TestMethod]
    public void WhatTheWindowWantsToHear_GoesToTheCpuToo()
    {
        var gpu = new PlayedGpu();
        using var test = new Setup(gpu);
        var cpu = new PlayedGpu();
        using var surfaces = new DefaultSurfaces(gpu) { CreateCpu = () => cpu };
        using var surface = surfaces.Create(((SdlWindow)test.First).NativeWindow, isTransparent: false);
        var calls = 0;
        surface.ImageReady = () => calls++;
        gpu.Last!.ImageReady!();
        gpu.Errors.Enqueue(new GraphicsDeviceLostException());
        var frame = new WindowFrame { Picture = new PictureRecorder(), Metrics = test.First.Metrics!.Value };
        Assert.AreEqual(PresentResult.Again, surface.Present(frame, frame.Metrics));
        cpu.Last!.ImageReady!();
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public void AnotherGpuAfterALoss_IsTold()
    {
        var gpu = new PlayedGpu();
        using var test = new Setup(gpu);
        test.Present(test.First);
        gpu.Name = "Another one";
        test.Present(test.First);
        Assert.AreEqual(new GraphicsInfo("Another one", IsCpu: false), test.Platform.Graphics);
    }

    [TestMethod]
    public void AWindowThatCannotBeMade_LeavesNothing()
    {
        var gpu = new PlayedGpu();
        using var test = new Setup(gpu);
        test.Platform.UseScreenReaders(new FailingBridge());
        test.Semantics = new NoSemantics();
        Assert.ThrowsExactly<NotSupportedException>(() => test.Open());
        Assert.AreEqual(1, gpu.Open, "The first window is still there.");

        // The one that was not made is not asked to draw with the CPU.
        gpu.Errors.Enqueue(new GraphicsDeviceLostException());
        Assert.AreEqual(PresentResult.Again, test.Present(test.First));
        Assert.AreEqual(PresentResult.Shown, test.Present(test.First));
    }

    [TestMethod]
    public void OneFrameThatFails_IsTriedAgain()
    {
        var gpu = new PlayedGpu();
        using var test = new Setup(gpu);
        for (var i = 0; i < 2; i++)
        {
            gpu.Errors.Enqueue(new GraphicsException("Once."));
            Assert.AreEqual(PresentResult.Again, test.Present(test.First));
            Assert.AreEqual(PresentResult.Shown, test.Present(test.First));
        }

        Assert.IsFalse(test.Platform.Graphics!.IsCpu);
        gpu.Errors.Enqueue(new GraphicsException("Once."));
        gpu.Errors.Enqueue(new GraphicsException("And again."));
        Assert.AreEqual(PresentResult.Again, test.Present(test.First));
        Assert.AreEqual(PresentResult.Again, test.Present(test.First));
        Assert.AreEqual("And again.", test.Platform.Graphics!.FallbackReason);
        Assert.AreEqual(PresentResult.Shown, test.Present(test.First));
    }

    [TestMethod]
    public void ErrorsWhileTheDriverGoes_HideNothing()
    {
        var gpu = new PlayedGpu { DisposeError = new GraphicsException("It is gone.") };
        using var test = new Setup(gpu);
        gpu.Errors.Enqueue(new GraphicsDeviceLostException());
        Assert.AreEqual(PresentResult.Again, test.Present(test.First));
        Assert.AreEqual(PresentResult.Shown, test.Present(test.First));
    }

    /// <summary>Otherwise the window of the system stays open.</summary>
    [TestMethod]
    public void AWindowCloses_AlsoWhenTheDriverHasFailed()
    {
        var gpu = new PlayedGpu { DisposeError = new GraphicsException("It is gone.") };
        using var test = new Setup(gpu);
        var second = test.Open();
        second.Dispose();
        Assert.AreEqual(1, gpu.Open);
        gpu.Errors.Enqueue(new GraphicsDeviceLostException());
        Assert.AreEqual(PresentResult.Again, test.Present(test.First));
        Assert.AreEqual(PresentResult.Shown, test.Present(test.First));
    }

    /// <summary>The driver has said no with the first frame, and the popup has no room for a shadow since then.</summary>
    [TestMethod]
    public void APopupThatCannotBeTransparent_StaysSoWithTheCpu()
    {
        var gpu = new PlayedGpu();
        using var test = new Setup(gpu);
        var cpu = new PlayedGpu();
        using var surfaces = new DefaultSurfaces(gpu) { CreateCpu = () => cpu };
        using var surface = surfaces.Create(((SdlWindow)test.First).NativeWindow, isTransparent: true);
        var picture = new PictureRecorder();
        var frame = new WindowFrame { Picture = picture, Metrics = test.First.Metrics!.Value };
        Assert.AreEqual(PresentResult.Shown, surface.Present(frame, frame.Metrics));
        Assert.IsTrue(gpu.WantsTransparent);
        Assert.AreEqual(false, surface.IsTransparent);
        gpu.Errors.Enqueue(new GraphicsDeviceLostException());
        Assert.AreEqual(PresentResult.Again, surface.Present(frame, frame.Metrics));
        Assert.AreEqual(1, cpu.Created);
        Assert.IsFalse(cpu.WantsTransparent);
    }

    [TestMethod]
    public void AnErrorOfTheApp_IsNoReason()
    {
        var gpu = new PlayedGpu();
        using var test = new Setup(gpu);
        gpu.Errors.Enqueue(new InvalidOperationException("A bug."));
        Assert.ThrowsExactly<InvalidOperationException>(() => test.Present(test.First));
        Assert.IsFalse(test.Platform.Graphics!.IsCpu);
    }

    /// <summary>The windows of these tests are of a driver of SDL without a screen, for which neither Metal nor Vulkan has a surface. So this is a real failure, with a GPU and without one.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public void Default_DrawsWithTheCpuWhereTheGpuHasNoWindow()
    {
        using var test = new Setup((SdlPlatform)Desktop.Default);
        Assert.AreEqual(PresentResult.Shown, test.Present(test.First));
        Assert.IsTrue(test.Platform.Graphics is { IsCpu: true, FallbackReason.Length: > 0 });
    }

    [TestMethod]
    public void Software_IsAChoiceAndNoFallback()
    {
        using var platform = Desktop.Software;
        Assert.AreEqual(new GraphicsInfo("CPU", IsCpu: true), platform.Graphics);
    }

    /// <summary>A GPU that fails when a test wants it.</summary>
    private sealed class PlayedGpu : WindowSurfaces
    {
        public Exception? CreateError { get; init; }

        public Exception? DisposeError { get; init; }

        public string Name { get; set; } = "Played";

        public Queue<Exception> Errors { get; } = new();

        public int Created { get; private set; }

        public bool WantsTransparent { get; private set; }

        public int Open { get; private set; }

        /// <summary>Gets the surface of the last window.</summary>
        public WindowSurface? Last { get; private set; }

        public int Frames { get; private set; }

        public bool IsDisposed { get; private set; }

        /// <summary>The GPU tells on another thread that it could not draw a frame.</summary>
        public void Fail() => Task.Run(OnFrameFailed).Wait();

        public override SDL_WindowFlags WindowFlags => 0;

        public override SurfaceFailure GetFailure(Exception exception) => exception is GraphicsDeviceLostException ? SurfaceFailure.Lost : exception is GraphicsException ? SurfaceFailure.Frame : SurfaceFailure.None;

        public override WindowSurface Create(SDL_Window window, bool isTransparent)
        {
            Created++;
            WantsTransparent = isTransparent;
            if (CreateError is not null)
            {
                throw CreateError;
            }

            Open++;
            Graphics = new GraphicsInfo(Name, IsCpu: false);
            return Last = new Surface(this);
        }

        public override void Dispose()
        {
            IsDisposed = true;
            if (DisposeError is not null)
            {
                throw DisposeError;
            }
        }

        private sealed class Surface(PlayedGpu gpu) : WindowSurface, IFrameMeter
        {
            public override long FrameCount => 0;

            public override TimeSpan LastWait => TimeSpan.Zero;

            public override bool TryReadShown(out long frame, out TimeSpan age)
            {
                (frame, age) = (0, default);
                return false;
            }

            public override bool? IsTransparent => false;

            public override IFrameMeter Meter => this;

            public bool IsOn { get; set; }

            public RenderStatistics? LastFrame => null;

            public PixelArea LastChanges => default;

            public bool AwaitsGpuTimes => false;

            public int ReadGpuTimes(Span<FrameGpuTime> times) => 0;

            public override PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
            {
                if (gpu.Errors.TryDequeue(out var error))
                {
                    throw error;
                }

                gpu.Graphics = new GraphicsInfo(gpu.Name, IsCpu: false);
                gpu.Frames++;
                return PresentResult.Shown;
            }

            public override void Invalidate()
            {
            }

            public override void Dispose()
            {
                gpu.Open--;
                if (gpu.DisposeError is not null)
                {
                    throw gpu.DisposeError;
                }
            }
        }
    }

    private sealed class FailingBridge : IScreenReaderBridge
    {
        public IScreenReaderWindow? Connect(in NativeWindow window, IWindowSemantics semantics) => throw new NotSupportedException("No bridge.");
    }

    private sealed class NoSemantics : IWindowSemantics
    {
        public IDisposable Read(Action<SemanticUpdate> reader) => throw new NotSupportedException();

        public void Perform(NodeRef target, SemanticActions actions, string? value, ActionOrigin origin) => throw new NotSupportedException();

        public void SetNumber(NodeRef target, double value, ActionOrigin origin) => throw new NotSupportedException();

        public void SelectText(NodeRef target, SemanticSelection selection) => throw new NotSupportedException();
    }

    private sealed class Setup : IPlatformSink, IWindowSink, IDisposable
    {
        public Setup(WindowSurfaces gpu) : this(new SdlPlatform(new DefaultSurfaces(gpu)))
        {
        }

        public Setup(SdlPlatform platform)
        {
            SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "dummy");
            Platform = platform;
            Platform.Start(this);
            First = Open();
        }

        public SdlPlatform Platform { get; }

        public IPlatformWindow First { get; }

        public int Exposed { get; set; }

        public IWindowSemantics? Semantics { get; set; }

        public ApplicationInfo Application { get; } = new();

        public TimeProvider TimeProvider => TimeProvider.System;

        public IPlatformWindow Open()
        {
            var window = Platform.Create(new WindowRequest("Test", new SizeF64(100, 100)), this);
            Platform.Wait(false);
            return window;
        }

        public PresentResult Present(IPlatformWindow window)
        {
            var picture = new PictureRecorder();
            picture.FillRect(RectF64.FromSize(10, 10, 20, 20), Colors.Red);
            return window.Present(new WindowFrame { Picture = picture, Metrics = window.Metrics!.Value });
        }

        void IWindowSink.Exposed() => Exposed++;

        public void Dispose()
        {
            Platform.Dispose();
            SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
        }

        public void StateChanged(WindowState state) { }

        public void FrameDue(in FrameTiming timing) { }

        public void Stopping()
        {
        }

        public void SettingsChanged(in SystemSettings settings)
        {
        }

        public void Resized(in WindowMetrics metrics)
        {
        }

        public void FrameShown(long frameId, in FrameTiming timing)
        {
        }

        public void Input(in InputEvent input)
        {
        }

        public void TextInput(in TextInputEvent input)
        {
        }

        public void CloseRequested(CloseReason reason)
        {
        }

        public void DrawNow()
        {
        }
    }

    internal sealed class ManualTime : TimeProvider
    {
        private long _now = 1000;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _now;

        public void Advance(TimeSpan time) => _now += time.Ticks;
    }
}
