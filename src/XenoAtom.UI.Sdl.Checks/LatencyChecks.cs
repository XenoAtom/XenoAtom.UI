// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>
/// Drags something with a mouse that moves 1,000 times a second. Its events come from another thread through the queue of SDL, so this needs no user of the window system. The times say
/// little on a computer without a GPU. The order of things must be right on each one.
/// </summary>
internal static class LatencyChecks
{
    private const int Moves = 1000;

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("drag-slider", static options => DragsASlider(options, bar: null)), ("drag-beside-progress", static options => DragsASlider(options, new ProgressBar { Name = "Copying", Value = 0 })), ("drag-dial", DragsADial), ("drag-splitter", DragsASplitter), ("drag-scrollbar", DragsAScrollBar)];

    /// <summary>A bar without a value asks for a frame in each refresh. That must not let the frames of the drag wait.</summary>
    private static void DragsASlider(CheckOptions options, ProgressBar? bar)
    {
        var slider = new Slider { Maximum = 1000, Name = "Volume", Width = 500 };
        var content = new VStack(slider, new TextBlock(() => string.Create(CultureInfo.InvariantCulture, $"{slider.Value:0}")));
        if (bar is not null)
        {
            content.Add(bar);
        }

        Drag(options, content, () => new PointF64(20, RealUser.GetCenter(slider).Y), 500, isAtEnd: () => slider.Value == slider.Maximum, bar: bar);
    }

    private static void DragsADial(CheckOptions options)
    {
        // To the right is more, and 200 units of the hand are the whole range.
        var dial = new Dial { Maximum = 1000, Name = "Volume", Width = 120, ShowsValue = true };
        var content = new HStack(dial, new Gauge { Maximum = 1000, Name = "Level", Width = 160 }.Value(() => dial.Value));
        Drag(options, content, () => RealUser.GetCenter(dial), 200, isAtEnd: () => dial.Value == dial.Maximum);
    }

    private static void DragsASplitter(CheckOptions options)
    {
        var splitter = new Splitter(new TextBlock("Rooms"), new TextBlock("Plants"));
        var place = 0.0;
        Drag(options, splitter, GetSeam, 200, isAtEnd: () => Math.Abs(GetSeam().X - place - 200) <= 1);

        PointF64 GetSeam()
        {
            var seam = RealUser.GetCenter(splitter.Children.ToArray().OfType<SplitterHandle>().Single());
            place = place == 0 ? seam.X : place;
            return seam;
        }
    }

    private static void DragsAScrollBar(CheckOptions options)
    {
        var lines = new VStack();
        for (var i = 0; i < 200; i++)
        {
            lines.Add(new TextBlock(string.Create(CultureInfo.InvariantCulture, $"Line {i}")));
        }

        var viewer = new ScrollViewer(lines);
        Drag(options, viewer, () => new PointF64(viewer.GetPositionInWindow().X + viewer.Size.Width - 6, viewer.GetPositionInWindow().Y + 10), 400, isAtEnd: () => viewer.Offset.Y == viewer.MaxOffset.Y, isDown: true);
    }

    /// <summary>Drags to and fro for a second, and then to the end.</summary>
    private static void Drag(CheckOptions options, Visual content, Func<PointF64> getStart, int way, Func<bool> isAtEnd, bool isDown = false, ProgressBar? bar = null)
        => CheckRun.Start(options, () => new Window("Drag") { Width = 560, Height = 320, Content = content }, async (run, window) =>
        {
            var log = AppInspector.Get(Application.Current).Frames;
            using var listening = log.Listen();
            var start = getStart();
            var inner = run.Platform.Get(window).Inner;
            var units = inner.UnitsPerPoint;
            var number = inner.Id;
            await run.Settle();

            // What is new on the screen, such as a pressed slider, can take longer than the whole drag when it is drawn for the first time. This is not what the drag measures.
            var before = inner.FrameCount;
            Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 0);
            Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, way / 2);
            await run.UntilFirstDrawn(() => inner.FrameCount > before);
            await run.Settle();
            Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, 0);
            Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, 0);
            await run.Settle();
            if (bar is not null)
            {
                before = inner.FrameCount;
                bar.Value = null;
                await run.UntilFirstDrawn(() => inner.FrameCount > before + 2);
            }

            var frames = inner.FrameCount;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            await Task.Run(() =>
            {
                Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 0);
                for (var i = 1; i <= Moves; i++)
                {
                    // The clock says where the pointer is. So a thread that sleeps too long leaves moves out, and is not slower.
                    var place = (int)(watch.Elapsed.TotalMilliseconds * way / 250) % (2 * way);
                    Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, place < way ? place : (2 * way) - place);
                    while (watch.Elapsed.TotalMilliseconds < i)
                    {
                        Thread.Yield();
                    }
                }

                Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, way);
                Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, way);
            });
            await run.Until(isAtEnd, "The end of the drag counts.");
            var statistics = log.GetStatistics(window, watch.Elapsed);
            bar?.Value = 0;
            await run.Settle();
            var drawn = inner.FrameCount - frames;
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"         {options.Name}: {drawn} frames, newest input {Write(statistics.NewestInputTime)}, oldest {Write(statistics.InputTime)}, update {Write(statistics.UpdateTime)}, draw {Write(statistics.DrawTime)}, present {Write(statistics.PresentTime)}, display {(statistics.DisplayTime is { } display ? Write(display) : "unknown")} ms, {statistics.RefreshInterval?.TotalMilliseconds:0.0} ms each, {statistics.AllocatedByUpdates / Math.Max(1, statistics.Scenes)} B an update"));
            CheckRun.IsTrue(drawn > 5, $"There are only {drawn} frames.");

            // SDL looks for events by itself each three seconds, so a wake that got lost shows as an input that is about as old.
            CheckRun.IsTrue(statistics.InputTime.P95 < TimeSpan.FromSeconds(1), "The window thread slept while the pointer moved.");
            if (statistics.RefreshInterval is { } interval)
            {
                CheckRun.IsTrue(drawn <= (watch.Elapsed / interval) + 5, $"{drawn} frames are more than the display shows.");
            }

            // At rest nothing runs.
            frames = inner.FrameCount;
            await Task.Delay(100);
            CheckRun.AreEqual(frames, inner.FrameCount);

            void Send(SDL_EventType type, double way)
            {
                var (x, y) = ((float)((start.X + (isDown ? 0 : way)) / units), (float)((start.Y + (isDown ? way : 0)) / units));
                var e = default(SDL_Event);
                if (type == SDL_EventType.SDL_EVENT_MOUSE_MOTION)
                {
                    (e.motion.type, e.motion.timestamp, e.motion.windowID, e.motion.state, e.motion.x, e.motion.y) = (type, SDL_GetTicksNS(), number, (SDL_MouseButtonFlags)1, x, y);
                }
                else
                {
                    (e.button.type, e.button.timestamp, e.button.windowID, e.button.button, e.button.down, e.button.clicks, e.button.x, e.button.y) = (type, SDL_GetTicksNS(), number, 1, type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 1, x, y);
                }

                SDL_PushEvent(ref e);
            }
        });

    private static string Write(in TimeDistribution times) => string.Create(CultureInfo.InvariantCulture, $"{times.P50.TotalMilliseconds:0.0}/{times.P95.TotalMilliseconds:0.0}");
}
