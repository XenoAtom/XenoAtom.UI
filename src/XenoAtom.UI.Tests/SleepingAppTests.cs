// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Tests;

/// <summary>What goes on while a handler of the application works, with two real threads.</summary>
[TestClass]
public sealed class SleepingAppTests
{
    private const int Interval = 8;
    private static readonly Motion s_second = new(TimeSpan.FromSeconds(1));

    [TestMethod]
    public void PaneLoopAndLayer_MissNoFrame()
    {
        var app = new App(Pulse.Breathe(s_second, .2));
        using var run = new ThreadedRun(() => app.Window);
        run.Run(app.Start);
        run.FallAsleep();
        var (frames, last) = (run.Window.Frames.Count, app.GetPlaces());
        for (var i = 1; i <= 125; i++)
        {
            run.Time.Advance(TimeSpan.FromMilliseconds(Interval));
            run.Window.TellFrame(GetNow(run.Time));
            run.Turn();
            Assert.HasCount(frames + i, run.Window.Frames);
            var places = app.GetPlaces();
            Assert.IsGreaterThan(last.Pane, places.Pane, $"Frame {i}");
            Assert.IsGreaterThan(last.Layer, places.Layer, $"Frame {i}");
            last = places;
        }

        Assert.AreEqual(100, last.Pane, 2);

        // The loop goes on after the others.
        for (var i = 0; i < 300; i++)
        {
            run.Time.Advance(TimeSpan.FromMilliseconds(Interval));
            run.Window.TellFrame(GetNow(run.Time));
            run.Turn();
        }

        Assert.HasCount(frames + 425, run.Window.Frames);
        Assert.AreEqual(100, app.GetPlaces().Pane);
        run.WakeUp();
    }

    [TestMethod]
    public void Blink_GoesOn()
    {
        var app = new App(Pulse.Blink(s_second));
        using var run = new ThreadedRun(() => app.Window);
        run.FallAsleep();
        var frames = run.Window.Frames.Count;
        for (var i = 0; i < 200; i++)
        {
            run.Time.Advance(TimeSpan.FromMilliseconds(50));
            run.Turn();
        }

        Assert.HasCount(frames + 20, run.Window.Frames, "Two for each of ten seconds, and nothing between them.");
        run.WakeUp();
    }

    /// <summary>A form with 200 rows scrolls at the rate of the display while a handler sleeps: with a wheel, with a finger that throws, and with the thumb.</summary>
    [TestMethod]
    public void Form_Scrolls()
    {
        var viewer = ScrollTests.CreateRows(200);
        using var run = new ThreadedRun(() => new Window("Test") { Width = 400, Height = 100, Content = viewer }.WithAnimatedControls());
        run.FallAsleep();
        var frames = run.Window.Frames.Count;
        var top = GetTop();
        Assert.AreEqual(0, top);
        for (var i = 1; i <= 60; i++)
        {
            Tick();
            if (i % 10 == 1)
            {
                Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(20, 50), Scroll = new ScrollDelta(0, 3) { Source = ScrollSource.Wheel } });
            }

            if (run.Window.IsFrameWanted)
            {
                run.Window.TellFrame(GetNow(run.Time));
            }

            run.Turn();
            var next = GetTop();
            Assert.IsLessThan(top, next, $"Frame {i}");
            top = next;
        }

        Assert.IsGreaterThanOrEqualTo(frames + 60, run.Window.Frames.Count);
        Finish();
        Assert.AreEqual(-6 * 3 * 54, GetTop());

        // A finger throws it to another place, and the thumb goes to the end.
        Touch(InputEventKind.PointerPressed, 90);
        for (var y = 80; y >= 20; y -= 10)
        {
            Tick();
            Touch(InputEventKind.PointerMoved, y);
        }

        Tick();
        Touch(InputEventKind.PointerReleased, 20);
        var hand = GetTop();
        Finish();
        Assert.IsLessThan(hand - 100, GetTop());
        var thumb = 2 + (-GetTop() / 3900 * (96 - 24));
        Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(394, thumb + 5), Button = PointerButton.Left });
        Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(394, 99) });
        run.Turn();
        Assert.AreEqual(-3900, GetTop());

        // When the app wakes up, it hears where the content is.
        run.WakeUp();
        var offset = 0d;
        run.Run(() => offset = viewer.Offset.Y);
        Assert.AreEqual(3900, offset);
        Assert.AreEqual(-3900, GetTop());

        void Tick() => run.Time.Advance(TimeSpan.FromMilliseconds(Interval));

        void Send(in InputEvent input) => run.Window.Sink.Input(input);

        void Touch(InputEventKind kind, double y)
        {
            Send(new InputEvent { Kind = kind, Position = new PointF64(20, y), PointerKind = PointerKind.Touch, PointerId = 3, Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left });
            run.Turn();
        }

        void Finish()
        {
            for (var i = 0; run.Window.IsFrameWanted; i++)
            {
                Assert.IsLessThan(1000, i, "It must end.");
                Tick();
                run.Window.TellFrame(GetNow(run.Time));
                run.Turn();
            }
        }

        double GetTop()
        {
            var scene = viewer.Window!.View!.Scenes.Shown;
            return scene.GetShownPlace(scene.FindGroup(viewer.UntrackedContent!.Number)).Offset.Y;
        }
    }

    /// <summary>One thread that does everything and two of which one sleeps show the same.</summary>
    [TestMethod]
    [DataRow(PresentResult.Shown)]
    [DataRow(PresentResult.Later)]
    [DataRow(PresentResult.Again)]
    [DataRow(PresentResult.Hidden)]
    public void OneThreadAndTwo_ShowTheSame(PresentResult answer)
    {
        var one = new App(pulse: null);
        List<(double Pane, double Layer)> expected;
        var time = new ManualTime();
        using (var run = new ScriptedRun(new ScriptedPlatform(), one.Window, time))
        {
            run.Turn();
            one.Start();
            run.Turn();
            expected = Play(one, run.Window, time, run.Turn, answer);
        }

        var two = new App(pulse: null);
        using var threaded = new ThreadedRun(() => two.Window);
        threaded.Run(two.Start);
        threaded.FallAsleep();
        CollectionAssert.AreEqual(expected, Play(two, threaded.Window, threaded.Time, threaded.Turn, answer));
        Assert.AreEqual(100, expected[^1].Pane);
        Assert.IsGreaterThan(expected[0].Layer + 20, expected[^1].Layer);
        threaded.WakeUp();
    }

    private static List<(double Pane, double Layer)> Play(App app, ScriptedWindow window, ManualTime time, Action turn, PresentResult answer)
    {
        var places = new List<(double, double)>();
        for (var i = 0; i < 400; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(Interval));
            if (i is 3 or 20)
            {
                window.Answers.Enqueue(answer);
            }

            if (answer == PresentResult.Hidden && i is 30 or 50)
            {
                window.Sink.StateChanged(i == 30 ? WindowState.Hidden : WindowState.None);
            }

            if (window.IsFrameWanted)
            {
                window.TellFrame(GetNow(time));
            }

            turn();
            if (answer == PresentResult.Hidden && i is 5 or 25)
            {
                window.Sink.StateChanged(WindowState.None);
            }

            places.Add(app.GetPlaces());
        }

        return places;
    }

    private static double GetNow(TimeProvider time) => ApplicationInfo.GetTime(time).TotalMilliseconds;

    private sealed class App
    {
        private readonly Probe _room = new(0, 10);
        private readonly Probe _pane = new(20, 10) { Fill = ThemeColor.Ink };
        private readonly Probe _menu = new(40, 40) { Fill = ThemeColor.Ink };
        private readonly Layer _layer;

        public App(Pulse? pulse)
        {
            Window = new Window("Test")
            {
                Width = 400,
                Height = 100,
                Content = new HStack(_room, _pane.Animate(s_second), new Lamp { Pulse = pulse, Width = 10, Height = 10 }),
            };
            _layer = new Layer { Content = _menu, Anchor = _room };
            _layer.SetTransition(Transition.Slide(0, -30), s_second, s_second);
        }

        public Window Window { get; }

        /// <summary>A pane moves by 100, and a layer comes from above.</summary>
        public void Start()
        {
            _room.Wanted = new SizeF64(100, 10);
            _layer.Open(_room);
        }

        /// <summary>Gets what the user sees. The window thread calls it.</summary>
        public (double Pane, double Layer) GetPlaces()
        {
            var scene = Window.View!.Scenes.Shown;
            return (GetPlace(_pane).Left, GetPlace(_layer).Top);

            RectF64 GetPlace(Visual visual)
            {
                var number = scene.FindGroup(visual.Number);
                return number < 0 ? default : scene.GetShownBounds(new SceneArea(number, RectF64.FromSize(0, 0, 1, 1)));
            }
        }
    }

    private sealed class Lamp : Control
    {
        public Pulse? Pulse { get; init; }

        protected override ControlRenderer GetRenderer(Skin skin) => Renderer.Default;

        private sealed class Renderer : ControlRenderer<Lamp>
        {
            public static Renderer Default { get; } = new();

            public override void Render(Lamp control, DrawContext context)
            {
                if (control.Pulse is { } pulse)
                {
                    using (context.Pulsing(pulse))
                    {
                        context.Fill(context.Bounds, ThemeColor.Ink);
                    }
                }
            }
        }
    }
}
