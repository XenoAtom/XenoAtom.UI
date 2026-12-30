// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>How old the inputs are that a picture answers, when it answers several of them.</summary>
[TestClass]
[DoNotParallelize]
public sealed class InputDelayTests
{
    [TestMethod]
    public void MovesOfOnePicture_HaveTheTimeOfTheFirst_AndOfTheNewest()
    {
        var place = new State<double>(0);
        using var app = new Shown(new Area(place));
        app.Screen.CanPresent = false;
        app.Send(InputEventKind.PointerMoved, 10);
        app.Wait(3);
        app.Send(InputEventKind.PointerMoved, 20);
        app.Wait(4);
        app.Send(InputEventKind.PointerMoved, 30);
        app.Wait(2);
        app.Free();
        Assert.AreEqual(30, place.Value);
        var timing = app.Statistics.LastInput!.Value;
        Assert.AreEqual((InputEventKind.PointerMoved, Ms(9), Ms(7), Ms(2)), (timing.Kind, timing.Total, timing.Gathered, timing.Newest));
        Assert.AreEqual((Ms(9), Ms(2)), (app.Statistics.InputTime.Worst, app.Statistics.NewestInputTime.Worst));
    }

    [TestMethod]
    public void AThumbThatTheWindowThreadMoves_HasItsTime()
    {
        var viewer = new ScrollViewer(new Probe(50, 1000));
        using var app = new Shown(viewer);
        app.Send(InputEventKind.PointerPressed, 295, 10);
        app.Run.Turn();
        app.Screen.CanPresent = false;
        app.Send(InputEventKind.PointerMoved, 295, 20);
        app.Wait(5);
        app.Send(InputEventKind.PointerMoved, 295, 30);
        app.Wait(1);
        app.Free();
        Assert.IsGreaterThan(0, viewer.Offset.Y);
        var timing = app.Statistics.LastInput!.Value;
        Assert.AreEqual((InputEventKind.PointerMoved, Ms(6), Ms(5), Ms(1)), (timing.Kind, timing.Total, timing.Gathered, timing.Newest));
    }

    [TestMethod]
    public void AThumbWhoseFrameHasToWait_KeepsItsTime()
    {
        using var app = new Shown(new ScrollViewer(new Probe(50, 1000)));
        app.Send(InputEventKind.PointerPressed, 295, 10);
        app.Run.Turn();
        app.Screen.CanPresent = false;
        app.Send(InputEventKind.PointerMoved, 295, 20);
        app.Wait(5);
        app.Screen.Answers.Enqueue(PresentResult.Later);
        app.Free();
        app.Wait(3);
        app.Free();
        Assert.AreEqual((InputEventKind.PointerMoved, Ms(8)), (app.Statistics.LastInput!.Value.Kind, app.Statistics.LastInput!.Value.Total));
    }

    [TestMethod]
    public void AThumbWhoseFrameNobodySees_HasNoTime()
    {
        using var app = new Shown(new ScrollViewer(new Probe(50, 1000)));
        app.Send(InputEventKind.PointerPressed, 295, 10);
        app.Run.Turn();
        app.Screen.CanPresent = false;
        app.Send(InputEventKind.PointerMoved, 295, 20);
        app.Screen.Answers.Enqueue(PresentResult.Later);
        app.Free();
        app.Screen.Sink.StateChanged(WindowState.Hidden);
        app.Run.Turn();
        app.Wait(30_000);
        app.Screen.Sink.StateChanged(WindowState.None);
        app.Screen.Sink.Exposed();
        app.Free();
        Assert.IsLessThan(Ms(1000), app.Statistics.InputTime.Worst);
    }

    [TestMethod]
    public void SomethingThatComesUnderAPointerAtRest_HasNoOldTime()
    {
        var (place, other) = (new State<double>(0), new State<double>(0));
        var isThere = new State<bool>(false);
        using var app = new Shown(new VStack(new Area(place).IsVisible(() => !isThere.Value), new Area(other)));
        app.Screen.CanPresent = false;
        app.Send(InputEventKind.PointerMoved, 10);
        app.Wait(1);
        app.Send(InputEventKind.PointerMoved, 11);
        app.Free();
        app.Wait(14_000);
        isThere.Value = true;
        app.Run.Turn();
        app.Run.Turn();
        Assert.AreEqual(11, other.Value);
        Assert.IsLessThan(Ms(1000), app.Statistics.InputTime.Worst);
    }

    [TestMethod]
    public void ScenesOfOnePicture_CountOnce()
    {
        var place = new State<double>(0);
        using var app = new Shown(new Area(place));
        app.Screen.CanPresent = false;

        // A pen is not held, so each point makes a scene of its own.
        app.SendPen(10);
        app.Run.Turn();
        app.Wait(8);
        app.SendPen(20);
        app.Run.Turn();
        app.Wait(1);
        app.Free();
        Assert.AreEqual((Ms(9), Ms(1)), (app.Statistics.InputTime.Worst, app.Statistics.NewestInputTime.Worst));
    }

    [TestMethod]
    public void TheTimeOfTheDisplay_IsKnownWhenTheWindowSystemTellsIt()
    {
        using var app = new Shown(new Area(new State<double>(0)));
        app.Send(InputEventKind.PointerMoved, 10);
        app.Run.Turn();
        Assert.IsNull(app.Statistics.DisplayTime);
        app.Tell(12);
        Assert.AreEqual(Ms(12), app.Statistics.DisplayTime!.Value.Worst);
        Assert.AreEqual(Ms(12), app.Statistics.LastInput!.Value.Display);
    }

    [TestMethod]
    public void ASeamThatIsDragged_NeedsOneSceneForEachPicture()
    {
        var splitter = new Splitter(new Probe(50, 50), new Probe(50, 50));
        using var app = new Shown(splitter);
        var seam = splitter.Children.ToArray().OfType<SplitterHandle>().Single();
        var x = seam.GetPositionInWindow().X + (seam.Size.Width / 2);
        app.Send(InputEventKind.PointerMoved, x, 20);
        app.Send(InputEventKind.PointerPressed, x, 20);
        app.Run.Turn();
        for (var i = 1; i <= 5; i++)
        {
            var scene = app.Window.SceneNumber;
            app.Screen.CanPresent = false;
            app.Send(InputEventKind.PointerMoved, x + (12 * i), 20);
            app.Free();
            Assert.AreEqual(x + (12 * i), seam.GetPositionInWindow().X + (seam.Size.Width / 2), 1);
            Assert.AreEqual(scene + 1, app.Window.SceneNumber, "What is under the pointer now does not matter while a button is down.");
        }
    }

    [TestMethod]
    public void AThumbThatIsDragged_AllocatesNothing()
    {
        using var app = new Shown(new ScrollViewer(new Probe(50, 1000)));
        app.Send(InputEventKind.PointerPressed, 295, 10);
        app.Run.Turn();
        for (var i = 0; i < 60; i++)
        {
            Drag(i);
        }

        // The list of the frames in the window of this test grows now and then.
        app.Screen.Frames.Clear();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 20; i++)
        {
            Drag(i);
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Drag(int i)
        {
            app.Screen.CanPresent = false;
            app.Send(InputEventKind.PointerMoved, 295, 10 + i);
            app.Send(InputEventKind.PointerMoved, 295, 11 + i);
            app.Wait(8);
            app.Free();
        }
    }

    private static TimeSpan Ms(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    private sealed class Area(State<double> place) : Visual
    {
        protected internal override bool IsPointerTarget => true;

        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => new(new SizeF64(300, 100));

        protected override void OnRender(Rendering.DrawContext context) => context.Fill(new RectF64(0, 0, place.Value, 10), ThemeColor.Ink);

        protected internal override void OnPointerMoved(ref PointerEvent e) => place.Value = e.GetPosition(this).X;
    }

    private sealed class Shown : IDisposable
    {
        private readonly TestClock _clock = new();
        private readonly IDisposable _listening;
        private readonly FrameLog _log;
        private bool _isHeld;

        public Shown(Visual content)
        {
            _clock.MoveTo(TimeSpan.FromSeconds(1));
            Window = new Window("Test") { Width = 300, Height = 100, Content = content };
            Run = new ScriptedRun(new ScriptedPlatform(), Window, _clock);
            Run.Turn();
            _log = AppInspector.Get(Application.Current).Frames;
            _listening = _log.Listen();
        }

        public Window Window { get; }

        public ScriptedRun Run { get; }

        public ScriptedWindow Screen => Run.Platform.Windows[0];

        public FrameStatistics Statistics => _log.GetStatistics(Window, TimeSpan.FromHours(1));

        public void Wait(double milliseconds) => _clock.MoveTo(_clock.Now + Ms(milliseconds));

        public void Send(InputEventKind kind, double x, double y = 5)
        {
            _isHeld |= kind == InputEventKind.PointerPressed;
            Screen.Sink.Input(new InputEvent
            {
                Kind = kind, Position = new PointF64(x, y), Time = _clock.Now, HeldButtons = _isHeld ? PointerButtons.Left : 0,
                Button = kind == InputEventKind.PointerPressed ? PointerButton.Left : PointerButton.None,
            });
        }

        public void SendPen(double x) => Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, PointerKind = PointerKind.Pen, Position = new PointF64(x, 5), Time = _clock.Now });

        /// <summary>The display shows the last frame some time later.</summary>
        public void Tell(double milliseconds)
        {
            Wait(milliseconds);
            Screen.Sink.FrameShown(Screen.Frames[^1].Id, new FrameTiming(_clock.Now, default));
        }

        public void Free()
        {
            Screen.CanPresent = true;
            if (Screen.IsFrameWanted)
            {
                Screen.TellFrame(_clock.Now.TotalMilliseconds);
            }

            Run.Turn();
        }

        public void Dispose()
        {
            _listening.Dispose();
            Run.Dispose();
        }
    }
}
