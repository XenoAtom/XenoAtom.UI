// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.Versioning;
using Pomme;
using XenoAtom.Drawing.Metal;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Mcp.Offline;
using XenoAtom.UI.Metal;
using XenoAtom.UI.Testing;
using static Pomme.Foundation;
using static Pomme.Metal;
using static Pomme.ObjCRuntime;
using static Pomme.QuartzCore;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>A <see cref="SceneView{TState}"/> with an engine for Metal: a whole application whose windows the GPU of a Mac draws, in layers that no window has.</summary>
public sealed partial class MetalTests
{
    private static readonly (int, int, int) s_sceneRed = (200, 30, 20);
    private static readonly (int, int, int) s_sceneGreen = (20, 160, 40);

    [TestMethod]
    public void AScene_IsInTheFrameWithItsState()
    {
        using var screen = new Screen();
        var engine = new Square();
        var color = new State<(int, int, int)>(s_sceneRed);
        var view = new SceneView<(int, int, int)>(() => color.Value, engine) { Width = 100, Height = 66 };
        using var app = TestApplication.Show(new VStack(view) { HorizontalAlignment = HorizontalAlignment.Start, Margin = new InsetsF64(20) }, screen.Options);
        Assert.AreEqual((1, 1), (engine.Created, engine.Count));
        Assert.AreEqual(new Size32(100, 66), engine.Size);

        // The upper left quarter of the image has the color, each pixel exactly. The rest is black, and nothing is drawn beside it.
        Assert.AreEqual(s_sceneRed, screen.Read(20, 20));
        Assert.AreEqual(s_sceneRed, screen.Read(69, 52));
        Assert.AreEqual((0, 0, 0), screen.Read(70, 52));
        Assert.AreEqual((0, 0, 0), screen.Read(69, 53));
        Assert.AreEqual((0, 0, 0), screen.Read(119, 85));
        Assert.AreNotEqual((0, 0, 0), screen.Read(120, 85));
        Assert.AreNotEqual(s_sceneRed, screen.Read(19, 20));

        var frames = screen.FrameCount;
        app.Run(() => color.Value = s_sceneGreen);
        Assert.AreEqual((1, 2), (engine.Created, engine.Count));
        Assert.AreEqual(s_sceneGreen, screen.Read(20, 20));
        Assert.AreEqual(frames + 1, screen.FrameCount, "State and picture come in the same frame.");

        // A size comes with its picture too.
        app.Run(() => view.Width = 200);
        Assert.AreEqual((1, 3, new Size32(200, 66)), (engine.Created, engine.Count, engine.Size));
        Assert.AreEqual(s_sceneGreen, screen.Read(119, 52));
        Assert.AreEqual((0, 0, 0), screen.Read(120, 52));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(3, engine.Count, "A scene that stands still costs nothing.");
        Assert.AreEqual(frames + 2, screen.FrameCount);
    }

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
        Assert.AreEqual(depth != SceneDepth.None, engine.Device!.DepthFormat != MTLPixelFormat.MTLPixelFormatInvalid);
        Assert.AreEqual(depth == SceneDepth.DepthAndStencil, engine.Device.StencilFormat != MTLPixelFormat.MTLPixelFormatInvalid);
        Assert.IsTrue(engine.Device.SampleCount <= samples && engine.Device.SampleCount > 1 == samples > 1);
    }

    [TestMethod]
    public void TheEngine_IsReleasedWithItsView_AfterTheGpuHasFinished()
    {
        using var screen = new Screen();
        var engine = new Square();
        var isShown = new State<bool>(true);
        var results = new ConcurrentQueue<int>();
        engine.Finished = results.Enqueue;
        var view = new SceneView<(int, int, int)>(engine) { State = s_sceneRed };
        using var app = TestApplication.Show(new ComputedVisual(() => isShown.Value ? view : new TextBlock("Gone")), screen.Options);

        // A result comes to the UI without another frame.
        app.WaitUntil(() => results.Count == 1);
        Assert.AreEqual(1, screen.FrameCount);

        // The GPU still has a frame when the view leaves.
        var signal = screen.Graphics.Device.NewSharedEvent();
        try
        {
            engine.Waited = signal.AsMTLEventProtocol;
            app.Run(() => view.State = s_sceneGreen);
            app.Run(() => isShown.Value = false);
            app.Advance(TimeSpan.FromSeconds(1));
            Assert.AreEqual(0, engine.Released, "The GPU uses what the engine has.");
        }
        finally
        {
            signal.SetSignaledValue(1);
            engine.Waited = default;
        }

        app.WaitUntil(() => engine.Released == 1);
        objc_release(signal);

        // And it comes again.
        app.Run(() => isShown.Value = true);
        Assert.AreEqual((2, 1), (engine.Created, engine.Released));
        Assert.AreEqual(s_sceneGreen, screen.Read(20, 20));
    }

    /// <summary>An exception in the middle of a pass: Metal would end the program when nobody ended the pass.</summary>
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
        engine.Loses = true;
        app.Run(() => color.Value = s_sceneGreen);
        app.WaitUntil(() => engine.Created == 2);
        Assert.AreEqual(1, engine.Released);
        Assert.AreEqual(s_sceneGreen, screen.Read(20, 20));
        Assert.AreEqual(SceneStatus.Shown, view.Status);
    }

    /// <summary>The GPU tells only later that it could not draw an image. Then the engine draws it again.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public void ASceneThatTheGpuCouldNotDraw_IsDrawnAgain()
    {
        using var screen = new Screen();
        using var pass = new FailingPass(screen.Graphics.Device);
        var engine = new Square();
        using var app = TestApplication.Show(new SceneView<(int, int, int)>(engine) { State = s_sceneRed }, screen.Options);
        engine.Failing = pass;
        app.Run(() => app.Find<SceneView<(int, int, int)>>().Visual.State = s_sceneGreen);
        Assert.AreEqual(2, engine.Count);
        Assert.IsTrue(SpinWait.SpinUntil(() => screen.Graphics.Frames.FailureCount > 0, TimeSpan.FromSeconds(30)));
        app.Platform.Do(() => app.Platform.Windows[0].Sink.Exposed());
        app.Advance(TimeSpan.FromSeconds(1) / 60);
        Assert.AreEqual(3, engine.Count);
        Assert.AreEqual(s_sceneGreen, screen.Read(20, 20));
    }

    /// <summary>Millions of triangles in one pass need memory for the depth and the samples.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public void AHugeScene_IsDrawn()
    {
        using var screen = new Screen();
        var engine = new Square { HugeCount = 20_000_000 };
        using var app = TestApplication.Show(new SceneView<(int, int, int)>(engine) { State = s_sceneRed, Width = 400, Height = 400 }, screen.Options);
        screen.Read(0, 0);
        Assert.AreEqual(0, screen.Graphics.Frames.FailureCount);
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
    }

    [TestMethod]
    [DoNotParallelize]
    public void ASceneThatRuns_AllocatesNothing()
    {
        using var screen = new Screen { IsRead = false };
        var engine = new Square();
        var view = new SceneView<(int, int, int)>(engine) { State = s_sceneRed, IsRunning = true, Width = 200, Height = 100 };
        using var app = TestApplication.Show(new VStack(view), screen.Options);
        Advance(200);
        var least = long.MaxValue;
        for (var i = 0; i < 3; i++)
        {
            var (count, before) = (engine.Count, screen.Allocated);
            Advance(60);
            Assert.AreEqual(count + 60, engine.Count);
            least = Math.Min(least, screen.Allocated - before);
        }

        // On a busy computer more frames than before can be on their way to the GPU, and a list grows once for them.
        Assert.AreEqual(0, least);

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

        public Screen()
        {
            Graphics = CreateGraphics();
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

        public MetalGraphics Graphics { get; }

        public TestOptions Options { get; }

        public bool IsRead { get; init; } = true;

        public int FrameCount => (int)_presenters[0].Inner.FrameCount;

        /// <summary>Gets what the presenters have allocated.</summary>
        public long Allocated { get; private set; }

        /// <summary>Gets the meter of the window that was opened last.</summary>
        public IFrameMeter Meter => _presenters[^1].Inner.Meter;

        public (int Red, int Green, int Blue) Read(int x, int y) => _presenters[0].Read(x, y);

        /// <summary>Gets how long the window thread has presented since the last call.</summary>
        public TimeSpan TakePresentTime() => Stopwatch.GetElapsedTime(0, Interlocked.Exchange(ref _presentTicks, 0));

        public void Dispose() => Graphics.Dispose();

        private sealed class Presenter : IPlayedPresenter
        {
            private readonly Screen _screen;
            private readonly CAMetalLayer _layer = CAMetalLayer.New();
            private MTLBufferProtocol _pixels;
            private MTLCommandBufferProtocol _commands;
            private int _width;

            public Presenter(Screen screen)
            {
                _screen = screen;
                Inner = new MetalPresenter(screen.Graphics, _layer) { Showing = OnShowing };
            }

            public MetalPresenter Inner { get; }

            public PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
            {
                while (true)
                {
                    var before = GC.GetAllocatedBytesForCurrentThread();
                    var start = Stopwatch.GetTimestamp();
                    var result = Inner.Present(frame, metrics);
                    _screen._presentTicks += Stopwatch.GetTimestamp() - start;
                    _screen.Allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                    if (result != PresentResult.Later)
                    {
                        return result;
                    }

                    Thread.Yield();
                }
            }

            public unsafe (int Red, int Green, int Blue) Read(int x, int y)
            {
                _commands.WaitUntilCompleted();
                var pixel = (byte*)_pixels.Contents() + (((y * _width) + x) * 4);
                return (pixel[2], pixel[1], pixel[0]);
            }

            public void Dispose()
            {
                Inner.Dispose();
                Release(_pixels.Handle);
                Release(_commands.Handle);
                Release(_layer.Handle);
            }

            private void OnShowing(MTLCommandBufferProtocol commands, MTLTextureProtocol image)
            {
                if (!_screen.IsRead)
                {
                    return;
                }

                objc_retain(commands);
                Release(_commands.Handle);
                Release(_pixels.Handle);
                var (width, height) = (image.Width(), image.Height());
                (_commands, _width) = (commands, (int)width);
                _pixels = _screen.Graphics.Device.NewBufferWithLengthOptions(width * height * 4, 0);
                var copy = commands.BlitCommandEncoder();
                copy.CopyFromTextureSourceSliceSourceLevelSourceOriginSourceSizeToBufferDestinationOffsetDestinationBytesPerRowDestinationBytesPerImage(
                    image, 0, 0, default, new MTLSize { width = width, height = height, depth = 1 }, _pixels, 0, width * 4, width * height * 4);
                copy.AsMTLCommandEncoderProtocol.EndEncoding();
            }

            private static void Release(nint handle)
            {
                if (handle != 0)
                {
                    objc_release(new ObjCObject(handle));
                }
            }
        }
    }

    /// <summary>Gives the upper left quarter of its image the color of its state. With a depth, something blue is drawn later behind it.</summary>
    private sealed unsafe class Square : MetalSceneEngine<(int Red, int Green, int Blue)>
    {
        private const string Code = """
            #include <metal_stdlib>
            using namespace metal;
            struct Square { float4 color; float depth; };
            struct Varyings { float4 position [[position]]; float4 color; };
            vertex Varyings vertexMain(uint id [[vertex_id]], constant Square& square [[buffer(0)]])
            {
                float2 corner = float2(id == 1 || id == 2 || id == 4, id == 2 || id == 4 || id == 5);
                return { float4(corner.x - 1, 1 - corner.y, square.depth, 1), square.color };
            }
            fragment float4 fragmentMain(Varyings input [[stage_in]]) { return input.color; }
            """;

        private MTLRenderPipelineStateProtocol _pipeline;
        private MTLDepthStencilStateProtocol _depth;

        public SceneTargetOptions Options { get; init; } = SceneTargetOptions.Default;

        public (int, int, int)? ThrowsFor { get; init; }

        public int HugeCount { get; init; }

        public Action<int>? Finished { get; set; }

        public MTLEventProtocol Waited { get; set; }

        public FailingPass? Failing { get; set; }

        public bool Loses { get; set; }

        public MetalSceneDevice? Device { get; private set; }

        public int Created { get; private set; }

        public int Count { get; private set; }

        public int Released { get; private set; }

        public Size32 Size { get; private set; }

        protected override SceneTargetOptions Target => Options;

        protected override void Create(MetalSceneDevice device)
        {
            (Device, Created) = (device, Created + 1);
            NSError error = default;
            var library = device.Device.NewLibraryWithSourceOptionsError(NSString.FromUtf8(System.Text.Encoding.UTF8.GetBytes(Code)), default, &error);
            Assert.AreNotEqual(0, library.Handle);
            var vertex = library.NewFunctionWithName(NSString.FromUtf8("vertexMain"u8));
            var fragment = library.NewFunctionWithName(NSString.FromUtf8("fragmentMain"u8));
            var descriptor = MTLRenderPipelineDescriptor.New();
            descriptor.SetVertexFunction(vertex);
            descriptor.SetFragmentFunction(fragment);
            descriptor.ColorAttachments().ObjectAtIndexedSubscript(0).SetPixelFormat(device.ColorFormat);
            descriptor.SetDepthAttachmentPixelFormat(device.DepthFormat);
            descriptor.SetStencilAttachmentPixelFormat(device.StencilFormat);
            descriptor.SetRasterSampleCount((nuint)device.SampleCount);
            _pipeline = device.Device.NewRenderPipelineStateWithDescriptorError(descriptor, &error);
            Assert.AreNotEqual(0, _pipeline.Handle);
            var test = MTLDepthStencilDescriptor.New();
            test.SetDepthCompareFunction(MTLCompareFunction.MTLCompareFunctionLess);
            test.SetDepthWriteEnabled(true);
            _depth = device.Device.NewDepthStencilStateWithDescriptor(test);
            foreach (var handle in new[] { test.Handle, descriptor.Handle, vertex.Handle, fragment.Handle, library.Handle })
            {
                objc_release(new(handle));
            }
        }

        protected override void Render(MetalSceneFrame frame)
        {
            if (Loses)
            {
                Loses = false;
                throw new MetalDeviceLostException("Played");
            }

            (Count, Size) = (Count + 1, frame.Size);
            if (Waited.Handle != 0)
            {
                frame.Commands.EncodeWaitForEventValue(Waited, 1);
            }

            if (Failing is not null)
            {
                Failing.Record(frame.Commands);
                Failing = null;
            }

            var encoder = frame.BeginPass();
            encoder.SetRenderPipelineState(_pipeline);
            Draw(encoder, State, .25f, 6);
            if (Device!.DepthFormat != MTLPixelFormat.MTLPixelFormatInvalid)
            {
                encoder.SetDepthStencilState(_depth);
                Draw(encoder, State, .25f, 6);
                Draw(encoder, (0, 0, 255), .5f, HugeCount == 0 ? 6 : HugeCount * 3);
            }

            if (ThrowsFor is { } color && State == color)
            {
                throw new InvalidOperationException("Not this color");
            }

            if (Count == 1 && Finished is not null)
            {
                Tell(frame);
            }
        }

        protected override void Release()
        {
            objc_release(new ObjCObject(_pipeline.Handle));
            objc_release(new ObjCObject(_depth.Handle));
            Released++;
        }

        private void Tell(MetalSceneFrame frame)
        {
            var (finished, count) = (Finished!, Count);
            frame.WhenCompleted(() => Post(() => finished(count)));
        }

        private static void Draw(MTLRenderCommandEncoderProtocol encoder, (int Red, int Green, int Blue) color, float depth, int vertices)
        {
            var square = stackalloc float[8] { Linear(color.Red), Linear(color.Green), Linear(color.Blue), 1, depth, 0, 0, 0 };
            encoder.SetVertexBytesLengthAtIndex(square, 32, 0);
            encoder.DrawPrimitivesVertexStartVertexCount(MTLPrimitiveType.MTLPrimitiveTypeTriangle, 0, (nuint)vertices);
        }

        private static float Linear(int value)
        {
            var part = value / 255f;
            return part <= .04045f ? part / 12.92f : MathF.Pow((part + .055f) / 1.055f, 2.4f);
        }
    }
}
