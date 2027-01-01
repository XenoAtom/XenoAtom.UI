// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.Versioning;
using XenoAtom.Reactive;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Metal;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>An app with <see cref="Desktop.Default"/> shows its windows without a driver for Vulkan, and after one that has failed.</summary>
internal static class DriverChecks
{
    /// <summary>The argument with which this program is the app. With <see cref="LosesArgument"/> its driver works at first.</summary>
    public const string AppArgument = "driver-app";

    public const string LosesArgument = "loses";

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("no-driver", static _ => RunsWithoutADriver()), ("no-opengl", static _ => RunsWithoutOpenGL()), ("driver-lost-app", RunsAfterItsDriver), ("driver-lost", GoesOnAfterTheDriver), ("gpu-replaced", GoesOnWithTheNextGpu)];

    // The default of this Mac is then another one than what the checks are about.
    private static bool HasVulkanBesidesMetal => MetalGraphics.IsSupported && !Renderers.IsMetal;

    public static void RunApp(bool loses)
    {
        var gpu = loses ? new FailingSurfaces(Renderers.CreateGpu()) : null;
        var text = new State<string>("one");
        Application.Run(gpu is null && !HasVulkanBesidesMetal ? Desktop.Default : new SdlPlatform(new DefaultSurfaces(gpu ?? (WindowSurfaces)new VulkanSurfaces(acceptsCpu: false))), () =>
        {
            Application.Current.Dispatcher.Post(() => _ = Tell());
            return new Window("Driver") { Width = 200, Height = 100, Content = new TextBlock(() => text.Value) };
        });

        async Task Tell()
        {
            while (Application.Current.Graphics is null)
            {
                await Task.Delay(20);
            }

            if (gpu is not null)
            {
                while (gpu.Frames == 0)
                {
                    await Task.Delay(20);
                }

                gpu.Fails = true;
            }

            // Some frames, so that one that fails would be seen.
            for (var i = 0; i < 10; i++)
            {
                text.Value = $"{i}";
                await Task.Delay(50);
            }

            Console.WriteLine($"{Application.Current.Graphics}");
            Application.Current.Shutdown();
        }
    }

    private static void RunsWithoutADriver()
    {
        if (Renderers.IsMetal)
        {
            throw new CheckSkippedException("Metal is a part of macOS. \"vulkan\" runs it.");
        }

        EndsWithTheCpu(CreateStartWithoutADriver());
    }

    /// <summary>A small Linux system can lack both.</summary>
    private static void RunsWithoutOpenGL()
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new CheckSkippedException("Only Linux can be without OpenGL.");
        }

        // The library that finds the drivers of OpenGL then looks nowhere else for one.
        var start = CreateStartWithoutADriver();
        start.Environment["__EGL_VENDOR_LIBRARY_FILENAMES"] = Path.Combine(AppContext.BaseDirectory, "no-driver.json");
        EndsWithTheCpu(start);
    }

    private static ProcessStartInfo CreateStartWithoutADriver()
    {
        // The loader of Vulkan then looks nowhere else for a driver.
        var start = CreateStart();
        start.Environment["VK_DRIVER_FILES"] = start.Environment["VK_ICD_FILENAMES"] = Path.Combine(AppContext.BaseDirectory, "no-driver.json");
        return start;
    }

    private static void RunsAfterItsDriver(CheckOptions options)
    {
        SkipWithoutGpu(options);
        var start = CreateStart();
        start.ArgumentList.Add(LosesArgument);
        EndsWithTheCpu(start);
    }

    private static ProcessStartInfo CreateStart() => new(Environment.ProcessPath!) { RedirectStandardOutput = true, ArgumentList = { typeof(DriverChecks).Assembly.Location, AppArgument } };

    private static void SkipWithoutGpu(CheckOptions options)
    {
        if (options.IsSoftware)
        {
            throw new CheckSkippedException("This one begins with the GPU.");
        }
    }

    private static void EndsWithTheCpu(ProcessStartInfo start)
    {
        using var app = Process.Start(start)!;
        try
        {
            var output = app.StandardOutput.ReadToEndAsync();
            CheckRun.IsTrue(app.WaitForExit(TimeSpan.FromSeconds(30)), "It has ended.");
            var text = output.GetAwaiter().GetResult();
            CheckRun.AreEqual(0, app.ExitCode);
            CheckRun.IsTrue(text.Contains("Name = CPU, IsCpu = True, FallbackReason = ") && !text.Contains("FallbackReason =  }"), text);
        }
        finally
        {
            if (!app.HasExited)
            {
                app.Kill();
            }
        }
    }

    private static void GoesOnAfterTheDriver(CheckOptions options)
    {
        SkipWithoutGpu(options);
        var gpu = new FailingSurfaces(Renderers.CreateGpu());
        var text = new State<string>("with the GPU");
        CheckRun.Start(options with { Surfaces = new DefaultSurfaces(gpu) }, () => new Window("Driver") { Width = 320, Height = 160, Content = new VStack(new TextBlock(() => text.Value), new Button("Go")).Padding(16) }, async (run, window) =>
        {
            CheckRun.IsTrue(run.Platform.Graphics is { FallbackReason: null });
            await run.ShowsItsScene(window);
            gpu.Fails = true;
            text.Value = "with the CPU, after the driver has failed";
            await run.Until(() => run.Platform.Graphics is { IsCpu: true, FallbackReason: not null });
            await ShowsItsScene("cpu");

            // The other size makes new pixels. It is a smaller one: Weston puts the window where its first size fits, and a larger one can hang over the edge of the screen.
            window.Resize(new SizeF64(300, 140));
            await run.Until(() => window.Size == new SizeF64(300, 140));
            await ShowsItsScene("cpu-size");

            async Task ShowsItsScene(string what)
            {
                await run.ShowsItsScene(window);
                if (run.Platform.Driver == "wayland" && PixelChecks.HasWeston)
                {
                    await PixelChecks.IsOnTheScreen(run, window, window, what);
                }
            }
        });
    }

    /// <summary>The device ends in the middle, as after a loss. The next one is not good enough when its driver draws with the CPU, and then our own renderer goes on.</summary>
    private static void GoesOnWithTheNextGpu(CheckOptions options)
    {
        SkipWithoutGpu(options);
        var inner = Renderers.CreateGpu();
        var gpu = new FailingSurfaces(inner);
        var text = new State<string>("on the first device");
        CheckRun.Start(options with { Surfaces = new DefaultSurfaces(gpu) }, () => new Window("Driver") { Width = 320, Height = 160, Content = new VStack(new TextBlock(() => text.Value)).Padding(16) }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            var first = run.Platform.Graphics!;
            var isReplaced = LoseDevice(inner, gpu);
            text.Value = "on the next one";
            await run.Until(() => isReplaced() && run.Platform.Graphics is { } graphics && (first.IsCpu ? graphics.FallbackReason is not null : graphics == first));
            await run.ShowsItsScene(window);
            CheckRun.AreEqual(first.IsCpu, run.Platform.Graphics!.IsCpu);
        });
    }

    /// <summary>Ends the device before the next frame.</summary>
    /// <returns>What tells whether another one has come.</returns>
    private static Func<bool> LoseDevice(WindowSurfaces inner, FailingSurfaces gpu)
    {
        if (MetalGraphics.IsSupported && inner is MetalSurfaces { Gpu: { } metal })
        {
            var lost = new LostMetal(metal);
            gpu.BeforeFrame = lost.Lose;
            return lost.IsReplaced;
        }

        var vulkan = (VulkanSurfaces)inner;
        var device = vulkan.Gpu!.Device;
        vulkan.AcceptsCpu = false;
        gpu.BeforeFrame = () => vulkan.Gpu.Restart();
        return () => device.IsDisposed;
    }

    /// <summary>The device of Metal, before it is lost.</summary>
    [SupportedOSPlatform("macos26.0")]
    private sealed class LostMetal(MetalGraphics metal)
    {
        private readonly object? _renderer = metal.CurrentRenderer;

        public bool IsReplaced() => metal.CurrentRenderer is { } next && next != _renderer;

        public void Lose() => metal.Restart();
    }

    /// <summary>The GPU, until the check says that its driver is gone. No driver can be made to fail from outside.</summary>
    private sealed class FailingSurfaces(WindowSurfaces inner) : WindowSurfaces
    {
        private volatile bool _fails;
        private volatile int _frames;
        private volatile Action? _beforeFrame;

        public bool Fails
        {
            get => _fails;
            set => _fails = value;
        }

        public int Frames => _frames;

        /// <summary>Gets or sets what the window thread does once, before the next frame.</summary>
        public Action? BeforeFrame
        {
            get => _beforeFrame;
            set => _beforeFrame = value;
        }

        public override SDL_WindowFlags WindowFlags => inner.WindowFlags;

        public override SurfaceFailure GetFailure(Exception exception) => inner.GetFailure(exception);

        public override void Start(string? cacheFolder) => inner.Start(cacheFolder);

        public override WindowSurface Create(SDL_Window window, bool isTransparent)
        {
            var surface = inner.Create(window, isTransparent);
            TakeGraphics();
            return new Surface(this, surface);
        }

        public override void Dispose() => inner.Dispose();

        private void TakeGraphics() => Graphics = inner.Graphics;

        private sealed class Surface(FailingSurfaces surfaces, WindowSurface inner) : WindowSurface
        {
            public override bool? IsTransparent => inner.IsTransparent;

            public override long FrameCount => inner.FrameCount;

            public override TimeSpan LastWait => inner.LastWait;

            public override bool TryReadShown(out long frame, out TimeSpan age) => inner.TryReadShown(out frame, out age);

            public override int? WaitingFrames => inner.WaitingFrames;

            public override Action? ImageReady
            {
                get => inner.ImageReady;
                set => inner.ImageReady = value;
            }

            public override bool IsUrgent
            {
                get => inner.IsUrgent;
                set => inner.IsUrgent = value;
            }

            public override IFrameMeter Meter => inner.Meter;

            public override PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
            {
                Interlocked.Exchange(ref surfaces._beforeFrame, null)?.Invoke();
                var result = surfaces.Fails ? throw Renderers.CreateLoss() : inner.Present(frame, metrics);
                surfaces.TakeGraphics();
                surfaces._frames += result == PresentResult.Shown ? 1 : 0;
                return result;
            }

            public override void Rest() => inner.Rest();

            public override void Invalidate() => inner.Invalidate();

            public override void Dispose() => inner.Dispose();
        }
    }
}
