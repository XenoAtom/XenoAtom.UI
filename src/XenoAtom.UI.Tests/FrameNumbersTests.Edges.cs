// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

// What several things at the same time, a long time or an unusual order do to the numbers.
public sealed partial class FrameNumbersTests
{
    [TestMethod]
    public void AnInputWhoseFrameIsForgotten_HasNoWay()
    {
        using var app = new Played(PlatformFeatures.None);
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, Time = app.Now });
        app.Turn();
        Assert.AreEqual(TimeSpan.Zero, app.Statistics.LastInput!.Value.Wait);
        for (var i = 0; i < 1001; i++)
        {
            // The same scene again
            app.Wait(10);
            app.Screen.Sink.Exposed();
            app.Turn();
        }

        Assert.IsNull(app.Statistics.LastInput);
    }

    [TestMethod]
    public void AFrameThatIsDrawnAtOnce_IsNoPartOfTheUpdate()
    {
        // The window thread can be done with it before the UI thread goes on.
        using var app = new Played(PlatformFeatures.None);
        app.Screen.Presenting = () => app.Wait(8);
        var start = app.Now;
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, Time = start });
        app.Platform.Woken = () => app.Window.View!.Draw();
        app.Turn();
        app.Platform.Woken = null;
        var timing = app.Statistics.LastInput!.Value;
        Assert.AreEqual((Ms(0), Ms(8), Ms(8)), (timing.Update, timing.Present, timing.Total));
        Assert.AreEqual(app.Now - start, timing.Total);
    }

    [TestMethod]
    public void AnotherVisualUnderTheRestingPointer_IsAnInputOfNow()
    {
        using var app = new Played(PlatformFeatures.None);
        app.Panel.Add(new Button("Go") { Width = 100, Height = 100 });
        app.Turn();
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(10, 60), Time = app.Now });
        app.Turn();
        app.Turn();
        app.Wait(14_000);
        app.Panel.Remove(app.Panel.Children[1]);
        app.Panel.Add(new Button("Other") { Width = 100, Height = 100 });
        app.Turn();
        app.Turn();
        Assert.AreEqual(InputEventKind.PointerMoved, app.Statistics.LastInput!.Value.Kind);
        Assert.AreEqual(TimeSpan.Zero, app.Statistics.LastInput!.Value.Total);
    }

    [TestMethod]
    public void PicturesThatTheDisplayHasShownLate_AreMissed()
    {
        using var app = new Played(PlatformFeatures.FrameShown);
        app.Probe.Animate(new Motion(TimeSpan.FromSeconds(10)));
        app.Due();
        app.Probe.Margin = new InsetsF64(100, 0, 0, 0);
        app.Turn();
        for (var i = 0; i < 3; i++)
        {
            app.Wait(10);
            app.Due();
        }

        // Each frame was made in time, and the display tells that they came 30 ms apart.
        var frames = app.Screen.Frames;
        app.Screen.Sink.FrameShown(frames[^2].Id, new FrameTiming(app.Now, Ms(10)));
        app.Screen.Sink.FrameShown(frames[^1].Id, new FrameTiming(app.Now + Ms(30), Ms(10)));
        Assert.AreEqual(2, app.Statistics.MissedFrames);
    }

    [TestMethod]
    public void AMotionInAHiddenWindow_MissesNothing()
    {
        using var app = new Played(PlatformFeatures.None);
        app.Probe.Animate(new Motion(TimeSpan.FromSeconds(10)));
        app.Due();
        app.Probe.Margin = new InsetsF64(100, 0, 0, 0);
        app.Turn();
        app.Wait(10);
        app.Due();
        app.Screen.Sink.StateChanged(WindowState.Hidden);
        app.Turn();
        app.Wait(500);
        app.Screen.Sink.StateChanged(WindowState.None);
        app.Turn();
        app.Due();
        app.Wait(10);
        app.Due();
        Assert.AreEqual(0, app.Statistics.MissedFrames);

        // The same when the window system refuses the frame.
        app.Screen.Answers.Enqueue(PresentResult.Hidden);
        app.Wait(10);
        app.Due();
        app.Wait(500);
        app.Screen.Sink.Exposed();
        app.Turn();
        Assert.AreEqual(0, app.Statistics.MissedFrames);
    }

    [TestMethod]
    public void TheDisplay_CanTellInAnyOrder()
    {
        using var app = new Played(PlatformFeatures.FrameShown);
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, Time = app.Now });
        app.Turn();
        var shown = app.Now + Ms(5);
        app.Change();
        var frames = app.Screen.Frames;
        app.Screen.Sink.FrameShown(frames[^1].Id, new FrameTiming(shown + Ms(10), Ms(10)));
        app.Screen.Sink.FrameShown(frames[^2].Id, new FrameTiming(shown, Ms(10)));
        Assert.AreEqual(Ms(5), app.Statistics.LastInput!.Value.Display);
    }

    [TestMethod]
    public void AText_IsAnInput()
    {
        using var app = new Played(PlatformFeatures.None);
        using var listening = AppInspector.Get(app.Application).Changes.Listen();
        app.Probe.Typed = () => app.Wait(3);
        var start = app.Now;
        app.Wait(2);
        app.Screen.Sink.TextInput(new TextInputEvent { Text = "hunter2", Time = start });
        app.Turn();
        var timing = app.Statistics.LastInput!.Value;
        Assert.IsNull(timing.Kind);
        Assert.AreEqual((Ms(2), Ms(3)), (timing.Queue, timing.Handler));
        var log = AppInspector.Get(app.Application).Changes.ToString();
        Assert.Contains("  TextInput on Slow", log);
        Assert.Contains("\n    Slow", log);
        Assert.DoesNotContain("hunter", log);
    }

    [TestMethod]
    public void TheTimeBetweenTwoInputs_IsNotOneOfTheHandlers()
    {
        using var app = new Played(PlatformFeatures.None);
        app.Handling = () => app.Wait(1);
        app.Window.Closing += _ =>
        {
            app.Wait(20);
            return default;
        };
        app.Window.Closing += static e =>
        {
            e.IsCanceled = true;
            return default;
        };
        var input = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, Time = app.Now };
        app.Screen.Sink.Input(input);
        app.Screen.Sink.CloseRequested(CloseReason.User);
        app.Screen.Sink.Input(input);
        app.Turn();
        var timing = app.Statistics.LastInput!.Value;
        Assert.AreEqual((Ms(2), Ms(20), Ms(22)), (timing.Handler, timing.Update, timing.Total));
    }

    [TestMethod]
    public void AnInputInAPopup_IsAWakeByInput()
    {
        using var app = new Played(PlatformFeatures.Popups);
        var layer = new Layer { Content = new Probe(80, 900), Anchor = app.Probe };
        layer.Open(app.Probe);
        app.Turn();
        app.Turn();
        Assert.IsTrue(layer.HasWindow);
        app.Wait(5000);
        app.Popup.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(5, 5) });
        app.Turn();
        var wakes = app.Log.GetWakes(Ms(1000));
        Assert.AreEqual((1, 1), (wakes.Wakes, wakes.ByInput));
    }

    [TestMethod]
    public void APopupThatHasToWait_CountsTheTimeUntilItIsShown()
    {
        using var app = new Played(PlatformFeatures.Popups);
        var content = new Probe(80, 900);
        var layer = new Layer { Content = content, Anchor = app.Probe };
        layer.Open(app.Probe);
        app.Turn();
        app.Turn();
        app.Handling = () => content.Fill = ThemeColor.Signal;
        app.Popup.Answers.Enqueue(PresentResult.Later);
        var start = app.Now;
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, Time = start });
        app.Turn();
        app.Wait(100);
        app.Popup.TellFrame(app.Now.TotalMilliseconds);
        app.Turn();
        var timing = app.Statistics.LastInput!.Value;
        Assert.AreEqual((Ms(100), Ms(100)), (timing.Wait, timing.Total));
    }

    [TestMethod]
    public void AScroll_IsAWakeByInput()
    {
        // The window thread has scrolled already, and only tells it.
        using var app = new Played(PlatformFeatures.None);
        app.Panel.Add(new ScrollViewer(new Probe(50, 900)) { Height = 100 });
        app.Turn();
        app.Turn();
        app.Wait(5000);
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(10, 60), Scroll = new ScrollDelta(0, 1) });
        app.Turn();
        Assert.IsGreaterThan(0, ((ScrollViewer)app.Panel.Children[1]).Offset.Y);
        var wakes = app.Log.GetWakes(Ms(1000));
        Assert.AreEqual((1, 0), (wakes.ByInput, wakes.ByWindow));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AText_IsTypedByThePerson(bool isFromProgram)
    {
        using var app = new Played(PlatformFeatures.None);
        TimeSpan? acted = TimeSpan.MinValue;
        app.Probe.Typed = () => acted = app.Window.PersonActedAt;
        var time = app.Now;
        app.Screen.Sink.TextInput(new TextInputEvent { Text = "a", Time = time, IsFromProgram = isFromProgram });
        app.Turn();
        Assert.AreEqual(isFromProgram ? null : time, acted);
        Assert.IsNull(app.Window.PersonActedAt);
    }

    [TestMethod]
    public void CodeOfTheAppInATurnOfTheOverlay_Counts()
    {
        var probe = new Probe(50, 20);
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 200, Content = probe });
        app.Inspector.ShowOverlay(app.Window);
        app.Advance(TimeSpan.FromSeconds(5));
        probe.Fill = ThemeColor.Signal;
        app.Turn();
        var before = app.Inspector.Frames.GetWakes(s_ever);
        var overlay = app.Window.Overlay!;
        var version = overlay.Version;
        app.Application.Loop.PostTool(app.Window.View!, static () => { });
        app.Application.Dispatcher.Post(static () => { });
        app.Turn();
        Assert.AreEqual((before.Wakes + 1, before.ByCode + 1), (app.Inspector.Frames.GetWakes(s_ever).Wakes, app.Inspector.Frames.GetWakes(s_ever).ByCode));
        Assert.AreEqual(version, overlay.Version);
    }

    [TestMethod]
    public void ALayerThatLeavesWithItsAnchor_IsNoSlowestGroup()
    {
        // It is recorded for the last time in the frame that closes it, because the layout hides its anchor.
        using var app = new Played(PlatformFeatures.None);
        var isShown = new State<bool>(true);
        app.Panel.Add(new Acting(() => app.Probe.IsVisible = isShown.Value));
        var content = new Acting(static () => { })
        {
            Drawn = () =>
            {
                _ = isShown.Value;
                app.Wait(9);
            },
        };
        var layer = new Layer { Content = content, Anchor = app.Probe };
        layer.Open(app.Window);
        app.Turn();
        isShown.Value = false;
        app.Turn();
        Assert.IsFalse(layer.IsOpen);
        Assert.AreEqual(app.Window.SceneNumber, app.Statistics.LastUpdate!.Value.Scene);
    }

    [TestMethod]
    public void AfterAPicture_NoGroupIsCountedTwice()
    {
        var one = new Probe(5, 5);
        var many = new VStack([.. Enumerable.Range(0, 30).Select(static _ => new TextBlock("Other"))]);
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(one, new SecretBox(), many) });
        app.Inspector.Render(default);
        using var listening = app.Inspector.Frames.Listen();
        one.Fill = ThemeColor.Signal;
        app.Turn();
        var update = app.Inspector.Frames.GetStatistics(app.Window, s_ever).LastUpdate!.Value;
        Assert.AreEqual((1, 1), (update.RecordedGroups, update.ReusedGroups));
    }

    private sealed class SecretBox : Visual
    {
        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => new(new SizeF64(10, 10));

        protected internal override void Describe(ref Accessibility.Semantics semantics) => semantics.IsSecret = true;
    }

    private sealed class Acting(Action action) : Visual
    {
        public Action? Drawn { get; init; }

        protected override void OnRender(Rendering.DrawContext context) => Drawn?.Invoke();

        protected override SizeHints OnMeasure(Rendering.MeasureContext context)
        {
            action();
            return new SizeHints(new SizeF64(10, 10));
        }
    }
}
