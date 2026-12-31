// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Testing;

/// <summary>What each <see cref="IWindowPlatform"/> has to do, whatever its features are. A window system runs them in its own tests.</summary>
/// <remarks>
/// <code>
/// [TestMethod]
/// [DynamicData(nameof(Names))]
/// public void Platform_DoesWhatItMust(string name) => PlatformTests.Run(name, () => new MyPlatform());
///
/// private static IEnumerable&lt;string&gt; Names => PlatformTests.Names;
/// </code>
/// They use only the interfaces, so they do not know what a window shows on the display.
/// </remarks>
public static class PlatformTests
{
    private static readonly (string Name, Func<PlatformTest, bool> Run)[] s_tests =
    [
        ("Features stay the same", FeaturesStay),
        ("Wake ends a wait", WakeEndsAWait),
        ("A window has a size", WindowHasASize),
        ("One request is one frame", OneRequestIsOneFrame),
        ("Frames go on in time", FramesGoOnInTime),
        ("A hidden window gets no frame", HiddenWindowGetsNoFrame),
        ("A window can be as large as its content", WindowIsAsLargeAsItsContent),
        ("A window gets another size or keeps its own", WindowGetsAnotherSize),
        ("Nothing comes after the end of a window", NothingComesAfterTheEnd),
        ("Several windows live on their own", SeveralWindowsLiveOnTheirOwn),
        ("A popup is at its anchor", PopupIsAtItsAnchor),
        ("A frame was shown", FrameWasShown),
        ("Cursors and text fail never", CursorsAndTextFailNever),
        ("Parts of a title are taken or left out", PartsAreTakenOrLeftOut),
    ];

    /// <summary>Gets the names of all tests.</summary>
    public static IEnumerable<string> Names
    {
        get
        {
            foreach (var (name, _) in s_tests)
            {
                yield return name;
            }
        }
    }

    /// <summary>Runs a test on this thread, which is the window thread for it. A platform that needs the main thread of the program gets it from the caller.</summary>
    /// <param name="name">One of <see cref="Names"/>.</param>
    /// <param name="create">Creates the platform, which was not started. The test disposes it.</param>
    /// <returns>Whether the test has found something to check. It has not when the platform has no such feature, or the system refuses a state.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">No test has this name.</exception>
    /// <exception cref="TestFailedException">The platform does something else.</exception>
    public static bool Run(string name, Func<IWindowPlatform> create) => Run(name, create, TimeProvider.System, advance: null);

    /// <summary>Runs a test with a clock that the caller moves.</summary>
    /// <param name="name">One of <see cref="Names"/>.</param>
    /// <param name="create">Creates the platform, which was not started. The test disposes it.</param>
    /// <param name="timeProvider">The clock of the application.</param>
    /// <param name="advance">Moves the clock, or <see langword="null"/> when it runs by itself.</param>
    /// <returns>Whether the test has found something to check.</returns>
    /// <exception cref="ArgumentNullException">An argument other than <paramref name="advance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">No test has this name.</exception>
    /// <exception cref="TestFailedException">The platform does something else.</exception>
    public static bool Run(string name, Func<IWindowPlatform> create, TimeProvider timeProvider, Action<TimeSpan>? advance)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(timeProvider);
        foreach (var (other, run) in s_tests)
        {
            if (other == name)
            {
                using var test = new PlatformTest(create(), timeProvider, advance);
                return run(test);
            }
        }

        throw new ArgumentException($"There is no test \"{name}\".", nameof(name));
    }

    private static bool FeaturesStay(PlatformTest test)
    {
        var features = test.Platform.Features;
        test.Open();
        test.AreEqual(features, test.Platform.Features, "Features");
        return true;
    }

    private static bool WakeEndsAWait(PlatformTest test)
    {
        // A test cannot end a wait that goes on after Wake. So it hangs with such a platform.
        test.Open();

        // It came before, so this does not wait.
        test.Platform.Wake();
        test.Platform.Wait(mayBlock: true);

        // A platform that only looks again after some time can be right by chance, but not for two times that differ much.
        EndsAWaitAfter(test, TimeSpan.FromMilliseconds(100));
        EndsAWaitAfter(test, TimeSpan.FromMilliseconds(250));
        return true;
    }

    private static void EndsAWaitAfter(PlatformTest test, TimeSpan silence)
    {
        // An event of the system can end a wait too, and a busy computer can stop a thread for a while. So one round of several has to be right: the wait does
        // not end by itself, and it ends soon after Wake.
        const int mostRounds = 6;
        var soon = TimeSpan.FromMilliseconds(15);
        var problem = "";
        for (var round = 0; round < mostRounds; round++)
        {
            var wokenAt = 0L;
            var waker = new Thread(() =>
            {
                Thread.Sleep(silence);
                Volatile.Write(ref wokenAt, Stopwatch.GetTimestamp());
                test.Platform.Wake();
            }) { IsBackground = true };
            waker.Start();
            var waits = 0;
            while (Volatile.Read(ref wokenAt) == 0)
            {
                test.Platform.Wait(mayBlock: true);
                waits++;
            }

            var isLate = Stopwatch.GetElapsedTime(Volatile.Read(ref wokenAt)) > soon;
            waker.Join();
            test.Platform.Wait(mayBlock: false);
            if (waits == 1 && !isLate)
            {
                return;
            }

            problem = waits > 1 ? $"It has ended {waits - 1} times before." : "It has ended long after Wake.";
        }

        test.IsTrue(false, $"A wait lasts until something happens, and Wake ends it. {problem}");
    }

    private static bool WindowHasASize(PlatformTest test)
    {
        var window = test.Open();
        window.Verify(window.Window.Metrics!.Value);
        foreach (var metrics in window.Sizes)
        {
            window.Verify(metrics);
        }

        return true;
    }

    private static bool OneRequestIsOneFrame(PlatformTest test)
    {
        var window = test.Open();
        window.Frames.Clear();
        window.Window.RequestFrame();
        window.Window.RequestFrame();
        test.Until(() => window.Frames.Count > 0, "FrameDue comes after RequestFrame.");
        test.WaitAWhile();
        test.AreEqual(1, window.Frames.Count, "The calls of FrameDue after two requests, and none later");
        return true;
    }

    private static bool FramesGoOnInTime(PlatformTest test)
    {
        var window = test.Open();
        window.Frames.Clear();
        for (var i = 0; i < 5; i++)
        {
            var now = ApplicationInfo.GetTime(test.TimeProvider);
            window.Window.RequestFrame();
            test.Until(() => window.Frames.Count > i, "FrameDue comes after each request.");
            var (timing, last) = (window.Frames[i], i > 0 ? window.Frames[i - 1].Time : TimeSpan.MinValue);
            test.IsTrue(timing.Interval > TimeSpan.Zero, $"The interval of a display is positive, and not {timing.Interval}.");
            test.IsTrue(timing.Time >= now, $"A frame is seen at {timing.Time}, before it was asked for at {now}. The clock is the one of the application.");
            test.IsTrue(timing.Time > last, $"A frame is seen at {timing.Time}, and the one before at {last}.");
            window.Present();
        }

        return true;
    }

    private static bool HiddenWindowGetsNoFrame(PlatformTest test)
    {
        var window = test.Open();
        window.Window.RequestFrame();
        window.Window.SetState(WindowState.Hidden);
        if (!test.TryUntil(IsHidden, TimeSpan.FromSeconds(2)))
        {
            // The system has refused it.
            return false;
        }

        test.WaitAWhile();
        test.AreEqual(0, window.HiddenFrames, "The calls of FrameDue of a hidden window");
        window.Frames.Clear();
        window.Window.SetState(WindowState.None);
        window.Window.Activate();
        if (test.TryUntil(() => (window.State & WindowState.Hidden) == 0, TimeSpan.FromSeconds(2)))
        {
            test.WaitAWhile();
            test.AreEqual(0, window.Frames.Count, "The calls of FrameDue for a request from before the window was hidden");
            window.Window.RequestFrame();
            test.Until(() => window.Frames.Count > 0, "FrameDue comes again when the window is back.");
        }

        return true;

        bool IsHidden()
        {
            if ((window.State & WindowState.Hidden) != 0)
            {
                return true;
            }

            // The system can take its time. So there is always a request that has to end.
            window.Window.RequestFrame();
            return false;
        }
    }

    private static bool WindowIsAsLargeAsItsContent(PlatformTest test)
    {
        var request = new WindowRequest("Content", new SizeF64(200, 120)) { SizeToContent = true };

        // The framework measures the content of a new window, and shows no frame before the window has this size.
        var window = test.Create(request);
        foreach (var size in new[] { new SizeF64(240, 140), new SizeF64(320, 180), new SizeF64(160, 100) })
        {
            window.Window.Update(request with { Size = size });
            test.Until(() => FillsTheScreen(window) || (window.Window.Metrics is { } metrics && IsNear(metrics.Size, size)), () => $"The window gets the size {size}. It has {window.Window.Metrics?.Size}.");
            if (FillsTheScreen(window))
            {
                return false;
            }

            window.Present();
        }

        return true;
    }

    /// <summary>Gets whether the system shows the window over the whole screen, although nobody has asked for it. Then it has no size of its own.</summary>
    private static bool FillsTheScreen(PlatformTestWindow window) => (window.State & (WindowState.Maximized | WindowState.FullScreen)) != 0;

    private static bool WindowGetsAnotherSize(PlatformTest test)
    {
        var window = test.Open();
        var isDone = false;
        foreach (var size in new[] { new SizeF64(340, 260), new SizeF64(260, 180) })
        {
            window.Window.SetSize(size);
            isDone |= test.TryUntil(() => window.Window.Metrics is { } metrics && IsNear(metrics.Size, size), TimeSpan.FromSeconds(2));
            window.Present();
        }

        var content = test.Create(new WindowRequest("Content", new SizeF64(200, 120)) { SizeToContent = true });
        content.Window.SetSize(new SizeF64(300, 220));
        content.Present();
        test.WaitAWhile();
        test.IsTrue(FillsTheScreen(content) || content.Window.Metrics is not { } kept || IsNear(kept.Size, new SizeF64(200, 120)), $"A window that is as large as its content keeps its size. It has {content.Window.Metrics?.Size}.");
        return isDone;
    }

    private static bool NothingComesAfterTheEnd(PlatformTest test)
    {
        var window = test.Open();
        window.Window.RequestFrame();
        window.Close();
        test.WaitAWhile();
        test.Open();
        return true;
    }

    private static bool SeveralWindowsLiveOnTheirOwn(PlatformTest test)
    {
        if (!test.Has(PlatformFeatures.SeveralWindows))
        {
            return false;
        }

        var first = test.Open();
        var second = test.Open(new WindowRequest("Second", new SizeF64(200, 100)) { Owner = first.Window });
        first.Frames.Clear();
        second.Frames.Clear();
        second.Window.RequestFrame();
        test.Until(() => second.Frames.Count > 0, "FrameDue comes for the second window.");
        test.AreEqual(0, first.Frames.Count, "The calls of FrameDue of a window that has not asked");
        second.Close();
        first.Window.RequestFrame();
        test.Until(() => first.Frames.Count > 0, "FrameDue comes for the first window after the end of the second one.");
        return true;
    }

    private static bool PopupIsAtItsAnchor(PlatformTest test)
    {
        if (!test.Has(PlatformFeatures.Popups))
        {
            return false;
        }

        var owner = test.Open();
        var request = new WindowRequest("", new SizeF64(120, 80))
        {
            Kind = WindowKind.Popup,
            Owner = owner.Window,
            Placement = new PopupPlacement(RectF64.FromSize(20, 10, 60, 20), PopupSide.Bottom, PopupChanges.None),
            Insets = new InsetsF64(8),
        };
        var popup = test.Open(request);
        Verify(new PointF64(20, 30));

        // The anchor moves, such as with a row that is scrolled.
        popup.Window.Update(request with { Placement = request.Placement with { Anchor = RectF64.FromSize(40, 30, 60, 20) } });
        test.Until(() => popup.Window.Metrics is { } metrics && metrics.PlaceInOwner.X > 24, "The popup moves with its anchor.");
        Verify(new PointF64(40, 50));
        popup.Present();
        popup.Close();
        owner.Frames.Clear();
        owner.Window.RequestFrame();
        test.Until(() => owner.Frames.Count > 0, "The owner goes on after the end of its popup.");
        return true;

        void Verify(PointF64 place)
        {
            var metrics = popup.Window.Metrics!.Value;
            var inset = metrics.IsTransparent ? 8 : 0;
            test.IsTrue(test.Has(PlatformFeatures.Transparency) || !metrics.IsTransparent, "A popup is transparent only with PlatformFeatures.Transparency.");
            test.IsTrue(IsNear(metrics.Size, new SizeF64(104 + (2 * inset), 64 + (2 * inset))), $"The edges for the shadow are in the size of a transparent popup only: {metrics}.");
            test.IsTrue(
                Math.Abs(metrics.PlaceInOwner.X + inset - place.X) <= 1.5 && Math.Abs(metrics.PlaceInOwner.Y + inset - place.Y) <= 1.5,
                $"The content of the popup is below its anchor, at {place}: {metrics}.");
        }
    }

    private static bool FrameWasShown(PlatformTest test)
    {
        var window = test.Open();
        window.Shown.Clear();
        if (!test.Has(PlatformFeatures.FrameShown))
        {
            window.Present(wantsShown: true);
            test.WaitAWhile();
            test.AreEqual(0, window.Shown.Count, "The calls of FrameShown without PlatformFeatures.FrameShown");
            return false;
        }

        // The picture is the same as before. It is shown again, because somebody asks for it.
        var presented = TimeSpan.Zero;
        if (!test.TryUntil(TryPresent, TimeSpan.FromSeconds(2)))
        {
            // Nobody can see a window now, such as with a locked screen.
            return false;
        }

        test.Until(() => window.Shown.Count > 0, "FrameShown comes for a frame with WantsShown.");
        var (id, time, told) = window.Shown[0];
        test.AreEqual(window.FrameId, id, "The number of the frame that was shown");

        // The clock of the display is not exactly the one of the application.
        var tolerance = TimeSpan.FromMilliseconds(50);
        test.IsTrue(
            time >= presented - tolerance && time <= told + tolerance,
            $"A frame was seen at {time}, between Present at {presented} and FrameShown at {told}. The clock is the one of the application.");
        window.Present();
        test.WaitAWhile();
        test.AreEqual(1, window.Shown.Count, "The calls of FrameShown, with one frame that wants it");
        return true;

        bool TryPresent()
        {
            presented = test.Now;
            return window.Present(wantsShown: true) == PresentResult.Shown;
        }
    }

    private static bool CursorsAndTextFailNever(PlatformTest test)
    {
        var window = test.Open();
        foreach (var cursor in Enum.GetValues<CursorShape>())
        {
            window.Window.SetCursor(cursor);
            test.Platform.Wait(mayBlock: false);
        }

        var request = new TextInputRequest { Area = RectF64.FromSize(10, 10, 100, 20) };
        window.Window.SetTextInput(request);
        window.Window.SetTextInput(request with { Area = RectF64.FromSize(20, 10, 100, 20) });
        test.Platform.Wait(mayBlock: false);
        window.Window.SetTextInput(null);
        window.Window.SetTextInput(null);
        window.Window.SetResponding(false);
        window.Window.SetResponding(true);
        test.WaitAWhile();
        return true;
    }

    private static bool PartsAreTakenOrLeftOut(PlatformTest test)
    {
        var window = test.Open(new WindowRequest("Title", new SizeF64(300, 200)) { Frame = WindowFrameKind.Content });
        window.Present(parts: [new WindowPartArea(RectF64.FromSize(0, 0, 300, 30), WindowPart.Title), new WindowPartArea(RectF64.FromSize(260, 0, 40, 30), WindowPart.Close)]);
        test.WaitAWhile();
        window.Present();
        var buttons = window.Window.Metrics!.Value.SystemButtons;
        test.IsTrue(buttons == default || test.Has(PlatformFeatures.SystemButtons), "The system has buttons over the content only with PlatformFeatures.SystemButtons.");
        return test.Has(PlatformFeatures.WindowParts);
    }

    private static bool IsNear(SizeF64 size, SizeF64 other) => Math.Abs(size.Width - other.Width) <= 1.5 && Math.Abs(size.Height - other.Height) <= 1.5;
}
