// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

/// <summary>Host-driven single-threaded loops, embedded native parent windows, synchronous input handling and hit testing.</summary>
[TestClass]
public sealed class EmbeddedHostingTests
{
    [TestMethod]
    public void HostRunner_StartsWithoutAWindow_AndStaysAliveAcrossWindowLifecycles()
    {
        var platform = new ScriptedPlatform { Features = PlatformFeatures.SeveralWindows | PlatformFeatures.WindowParts };
        using var runner = new ApplicationRunner(platform);

        Assert.IsTrue(runner.IsRunning);
        Assert.AreSame(Application.Current, runner.Application);
        Assert.IsEmpty(runner.Application.Windows);
        runner.Turn();
        Assert.IsTrue(runner.IsRunning);
        Assert.IsFalse(runner.HasWork);

        var parent1 = new NativeWindow(NativeWindowKind.Windows, 0x1001);
        var parent2 = new NativeWindow(NativeWindowKind.MacOSView, 0x2002);
        var first = new Window("Plugin 1") { NativeParent = parent1, Width = 320, Height = 200, Content = new TextBlock("One") };
        var second = new Window("Plugin 2") { NativeParent = parent2, Width = 400, Height = 240, Content = new TextBlock("Two") };

        runner.Application.Show(first);
        runner.Application.Show(second);
        Assert.IsTrue(runner.HasWork);
        Drain(runner, platform);

        Assert.HasCount(2, platform.Windows);
        Assert.AreEqual(parent1, platform.Windows[0].Request.Parent);
        Assert.AreEqual(parent2, platform.Windows[1].Request.Parent);
        Assert.AreEqual(WindowFrameKind.None, platform.Windows[0].Request.Frame);
        Assert.AreEqual(WindowFrameKind.None, platform.Windows[1].Request.Frame);
        Assert.IsNull(first.TitleBar, "An embedded window draws no title bar of its own.");
        Assert.IsNull(second.TitleBar);
        Assert.HasCount(1, platform.Windows[0].Frames);
        Assert.HasCount(1, platform.Windows[1].Frames);

        // Closing the first keeps the second alive.
        first.Close();
        Drain(runner, platform);
        Assert.IsTrue(runner.IsRunning);
        Assert.HasCount(1, platform.Windows);

        // Closing the last window keeps the host-owned application alive for future editor views.
        second.Close();
        Drain(runner, platform);
        Assert.IsTrue(runner.IsRunning);
        Assert.IsEmpty(platform.Windows);
        Assert.IsEmpty(runner.Application.Windows);
        Assert.IsFalse(runner.HasWork);

        // Re-opening a new embedded window works on the same runner.
        var third = new Window("Plugin 3") { NativeParent = new NativeWindow(NativeWindowKind.X11, 0x3003), Width = 300, Height = 180, Content = new TextBlock("Three") };
        runner.Application.Show(third);
        Drain(runner, platform);
        Assert.HasCount(1, platform.Windows);
        Assert.AreEqual(new NativeWindow(NativeWindowKind.X11, 0x3003), platform.Windows[0].Request.Parent);

        // Explicit Shutdown ends the host-owned application and closes its platform windows on the next turn.
        runner.Application.Shutdown();
        Assert.IsFalse(runner.IsRunning);
        runner.Turn();
        Assert.IsEmpty(platform.Windows);

        runner.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = runner.Application);
    }

    [TestMethod]
    public void NativeParent_ValidatesArgumentsAndCombinations()
    {
        Assert.ThrowsExactly<ArgumentException>(static () => new Window("Bad") { NativeParent = new NativeWindow(NativeWindowKind.Windows, 0) });

        var platform = new ScriptedPlatform { Features = PlatformFeatures.SeveralWindows };
        using var runner = new ApplicationRunner(platform);

        var parent = new NativeWindow(NativeWindowKind.Windows, 0x1234);
        var host = new Window("Host") { NativeParent = parent, Width = 320, Height = 200 };
        runner.Application.Show(host);
        Drain(runner, platform);

        // Cannot change NativeParent while open.
        Assert.ThrowsExactly<InvalidOperationException>(() => host.NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x5678));

        // Cannot have both Owner and NativeParent.
        var invalid = new Window("Both") { Owner = host, NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x5678) };
        Assert.ThrowsExactly<InvalidOperationException>(() => runner.Application.Show(invalid));

        // Cannot show an embedded window inside a WindowArea.
        var area = new WindowArea();
        var embedded = new Window("Embedded") { NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x9999) };
        Assert.ThrowsExactly<InvalidOperationException>(() => area.Show(embedded));

        // An owned dialog/popup of an embedded window opens cleanly with Parent = null.
        var dialog = new Window("Dialog") { Owner = host, IsModal = true, Width = 200, Height = 120 };
        runner.Application.Show(dialog);
        Drain(runner, platform);
        Assert.HasCount(2, platform.Windows);
        Assert.IsNull(platform.Windows[1].Request.Parent);
        Assert.AreSame(platform.Windows[0], platform.Windows[1].Request.Owner);
    }

    [TestMethod]
    public void StateMutationBetweenTurns_WakesHostPlatformWithoutSpuriousWakes()
    {
        var platform = new ScriptedPlatform();
        var label = new State<string>("Initial");
        using var runner = new ApplicationRunner(platform);
        var window = new Window("Plugin") { NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x1001), Width = 240, Height = 120, Content = new TextBlock(() => label.Value) };
        runner.Application.Show(window);
        Drain(runner, platform);

        // Clear any wake flag; after a settled turn there must be no spurious wake left over.
        platform.Wait(mayBlock: false);
        Assert.IsFalse(platform.IsWoken);
        Assert.IsFalse(runner.HasWork);

        // Simulate a DAW callback mutating reactive state on the host UI thread between turns.
        var framesBefore = platform.Windows[0].Frames.Count;
        label.Value = "Automated 0.75";
        Assert.IsTrue(platform.IsWoken, "Changing reactive state between turns must wake the host loop.");
        Assert.IsTrue(runner.HasWork);

        // One Turn consumes the wake, lays out, and presents without posting a redundant follow-up wake.
        runner.Turn();
        Assert.AreEqual(framesBefore + 1, platform.Windows[0].Frames.Count);
        Assert.IsFalse(runner.HasWork);
        Assert.IsFalse(platform.IsWoken, "A completed turn with no remaining work must not leave a spurious wake.");
    }

    [TestMethod]
    public void ReentrantTurnDuringWindowCreation_DoesNotCorruptState()
    {
        var reentered = false;
        ApplicationRunner? runner = null;
        var platform = new ScriptedPlatform
        {
            GetMetrics = request =>
            {
                reentered = true;
                runner!.Turn();
                return ScriptedPlatform.CreateMetrics(request.Size);
            },
        };

        using (runner = new ApplicationRunner(platform))
        {
            var window = new Window("Plugin") { NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x1001), Width = 240, Height = 120, Content = new TextBlock("Hello") };
            runner.Application.Show(window);
            runner.Turn();
            Assert.IsTrue(reentered);
            Assert.HasCount(1, platform.Windows);
            Assert.HasCount(1, platform.Windows[0].Frames);
        }
    }

    [TestMethod]
    public void HandleInput_ReportsWhetherKeyAndWheelWereUsed()
    {
        var platform = new ScriptedPlatform();
        using var runner = new ApplicationRunner(platform);

        var clicked = 0;
        var button = new Button("Play").Click(() => clicked++);
        var textBox = new TextBox();
        var scrollViewer = new ScrollViewer { Width = 140, Height = 60, Content = new VStack(new TextBlock("Line 1"), new TextBlock("Line 2"), new TextBlock("Line 3"), new TextBlock("Line 4"), new TextBlock("Line 5")) { Spacing = 12 } };
        var window = new Window("Plugin")
        {
            NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x1001),
            Width = 300,
            Height = 200,
            Content = new VStack(button, textBox, scrollViewer),
        };
        runner.Application.Show(window);
        Drain(runner, platform);
        var sink = platform.Windows[0].Sink;

        // Nothing focused: Space must NOT be handled so the DAW can toggle transport playback.
        Assert.IsFalse(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space, MissedCharacter = new Rune(' ') }));
        Assert.IsFalse(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Space }));

        // Escape with no open popup and no focused text field must NOT be handled.
        Assert.IsFalse(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Escape }));

        // Tab moves focus to the first focusable control (button) -> handled.
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Tab }));
        Assert.AreSame(button, window.FocusedVisual);

        // Space while button is focused presses the button -> handled.
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space, MissedCharacter = new Rune(' ') }));
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Space }));
        Assert.AreEqual(1, clicked);

        // Tab moves focus to textBox -> handled.
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Tab }));
        Assert.AreSame(textBox, window.FocusedVisual);

        // Typing Space into textBox commits via MissedCharacter -> handled!
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space, MissedCharacter = new Rune(' ') }));
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.A, MissedCharacter = new Rune('a') }));
        Assert.AreEqual(" a", textBox.Text);

        // Escape leaves the text field -> handled! Second Escape -> not handled!
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Escape }));
        Assert.IsNull(window.FocusedVisual);
        Assert.IsFalse(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Escape }));

        // Wheel over empty space -> not handled; wheel over scrollable ScrollViewer -> handled!
        Drain(runner, platform);
        var scrollCenter = new RectF64(scrollViewer.GetPositionInWindow(), scrollViewer.Size).Center;
        Assert.IsFalse(sink.HandleInput(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(295, 195), Scroll = new ScrollDelta(0, -1) }));
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = scrollCenter, Scroll = new ScrollDelta(0, 1) }));
    }

    [TestMethod]
    public void HandleInput_TwoThreadMode_ReportsResultAccurately()
    {
        var platform = new ScriptedPlatform();
        var textBox = new TextBox();
        var info = new ApplicationInfo();
        var windows = new WindowLoop(platform, info) { Waiting = WaitPatiently };
        using var loop = new UILoop(windows, () => new Window("Plugin") { Width = 300, Height = 200, Content = textBox });
        windows.Start();
        var thread = new Thread(loop.RunThread) { IsBackground = true };
        thread.Start();
        try
        {
            Assert.IsTrue(SpinWait.SpinUntil(() =>
            {
                windows.Turn();
                return platform.Windows is [{ Frames.Count: > 0 }];
            }, TimeSpan.FromSeconds(10)));

            var sink = platform.Windows[0].Sink;
            Assert.IsFalse(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space, MissedCharacter = new Rune(' ') }));
            Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Tab }));
            Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.A, MissedCharacter = new Rune('a') }));
        }
        finally
        {
            platform.Sink.Stopping();
            Assert.IsTrue(SpinWait.SpinUntil(() =>
            {
                windows.Turn();
                return windows.IsDone;
            }, TimeSpan.FromSeconds(10)));
            Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(10)));
            windows.CloseAll();
        }
    }

    [TestMethod]
    public void HandleInput_AllocatesNothingInSteadyState()
    {
        var platform = new ScriptedPlatform();
        using var runner = new ApplicationRunner(platform);
        var window = new Window("Plugin")
        {
            NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x1001),
            Width = 300,
            Height = 200,
            Content = new VStack(new Button("Go")),
        };
        runner.Application.Show(window);
        Drain(runner, platform);
        var sink = platform.Windows[0].Sink;
        var unhandled = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space };

        // Warm up JIT and caches.
        for (var i = 0; i < 4; i++)
        {
            Assert.IsFalse(sink.HandleInput(unhandled));
            runner.Turn();
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 16; i++)
        {
            Assert.IsFalse(sink.HandleInput(unhandled));
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(0, allocated);
    }

    [TestMethod]
    public void HandleInput_ReentrantDuringKeyHandler_ClaimsWithoutDoubleHandling()
    {
        var platform = new ScriptedPlatform();
        using var runner = new ApplicationRunner(platform);
        var innerHandled = false;
        var reentrantTurnRan = false;
        var calls = 0;
        var button = new Button("Trigger");
        button.AddHandler(Visual.PreviewKeyDownEvent, (Visual _, ref KeyEvent e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.IsHandled = true;
                calls++;
                if (calls == 1)
                {
                    // Re-entrant Turn and HandleInput during synchronous input dispatch must not spin, corrupt state, or return false while queueing.
                    Assert.IsFalse(platform.Sink.Turn(), "Re-entrant platform Turn must return false so nested native loops do not spin.");
                    runner.Turn();
                    reentrantTurnRan = true;
                    innerHandled = platform.Windows[0].Sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space });
                }
            }
        });
        var window = new Window("Plugin") { NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x1001), Width = 300, Height = 200, Content = button };
        runner.Application.Show(window);
        Drain(runner, platform);
        var sink = platform.Windows[0].Sink;

        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Tab }));
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter }));
        Assert.IsTrue(reentrantTurnRan);
        Assert.IsTrue(innerHandled, "A re-entrant HandleInput that queues for later delivery must return true to prevent double-handling.");
        Drain(runner, platform);
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public void HandleInput_ReadOnlyTextBoxDoesNotSwallowMissedCharacter_AndThrowingHandlerClaimsEvent()
    {
        var platform = new ScriptedPlatform();
        using var runner = new ApplicationRunner(platform);
        var readOnlyBox = new TextBox { Text = "Preset", IsReadOnly = true };
        var lockedText = new State<string>("");
        var lockOnEditBox = new TextBox().Text(lockedText).IsReadOnly(() => lockedText.Value.Length > 0);
        var throwingButton = new Button("Boom");
        throwingButton.AddHandler(Visual.KeyDownEvent, (Visual _, ref KeyEvent e) =>
        {
            if (e.Key == Key.X)
            {
                throw new InvalidOperationException("Handler failed");
            }
        });
        var failures = new List<Exception>();
        runner.Application.Failed += failures.Add;
        var window = new Window("Plugin") { NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x1001), Width = 300, Height = 200, Content = new VStack(readOnlyBox, lockOnEditBox, throwingButton) };
        runner.Application.Show(window);
        Drain(runner, platform);
        var sink = platform.Windows[0].Sink;

        // Focus read-only TextBox: Space with MissedCharacter must NOT be swallowed because the box cannot edit.
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Tab }));
        Assert.AreSame(readOnlyBox, window.FocusedVisual);
        Assert.IsFalse(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space, MissedCharacter = new Rune(' ') }));
        Assert.AreEqual("Preset", readOnlyBox.Text);

        // Focus editable TextBox that switches itself read-only on edit: the accepted character must still be reported as handled.
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Tab }));
        Assert.AreSame(lockOnEditBox, window.FocusedVisual);
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.A, MissedCharacter = new Rune('a') }));
        Assert.AreEqual("a", lockOnEditBox.Text);
        Assert.IsTrue(lockOnEditBox.IsReadOnly);

        // Focus throwing button: a handler that throws and is caught by Application.Failed must still report true so the host does not double-handle.
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Tab }));
        Assert.AreSame(throwingButton, window.FocusedVisual);
        Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.X }));
        Assert.HasCount(1, failures);
    }

    [TestMethod]
    public void HandleInput_TwoThreadTimeout_SkipsEventSoNoDoubleDeliveryOccurs()
    {
        var platform = new ScriptedPlatform();
        var clicked = 0;
        var button = new Button("Go").Click(() => clicked++);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var info = new ApplicationInfo();
        Action<Func<bool>, TimeSpan> waiting = WaitPatiently;
        var windows = new WindowLoop(platform, info) { Waiting = (isReady, patience) => waiting(isReady, patience) };
        using var loop = new UILoop(windows, () => new Window("Plugin") { Width = 300, Height = 200, Content = button });
        windows.Start();
        var thread = new Thread(loop.RunThread) { IsBackground = true };
        thread.Start();
        try
        {
            Assert.IsTrue(SpinWait.SpinUntil(() =>
            {
                windows.Turn();
                return platform.Windows is [{ Frames.Count: > 0 }];
            }, TimeSpan.FromSeconds(10)));

            var sink = platform.Windows[0].Sink;
            Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Tab }));

            // Stall the UI thread so the next synchronous HandleInput times out before dispatch starts.
            loop.Post(() =>
            {
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(10));
            });
            Assert.IsTrue(entered.Wait(TimeSpan.FromSeconds(10)));

            // Timed out before UI thread picked up the event: returns false AND must NOT execute once UI thread resumes.
            waiting = static (_, _) => { };
            Assert.IsFalse(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter }));

            // Immediately queue a second synchronous input while the timed-out Enter is still queued behind the stall, then unblock the UI thread:
            // Enter (canceled) must still be skipped while the follow-up Tab runs and returns true.
            waiting = (isReady, patience) =>
            {
                release.Set();
                WaitPatiently(isReady, patience);
            };
            Assert.IsTrue(sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Tab }));

            Assert.AreEqual(0, clicked, "A timed-out HandleInput that returned false must never run later, even when another synchronous input overlaps it.");
        }
        finally
        {
            release.Set();
            platform.Sink.Stopping();
            Assert.IsTrue(SpinWait.SpinUntil(() =>
            {
                windows.Turn();
                return windows.IsDone;
            }, TimeSpan.FromSeconds(10)));
            Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(10)));
            windows.CloseAll();
        }
    }

    [TestMethod]
    public void Stopping_AndShutdownDuringAttach_TerminateHostRunnerCleanly()
    {
        // Stopping() must settle HasWork to false and stop platform.Sink.Turn() cleanly without spinning.
        var platform = new ScriptedPlatform();
        using (var runner = new ApplicationRunner(platform))
        {
            runner.Application.Show(new Window("Plugin") { NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x1001), Width = 200, Height = 120 });
            Drain(runner, platform);

            platform.Sink.Stopping();
            var turns = 0;
            while (platform.Sink.Turn())
            {
                Assert.IsLessThan(8, ++turns, "Stopping must settle without spinning.");
            }

            Assert.IsFalse(runner.IsRunning);
            Assert.IsFalse(runner.HasWork);
            Assert.IsEmpty(platform.Windows);
        }

        // Explicit Shutdown() while a window is attaching must still end the host-owned runner once attach finishes.
        var platform2 = new ScriptedPlatform();
        using (var runner2 = new ApplicationRunner(platform2))
        {
            var probe = new ShutdownOnAttachVisual();
            runner2.Application.Show(new Window("Attaching") { NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x2002), Width = 200, Height = 120, Content = probe });
            Drain(runner2, platform2);
            Assert.IsFalse(runner2.IsRunning);
            Assert.IsEmpty(platform2.Windows);
        }
    }

    [TestMethod]
    public void HitTest_RespectsModalBlockingAndInnerWindows()
    {
        var platform = new ScriptedPlatform { Features = PlatformFeatures.SeveralWindows };
        using var runner = new ApplicationRunner(platform);
        var area = new WindowArea();
        var innerButton = new Button("Inner") { Width = 100, Height = 30 };
        var innerWindow = new Window("Child") { Width = 180, Height = 100, Content = innerButton };
        var main = new Window("Host")
        {
            NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x1001),
            Width = 360,
            Height = 240,
            Content = area,
        };
        runner.Application.Show(main);
        area.Show(innerWindow);
        Drain(runner, platform);

        // HitTest on an inner window converts coordinates to the system window and returns its own control.
        var buttonInInner = new RectF64(innerButton.GetPositionInWindow() - new SizeF64(innerWindow.GetPositionInWindow().X, innerWindow.GetPositionInWindow().Y), innerButton.Size).Center;
        Assert.AreSame(innerButton, FindAncestor(innerWindow.HitTest(buttonInInner), innerButton));

        // When an owned modal window blocks main, HitTest on main returns null.
        var modal = new Window("Modal") { Owner = main, IsModal = true, Width = 160, Height = 100 };
        runner.Application.Show(modal);
        Drain(runner, platform);
        Assert.IsNull(main.HitTest(new RectF64(innerButton.GetPositionInWindow(), innerButton.Size).Center));

        static Visual? FindAncestor(Visual? visual, Visual target)
        {
            for (; visual is not null; visual = visual.Parent)
            {
                if (ReferenceEquals(visual, target))
                {
                    return visual;
                }
            }

            return null;
        }
    }

    [TestMethod]
    public void Replace_RejectsChangingNativeParent()
    {
        var platform = new ScriptedPlatform { Features = PlatformFeatures.SeveralWindows };
        using var runner = new ApplicationRunner(platform);
        var first = new Window("First") { NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x1001), Width = 200, Height = 120 };
        runner.Application.Show(first);
        Drain(runner, platform);

        var different = new Window("Second") { NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x2002), Width = 200, Height = 120 };
        Assert.ThrowsExactly<InvalidOperationException>(() => runner.Application.Replace(first, different));
    }

    [TestMethod]
    public void HitTest_FindsTopmostControlAndAllocatesNothing()
    {
        var platform = new ScriptedPlatform();
        using var runner = new ApplicationRunner(platform);
        var gain = new Slider { Width = 120, Height = 28 };
        var bypass = new Button("Bypass") { Width = 120, Height = 28 };
        var hidden = new Button("Hidden") { Width = 120, Height = 28, IsVisible = false };
        var window = new Window("Plugin")
        {
            NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x1001),
            Width = 300,
            Height = 200,
            Content = new VStack(gain, bypass, hidden) { Spacing = 8 }.Padding(12),
        };
        runner.Application.Show(window);
        Drain(runner, platform);

        var gainCenter = new RectF64(gain.GetPositionInWindow(), gain.Size).Center;
        var bypassCenter = new RectF64(bypass.GetPositionInWindow(), bypass.Size).Center;

        Assert.AreSame(gain, FindAncestor(window.HitTest(gainCenter), gain));
        Assert.AreSame(bypass, FindAncestor(window.HitTest(bypassCenter), bypass));
        Assert.IsNull(window.HitTest(new PointF64(295, 195)));
        Assert.IsNull(window.HitTest(new PointF64(double.NaN, 10)));

        // Warm up, then verify zero managed allocations in steady state.
        Visual? last = null;
        for (var i = 0; i < 4; i++)
        {
            last = window.HitTest(gainCenter);
        }

        Assert.IsNotNull(last);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 32; i++)
        {
            last = window.HitTest(gainCenter);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.IsNotNull(last);
        Assert.AreEqual(0, allocated);

        static Visual? FindAncestor(Visual? visual, Visual target)
        {
            for (; visual is not null; visual = visual.Parent)
            {
                if (ReferenceEquals(visual, target))
                {
                    return visual;
                }
            }

            return null;
        }
    }

    private static void Drain(ApplicationRunner runner, ScriptedPlatform platform)
    {
        for (var i = 0; i < 16 && (runner.HasWork || platform.IsWoken); i++)
        {
            runner.Turn();
        }

        Assert.IsFalse(runner.HasWork, "Runner should have reached quiescence.");
        Assert.IsFalse(platform.IsWoken, "Platform should have no remaining wake after quiescence.");
    }

    /// <summary>Waits for the UI thread until it has answered. On a busy computer that can take longer than a window waits for it.</summary>
    private static void WaitPatiently(Func<bool> isReady, TimeSpan patience) => SpinWait.SpinUntil(isReady, TimeSpan.FromSeconds(10));

    private sealed class ShutdownOnAttachVisual : Visual
    {
        protected override void OnAttached() => Application.Current.Shutdown();
    }
}
