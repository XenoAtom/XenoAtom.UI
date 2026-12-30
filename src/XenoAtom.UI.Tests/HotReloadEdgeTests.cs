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

    private sealed class Hooked : Visual
    {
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
