// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using XenoAtom.Reactive;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>How the pixels of the CPU come to the screen. On Wayland a window has several images, and each frame draws only what is old in the next one.</summary>
/// <remarks>
/// Weston puts a new window at a random place where all of it can be seen, and leaves it there when it grows. So each window starts as large as all that the check looks for.
/// </remarks>
internal static class PixelChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("wayland-screen", ShowsEachFrame), ("wayland-popup", ShowsAPopup), ("cpu-memory", DrawsWithoutAllocations)];

    private static void ShowsEachFrame(CheckOptions options)
    {
        var text = new State<string>("first");
        var margin = new State<double>(0);
        var content = new VStack(new TextBlock(() => text.Value).Margin(() => new InsetsF64(margin.Value, 0, 0, 0)), new Button("Go")).Padding(16);
        CheckRun.Start(options, () => new Window("Screen") { Width = 401, Height = 233, Content = content }, async (run, window) =>
        {
            RequireWeston(run);
            await IsOnTheScreen(run, window, window, "first");

            // Each frame changes another place, and the images are used in turns.
            for (var i = 0; i < 12; i++)
            {
                (text.Value, margin.Value) = ($"Frame {i}", i % 5 * 30);
                await IsOnTheScreen(run, window, window, $"frame-{i}");
            }

            // Many frames, faster than the display, and then the last one.
            for (var i = 0; i < 40; i++)
            {
                (text.Value, margin.Value) = ($"Fast {i}", i * 3);
                await Task.Delay(3);
            }

            await IsOnTheScreen(run, window, window, "fast");
            foreach (var size in new[] { new SizeF64(320, 160), new SizeF64(250, 120), new SizeF64(401, 233) })
            {
                window.Resize(size);
                await run.Until(() => window.Size == size, $"{size}");
                await IsOnTheScreen(run, window, window, $"size-{size.Width}");
                text.Value = $"{size.Width} wide";
                await IsOnTheScreen(run, window, window, $"text-{size.Width}");
            }
        });
    }

    private static void ShowsAPopup(CheckOptions options)
    {
        var button = new Button("Menu");
        CheckRun.Start(options, () => new Window("Popup") { Width = 300, Height = 300, Content = new VStack(button).Padding(16) }, async (run, window) =>
        {
            RequireWeston(run);
            PopupChecks.RequirePopups(window);

            // The popup and its shadow are then over the desktop, and still on the screen.
            var size = new SizeF64(150, 100);
            window.Resize(size);
            await run.Until(() => window.Size == size);
            var layer = new Layer { Content = new Plate(new Button("Item")) { Height = 200, Width = 160 }, Anchor = button, Shadow = new() { Color = Color.Parse("#000000"), Blur = 12, Offset = new SizeF64(0, 4) }, ShadowRadius = 8 };
            for (var i = 0; i < 2; i++)
            {
                layer.Open(button);
                await run.Until(() => run.Platform.Get(layer) is { Frames: > 0 });
                await run.Settle();
                var (screen, left, top) = await IsOnTheScreen(run, window, layer.Content, $"popup-{i}");
                CheckRun.IsTrue(run.Platform.Get(layer)!.Metrics!.Value.IsTransparent);

                // The shadow is over the desktop, which is lighter farther away.
                var right = left + (int)(160 * window.Scale);
                var row = screen.GetRow(top + (int)(100 * window.Scale));
                var (near, far) = (row[(right + 2) * 4], row[(right + (int)(40 * window.Scale)) * 4]);
                CheckRun.IsTrue(near < far - 10, $"The shadow has {near}, and the desktop {far}.");
                layer.Close();
                await run.Until(() => run.Platform.Get(layer) is null);
                await IsOnTheScreen(run, window, window, $"closed-{i}");
            }
        });
    }

    private static void DrawsWithoutAllocations(CheckOptions options)
    {
        if (!options.IsSoftware)
        {
            throw new CheckSkippedException("This one is about the CPU.");
        }

        var surfaces = new MeasuredSurfaces(new SoftwareSurfaces());
        var text = new State<string>("a");
        CheckRun.Start(options with { Surfaces = surfaces }, () => new Window("Memory") { Width = 320, Height = 160, Content = new VStack(new TextBlock(() => text.Value)).Padding(16) }, async (run, window) =>
        {
            for (var i = 0; i < 80; i++)
            {
                var frames = surfaces.Allocated.Count;
                text.Value = i % 2 == 0 ? "b" : "a";
                await run.Until(() => surfaces.Allocated.Count > frames);
            }

            // The first ones make the images and what the renderer keeps.
            var later = surfaces.Allocated.Skip(40).ToArray();
            CheckRun.IsTrue(later.All(static bytes => bytes == 0), $"Bytes for each frame: {string.Join(", ", later)}");
        });
    }

    /// <summary>Gets whether the program of Weston can take a picture, when the window system is Wayland.</summary>
    internal static bool HasWeston => Environment.GetEnvironmentVariable("CHECK_PLACE") is null;

    private static void RequireWeston(CheckRun run)
    {
        if (run.Platform.Driver != "wayland")
        {
            throw new CheckSkippedException("This one is about Wayland. The others compare each window with the screen.");
        }

        if (!HasWeston)
        {
            throw new CheckSkippedException("Only Weston has the program that takes this picture. Here each window is compared with the screen.");
        }
    }

    /// <summary>
    /// Finds a window or a part of it on the screen, without its corners, which can be round. Only the compositor knows where it is. It also needs some time for
    /// a frame.
    /// </summary>
    internal static async Task<(Bitmap Screen, int Left, int Top)> IsOnTheScreen(CheckRun run, Window window, Visual target, string what)
    {
        var start = Stopwatch.GetTimestamp();
        while (true)
        {
            var expected = (await AppInspector.Get(window.Application!).RenderAsync(new PictureRequest { Target = target.GetNodeRef(), Padding = 0 })).Bitmap!.ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight);
            var screen = TakeScreen();
            if (Find(screen, expected, corner: (int)(12 * window.Scale)) is var (left, top))
            {
                run.Keep(screen, what);
                return (screen, left, top);
            }

            if (Stopwatch.GetElapsedTime(start) > TimeSpan.FromSeconds(10))
            {
                run.Keep(expected, $"{what}-expected");
                run.Keep(screen, $"{what}-screen");
                throw new CheckFailedException($"The screen does not show \"{what}\".");
            }

            await Task.Delay(20);
        }
    }

    /// <summary>Takes a picture of the whole screen with the program of Weston, which writes it into its folder.</summary>
    private static Bitmap TakeScreen()
    {
        var folder = Directory.CreateTempSubdirectory("xenoatom-ui-");
        try
        {
            using var process = Process.Start(new ProcessStartInfo("weston-screenshooter") { WorkingDirectory = folder.FullName })!;
            process.WaitForExit();
            CheckRun.AreEqual(0, process.ExitCode);
            return Bitmap.Decode(File.ReadAllBytes(folder.GetFiles().Single().FullName)).ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static (int Left, int Top)? Find(Bitmap screen, Bitmap part, int corner)
    {
        for (var top = 0; top <= screen.Height - part.Height; top++)
        {
            for (var left = 0; left <= screen.Width - part.Width; left++)
            {
                if (IsAt(left, top))
                {
                    return (left, top);
                }
            }
        }

        return null;

        bool IsAt(int left, int top)
        {
            for (var y = 0; y < part.Height; y++)
            {
                var skipped = y < corner || y >= part.Height - corner ? corner : 0;
                var expected = part.GetRow(y)[(skipped * 4)..^(skipped * 4)];
                var actual = screen.GetRow(top + y).Slice((left + skipped) * 4, expected.Length);
                if (expected.SequenceEqual(actual))
                {
                    continue;
                }

                // The GPU rounds in another way.
                for (var i = 0; i < expected.Length; i++)
                {
                    if (Math.Abs(expected[i] - actual[i]) > 4)
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }

    /// <summary>Counts what each frame that was shown has allocated.</summary>
    private sealed class MeasuredSurfaces(WindowSurfaces inner) : WindowSurfaces
    {
        public ConcurrentQueue<long> Allocated { get; } = new();

        public override SDL_WindowFlags WindowFlags => inner.WindowFlags;

        public override SurfaceFailure GetFailure(Exception exception) => inner.GetFailure(exception);

        public override void Start(string? cacheFolder) => inner.Start(cacheFolder);

        public override WindowSurface Create(SDL_Window window, bool isTransparent)
        {
            Graphics = inner.Graphics;
            return new Surface(this, inner.Create(window, isTransparent));
        }

        public override void Dispose() => inner.Dispose();

        private sealed class Surface(MeasuredSurfaces surfaces, WindowSurface inner) : WindowSurface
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
                var before = GC.GetAllocatedBytesForCurrentThread();
                var result = inner.Present(frame, metrics);
                var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                if (result == PresentResult.Shown)
                {
                    surfaces.Allocated.Enqueue(bytes);
                }

                return result;
            }

            public override bool CanRest => inner.CanRest;

            public override void Rest() => inner.Rest();

            public override void Invalidate() => inner.Invalidate();

            public override void Dispose() => inner.Dispose();
        }
    }
}
