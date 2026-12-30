// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Sdl.Tests;

[TestClass]
public sealed class SdlTests
{
    private const int Timeout = 30_000;

    [TestMethod]
    [Timeout(Timeout)]
    public void Window_ShowsTheFramesOfTheApplication()
    {
        var states = new List<byte[]>();
        PlayedPlatform.Run(CreateCounter, Play);

        using var app = new TestApplication(CreateCounter);
        AssertSame(app.Capture(), states[0]);
        app.MovePointer(new PointF64(30, 50));
        AssertSame(app.Capture(), states[1]);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            states.Add(platform.GetPixels());
            platform.Move(30, 50);
            yield return () => !platform.GetPixels().AsSpan().SequenceEqual(states[0]);
            states.Add(platform.GetPixels());
        }

        static void AssertSame(Bitmap expected, byte[] actual)
        {
            Assert.HasCount(expected.Pixels.Length, actual);
            for (var i = 0; i < actual.Length; i += 4)
            {
                var pixel = expected.Pixels.Slice(i, 4);
                if ((pixel[0], pixel[1], pixel[2]) != (actual[i + 2], actual[i + 1], actual[i]))
                {
                    Assert.Fail($"Pixel {i / 4 % expected.Width}, {i / 4 / expected.Width} is another one.");
                }
            }
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Button_ActsWithPointerAndKeys()
    {
        var clicks = 0;
        PlayedPlatform.Run(() => new Window("Test") { Content = new Button("Go").Click(() => Interlocked.Increment(ref clicks)) }, Play);
        Assert.AreEqual(3, clicks);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            platform.Press(10, 10);
            yield return Until(platform, () => clicks == 1);

            // The one that goes back, one without a name, and the one for a menu.
            platform.Press(10, 10, button: 4);
            platform.Press(10, 10, button: 6);
            platform.Press(10, 10, button: 3);
            platform.Type(SDL.Keycode.Return);
            yield return Until(platform, () => clicks == 2);
            platform.Type(SDL.Keycode.Space);
            yield return Until(platform, () => clicks == 3);
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Window_FollowsItsSize()
    {
        Window? window = null;
        PlayedPlatform.Run(() => window = new Window("Test") { Width = 200, Height = 100, Content = new Plate() }, Play);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            Assert.IsTrue(SDL.GetWindowSize(platform.Window, out var width, out var height));
            Assert.AreEqual((200, 100), (width, height));
            var plate = platform.GetPixels()[((50 * 200 + 100) * 4)..][..3];
            Assert.IsTrue(SDL.SetWindowSize(platform.Window, 300, 150));

            // The plate goes to the new edge.
            yield return () => platform.GetPixels() is { Length: 300 * 150 * 4 } pixels && pixels.AsSpan((75 * 300 + 290) * 4, 3).SequenceEqual(plate);
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void WindowInADrag_IsDrawnBeforeTheEventEnds()
    {
        PlayedPlatform.Run(CreateCounter, Play);

        static IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            // SDL sends this event while the system does not come back.
            var frames = platform.FrameCount;
            Assert.IsTrue(SDL.SetWindowSize(platform.Window, 400, 300));
            platform.PushWindowEvent(SDL.EventType.WindowExposed, data: 1);
            Assert.IsGreaterThan(frames, platform.FrameCount);
            Assert.HasCount(400 * 300 * 4, platform.GetPixels());
            yield break;
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Hover_AllocatesNothingOnBothThreads()
    {
        const int Count = 100;
        long uiBytes = 0, windowBytes = 0;
        Dispatcher? dispatcher = null;
        var place = 0d;
        PlayedPlatform.Run(
            () =>
            {
                dispatcher = Application.Current.Dispatcher;
                return CreateCounter().OnPreviewPointerMoved((_, ref e) => Volatile.Write(ref place, e.Position.Y));
            },
            Play);
        Assert.AreEqual(0, windowBytes, "Window thread");
        Assert.AreEqual(0, uiBytes, "UI thread");

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            var frames = 0;
            var next = 0;

            // A new frame alone can still be one of the fade before. The next move would then replace this one, and nothing would change.
            Func<bool> hasNewFrame = () => platform.FrameCount > frames && Volatile.Read(ref place) == next;
            var isMeasured = false;
            Func<bool> isDone = Until(platform, () => Volatile.Read(ref isMeasured));
            Action measure = () =>
            {
                uiBytes = GC.GetAllocatedBytesForCurrentThread() - uiBytes;
                Volatile.Write(ref isMeasured, true);
            };

            // The first round is a warm-up. The threads exchange several scenes, and the first use of the last one can also come later. So a round without an
            // allocation has to come soon, and what allocates again and again is still found.
            for (var round = 0; round == 0 || (round < 5 && (round == 1 || uiBytes != 0 || windowBytes != 0)); round++)
            {
                (uiBytes, isMeasured) = (0, false);
                dispatcher!.Post(measure);
                yield return isDone;
                windowBytes = GC.GetAllocatedBytesForCurrentThread();
                for (var i = 0; i < Count; i++)
                {
                    frames = platform.FrameCount;
                    next = i % 2 == 0 ? 50 : 150;
                    platform.Move(30, next);
                    yield return hasNewFrame;
                }

                windowBytes = GC.GetAllocatedBytesForCurrentThread() - windowBytes;
                isMeasured = false;
                dispatcher!.Post(measure);
                yield return isDone;
            }
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Windows_HaveTheirTitleAndEnd()
    {
        var second = new Window("Second") { Width = 100, Height = 50 };
        PlayedPlatform.Run(
            () => new Window("First") { Content = new Button("Go").Click(() =>
            {
                Application.Current.Show(second);
                second.Title = "Ünïcode";
            }) },
            Play);

        static IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            Assert.AreEqual("First", SDL.GetWindowTitle(platform.Window));
            platform.Press(10, 10);
            yield return () => platform.Windows.Length == 2 && platform.Windows.Any(static window => SDL.GetWindowTitle(window) == "Ünïcode");

            // The command that ends an application closes both. The end of the script closes only the first one.
            var quit = default(SDL.Event);
            quit.Quit.Type = SDL.EventType.Quit;
            PlayedPlatform.Push(quit);
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void ValueFromAnotherThread_WakesTheWindow()
    {
        var count = new State<int>(0);
        Dispatcher? dispatcher = null;
        PlayedPlatform.Run(
            () =>
            {
                dispatcher = Application.Current.Dispatcher;
                return new Window("Test") { Content = new TextBlock(() => $"{count.Value}") };
            },
            Play);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            for (var i = 0; i < 20; i++)
            {
                var frames = platform.FrameCount;
                _ = Task.Run(async () =>
                {
                    await Task.Delay(1);
                    dispatcher!.Post(() => count.Value++);
                });
                yield return () => platform.FrameCount > frames;
            }
        }
    }

    [TestMethod]
    public void OtherThread_CannotOpenAWindowOnMacOS()
    {
        if (!OperatingSystem.IsMacOS())
        {
            Assert.Inconclusive("Other systems have no such rule.");
        }

        var exception = Assert.ThrowsExactly<InvalidOperationException>(static () => Task.Run(static () => Application.Run(Desktop.Software, CreateCounter)).GetAwaiter().GetResult());
        Assert.Contains("main thread", exception.Message);
    }

    /// <summary>Waits for something that the UI thread does, which does not have to wake the window thread.</summary>
    private static Func<bool> Until(PlayedPlatform platform, Func<bool> condition) => () =>
    {
        if (condition())
        {
            return true;
        }

        platform.Wake();
        return false;
    };

    private static Window CreateCounter()
    {
        var count = new State<int>(0);
        return new Window("Counter")
        {
            Width = 200,
            Height = 160,
            Content = new VStack(new TextBlock(() => $"Clicked {count.Value} times"), new Button("Click").Click(() => count.Value++)) { Spacing = 12 }.Padding(16),
        };
    }
}
