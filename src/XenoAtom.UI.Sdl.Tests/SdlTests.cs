// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Scenes;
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
            platform.Type(SDL_Keycode.SDLK_RETURN);
            yield return Until(platform, () => clicks == 2);
            platform.Type(SDL_Keycode.SDLK_SPACE);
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
            Assert.IsTrue(SDL_GetWindowSize(platform.Window, out var width, out var height));
            Assert.AreEqual((200, 100), (width, height));
            var plate = platform.GetPixels()[((50 * 200 + 100) * 4)..][..3];
            Assert.IsTrue(SDL_SetWindowSize(platform.Window, 300, 150));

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
            Assert.IsTrue(SDL_SetWindowSize(platform.Window, 400, 300));
            platform.PushWindowEvent(SDL_EventType.SDL_EVENT_WINDOW_EXPOSED, data: 1);
            Assert.IsGreaterThan(frames, platform.FrameCount);
            Assert.HasCount(400 * 300 * 4, platform.GetPixels());
            yield break;
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Hover_AllocatesNothingOnBothThreads()
    {
        const int Moves = 40;
        const int Fades = 10;
        long uiBytes = 0, windowBytes = 0;
        Window window = null!;
        Dispatcher? dispatcher = null;
        PlayedPlatform.Run(
            () =>
            {
                // The test waits for the end of each fade, so they are short. But there is still time for a frame between their start and their end.
                var app = Application.Current;
                app.Motions = app.Motions with { Speed = 3 };
                dispatcher = app.Dispatcher;
                return window = CreateCounter();
            },
            Play);
        Assert.AreEqual(0, windowBytes, "Window thread");
        Assert.AreEqual(0, uiBytes, "UI thread");

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            var isMeasured = false;
            var view = window.View!;
            var scene = view.Scenes.Shown.Number;

            // A new picture is not enough, because the fade of the move before draws some too. Then the next move comes too early, and two moves that the
            // UI thread sees at once change nothing.
            var (isSeen, isUp) = (false, false);
            Func<bool> hasSettled = () =>
            {
                isSeen |= IsHalfway(view.Scenes.Shown);
                return view.Scenes.Shown.Number > scene && !view.IsMoving;
            };

            // The middle of a fade has a layer, and the first one makes lists longer. A busy computer can leave out all frames of a fade, so the moves go on until the middle
            // of enough fades was seen, before the measurement and in it.
            for (var isWarm = false; ; isWarm = true)
            {
                for (var (move, fades) = (0, 0); move < Moves || fades < Fades; move++)
                {
                    scene = view.Scenes.Shown.Number;
                    isSeen = false;
                    isUp = !isUp; // Also from the last move before the measurement to the first one in it
                    platform.Move(30, isUp ? 50 : 150);
                    yield return hasSettled;
                    fades += isSeen ? 1 : 0;
                }

                if (isWarm)
                {
                    break;
                }

                dispatcher!.Post(() => Volatile.Write(ref uiBytes, GC.GetAllocatedBytesForCurrentThread()));
                yield return Until(platform, () => Volatile.Read(ref uiBytes) != 0);
                windowBytes = GC.GetAllocatedBytesForCurrentThread();
            }

            windowBytes = GC.GetAllocatedBytesForCurrentThread() - windowBytes;
            dispatcher!.Post(() =>
            {
                uiBytes = GC.GetAllocatedBytesForCurrentThread() - uiBytes;
                Volatile.Write(ref isMeasured, true);
            });
            yield return Until(platform, () => Volatile.Read(ref isMeasured));
        }

        static bool IsHalfway(Scene scene)
        {
            for (var i = 0; i < scene.Groups.Length; i++)
            {
                if (scene.GetShownPlace(i) is { IsVisible: true, Opacity: > 0 and < 1 })
                {
                    return true;
                }
            }

            return false;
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
            Assert.AreEqual("First", SDL_GetWindowTitle(platform.Window));
            platform.Press(10, 10);
            yield return () => platform.Windows.Length == 2 && platform.Windows.Any(static window => SDL_GetWindowTitle(window) == "Ünïcode");

            // The command that ends an application closes both. The end of the script closes only the first one.
            PlayedPlatform.Push(new SDL_Event { type = SDL_EventType.SDL_EVENT_QUIT });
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

    [TestMethod]
    [Timeout(Timeout)]
    public void EmbeddedWindow_IsRejectedByDesktop()
    {
        var exception = Assert.ThrowsExactly<NotSupportedException>(static () => PlayedPlatform.Run(
            static () => new Window("Embedded")
            {
                NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x1001),
                Content = new TextBlock("Hello"),
            },
            static _ => []));
        Assert.Contains("embedded", exception.Message);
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
