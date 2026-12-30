// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>From an input to its picture, frames that came too late, and an app at rest, each with a clock that the test moves.</summary>
[TestClass]
public sealed partial class FrameNumbersTests
{
    private static readonly TimeSpan s_ever = TimeSpan.FromHours(1);

    [TestMethod]
    public void AnInput_HasItsWayToTheDisplay()
    {
        using var app = new Played(PlatformFeatures.FrameShown);
        app.Handling = () => app.Wait(3);
        app.Rendering = () => app.Wait(5);
        app.Screen.Presenting = () => app.Wait(7);
        var start = app.Now;
        app.Wait(2);
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, Time = start });
        app.Turn();
        var timing = app.Statistics.LastInput!.Value;
        Assert.IsNull(timing.Display, "The display has not told anything yet.");
        app.Wait(4);
        app.Screen.Sink.FrameShown(app.Screen.Frames[^1].Id, new FrameTiming(app.Now, Ms(8)));
        timing = app.Statistics.LastInput!.Value;
        Assert.AreEqual(InputEventKind.KeyDown, timing.Kind);
        Assert.AreEqual((Ms(2), Ms(3), Ms(5), Ms(0), Ms(0), Ms(7), Ms(4)), (timing.Queue, timing.Handler, timing.Update, timing.Wait, timing.Draw, timing.Present, timing.Display));
        Assert.AreEqual(Ms(21), timing.Total);
        Assert.AreEqual(Ms(21), app.Statistics.InputTime.Worst);
        Assert.AreEqual(app.Window.SceneNumber, timing.Scene);
        Assert.IsTrue(app.Screen.Frames[^1].WantsShown);

        // A change without an input has no way.
        app.Rendering = null;
        app.Change();
        Assert.AreEqual(timing.Scene, app.Statistics.LastInput!.Value.Scene);
    }

    [TestMethod]
    public void AnInputThatChangesNothing_IsNotCounted()
    {
        using var app = new Played(PlatformFeatures.None);
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.A });
        app.Turn();
        app.Change();
        Assert.IsNull(app.Statistics.LastInput, "The change of a later turn is not because of the key.");
        Assert.AreEqual(default, app.Statistics.InputTime);
        Assert.IsFalse(app.Screen.Frames[^1].WantsShown, "The platform cannot tell it.");
    }

    [TestMethod]
    public void TheInterval_IsAskedOnce()
    {
        using var app = new Played(PlatformFeatures.None);
        app.Change();
        Assert.IsNull(app.Statistics.RefreshInterval);
        var requests = app.Screen.Requests;
        Assert.AreEqual(1, requests);
        app.Screen.Sink.FrameDue(new FrameTiming(app.Now, Ms(8)));
        var frames = app.Screen.Frames.Count;
        app.Turn();
        Assert.AreEqual(frames, app.Screen.Frames.Count, "The answer alone draws nothing.");
        app.Screen.Presenting = () => app.Wait(3);
        app.Change();
        app.Screen.Presenting = () => app.Wait(12);
        app.Change();
        Assert.AreEqual(requests, app.Screen.Requests);
        Assert.AreEqual(Ms(8), app.Statistics.RefreshInterval);
        Assert.AreEqual(1, app.Statistics.LateFrames);
        app.Wait(100);
        var late = app.Log.GetLateFrames(app.Window, s_ever).Single();
        Assert.AreEqual((Ms(12), Ms(8), FrameStep.Present, Ms(100)), (late.PresentTime, late.Interval, late.Step, late.Age));
        Assert.IsEmpty(app.Log.GetLateFrames(app.Window, Ms(50)));

        // Another size can come with another display.
        app.Screen.Resize(500, 400);
        app.Turn();
        Assert.AreEqual(requests + 1, app.Screen.Requests);
    }

    [TestMethod]
    public void AFrameThatIsMissedInAMotion_IsCounted()
    {
        using var app = new Played(PlatformFeatures.None);
        app.Probe.Animate(new Motion(TimeSpan.FromSeconds(10)));
        app.Due();
        app.Probe.Margin = new InsetsF64(100, 0, 0, 0);
        app.Turn();
        for (var i = 0; i < 5; i++)
        {
            app.Wait(10);
            app.Due();
        }

        Assert.AreEqual(0, app.Statistics.MissedFrames);

        // The display has shown the same picture two more times.
        app.Wait(30);
        app.Due();
        Assert.AreEqual(2, app.Statistics.MissedFrames);
        app.Wait(10);
        app.Due();
        Assert.AreEqual(2, app.Statistics.MissedFrames);
    }

    [TestMethod]
    public void AHiddenWindow_MissesNoFrame()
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
        app.Wait(2000);
        app.Screen.Sink.StateChanged(WindowState.None);
        app.Turn();
        for (var i = 0; i < 3; i++)
        {
            app.Wait(10);
            app.Due();
        }

        Assert.AreEqual(0, app.Statistics.MissedFrames);
        Assert.AreEqual(Ms(10), app.Statistics.RefreshInterval);
    }

    [TestMethod]
    public void AnAppAtRest_DoesNotWake()
    {
        using var app = new Played(PlatformFeatures.None);
        app.Wait(5000);
        Assert.AreEqual(0, app.Log.GetWakes(Ms(1000)).Wakes);
        Assert.IsGreaterThanOrEqualTo(Ms(5000), app.Log.GetWakes(Ms(1000)).Quiet);
        app.Turn();
        Assert.AreEqual(0, app.Log.GetWakes(Ms(1000)).Wakes, "A turn in which nothing runs is none.");
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.A });
        app.Turn();
        app.Application.Dispatcher.Post(static () => { });
        app.Turn();
        app.Screen.Resize(300, 300);
        app.Turn();
        app.Wait(10);
        var wakes = app.Log.GetWakes(Ms(1000));
        Assert.AreEqual((3, 1, 1, 1, Ms(10)), (wakes.Wakes, wakes.ByInput, wakes.ByCode, wakes.ByWindow, wakes.Quiet));
        app.Wait(2000);
        Assert.AreEqual(0, app.Log.GetWakes(Ms(1000)).Wakes);
    }

    [TestMethod]
    public void TheOverlay_IsNoWakeOfTheApp()
    {
        var probe = new Probe(50, 20);
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 200, Content = probe });
        app.Inspector.ShowOverlay(app.Window);
        probe.Fill = ThemeColor.Signal;
        app.Turn();
        var before = app.Inspector.Frames.GetWakes(s_ever);
        app.Advance(TimeSpan.FromSeconds(10));
        var after = app.Inspector.Frames.GetWakes(s_ever);
        Assert.AreEqual(before.Wakes, after.Wakes);
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(9), after.Quiet);
    }

    [TestMethod]
    public void TheSlowestGroup_HasItsTime()
    {
        using var app = new Played(PlatformFeatures.None);
        app.Rendering = () => app.Wait(9);
        app.Change();
        var group = app.Statistics.SlowestGroup!.Value;
        Assert.AreEqual(AppInspector.Get(app.Application).GetNode(app.Window), group.Target);
        Assert.AreEqual((Ms(9), 3), (group.Time, group.Visuals));
    }

    [TestMethod]
    public void CountTree_CountsWhatIsThere()
    {
        var many = new VStack([.. Enumerable.Range(0, 30).Select(static _ => new TextBlock("Other"))]);
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(new Probe(5, 5), many) });
        var tree = app.Inspector.CountTree();
        Assert.AreEqual((1, 34, 2), (tree.Windows, tree.Visuals, tree.Groups));
        Assert.IsGreaterThan(tree.Visuals, tree.Runs);
        app.Application.Show(new Window("Other"));
        app.Turn();
        Assert.AreEqual((2, 35, 3), (app.Inspector.CountTree().Windows, app.Inspector.CountTree().Visuals, app.Inspector.CountTree().Groups));
    }

    [TestMethod]
    [DoNotParallelize]
    public void AnInputWithAListener_AllocatesNothing()
    {
        var button = new Button("Go");
        using var app = new TestApplication(() => new Window("Test") { Content = button });
        var place = app.Find<Button>().Bounds.Center;
        using var listening = app.Inspector.Frames.Listen();
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.MovePointer(place);
            app.LeavePointer();
        }));
        Assert.IsNotNull(app.Inspector.Frames.GetStatistics(app.Window, s_ever).LastInput);
    }

    private static TimeSpan Ms(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    /// <summary>An app whose test says how long each step takes.</summary>
    private sealed class Played : IDisposable
    {
        private readonly TestClock _clock = new();
        private readonly ScriptedPlatform _platform;
        private readonly ApplicationRunner _runner;
        private readonly IDisposable _listening;

        public Played(PlatformFeatures features)
        {
            _platform = new ScriptedPlatform { Features = features };
            _clock.MoveTo(TimeSpan.FromSeconds(1));
            Probe = new Slow(this);
            Panel = new VStack(Probe);
            _runner = new ApplicationRunner(_platform, new ApplicationInfo { TimeProvider = _clock }, () => Window = new Window("Test") { Content = Panel });
            Turn();
            Turn();
            Application = Application.Current;
            Probe.Focus();
            Turn();
            Log = AppInspector.Get(Application).Frames;
            _listening = Log.Listen();
        }

        public Action? Handling { get; set; }

        public Action? Rendering { get; set; }

        public Slow Probe { get; }

        public VStack Panel { get; }

        public Window Window { get; private set; } = null!;

        public Application Application { get; }

        public FrameLog Log { get; }

        public ScriptedWindow Screen => _platform.Windows[0];

        public ScriptedPlatform Platform => _platform;

        public ScriptedWindow Popup => _platform.Windows[1];

        public FrameStatistics Statistics => Log.GetStatistics(Window, s_ever);

        public TimeSpan Now => _clock.Now;

        public void Wait(double milliseconds) => _clock.MoveTo(_clock.Now + Ms(milliseconds));

        public void Turn() => _runner.Turn();

        public void Change()
        {
            Probe.Value++;
            Turn();
        }

        /// <summary>The display can take another frame, 10 ms after the last one.</summary>
        public void Due()
        {
            Screen.Sink.FrameDue(new FrameTiming(Now, Ms(10)));
            Turn();
        }

        public void Dispose()
        {
            _listening.Dispose();
            _runner.Dispose();
        }
    }

    private sealed partial class Slow(Played app) : Visual
    {
        [Bindable]
        public partial int Value { get; set; }

        public Action? Typed { get; set; }

        protected internal override bool IsFocusable => true;

        protected internal override void OnTextInput(in TextInputEvent e)
        {
            Typed?.Invoke();
            Value++;
        }

        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => new(new SizeF64(50, 20));

        protected override void OnRender(Rendering.DrawContext context)
        {
            app.Rendering?.Invoke();
            context.Fill(context.Bounds, Value % 2 == 0 ? ThemeColor.Accent : ThemeColor.Ink);
        }

        protected internal override void OnKeyDown(ref KeyEvent e)
        {
            if (e.Key == Key.Enter)
            {
                app.Handling?.Invoke();
                Value++;
            }
        }
    }
}
