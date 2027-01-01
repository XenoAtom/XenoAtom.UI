// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Graphics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Mcp.Offline;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Vulkan;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>The life of an engine and of its frames, with a GPU that a test plays: it finishes a frame when the test says so.</summary>
[TestClass]
public sealed class SceneSurfaceTests
{
    [TestMethod]
    public void WhatTheLastImageLoads_IsNotBegun()
    {
        using var screen = new Screen();
        var (isBegun, isHeard) = (false, false);
        var engine = new Played();
        engine.Rendering = surface => surface.WhenCompleted(() =>
        {
            isHeard = true;
            engine.Load(_ =>
            {
                isBegun = true;
                return 1;
            }, static _ => { });
        });
        var app = TestApplication.Show(new SceneView<int>(engine), screen.Options);
        Assert.IsFalse(isHeard);
        app.Dispose();
        Assert.IsTrue(isHeard, "The GPU has drawn it.");
        Assert.AreEqual(1, engine.Released);
        Assert.IsTrue(engine.IsIdleAtRelease);
        Assert.IsFalse(SpinWait.SpinUntil(() => Volatile.Read(ref isBegun), 200), "The device is gone.");
    }

    [TestMethod]
    public void AnImageThatTheGpuHasNotDrawn_TellsNobody()
    {
        using var screen = new Screen { FinishesAtOnce = true };
        var (heard, disposed) = (0, 0);
        var engine = new Played
        {
            Rendering = surface =>
            {
                surface.WhenCompleted(() => heard++);
                surface.DisposeLater(new Resource(() => disposed++));
            },
        };
        var view = new SceneView<int>(engine);
        using var app = TestApplication.Show(view, screen.Options);
        app.WaitUntil(() => (heard, disposed) == (1, 1));
        engine.ThrowsFor = 1;
        app.Run(() => view.State = 1);
        app.WaitUntil(() => engine.Released == 1);
        Assert.AreEqual((1, 2), (heard, disposed), "An exception has ended it.");

        // And one that the GPU could not draw.
        app.Run(() => view.State = 2);
        app.Run(view.Retry);
        app.WaitUntil(() => heard == 2);
        screen.Fails = true;
        app.Run(() => view.State = 3);
        app.WaitUntil(() => disposed == 4);
        Assert.AreEqual(2, heard);
    }

    [TestMethod]
    public void ResultsThatCannotBeFreed_KeepNobody()
    {
        using var screen = new Screen { FinishesAtOnce = true };
        var engine = new Played();
        var view = new SceneView<int>(engine);
        var stack = new VStack(view);
        using var app = TestApplication.Show(stack, screen.Options);
        app.Application.Failed += static _ => { };
        var (taken, disposed) = (0, 0);
        using var begun = new CountdownEvent(3);
        for (var i = 0; i < 3; i++)
        {
            app.Platform.Do(() => engine.Load(
                token =>
                {
                    token.Register(static () => throw new InvalidOperationException("Canceled"));
                    begun.Signal();
                    token.WaitHandle.WaitOne();
                    return new Resource(() =>
                    {
                        disposed++;
                        throw new InvalidOperationException("Not freed");
                    });
                },
                _ => taken++));
        }

        app.Turn();
        begun.Wait();
        app.Run(() => stack.Remove(view));
        app.WaitUntil(() => engine.Released == 1);
        Assert.AreEqual(3, disposed);
        app.Run(() => stack.Add(view));
        app.WaitUntil(() => engine.Created == 2);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(0, taken, "They are of the time before.");
    }

    [TestMethod]
    public void AnAsynchronousLoad_IsAwaited()
    {
        using var screen = new Screen { FinishesAtOnce = true };
        var engine = new Played();
        var view = new SceneView<int>(engine);
        var stack = new VStack(view);
        using var app = TestApplication.Show(stack, screen.Options);
        var taken = "";
        var isDone = false;
        app.Platform.Do(() => engine.Load(
            static async token =>
            {
                await Task.Yield();
                return "Mesh";
            },
            mesh => taken = mesh));
        app.WaitUntil(() => taken == "Mesh");
        using var begun = new ManualResetEventSlim();
        app.Platform.Do(() => engine.Load(
            async token =>
            {
                begun.Set();
                try
                {
                    await Task.Delay(Timeout.Infinite, token);
                }
                finally
                {
                    await Task.Delay(50, CancellationToken.None);
                    isDone = true;
                }

                return "Late";
            },
            mesh => taken = mesh));
        app.Turn();
        begun.Wait();
        app.Run(() => stack.Remove(view));
        app.WaitUntil(() => engine.Released == 1);
        Assert.IsTrue(isDone);
        Assert.IsTrue(engine.IsIdleAtRelease);
        Assert.AreEqual("Mesh", taken);
    }

    [TestMethod]
    public void ALoadWithoutAResult_IsRefused()
    {
        using var screen = new Screen();
        var engine = new Played();
        using var app = TestApplication.Show(new SceneView<int>(engine), screen.Options);
        Exception? thrown = null;
        app.Platform.Do(() => thrown = Assert.Throws<Exception>(() => engine.Load(static async token => await Task.Yield(), static _ => { })));
        app.Turn();
        Assert.IsInstanceOfType<ArgumentException>(thrown);
    }

    [TestMethod]
    public void ALoadThatFailsInAHiddenWindow_ReleasesTheEngine()
    {
        using var screen = new Screen { FinishesAtOnce = true };
        var engine = new Played();
        var view = new SceneView<int>(engine);
        using var app = TestApplication.Show(view, screen.Options);
        app.Application.Failed += static _ => { };
        screen.IsHidden = true;
        app.Run(() => view.State = 1);
        app.Platform.Do(() => engine.Load(static int (_) => throw new InvalidOperationException("No file"), static _ => { }));
        app.WaitUntil(() => engine.Released == 1);
        app.WaitUntil(() => view.Status == SceneStatus.Failed);
    }

    [TestMethod]
    public void EachFailure_IsSeen()
    {
        using var screen = new Screen { FinishesAtOnce = true };
        var engine = new Played { ThrowsFor = 0 };
        var view = new SceneView<int>(engine);
        using var app = TestApplication.Show(view, screen.Options);
        app.Application.Failed += static _ => { };
        for (var i = 1; i < 4; i++)
        {
            app.WaitUntil(() => view.Status == SceneStatus.Failed && engine.Released == i);
            Assert.IsNotNull(view.Notice);
            app.Run(view.Retry);
        }
    }

    [TestMethod]
    public void AToolDoesNotWaitForever_ForAViewInAHiddenWindow()
    {
        using var screen = new Screen { FinishesAtOnce = true };
        var stack = new VStack(new TextBlock("One"));
        var app = TestApplication.Show(stack, screen.Options);
        screen.IsHidden = true;
        app.Run(() => stack.Add(new TextBlock("Two")));
        app.Run(() => stack.Add(new SceneView<int>(new Played()) { Height = 50 }));
        var picture = app.Inspector.RenderAsync(default);
        app.WaitUntil(() => picture.IsCompleted);

        // Nor when the application ends first.
        app.Run(() => stack.Add(new SceneView<int>(new Played()) { Height = 50 }));
        picture = app.Inspector.RenderAsync(default);
        app.Turn();
        app.Dispose();
        Assert.IsTrue(Task.WhenAny(picture).Wait(TimeSpan.FromSeconds(10)));
    }

    [TestMethod]
    public void AViewThatHasLeft_KeepsNoWindow()
    {
        using var screen = new Screen { FinishesAtOnce = true };
        var engine = new Played();
        var view = new SceneView<int>(engine);
        var stack = new VStack(view);
        using var app = TestApplication.Show(stack, screen.Options);
        Assert.IsNotNull(engine.Drawing!.View);
        app.Run(() => stack.Remove(view));
        app.WaitUntil(() => engine.Released == 1);
        Assert.IsNull(engine.Drawing.View);
    }

    [TestMethod]
    public void TheTimeOfAScene_StandsStillWhileNobodySeesIt()
    {
        using var screen = new Screen { FinishesAtOnce = true };
        var engine = new Played();
        var view = new SceneView<int>(engine) { IsRunning = true, Height = 100 };
        var scroll = new ScrollViewer(new VStack(view, new Plate { Height = 5000 }));
        using var app = TestApplication.Show(scroll, screen.Options);
        Advance(10);
        app.Run(() => scroll.ScrollTo(new PointF64(0, 2000), Motion.None));
        var time = engine.Drawing!.Time;
        app.Advance(TimeSpan.FromSeconds(5));
        app.Run(() => scroll.ScrollTo(new PointF64(0, 0), Motion.None));
        Assert.AreEqual(time, engine.Drawing.Time);
        Advance(3);
        Assert.IsTrue(engine.Drawing.Time > time && engine.Drawing.Time < time + TimeSpan.FromSeconds(.1), $"{engine.Drawing.Time - time}");

        void Advance(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                app.Advance(TimeSpan.FromSeconds(1) / 60);
            }
        }
    }

    [TestMethod]
    public void AfterTheRelease_NothingWaits()
    {
        using var screen = new Screen { FinishesAtOnce = true };
        SceneSurface? last = null;
        var engine = new Played { Rendering = surface => last = surface };
        TestApplication.Show(new SceneView<int>(engine), screen.Options).Dispose();
        var isDisposed = false;
        last!.DisposeLater(new Resource(() => isDisposed = true));
        last.WhenCompleted(() => Assert.Fail("Nobody draws any more."));
        Assert.IsTrue(isDisposed);
    }

    [TestMethod]
    public void AnImageThatNobodyCouldCopy_IsRefused()
    {
        var memory = TextureImportDescription.FromIOSurface(3);
        _ = new VulkanSceneImage(new Size32(4, 4), PixelFormat.B8_G8_R8_A8_UNorm, memory);
        Assert.ThrowsExactly<ArgumentException>(() => new VulkanSceneImage(new Size32(0, 4), PixelFormat.B8_G8_R8_A8_UNorm, memory));
        Assert.ThrowsExactly<ArgumentException>(() => new VulkanSceneImage(new Size32(4, -1), PixelFormat.B8_G8_R8_A8_UNorm, memory));
        Assert.ThrowsExactly<ArgumentException>(() => new VulkanSceneImage(new Size32(4, 4), PixelFormat.R32_Float, memory));
        Assert.ThrowsExactly<ArgumentException>(() => new VulkanSceneImage(TextureDescription.Texture2D(4, 4, 2, 1, PixelFormat.B8_G8_R8_A8_UNorm, TextureUsage.TransferSource), memory));
        Assert.ThrowsExactly<ArgumentException>(() => new VulkanSceneImage(TextureDescription.Texture2D(4, 4, 1, 3, PixelFormat.B8_G8_R8_A8_UNorm, TextureUsage.TransferSource), memory));
        Assert.ThrowsExactly<ArgumentException>(() => new VulkanSceneImage(TextureDescription.Texture2D(4, 4, 1, 1, PixelFormat.B8_G8_R8_A8_UNorm, TextureUsage.Sampled), memory));
    }

    /// <summary>A window whose GPU is played.</summary>
    private sealed class Screen : IPlayedPresenter
    {
        public Screen() => Options = new TestOptions { CreatePresenter = () => this };

        public TestOptions Options { get; }

        public volatile bool FinishesAtOnce;

        public volatile bool Fails;

        public volatile bool IsHidden;

        public PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
        {
            if (IsHidden)
            {
                return PresentResult.Hidden;
            }

            foreach (var scene in frame.Scenes)
            {
                if (scene.Surface is null && scene.FindEngine<Played>() is { } engine)
                {
                    scene.Use(new Surface(this, scene, engine));
                }

                if (scene.NeedsFrame)
                {
                    (scene.Surface as Surface)?.Draw();
                }
            }

            return PresentResult.Shown;
        }

        public void Dispose()
        {
        }
    }

    private sealed class Surface(Screen screen, SceneDrawing drawing, Played engine) : SceneSurface(drawing, engine)
    {
        private readonly WritableBitmap _image = new(new Size32(4, 4), BitmapFormat.Bgra8Srgb, BitmapAlpha.Opaque);
        private readonly HashSet<long> _failed = [];
        private long _waited;

        public void Draw()
        {
            try
            {
                BeginFrame();
                try
                {
                    engine.Render(this);
                }
                catch
                {
                    AbandonFrame();
                    throw;
                }

                if (screen.Fails)
                {
                    _failed.Add(LastFrame);
                }

                Drawing.Show(_image);
            }
            catch (Exception exception)
            {
                Drawing.Fail(exception);
            }
        }

        protected override bool IsCompleted(long frame) => screen.FinishesAtOnce || frame <= _waited;

        protected override bool HasFailed(long frame) => _failed.Contains(frame);

        protected override void Wait() => _waited = LastFrame;

        protected override void ReleaseTargets()
        {
        }
    }

    private sealed class Played : SceneEngine<int>
    {
        private bool _isCreated;

        public Action<SceneSurface>? Rendering { get; set; }

        public int? ThrowsFor { get; set; }

        public int Created { get; private set; }

        public int Released { get; private set; }

        public bool IsIdleAtRelease { get; private set; }

        public SceneDrawing? Drawing { get; private set; }

        public new void Load<T>(Func<CancellationToken, T> work, Action<T> loaded) => base.Load(work, loaded);

        public new void Load<T>(Func<CancellationToken, Task<T>> work, Action<T> loaded) => base.Load(work, loaded);

        public void Render(SceneSurface surface)
        {
            Drawing = surface.Drawing;
            Created += _isCreated ? 0 : 1;
            _isCreated = true;
            Rendering?.Invoke(surface);
            if (State == ThrowsFor)
            {
                throw new InvalidOperationException("Not this number");
            }
        }

        protected override void Release() => (_isCreated, Released, IsIdleAtRelease) = (false, Released + 1, HasLoaded);
    }

    private sealed class Resource(Action dispose) : IDisposable
    {
        public void Dispose() => dispose();
    }
}
