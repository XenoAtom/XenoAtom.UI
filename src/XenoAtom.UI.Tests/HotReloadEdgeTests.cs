// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Tests.HotReloadTests;

namespace XenoAtom.UI.Tests;

/// <summary>Code of the app that fails or does something unusual while its window is created again.</summary>
[TestClass]
public sealed class HotReloadEdgeTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhenTheFocusFails_TheOldWindowGoes(bool failsWhenLost)
    {
        using var app = new Reloaded(static () => new Window("Before") { Content = new VStack(new Hooked(), new Hooked { FocusLost = static () => { } }.Id("same")) });
        var old = app.Window;
        old.Content!.Children[1].Focus();
        app.Create = () =>
        {
            var first = new Hooked { Attached = static visual => visual.Focus(), FocusLost = failsWhenLost ? Fail : null };
            return new Window("After") { Content = new VStack(first, new Hooked { IsFocusableNow = failsWhenLost ? static () => true : static () => throw new InvalidOperationException("Failed") }.Id("same")) };
        };
        Assert.IsTrue(app.Reload());
        app.Turn();
        Assert.IsNull(old.Application);
        Assert.IsNull(old.View);
        old.Title = "Nobody hears of it";
        app.Turn();
        Assert.AreEqual("After", app.Screen.Request.Title);

        static void Fail() => throw new InvalidOperationException("Failed");
    }

    [TestMethod]
    public void WindowsOfANewWindowThatFails_CloseToo()
    {
        using var app = new Reloaded(static () => new Window("Before"));
        app.Create = () =>
        {
            var window = new Window("After");
            window.Content = new Hooked
            {
                Attached = _ =>
                {
                    app.Application.Show(new Window("Question") { Owner = window, IsModal = true });
                    throw new InvalidOperationException("Failed");
                },
            };
            return window;
        };
        Assert.IsFalse(app.Reload());
        app.Turn();
        Assert.HasCount(1, app.Application.Windows);
        Assert.AreEqual("Before", app.Window.Title);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatFailsLater_FailsNow(bool isTitle)
    {
        // Nobody has told the size of the window yet.
        using var app = new Reloaded(static () => new Window("Before"), platform: new ScriptedPlatform { Features = PlatformFeatures.SeveralWindows, GetMetrics = static _ => null });
        var old = app.Window;
        app.Create = () =>
        {
            var window = new Window("After") { Content = new Hooked { Drawn = isTitle ? null : static () => throw new InvalidOperationException("Failed") } };
            if (isTitle)
            {
                window.Bind.Title.BindTo(new Reactive.Computed<string>(static () => throw new InvalidOperationException("Failed")));
            }

            return window;
        };
        Assert.IsFalse(app.Reload());
        app.Turn();
        Assert.AreSame(old, app.Window);
    }

    [TestMethod]
    public void AWindowThatBelongsToTheOldOne_IsNotItsOwnOwner()
    {
        using var app = new Reloaded(static () => new Window("Before"));
        var old = app.Window;
        app.Create = () => new Window("After") { Owner = old };
        Assert.IsTrue(app.Reload());
        Assert.IsNull(app.Window.Owner);
    }

    [TestMethod]
    public void AWindowThatClosesItself_IsClosed()
    {
        using var app = new Reloaded(static () => new Window("Before"));
        app.Create = static () =>
        {
            var window = new Window("After");
            window.Content = new Hooked { Attached = _ => window.Close() };
            return window;
        };
        Assert.IsTrue(app.Reload());
        app.Turn();
        Assert.IsFalse(app.IsRunning);
    }

    [TestMethod]
    public void WhatIsChosenBeforeAWindowOpens_IsNew()
    {
        using var app = new Reloaded(static () => new Window("Test") { Width = 300, Height = 300, Content = new Probe(120, 80) });
        app.Create = static () => new Window("Test") { SizeToContent = true, FrameKind = WindowFrameKind.Content, Content = new Probe(120, 80) };
        Assert.IsTrue(app.Reload());
        app.Turn();
        app.Turn();
        Assert.IsTrue(app.Screen.Request.SizeToContent);
        Assert.AreEqual(WindowFrameKind.Content, app.Screen.Request.Frame);
        Assert.AreEqual(new SizeF64(120, 80), app.Screen.Request.Size);
    }

    [TestMethod]
    public void TheOverlay_StillSeesWhatIsRecorded()
    {
        var probe = new Hooked();
        using var app = new Reloaded(() => new Window("Test") { Content = probe });
        var inspector = AppInspector.Get(app.Application);
        inspector.ShowOverlay(app.Window, OverlayContent.Redraws);
        app.Turn();

        // One that fails while it is drawn is no visual of the window.
        var overlay = (StatisticsOverlay)app.Window.Overlay!;
        app.Create = static () => new Window("Failing") { Content = new Hooked { Drawn = static () => throw new InvalidOperationException("Failed") } };
        Assert.IsFalse(app.Reload());
        Assert.IsTrue(overlay.Redraws.Keys.All(visual => ReferenceEquals(visual.Window, app.Window)));

        probe = new Hooked();
        app.Create = () => new Window("Test") { Content = probe };
        Assert.IsTrue(app.Reload());
        app.Turn();
        overlay = (StatisticsOverlay)app.Window.Overlay!;
        var before = overlay.Redraws.Values.Sum(static redraw => redraw.Count);
        probe.InvalidateDrawing();
        app.Turn();
        Assert.AreEqual(before + 1, overlay.Redraws.Values.Sum(static redraw => redraw.Count));
    }

    [TestMethod]
    public void TheFirstScene_HasTheWorkOfTheNewWindow()
    {
        using var app = new Reloaded(static () => new Window("Test") { Content = new Probe(10, 10) });
        var frames = AppInspector.Get(app.Application).Frames;
        using var listening = frames.Listen();
        app.Create = static () => new Window("Test") { Content = new VStack(new Probe(10, 10), new Probe(10, 10)) };
        Assert.IsTrue(app.Reload());
        app.Turn();
        var update = frames.GetStatistics(app.Window, TimeSpan.FromHours(1)).LastUpdate!.Value;
        Assert.IsGreaterThan(3, update.Measured);
        Assert.AreEqual((1, 0), (update.RecordedGroups, update.ReusedGroups));
    }

    [TestMethod]
    [DataRow(PresentResult.Shown)]
    [DataRow(PresentResult.Later)]
    public void AFrameDuringTheChange_IsOneOfTheOldWindow(PresentResult answer)
    {
        var clock = new TestClock();
        using var app = new Reloaded(static () => new Window("Test") { Content = new Probe(10, 10) }, clock);
        clock.MoveTo(TimeSpan.FromSeconds(5));
        app.Window.InvalidateScene();
        app.Turn();
        app.Turn();
        var old = app.Window;
        var time = GetTime(old);
        Assert.IsGreaterThan(TimeSpan.Zero, time);
        app.Create = static () => new Window("New") { Content = new Probe(10, 10) };
        if (answer == PresentResult.Shown)
        {
            // The window thread is in the middle of a frame.
            app.Screen.Presenting = () =>
            {
                app.Screen.Presenting = null;
                Assert.IsTrue(app.Reload());
            };
            app.Screen.Sink.Exposed();
            app.Window.View!.Draw();
            Assert.AreNotSame(old, app.Window);
            Assert.IsFalse(app.Window.Motions.Main.Refresh(), "Nobody has seen anything of it.");
        }
        else
        {
            Assert.IsTrue(app.Reload());
            app.Screen.Answers.Enqueue(answer);
            app.Turn();
            app.Turn();
        }

        Assert.AreEqual(time, GetTime(app.Window), "The time of the window thread goes on.");

        static TimeSpan GetTime(Window window)
        {
            var clock = new MotionClock();
            window.Motions.Main.Restore(clock);
            return clock.Time;
        }
    }

    [TestMethod]
    public void ALayerThatFails_KeepsNoOtherOneOpen()
    {
        using var app = new Reloaded(static () => new Window("Test") { Width = 100, Height = 100, Content = new Button("Menu") }, features: PlatformFeatures.Popups);
        var button = app.Window.Content!;
        var popup = new Layer { Content = new Probe(80, 300), Anchor = button };
        popup.Open(button);
        app.Turn();
        app.Turn();
        Assert.IsTrue(popup.HasWindow);
        var failing = new Layer { Content = new Probe(10, 10), Anchor = button };
        failing.Closed += static _ => throw new InvalidOperationException("Failed");
        failing.Open(button);
        app.Turn();
        var screen = app.Platform.Windows[1];
        Assert.IsTrue(app.Reload());
        screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(5, 5) });
        app.Turn();
        app.Turn();
        Assert.IsFalse(popup.IsOpen);
        Assert.IsFalse(failing.IsOpen);
        Assert.AreEqual(2, app.Platform.Log.Count(static line => line.StartsWith("Close", StringComparison.Ordinal)), "The second one lies over the first one, so both had a window.");
    }

    [TestMethod]
    public void TheFirstWindow_IsNotKeptAfterItsEnd()
    {
        using var app = new Reloaded(static () => new Window("First"));
        var other = new Window("Other");
        app.Application.Show(other);
        app.Turn();
        var first = Close(app);
        for (var i = 0; i < 4; i++)
        {
            other.InvalidateScene();
            app.Turn();
            app.Turn();
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.IsFalse(first.IsAlive);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Close(Reloaded app)
        {
            var window = new WeakReference(app.Window);
            app.Window.Close();
            return window;
        }
    }

    [TestMethod]
    public void AWindowThatBelongsToAChildOfTheOldOne_CannotTakeItsPlace()
    {
        using var app = new Reloaded(static () => new Window("Before"));
        var old = app.Window;
        var child = new Window("Child") { Owner = old };
        app.Application.Show(child);
        app.Create = () => new Window("After") { Owner = child };
        Assert.IsFalse(app.Reload(), "Each would belong to the other one.");
        Assert.AreSame(old, app.Window);
        Assert.AreSame(old, child.Owner);
    }

    [TestMethod]
    public void AWindowThatClosesItselfAndFails_IsClosed()
    {
        using var app = new Reloaded(static () => new Window("Before"));
        app.Create = static () =>
        {
            var window = new Window("After");
            window.Content = new Hooked { Attached = _ => window.Close(), Detached = static () => throw new InvalidOperationException("Failed") };
            return window;
        };
        Assert.IsTrue(app.Reload());
        Assert.IsEmpty(app.Application.Windows);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AStateThatIsChosenWhileAWindowOpens_IsOnlyForThatWindow(bool fails)
    {
        using var app = new Reloaded(static () => new Window("Before"));
        app.Create = () =>
        {
            var window = new Window("After");
            window.Content = new Hooked
            {
                Attached = _ =>
                {
                    window.State = WindowState.Hidden;
                    if (fails)
                    {
                        throw new InvalidOperationException("Failed");
                    }
                },
            };
            return window;
        };
        Assert.AreEqual(!fails, app.Reload());
        app.Turn();
        Assert.AreEqual(fails ? 0 : 1, app.Platform.Log.Count(static line => line == "State Hidden"));
    }

    [TestMethod]
    public void AListenerThatEndsWhileAWindowOpens_IsGone()
    {
        using var app = new Reloaded(static () => new Window("Before"));
        var log = AppInspector.Get(app.Application).Frames;
        var listening = log.Listen();
        app.Create = () => new Window("After") { Content = new Hooked { Attached = _ => listening.Dispose() } };
        Assert.IsTrue(app.Reload());
        Assert.ThrowsExactly<InvalidOperationException>(() => log.GetStatistics(app.Window, TimeSpan.FromSeconds(1)));
    }

    [TestMethod]
    public void AVisualWithAnotherId_IsNotTheSame()
    {
        using var app = new Reloaded(static () => new Window("Test") { Content = new VStack(Create("a"), Create("b")) });
        SetOffset(0, 120);
        SetOffset(1, 240);
        app.Turn();
        app.Create = static () => new Window("Test") { Content = new VStack(Create("other"), Create("a")) };
        Assert.IsTrue(app.Reload());
        Assert.AreEqual((0, 120), (Get(0).Offset.Y, Get(1).Offset.Y));

        ScrollViewer Get(int index) => (ScrollViewer)app.Window.Content!.Children[index];

        void SetOffset(int index, double offset) => Get(index).Offset = new PointF64(0, offset);

        static ScrollViewer Create(string id) => new ScrollViewer(new Probe(20, 1000)) { Height = 100 }.Id(id);
    }

    [TestMethod]
    public void AScrollThatIsOnItsWay_IsNotLost()
    {
        using var app = new Reloaded(static () => new Window("Test") { Content = new ScrollViewer(new Probe(20, 1000)) { Height = 100 } });
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(10, 10), Scroll = new ScrollDelta(0, 1) });
        Assert.AreEqual(0, ((ScrollViewer)app.Window.Content!).Offset.Y, "The UI thread has not heard of it.");
        Assert.IsTrue(app.Reload());
        app.Turn();
        Assert.IsGreaterThan(0, ((ScrollViewer)app.Window.Content!).Offset.Y);
    }

    [TestMethod]
    public void AFrameOfTheOldWindowAfterTheChange_DoesNotShowTheNewOne()
    {
        using var app = new Reloaded(static () => new Window("Before") { Content = new Probe(20, 20) });
        app.Create = static () => new Window("After") { Content = new Probe(20, 20) };
        Assert.IsTrue(app.Reload());

        // The new window has made no scene yet.
        app.Screen.Sink.Exposed();
        app.Window.View!.Draw();
        Assert.IsFalse(app.Window.Motions.Main.Refresh(), "Nobody has seen anything of it.");
        app.Turn();
        Assert.IsTrue(app.Window.Motions.Main.Refresh());
    }

    [TestMethod]
    public void TheTimeOfAFrameDuringTheChange_IsNotLost()
    {
        var clock = new TestClock();
        using var app = new Reloaded(static () => new Window("Before") { Content = new Probe(20, 20) }, clock);
        clock.MoveTo(TimeSpan.FromSeconds(5));
        app.Window.InvalidateScene();
        app.Turn();
        app.Turn();
        app.Create = static () => new Window("After") { Content = new Probe(20, 20) };
        app.Screen.Presenting = () =>
        {
            app.Screen.Presenting = null;
            Assert.IsTrue(app.Reload());
        };
        clock.MoveTo(TimeSpan.FromSeconds(10));
        app.Screen.Sink.Exposed();
        app.Window.View!.Draw();

        // The first frame of the new window is not shown, and then the clock is that of the last one that was.
        app.Screen.Answers.Enqueue(PresentResult.Later);
        app.Turn();
        var shown = new MotionClock();
        app.Window.Motions.Main.Restore(shown);
        Assert.AreEqual(TimeSpan.FromSeconds(10), shown.Time);
    }

    [TestMethod]
    public void AListenerThatEndsWhileTheWindowIsHidden_IsNotKept()
    {
        using var app = new Reloaded(static () => new Window("Before") { Content = new Probe(20, 20) });
        app.Screen.Sink.StateChanged(WindowState.Hidden);
        app.Turn();
        app.Create = static () => new Window("After") { Content = new Probe(20, 20) };
        var recorder = Listen(app);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(recorder.IsAlive);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Listen(Reloaded app)
        {
            using var listening = AppInspector.Get(app.Application).Frames.Listen();
            Assert.IsTrue(app.Reload());
            app.Turn();
            return new WeakReference(app.Window.Frames);
        }
    }

    [TestMethod]
    public void TheTimeInWhichAWindowIsHidden_IsNoWork()
    {
        var clock = new TestClock();
        using var app = new Reloaded(static () => new Window("Before") { Content = new Probe(20, 20) }, clock);
        var log = AppInspector.Get(app.Application).Frames;
        using var listening = log.Listen();
        app.Screen.Sink.StateChanged(WindowState.Hidden);
        app.Turn();
        app.Create = static () => new Window("After") { Content = new Probe(20, 20) };
        Assert.IsTrue(app.Reload());
        app.Turn();
        clock.MoveTo(clock.Now + TimeSpan.FromMinutes(1));
        app.Screen.Sink.StateChanged(WindowState.None);
        app.Turn();
        var update = log.GetStatistics(app.Window, TimeSpan.FromSeconds(1)).LastUpdate!.Value;
        Assert.AreEqual((TimeSpan.Zero, TimeSpan.Zero), (update.Time, update.RecordTime));
    }

    [TestMethod]
    public void AWindowThatFailsWhileItOpens_LeavesTheOldCommands()
    {
        using var app = new HotReloadTests.Reloaded(() =>
        {
            Application.Current.Commands.Add(new Command("Original", static () => { }));
            return new Window("Original");
        });
        HotReload.Watch(app.Application);
        app.Create = () =>
        {
            Application.Current.Commands.Add(new Command("Replacement", static () => { }));
            return new Window("Replacement") { Content = new Hooked { Attached = static _ => throw new InvalidOperationException("Failed") } };
        };
        Assert.IsFalse(app.Reload());
        Assert.AreEqual("Original", app.Window.Title);
        Assert.AreEqual("Original", string.Join(", ", app.Application.Commands));
    }

    private sealed class Hooked : Visual
    {
        public Action? Detached { get; init; }

        protected override void OnDetached() => Detached?.Invoke();

        public Action<Visual>? Attached { get; init; }

        public Action? FocusLost { get; init; }

        public Action? Drawn { get; init; }

        public Func<bool> IsFocusableNow { get; init; } = static () => true;

        protected internal override bool IsFocusable => IsFocusableNow();

        public void InvalidateDrawing() => Group!.Invalidate();

        protected override void OnAttached() => Attached?.Invoke(this);

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(10, 10));

        protected override void OnRender(DrawContext context) => Drawn?.Invoke();

        protected internal override void OnFocusLost() => FocusLost?.Invoke();
    }
}
