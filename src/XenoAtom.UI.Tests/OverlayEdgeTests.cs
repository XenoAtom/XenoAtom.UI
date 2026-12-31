// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Cases at the edges of the overlay, most of them found in a review.</summary>
[TestClass]
public sealed class OverlayEdgeTests
{
    private static readonly TimeSpan s_ever = TimeSpan.FromHours(1);

    [TestMethod]
    public void AVisualThatFails_DoesNotEndTheApp()
    {
        var failing = new Failing { Width = 50, Height = 50 };
        using var app = Create(failing);
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Statistics | OverlayContent.Visual);
        app.Turn();
        var (panel, version) = (CountPictures(app), app.Window.Overlay!.Version);

        // The test itself asks the visual too, so it only fails while the overlay does.
        app.Application.Dispatcher.Post(() =>
        {
            failing.Fails = true;
            app.Window.Dispatch(app.Window.View!, new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(10, 10) });
        });
        app.Advance(TimeSpan.FromSeconds(1));
        failing.Fails = false;
        Assert.IsTrue(app.IsRunning);
        Assert.AreEqual((panel + 1, version + 2), (CountPictures(app), app.Window.Overlay.Version), "The panel is there, and the place of the visual, as of a secret. The second picture tells that code has run.");
    }

    [TestMethod]
    public void AnOverlayThatComesDuringAMotion_GoesOn()
    {
        var probe = new Probe(20, 20).Animate(new Motion(TimeSpan.FromSeconds(10)));
        using var app = Create(new VStack(probe));
        using var listening = app.Inspector.Frames.Listen();
        app.Turn();
        probe.Margin = new InsetsF64(100, 0, 0, 0);
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(1));
        app.Inspector.ShowOverlay(app.Window);
        app.Turn();
        var version = app.Window.Overlay!.Version;
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.IsGreaterThan(version + 3, app.Window.Overlay.Version);
        Assert.IsLessThanOrEqualTo(version + 9, app.Window.Overlay.Version, "At most four times a second");
    }

    [TestMethod]
    public void AnOverlayThatIsGone_IsNotKept()
    {
        using var app = Create(new Probe(20, 20));
        using var listening = app.Inspector.Frames.Listen();
        var overlay = ShowAndHide(app);

        // No turn between: the next frame would let go of the overlay, and at rest there is none.
        for (var i = 0; i < 10 && overlay.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.IsFalse(overlay.IsAlive);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference ShowAndHide(TestApplication app)
        {
            app.Inspector.ShowOverlay(app.Window);
            ((Probe)app.Window.Content!).Fill = ThemeColor.Signal;
            app.Turn();
            app.Advance(TimeSpan.FromSeconds(3));
            var overlay = new WeakReference(app.Window.Overlay);
            app.Inspector.HideOverlay(app.Window);
            return overlay;
        }
    }

    [TestMethod]
    public void AGroupThatIsHidden_WasNotRecorded()
    {
        var many = new VStack([.. Enumerable.Range(0, 30).Select(static _ => new TextBlock("Other"))]);
        var panel = new VStack(many);
        using var app = Create(panel);
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Redraws);
        app.Advance(TimeSpan.FromSeconds(3));
        app.Run(() =>
        {
            many.Group!.Invalidate();
            panel.IsVisible = false;
        });
        app.Turn();
        Assert.DoesNotContain(many, ((StatisticsOverlay)app.Window.Overlay!).Redraws.Keys);
    }

    [TestMethod]
    public void AnOverlayForAWindowThatOpens_ListensOnlyOnce()
    {
        using var app = Create(new Probe(50, 50));
        app.Inspector.ShowOverlay(app.Window);
        Window? other = null;
        other = new Window("Other") { Content = new Attached(() => app.Inspector.ShowOverlay(other!)) };
        app.Application.Show(other);
        app.Turn();
        Assert.IsTrue(app.Inspector.IsOverlayShown(other));
        app.Inspector.HideOverlay(other);
        app.Inspector.HideOverlay(app.Window);
        Assert.IsNull(app.Window.Frames);

        var failing = new Window("Failing") { Content = null };
        failing.Content = new Attached(() =>
        {
            app.Inspector.ShowOverlay(failing);
            throw new NotSupportedException();
        });
        Assert.ThrowsExactly<NotSupportedException>(() => app.Application.Show(failing));
        Assert.IsNull(failing.Overlay);
        Assert.IsNull(failing.Frames);
        app.Turn();
        Assert.IsNull(app.Window.Frames, "Nobody listens any more.");
    }

    [TestMethod]
    public void AnOverlayThatComesAndGoes_IsNoFrame()
    {
        using var app = Create(new Probe(50, 50));
        using var listening = app.Inspector.Frames.Listen();
        app.Application.Dispatcher.Post(() =>
        {
            app.Inspector.ShowOverlay(app.Window);
            app.Window.Frame();
            app.Inspector.HideOverlay(app.Window);
        });
        app.Turn();
        Assert.AreEqual(0, Count(app));
    }

    [TestMethod]
    public void AnExposedWindow_CountsAlsoWithAnotherOverlay()
    {
        using var app = Create(new Probe(50, 50));
        using var listening = app.Inspector.Frames.Listen();
        app.Application.Dispatcher.Post(() =>
        {
            app.Inspector.ShowOverlay(app.Window);
            app.Window.View!.Exposed();
        });
        app.Turn();
        Assert.AreEqual(1, Count(app));
    }

    [TestMethod]
    public void AFrameThatComesLate_IsInThePanel()
    {
        var clock = new TestClock();
        var platform = new ScriptedPlatform();
        var probe = new Probe(50, 50);
        using var runner = new ApplicationRunner(platform, new ApplicationInfo { TimeProvider = clock }, () => new Window("Test") { Content = probe });
        Turn();
        var window = Application.Current.Windows[0];
        AppInspector.Get(Application.Current).ShowOverlay(window);
        Turn();

        // The display has no image for the frame of the app, and gives one much later.
        platform.Windows[0].Answers.Enqueue(PresentResult.Later);
        probe.Fill = ThemeColor.Signal;
        Turn();
        for (var i = 0; i < 8; i++)
        {
            Wait();
        }

        var version = window.Overlay!.Version;
        Wait();
        Assert.AreEqual(version, window.Overlay.Version, "It is at rest.");
        platform.Windows[0].Sink.FrameDue(new FrameTiming(default, TimeSpan.FromMilliseconds(8)));
        Turn();
        for (var i = 0; i < 8; i++)
        {
            Wait();
        }

        Assert.AreEqual(version + 2, window.Overlay.Version, "One picture with the frame, and one that tells of the rest.");

        void Turn()
        {
            for (var i = 0; i < 3; i++)
            {
                runner.Turn();
            }
        }

        void Wait()
        {
            clock.MoveTo(clock.Now + TimeSpan.FromMilliseconds(250));
            clock.RunDueTimers();
            Turn();
        }
    }

    [TestMethod]
    public void TheKey_IsNotSplit()
    {
        var keys = new Keys();
        using var app = Create(keys);
        app.Inspector.OverlayKey = Key.F12;
        keys.Focus();
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.F12, Modifiers = KeyModifiers.Control });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.F12 });
        CollectionAssert.AreEqual(new[] { "+F12", "-F12" }, keys.Seen);
        Assert.IsFalse(app.Inspector.IsOverlayShown(app.Window));
        keys.Seen.Clear();
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.F12 });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.F12, Modifiers = KeyModifiers.Shift });
        Assert.IsEmpty(keys.Seen);
        Assert.IsTrue(app.Inspector.IsOverlayShown(app.Window));

        // The app has got the first half, so it gets the second one too.
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.F11 });
        app.Inspector.OverlayKey = Key.F11;
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.F11 });
        CollectionAssert.AreEqual(new[] { "+F11", "-F11" }, keys.Seen);
    }

    [TestMethod]
    public void AKeyThatTypes_IsRefused()
    {
        using var app = Create(new Probe(50, 50));
        foreach (var key in new[] { Key.A, Key.Space, Key.D1, Key.Comma, Key.Enter, Key.Tab, Key.None, Key.Escape })
        {
            Assert.ThrowsExactly<ArgumentException>(() => app.Inspector.OverlayKey = key, $"{key}");
        }

        app.Inspector.OverlayKey = Key.F1;
        app.Inspector.OverlayKey = Key.F24;
        app.Inspector.OverlayKey = null;
    }

    [TestMethod]
    public void APointerThatRests_HasItsVisual()
    {
        var button = new Button("Go") { Width = 100, Height = 50 };
        using var app = Create(button);
        app.Inspector.OverlayKey = Key.F12;
        app.MovePointer(new PointF64(10, 10));
        app.PressKey(Key.F12);
        app.PressKey(Key.F12);
        Assert.AreEqual(2, CountPictures(app), "The panel and the mark.");
    }

    [TestMethod]
    public void ABlockedWindow_IsNotAsked()
    {
        using var app = Create(new Probe(50, 50));
        app.Inspector.OverlayKey = Key.F12;
        app.Application.Show(new Window("Question") { IsModal = true, Owner = app.Window });
        app.Turn();
        app.Window.Dispatch(app.Window.View!, new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.F12 });
        Assert.IsFalse(app.Inspector.IsOverlayShown(app.Window));
    }

    [TestMethod]
    public void AMarginFromRightToLeft_IsAtTheRight()
    {
        var probe = new Probe(50, 50) { Margin = new InsetsF64(20, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Start };
        using var app = Create(new VStack(probe) { FlowDirection = FlowDirection.RightToLeft });
        var bounds = SnapshotBuilder.GetBounds(probe);
        var plain = app.Capture();
        app.MovePointer(bounds.Center);
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Statistics | OverlayContent.Visual);
        app.MovePointer(new PointF64(bounds.Center.X + 1, bounds.Center.Y));
        app.Advance(TimeSpan.FromSeconds(1));
        var changes = BitmapComparison.Compare(plain, app.Capture()).Regions.Where(region => region.Top < 60).ToArray();
        Assert.IsTrue(changes.Any(region => region.Right >= bounds.Right + 19), "The space is at the right.");
        Assert.IsFalse(changes.Any(region => region.Left < bounds.Left - 2), "And not at the left.");
    }

    [TestMethod]
    public void AnotherContent_DoesNotDrawTwice()
    {
        using var app = Create(new Probe(50, 50));
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Statistics | OverlayContent.Visual);
        app.Turn();
        var version = app.Window.Overlay!.Version;
        app.MovePointer(new PointF64(10, 10));
        app.Advance(TimeSpan.FromMilliseconds(249));
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Statistics);
        app.Advance(TimeSpan.FromMilliseconds(100));
        Assert.AreEqual(version + 1, app.Window.Overlay!.Version);
    }

    [TestMethod]
    public void ALongId_StaysInTheWindow()
    {
        var probe = new Probe(50, 50) { Id = new string('w', 150) };
        using var app = Create(probe);
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Statistics | OverlayContent.Visual);
        app.MovePointer(new PointF64(10, 10));
        app.Advance(TimeSpan.FromSeconds(1));
        var scene = new Scenes.Scene();
        app.Window.Overlay!.AddTo(scene);
        var panel = scene.Nodes[^1];
        Assert.IsGreaterThan(0, panel.Offset.X);
        Assert.IsLessThanOrEqualTo(app.Window.Size.Width, panel.Offset.X + panel.Segment.Recorder.Bounds.Right);
        scene.Reset(default, default, 0, 0);
    }

    [TestMethod]
    public void TheBars_AreAboutTheSameTimeAsTheNumbers()
    {
        var probe = new Probe(50, 50);
        using var app = Create(probe);
        using var listening = app.Inspector.Frames.Listen();
        Change(app, probe);
        app.Advance(TimeSpan.FromSeconds(5));
        Change(app, probe);
        var times = new TimeSpan[10];
        Assert.AreEqual(1, app.Inspector.Frames.CopyFrameTimes(app.Window, TimeSpan.FromSeconds(2), times));
        Assert.AreEqual(2, app.Inspector.Frames.CopyFrameTimes(app.Window, s_ever, times));
    }

    private static int CountPictures(TestApplication app)
    {
        var scene = new Scenes.Scene();
        app.Window.Overlay!.AddTo(scene);
        var count = scene.Nodes.Length;
        scene.Reset(default, default, 0, 0);
        return count;
    }

    private static int Count(TestApplication app) => app.Inspector.Frames.GetStatistics(app.Window, s_ever).Frames;

    private static void Change(TestApplication app, Probe probe)
    {
        probe.Fill = probe.Fill == ThemeColor.Accent ? ThemeColor.Signal : ThemeColor.Accent;
        app.Turn();
    }

    private static TestApplication Create(Visual content) => new(() => new Window("Test") { Width = 400, Height = 200, Content = content }, Moving.Options);

    private sealed class Failing : Visual
    {
        public bool Fails { get; set; }

        protected internal override void Describe(ref Semantics semantics)
        {
            if (Fails)
            {
                throw new NotSupportedException();
            }
        }
    }

    private sealed class Attached(Action action) : Visual
    {
        protected override void OnAttached() => action();
    }

    private sealed class Keys : Visual
    {
        public List<string> Seen { get; } = [];

        protected internal override bool IsFocusable => true;

        protected internal override void OnKeyDown(ref KeyEvent e) => Seen.Add($"+{e.Key}");

        protected internal override void OnKeyUp(ref KeyEvent e) => Seen.Add($"-{e.Key}");
    }
}
