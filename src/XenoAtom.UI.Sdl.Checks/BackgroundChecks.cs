// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What the system shows where a window has no picture yet: its background, and never black.</summary>
internal static class BackgroundChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("new-strip", static options => ShowsTheBackground(options, title: null)), ("new-strip-title", static options => ShowsTheBackground(options, new TitleBar())), ("pull-edge", PullsAnEdge), ("size-event", DrawsInTheEvent), ("window-procedure", LeavesTheOtherProcedures)];

    private static void ShowsTheBackground(CheckOptions options, TitleBar? title)
        => CheckRun.Start(options, () => new Window("Strip") { Width = 320, Height = 160, TitleBar = title, Content = new VStack(new Button("Go")).Padding(16) }, async (run, window) =>
        {
            // The one of a theme is there from its first frame on.
            foreach (var theme in new[] { Theme.Aubade, Theme.Nocturne })
            {
                window.Application!.Use(theme);
                await run.Settle();
                await run.ShowsItsScene(window);
                foreach (var size in new SizeF64?[] { new(500, 300), new(360, 400), null })
                {
                    await StripHasTheBackground(run, window, size);
                }

                run.User.Restore(window);
                await run.Settle();
            }
        });

    /// <summary>Another program has put its own procedure before ours, and hears of the end of the window. It also sees in which order a new size comes.</summary>
    private static void LeavesTheOtherProcedures(CheckOptions options)
        => CheckRun.Start(options, static () => new Window("First") { Width = 320, Height = 160, Content = new Button("Go") }, static async (run, window) =>
        {
            const uint NcDestroy = 0x0082;
            if (!OperatingSystem.IsWindows())
            {
                throw new CheckSkippedException("Only Windows has procedures of windows.");
            }

            var second = new Window("Second") { Width = 200, Height = 100, Content = "Other" };
            window.Application!.Show(second);
            await run.UntilFirstDrawn(() => run.Platform.GetFrames(second) > 0);
            var hasEnded = false;
            var messages = new List<string>();
            nint next = 0;
            WindowsFrame.Procedure procedure = (handle, message, wide, @long) =>
            {
                messages.Add($"{message:X}");
                var frames = run.Platform.Sizes.Count(static size => size.IsFrame);
                var result = WindowsFrame.CallWindowProcW(next, handle, message, wide, @long);
                Volatile.Write(ref hasEnded, hasEnded || message == NcDestroy);
                if (run.Platform.Sizes.Count(static size => size.IsFrame) > frames)
                {
                    messages.Add("frame");
                }

                return result;
            };
            await run.Platform.Do(() =>
            {
                var native = SDL.GetPointerProperty(SDL.GetWindowProperties(run.Platform.Get(second).Inner.NativeWindow), SDL.Props.WindowWin32HWNDPointer, 0);
                next = WindowsFrame.SetProcedure(native, System.Runtime.InteropServices.Marshal.GetFunctionPointerForDelegate(procedure));
                messages.Clear();
                SDL.SetWindowSize(run.Platform.Get(second).Inner.NativeWindow, 300, 150);
                messages.Add("end");
                return true;
            });
            await run.Settle();

            // Windows paints the background before it tells the size. The other way round it would paint over the frame.
            CheckRun.IsTrue(messages.IndexOf("14") >= 0 && messages.IndexOf("14") < messages.IndexOf("frame") && messages.LastIndexOf("14") < messages.IndexOf("frame"));
            second.Close();
            await run.Until(() => Volatile.Read(ref hasEnded));
            GC.KeepAlive(procedure);
        });

    /// <summary>A system that does not come back while the user pulls an edge has the picture of each size when its event ends.</summary>
    private static void DrawsInTheEvent(CheckOptions options)
        => CheckRun.Start(options, () => new Window("Event") { Width = 400, Height = 240, Content = new VStack(new Button("Go"), new TextBlock("Some text")).Padding(16) }, async (run, window) =>
        {
            const int Count = 60;
            await run.Settle();
            if (!run.Platform.DrawsInEvents)
            {
                throw new CheckSkippedException("The sizes wait in the queue of SDL here.");
            }

            var handle = run.Platform.Get(window).Inner.NativeWindow;
            var times = new List<double>();
            var late = 0;
            for (var i = 1; i <= Count; i++)
            {
                var width = 400 + (4 * i);
                var (time, isDrawn) = await run.Platform.Do(() =>
                {
                    run.Platform.Sizes.Clear();
                    var start = Stopwatch.GetTimestamp();
                    SDL.SetWindowSize(handle, width, 240);
                    var end = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    var wanted = run.Platform.Sizes.Last(static size => !size.IsFrame).Size;
                    return (end, run.Platform.Sizes.Any(size => size.IsFrame && size.Size == wanted));
                });
                times.Add(time);
                late += isDrawn ? 0 : 1;
                await Task.Delay(10);
            }

            times.Sort();
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"         {options.Name}: the event with its picture takes {times[Count / 2]:F1}, 95 % {times[(int)(Count * .95)]:F1}, worst {times[^1]:F1} ms, {late} of {Count} pictures came later"));

            // On a busy computer the layout can be too slow for a few of them.
            CheckRun.IsTrue(late < Count / 2);
            await run.ShowsItsScene(window);
        });

    /// <summary>
    /// The user pulls the right edge to and fro. The numbers are the times from each size that the system tells to a picture with this size or a later one. They say little on a
    /// computer without a GPU.
    /// </summary>
    private static void PullsAnEdge(CheckOptions options)
        => CheckRun.Start(options, () => new Window("Edge") { Width = 400, Height = 240, TitleBar = new TitleBar(), Content = new VStack(new Button("Go"), new TextBlock("A text that has its place on the left")).Padding(16) }, async (run, window) =>
        {
            const int Steps = 60;
            await run.Settle();
            var (left, top) = await run.Platform.Do(() => SDL.GetWindowPosition(run.Platform.Get(window).Inner.NativeWindow, out var x, out var y) ? (x, y) : default);
            var (right, middle) = (left + (int)(window.Size.Width * window.Scale) - 2, top + (int)(window.Size.Height * window.Scale / 2));
            run.User.MoveOnScreen(right, middle);
            await run.Settle();
            run.User.Press(PointerButton.Left);
            await Task.Delay(100);
            run.Platform.Sizes.Clear();
            for (var i = 1; i <= Steps; i++)
            {
                run.User.MoveOnScreen(right + (4 * Math.Min(i, Steps - i)), middle);
                await Task.Delay(8);
            }

            run.User.MoveOnScreen(right + 60, middle);
            await Task.Delay(100);
            run.User.Release(PointerButton.Left);
            await run.Settle();
            await run.ShowsItsScene(window);
            CheckRun.AreEqual(460, (int)Math.Round(window.Size.Width * window.Scale));

            var waiting = new List<long>();
            var ages = new List<double>();
            var frames = 0;
            var last = default(Size32);
            foreach (var (time, size, isFrame) in run.Platform.Sizes)
            {
                if (!isFrame)
                {
                    last = size;
                    waiting.Add(time);
                }
                else if (size == last)
                {
                    frames++;
                    ages.AddRange(waiting.Select(start => Stopwatch.GetElapsedTime(start, time).TotalMilliseconds));
                    waiting.Clear();
                }
            }

            CheckRun.IsTrue(ages.Count > 10, $"The edge follows the pointer: {ages.Count} sizes");
            CheckRun.AreEqual(0, waiting.Count, "The count of sizes without a picture");
            ages.Sort();
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"         {options.Name}: {ages.Count} sizes, {frames} frames, from a size to its picture {ages[ages.Count / 2]:F1}, 95 % {ages[(int)(ages.Count * .95)]:F1}, worst {ages[^1]:F1} ms"));
        });

    /// <summary>Makes a window larger while it cannot draw, and looks at the screen.</summary>
    /// <param name="size">The new size, or <see langword="null"/> for as large as the display.</param>
    private static async Task StripHasTheBackground(CheckRun run, Window window, SizeF64? size)
    {
        var before = run.User.TakePicture(window);
        var background = (ColorRgba8)window.Group!.Background;
        var after = run.User.TakeLarger(window, size, background);
        if (before is not null && after is not null)
        {
            run.Keep(after, "strip");
            CheckRun.IsTrue(after.Size.Width > before.Size.Width || after.Size.Height > before.Size.Height, $"The window is larger than {before.Size}: {after.Size}");
            var (strip, changed) = (0, 0);
            for (var y = 0; y < after.Size.Height; y++)
            {
                for (var x = 0; x < after.Size.Width; x++)
                {
                    var actual = GetPixel(after, x, y);
                    if (x >= before.Size.Width || y >= before.Size.Height)
                    {
                        strip += IsSame(actual, background) ? 0 : 1;
                    }
                    else
                    {
                        changed += IsSame(actual, GetPixel(before, x, y)) ? 0 : 1;
                    }
                }
            }

            CheckRun.AreEqual(0, strip, $"The count of pixels in the new part that are not {background}");
            CheckRun.AreEqual(0, changed, "The count of pixels of the last picture that have changed");
        }

        await run.Settle();
        await run.ShowsItsScene(window);
    }

    private static ColorRgba8 GetPixel(Bitmap picture, int x, int y)
    {
        var pixel = picture.Pixels.Slice((y * picture.Stride) + (x * 4), 4);
        return picture.Format == BitmapFormat.Bgra8Srgb ? new(pixel[2], pixel[1], pixel[0]) : new(pixel[0], pixel[1], pixel[2]);
    }

    private static bool IsSame(ColorRgba8 a, ColorRgba8 b) => Math.Abs(a.R - b.R) <= 1 && Math.Abs(a.G - b.G) <= 1 && Math.Abs(a.B - b.B) <= 1;
}
