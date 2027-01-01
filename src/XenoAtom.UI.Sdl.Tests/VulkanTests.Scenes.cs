// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using XenoAtom.Graphics;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Mcp.Offline;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Vulkan;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>A <see cref="SceneView{TState}"/> with an engine for Vulkan: a whole application whose windows a real GPU draws, without a window of the system.</summary>
public sealed partial class VulkanTests
{
    private static readonly (int, int, int) s_sceneRed = (200, 30, 20);
    private static readonly (int, int, int) s_sceneGreen = (20, 160, 40);

    [TestMethod]
    public void AScene_IsInTheFrameWithItsState()
    {
        using var screen = new Screen();
        var engine = new Square();
        var color = new State<(int, int, int)>(s_sceneRed);
        var view = new SceneView<(int, int, int)>(() => color.Value, engine) { Width = 101, Height = 67 };
        using var app = TestApplication.Show(new VStack(view) { HorizontalAlignment = HorizontalAlignment.Start, Margin = new InsetsF64(20) }, screen.Options);
        Assert.AreEqual((1, 1), (engine.Created, engine.Count));
        Assert.AreEqual(new Size32(101, 67), engine.Size);

        // The upper left quarter of the image has the color, each pixel exactly. The rest is black, and nothing is drawn beside it.
        Assert.AreEqual(s_sceneRed, screen.Read(20, 20));
        Assert.AreEqual(s_sceneRed, screen.Read(69, 52));
        Assert.AreEqual((0, 0, 0), screen.Read(70, 52));
        Assert.AreEqual((0, 0, 0), screen.Read(69, 53));
        Assert.AreEqual((0, 0, 0), screen.Read(120, 86));
        Assert.AreNotEqual((0, 0, 0), screen.Read(121, 86));
        Assert.AreNotEqual(s_sceneRed, screen.Read(19, 20));

        var frames = screen.FrameCount;
        app.Run(() => color.Value = s_sceneGreen);
        Assert.AreEqual((1, 2), (engine.Created, engine.Count));
        Assert.AreEqual(s_sceneGreen, screen.Read(20, 20));
        Assert.AreEqual(frames + 1, screen.FrameCount, "State and picture come in the same frame.");

        // A size comes with its picture too.
        app.Run(() => view.Width = 201);
        Assert.AreEqual((1, 3, new Size32(201, 67)), (engine.Created, engine.Count, engine.Size));
        Assert.AreEqual(s_sceneGreen, screen.Read(119, 52));
        Assert.AreEqual((0, 0, 0), screen.Read(120, 52));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(3, engine.Count, "A scene that stands still costs nothing.");
        Assert.AreEqual(frames + 2, screen.FrameCount);
    }

    /// <summary>Only the pixels of a scene are drawn again when it changes, and none of it when something over it does.</summary>
    [TestMethod]
    public void ASceneThatChanges_LeavesTheRestOfTheWindow()
    {
        using var screen = new Screen();
        var engine = new Square();
        var color = new State<(int, int, int)>(s_sceneRed);
        var text = new State<string>("One");
        using var app = TestApplication.Show(
            new ZStack(
                new SceneView<(int, int, int)>(() => color.Value, engine) { Width = 200, Height = 100 },
                new TextBlock().Text(() => text.Value)) { HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Top },
            screen.Options);
        app.Run(() => color.Value = s_sceneGreen);
        var changes = screen.LastChanges;
        Assert.IsFalse(changes.IsEverything);
        for (var i = 0; i < changes.Count; i++)
        {
            Assert.IsTrue(changes[i] is { Left: >= 0, Top: >= 0, Right: <= 202, Bottom: <= 102 }, $"{changes}");
        }

        app.Run(() => text.Value = "Two");
        Assert.AreEqual(2, engine.Count);
    }

    [TestMethod]
    public void AScene_IsCutOffAndFadedAsEachVisual()
    {
        using var screen = new Screen();
        var view = new SceneView<(int, int, int)>(new Square()) { State = (255, 0, 0), Width = 100, Height = 100, CornerRadius = 20 };
        using var app = TestApplication.Show(new VStack(view) { HorizontalAlignment = HorizontalAlignment.Start }, screen.Options);
        Assert.AreNotEqual((255, 0, 0), screen.Read(1, 1), "The corner is round.");
        Assert.AreEqual((255, 0, 0), screen.Read(20, 20));
        app.Run(() => view.Opacity = .5);
        app.Advance(TimeSpan.FromSeconds(1));
        var (red, green, blue) = screen.Read(20, 20);
        Assert.IsTrue(red > green + 50 && red > blue + 50 && (red, green, blue) != (255, 0, 0), $"{(red, green, blue)}");
    }

    /// <summary>An engine without a depth, with one sample, or with colors through which the window is seen.</summary>
    [TestMethod]
    [DataRow(1, SceneDepth.None)]
    [DataRow(2, SceneDepth.Depth)]
    [DataRow(4, SceneDepth.DepthAndStencil)]
    [DataRow(8, SceneDepth.None)]
    public void EachTarget_IsSeen(int samples, SceneDepth depth)
    {
        using var screen = new Screen();
        var engine = new Square { Options = new SceneTargetOptions { SampleCount = samples, Depth = depth, IsOpaque = false } };
        using var app = TestApplication.Show(new SceneView<(int, int, int)>(engine) { State = s_sceneRed, Width = 100, Height = 100, HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Top }, screen.Options);
        Assert.AreEqual(s_sceneRed, screen.Read(10, 10));
        Assert.AreNotEqual((0, 0, 0), screen.Read(90, 90), "What is behind it is seen.");
        Assert.AreEqual(depth != SceneDepth.None, engine.Output.DepthAttachment is not null);
        Assert.IsTrue(engine.Output.SampleCount == (samples == 1 ? TextureSampleCount.Count1 : engine.Output.SampleCount));
        Assert.AreEqual(samples > 1, engine.Output.SampleCount != TextureSampleCount.Count1);
    }

    [TestMethod]
    public void TheEngine_IsReleasedWithItsView_AfterTheGpuHasFinished()
    {
        using var screen = new Screen();
        var engine = new Square();
        var isShown = new State<bool>(true);
        var view = new SceneView<(int, int, int)>(engine) { State = s_sceneRed };
        using var app = TestApplication.Show(new ComputedVisual(() => isShown.Value ? view : new TextBlock("Gone")), screen.Options);
        app.Run(() => isShown.Value = false);
        app.WaitUntil(() => engine.Released == 1);
        Assert.IsTrue(engine.WasFinished, "The GPU had finished the last frame before.");
        Assert.IsTrue(engine.Later!.IsDisposed);

        // And it comes again.
        app.Run(() => isShown.Value = true);
        Assert.AreEqual((2, 1), (engine.Created, engine.Released));
        Assert.AreEqual(s_sceneRed, screen.Read(20, 20));
    }

    [TestMethod]
    public void AResultOfTheGpu_ComesToTheUI()
    {
        using var screen = new Screen();
        var engine = new Square();
        var results = new ConcurrentQueue<int>();
        engine.Finished = results.Enqueue;
        using var app = TestApplication.Show(new SceneView<(int, int, int)>(engine) { State = s_sceneRed }, screen.Options);

        // No other frame comes after it.
        app.WaitUntil(() => results.Count == 1);
        Assert.IsTrue(results.TryDequeue(out var count));
        Assert.AreEqual(1, count);
        Assert.AreEqual(1, screen.FrameCount);
    }

    [TestMethod]
    public void AnEngineThatThrows_CostsItsView_AndNotTheWindow()
    {
        using var screen = new Screen();
        var (broken, other) = (new Square { ThrowsFor = s_sceneGreen }, new Square());
        var color = new State<(int, int, int)>(s_sceneRed);
        var view = new SceneView<(int, int, int)>(() => color.Value, broken) { Width = 100, Height = 100 };
        using var app = TestApplication.Show(
            new HStack(view, new SceneView<(int, int, int)>(() => color.Value, other) { Width = 100, Height = 100 }) { Spacing = 0, HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Top },
            screen.Options);
        app.Run(() => color.Value = s_sceneGreen);
        app.WaitUntil(() => view.Status == SceneStatus.Failed);
        Assert.AreEqual("Not this color", view.Error!.Message);
        Assert.AreEqual(s_sceneGreen, screen.Read(110, 10), "The other view goes on.");
        Assert.AreNotEqual(s_sceneRed, screen.Read(10, 10));
        app.WaitUntil(() => broken.Released == 1);

        app.Run(() => color.Value = s_sceneRed);
        app.Run(view.Retry);
        app.WaitUntil(() => view.Status == SceneStatus.Shown);
        Assert.AreEqual(s_sceneRed, screen.Read(10, 10));
        Assert.AreEqual(2, broken.Created);
    }

    [TestMethod]
    public void AfterALostDevice_TheEngineIsMadeAgain()
    {
        using var screen = new Screen();
        var engine = new Square();
        var color = new State<(int, int, int)>(s_sceneRed);
        var view = new SceneView<(int, int, int)>(() => color.Value, engine);
        using var app = TestApplication.Show(view, screen.Options);
        var device = screen.Graphics.Device;
        screen.Swapchain.PresentError = new GraphicsDeviceLostException();
        app.Run(() => color.Value = s_sceneGreen);
        app.WaitUntil(() => engine.Created == 2);
        Assert.AreNotSame(device, screen.Graphics.Device);
        Assert.AreEqual(1, engine.Released);
        Assert.AreEqual(s_sceneGreen, screen.Read(20, 20));
        Assert.AreEqual(SceneStatus.Shown, view.Status);

        // The engine hears of it first.
        engine.Loses = true;
        app.Run(() => color.Value = s_sceneRed);
        app.WaitUntil(() => engine.Created == 3);
        Assert.AreEqual(s_sceneRed, screen.Read(20, 20));
        Assert.AreEqual(SceneStatus.Shown, view.Status);
    }

    /// <summary>A tool draws with the CPU, so it gets a copy of the image, and the one of its picture.</summary>
    [TestMethod]
    public void APictureForATool_HasTheScene()
    {
        using var screen = new Screen();
        var view = new SceneView<(int, int, int)>(new Square()) { State = s_sceneRed, Width = 100, Height = 66, CornerRadius = 12 };
        using var app = TestApplication.Show(new VStack(view) { HorizontalAlignment = HorizontalAlignment.Start, Margin = new InsetsF64(20) }, screen.Options);
        Check(s_sceneRed);
        view.State = s_sceneGreen;
        Check(s_sceneGreen);
        app.Run(() => view.ResolutionScale = .5);
        Check(s_sceneGreen);

        void Check((int, int, int) color)
        {
            var task = app.Inspector.RenderAsync(default);
            while (!task.Wait(1))
            {
                app.Advance(TimeSpan.Zero);
            }

            var bitmap = task.Result.Bitmap!;
            Assert.AreEqual(color, Read(bitmap, 60, 40));
            Assert.AreEqual((0, 0, 0), Read(bitmap, 110, 60));
            Assert.AreNotEqual(color, Read(bitmap, 21, 21), "The corner is round.");
        }

        static (int, int, int) Read(Bitmap bitmap, int x, int y)
        {
            var pixel = bitmap.Pixels[((y * bitmap.Stride) + (x * 4))..];
            return bitmap.Format == BitmapFormat.Bgra8Srgb ? (pixel[2], pixel[1], pixel[0]) : (pixel[0], pixel[1], pixel[2]);
        }
    }

    [TestMethod]
    public void TheEndOfTheApplication_ReleasesTheEngine()
    {
        using var screen = new Screen();
        var engine = new Square();
        TestApplication.Show(new SceneView<(int, int, int)>(engine) { State = s_sceneRed }, screen.Options).Dispose();
        Assert.AreEqual(1, engine.Released);
        Assert.IsTrue(engine.WasFinished);
    }

    /// <summary>A scene for the GPU, and one for the CPU for a window without one.</summary>
    [TestMethod]
    public void WithoutAGpu_TheNextEngineDraws()
    {
        var (engine, other) = (new Square(), new Gray());
        using (var app = TestApplication.Show(new SceneView<(int, int, int)>(engine, other) { State = s_sceneRed }))
        {
            app.WaitUntil(() => other.Count == 1);
            Assert.AreEqual(0, engine.Created);
        }

        using var screen = new Screen();
        var (first, last) = (new Square(), new Gray());
        using var second = TestApplication.Show(new SceneView<(int, int, int)>(first, last) { State = s_sceneRed }, screen.Options);
        Assert.AreEqual((1, 0), (first.Created, last.Count));
    }

    /// <summary>The layers of Vulkan look at what the engine and the window do together: a resize, a release and a frame after the other.</summary>
    [TestMethod]
    public void TheValidationOfVulkan_FindsNothing() => RunWithLayers(static screen =>
    {
        var engine = new Square();
        RunThroughChanges(engine, screen, static () => { });
        Assert.IsGreaterThan(30, engine.Count);
        Assert.IsGreaterThan(1, engine.Released);
    });

    /// <summary>Shows a view in another size and with another state in each frame, and takes it away now and then.</summary>
    private static void RunThroughChanges(SceneEngine<(int, int, int)> engine, Screen screen, Action finish)
    {
        var isShown = new State<bool>(true);
        var view = new SceneView<(int, int, int)>(engine) { State = s_sceneRed, Width = 100, Height = 100, IsRunning = true };
        using var app = TestApplication.Show(new VStack(new ComputedVisual(() => isShown.Value ? view : new TextBlock("Gone"))), screen.Options);
        for (var i = 0; i < 40; i++)
        {
            app.Advance(TimeSpan.FromSeconds(1) / 60);
            finish();
            app.Run(() =>
            {
                view.Width = 100 + (i % 7);
                view.State = i % 2 == 0 ? s_sceneGreen : s_sceneRed;
                isShown.Value = i % 10 != 9;
            });
        }
    }

    /// <summary>Runs something with a device that the layers of Vulkan look at, and fails when they say something.</summary>
    private static void RunWithLayers(Action<Screen> run)
    {
        var messages = new ConcurrentQueue<string>();
        GraphicsManager manager;
        try
        {
            manager = GraphicsManager.Create(new GraphicsManagerOptions(true, Note, DebugLogLevel.Warning | DebugLogLevel.Error, DebugLogKind.Validation)
            {
                SynchronizationValidation = true,
            });
        }
        catch (GraphicsException exception)
        {
            Assert.Inconclusive($"No layers, or no Vulkan: {exception.Message}");
            throw;
        }

        using (manager)
        {
            if (messages.Any(static message => message.Contains("VK_LAYER_KHRONOS_validation is not available", StringComparison.Ordinal)))
            {
                Assert.Inconclusive("The layers of Vulkan are not installed.");
            }

            using var device = manager.GetBestAdapter().CreateDevice(new GraphicsDeviceOptions());
            using var screen = new Screen(new VulkanGraphics(device));
            run(screen);
        }

        Assert.IsTrue(messages.IsEmpty, string.Join("\n", messages));

        void Note(DebugLogLevel level, DebugLogKind kind, string text)
        {
            // XenoAtom.Drawing reads the alpha of an opaque texture as 1. MoltenVK does not promise it, but does it: AScene_IsInTheFrameWithItsState sees black where the alpha is 0.
            if (!text.Contains("swizzle is disabled for this device", StringComparison.Ordinal))
            {
                messages.Enqueue(text);
            }
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void ASceneThatRuns_AllocatesNothing()
    {
        using var screen = new Screen();
        var engine = new Square();
        var view = new SceneView<(int, int, int)>(engine) { State = s_sceneRed, IsRunning = true, Width = 200, Height = 100 };
        using var app = TestApplication.Show(new VStack(view), screen.Options);
        Advance(120);
        var (count, before) = (engine.Count, screen.Allocated);
        Advance(60);
        Assert.AreEqual(count + 60, engine.Count);
        Assert.AreEqual(0, screen.Allocated - before);

        void Advance(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                app.Advance(TimeSpan.FromSeconds(1) / 60);
            }
        }
    }

    /// <summary>What the windows of a test are drawn with. Each pixel of the last frame can be read.</summary>
    private sealed class Screen : IDisposable
    {
        private readonly List<Presenter> _presenters = [];
        private long _presentTicks;

        public Screen() : this(CreateGraphics())
        {
        }

        public Screen(VulkanGraphics graphics)
        {
            Graphics = graphics;
            Options = new TestOptions
            {
                CreatePresenter = () =>
                {
                    var presenter = new Presenter(this);
                    _presenters.Add(presenter);
                    return presenter;
                },
            };
        }

        public VulkanGraphics Graphics { get; }

        public TestOptions Options { get; }

        public FakeSwapchain Swapchain => _presenters[0].Swapchain;

        public bool IsRead { get; init; } = true;

        public int FrameCount => (int)_presenters[0].Inner.FrameCount;

        public PixelArea LastChanges => _presenters[0].Inner.LastChanges;

        /// <summary>Gets what the presenters have allocated.</summary>
        public long Allocated { get; private set; }

        /// <summary>Gets the meter of the window that was opened last.</summary>
        public IFrameMeter Meter => _presenters[^1].Inner.Meter;

        public unsafe (int Red, int Green, int Blue) Read(int x, int y)
        {
            var copy = Swapchain.Copy!;
            var mapped = Graphics.Device.Map(copy, MapMode.Read, 0);
            var pixel = (byte*)mapped.Data + (y * mapped.RowPitch) + (x * 4);
            var color = (pixel[0], pixel[1], pixel[2]);
            Graphics.Device.Unmap(copy, 0);
            return color;
        }

        /// <summary>Gets how long the window thread has presented since the last call.</summary>
        public TimeSpan TakePresentTime() => Stopwatch.GetElapsedTime(0, Interlocked.Exchange(ref _presentTicks, 0));

        public void Dispose() => Graphics.Dispose();

        private sealed class Presenter : IPlayedPresenter
        {
            private readonly Screen _screen;

            public Presenter(Screen screen)
            {
                _screen = screen;
                Inner = new VulkanPresenter(screen.Graphics, (device, size) =>
                {
                    Swapchain = new FakeSwapchain(device) { HasCopy = screen.IsRead };
                    Swapchain.Resize((uint)size.Width, (uint)size.Height);
                    return Swapchain;
                })
                {
                    IsWindowInUse = static _ => false,
                    GetWaitable = static _ => null,
                };
            }

            public VulkanPresenter Inner { get; }

            public FakeSwapchain Swapchain { get; private set; } = null!;

            public PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                var start = Stopwatch.GetTimestamp();
                var result = Inner.Present(frame, metrics);
                _screen._presentTicks += Stopwatch.GetTimestamp() - start;
                _screen.Allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                return result;
            }

            public void Dispose() => Inner.Dispose();
        }
    }

    /// <summary>Gives the upper left quarter of its image the color of its state, without a shader.</summary>
    private sealed class Square : VulkanSceneEngine<(int Red, int Green, int Blue)>
    {
        private VulkanSceneDevice? _device;
        private SubmissionToken _last;
        private CommandBuffer? _own;

        public SceneTargetOptions Options { get; init; } = SceneTargetOptions.Default;

        public (int, int, int)? ThrowsFor { get; init; }

        public Action<int>? Finished { get; set; }

        public bool Loses { get; set; }

        public OutputDescription Output => _device!.Output;

        public int Created { get; private set; }

        public int Count { get; private set; }

        public int Released { get; private set; }

        public bool WasFinished { get; private set; }

        public Size32 Size { get; private set; }

        public Resource? Later { get; private set; }

        protected override SceneTargetOptions Target => Options;

        protected override void Create(VulkanSceneDevice device)
        {
            (_device, Created) = (device, Created + 1);
            _own = device.Device.CreateCommandBuffer();
        }

        protected override void Render(VulkanSceneFrame frame)
        {
            if (Loses)
            {
                Loses = false;
                throw new GraphicsDeviceLostException();
            }

            Count++;
            Size = frame.Size;
            var commands = frame.Commands;
            commands.SetRenderArea(0, 0, (uint)frame.Size.Width / 2, (uint)frame.Size.Height / 2);
            commands.ClearColorTarget(0, new RgbaFloat(Linear(State.Red), Linear(State.Green), Linear(State.Blue), 1));
            if (Count == 1)
            {
                BeginFirst(frame);
            }

            // Work of the engine itself, whose end it can see.
            _own!.Begin();
            _own.End();
            _last = _device!.Device.Submit(_own);
            if (ThrowsFor is { } color && State == color)
            {
                throw new InvalidOperationException("Not this color");
            }
        }

        private void BeginFirst(VulkanSceneFrame frame)
        {
            Later = new Resource();
            frame.DisposeLater(Later);
            if (Finished is { } finished)
            {
                var count = Count;
                frame.WhenCompleted(() => Post(() => finished(count)));
            }
        }

        protected override void Release()
        {
            WasFinished = _last.IsCompleted;
            _own?.Dispose();
            Released++;
        }

        private static float Linear(int value)
        {
            var part = value / 255f;
            return part <= .04045f ? part / 12.92f : MathF.Pow((part + .055f) / 1.055f, 2.4f);
        }
    }

    private sealed class Resource : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class Gray : BitmapSceneEngine<(int, int, int)>
    {
        public int Count { get; private set; }

        protected override void Render(BitmapSceneFrame frame) => Count++;
    }
}
