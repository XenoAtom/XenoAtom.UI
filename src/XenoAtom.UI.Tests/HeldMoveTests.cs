// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>While a frame waits for the display, a move of the pointer waits for the next one. What comes after it finds the pointer at its newest place.</summary>
[TestClass]
public sealed partial class HeldMoveTests
{
    [TestMethod]
    public void Moves_WhileAFrameWaits_ComeOnce_WithTheNextFrame()
    {
        using var app = new Shown();
        app.Move(10);
        app.Move(11);
        app.Move(12);
        app.Run.Turn();
        app.AssertLog();
        Assert.IsTrue(app.Screen.IsFrameWanted);
        app.Free();
        app.AssertLog("PointerMoved 12");
        Assert.IsFalse(app.Screen.IsFrameWanted, "At rest nothing runs.");
    }

    [TestMethod]
    public void AValueOfAnotherThread_ComesWithTheFrame_WhileAMoveWaits()
    {
        using var app = new Shown();
        var value = new LiveState<int>(0);
        app.Screen.CanPresent = true;
        app.Content.Shown = value;
        app.Run.Turn();
        value.Set(1);
        app.Run.Turn();
        Assert.AreEqual(1, app.Content.Drawn, "After a rest it comes at once.");
        app.Screen.CanPresent = false;
        app.Move(10);
        value.Set(2);
        app.Run.Turn();
        Assert.AreEqual(1, app.Content.Drawn);
        app.AssertLog();
        app.Free();
        Assert.AreEqual(2, app.Content.Drawn);
        app.AssertLog("PointerMoved 10");
    }

    [TestMethod]
    public void AMove_WithRoomForAFrame_ComesAtOnce()
    {
        using var app = new Shown();
        app.Screen.CanPresent = true;
        app.Move(10);
        app.Run.Turn();
        app.AssertLog("PointerMoved 10");
    }

    [TestMethod]
    [DataRow(InputEventKind.PointerPressed)]
    [DataRow(InputEventKind.PointerReleased)]
    [DataRow(InputEventKind.PointerScrolled)]
    [DataRow(InputEventKind.KeyDown)]
    public void AnotherInput_ComesAfterTheNewestMove(InputEventKind kind)
    {
        using var app = new Shown();
        if (kind == InputEventKind.PointerReleased)
        {
            app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(9, 5), Button = PointerButton.Left, HeldButtons = PointerButtons.Left, Time = app.Now });
            app.Run.Turn();
            app.Log.Clear();
        }

        app.Move(10, kind == InputEventKind.PointerReleased);
        app.Move(20, kind == InputEventKind.PointerReleased);
        app.Screen.Sink.Input(new InputEvent { Kind = kind, Key = kind == InputEventKind.KeyDown ? Key.A : default, Position = new PointF64(21, 5), Button = PointerButton.Left, Time = app.Now });
        app.Run.Turn();
        app.AssertLog("PointerMoved 20", kind == InputEventKind.KeyDown ? "KeyDown" : $"{kind} 21");
        app.Free();
        app.AssertLog("PointerMoved 20", kind == InputEventKind.KeyDown ? "KeyDown" : $"{kind} 21");
    }

    [TestMethod]
    public void AText_ComesAfterTheNewestMove()
    {
        using var app = new Shown();
        app.Move(10);
        app.Screen.Sink.TextInput(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "a", Time = app.Now });
        app.Run.Turn();
        app.AssertLog("PointerMoved 10", "Text");
    }

    [TestMethod]
    public void MovesWithAnotherButton_AreNotOne()
    {
        using var app = new Shown();
        app.Move(10);
        app.Move(20, isHeld: true);
        app.Move(30, isHeld: true);
        app.Run.Turn();
        app.AssertLog("PointerMoved 10");
        app.Free();
        app.AssertLog("PointerMoved 10", "PointerMoved 30");
    }

    [TestMethod]
    public void APen_AndAProgram_GiveEachMove()
    {
        using var app = new Shown();
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, PointerKind = PointerKind.Pen, Position = new PointF64(10, 5) });
        app.Run.Turn();
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, PointerKind = PointerKind.Pen, Position = new PointF64(11, 5) });
        app.Run.Turn();
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, IsFromProgram = true, Position = new PointF64(12, 5) });
        app.Run.Turn();
        app.AssertLog("PointerMoved 10", "PointerMoved 11", "PointerMoved 12");
    }

    [TestMethod]
    [DataRow(PresentResult.Hidden)]
    [DataRow(PresentResult.Shown)]
    public void AFrameOfTheSystem_TakesTheMove(PresentResult result)
    {
        using var app = new Shown();
        app.Move(10);
        app.Screen.Answers.Enqueue(result);
        app.Screen.Sink.Exposed();
        app.Screen.Sink.DrawNow();
        app.Run.Turn();
        app.AssertLog("PointerMoved 10");
    }

    [TestMethod]
    public void AWindowThatIsHidden_TakesTheMoveBefore()
    {
        using var app = new Shown();
        app.Move(10);
        app.Screen.Sink.StateChanged(WindowState.Hidden);
        app.Run.Turn();
        app.AssertLog("PointerMoved 10");

        // Nobody asks for a frame of it that would bring this one.
        app.Move(20);
        app.Run.Turn();
        app.AssertLog("PointerMoved 10", "PointerMoved 20");
    }

    [TestMethod]
    public void AMoveInAPopup_ComesAfterTheOneInItsOwner()
    {
        using var app = new Shown();
        var inside = new Listener(app.Log, "popup ") { Height = 300 };
        app.Screen.CanPresent = true;
        var layer = new Layer { Content = inside, Anchor = app.Content };
        layer.Open(app.Content);
        app.Run.Turn();
        var popup = app.Run.Platform.Windows[1];
        app.Screen.CanPresent = popup.CanPresent = false;
        app.Move(10);
        popup.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(3, 3), Time = app.Now });

        // Some systems say this late.
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerLeft, Time = app.Now });
        app.Run.Turn();
        app.AssertLog("PointerMoved 10", "popup PointerMoved 3");
    }

    [TestMethod]
    public void AWindowThatClosesWithAMove_LeavesNothing()
    {
        using var app = new Shown();
        var layer = new Layer { Content = new Listener(app.Log, "popup ") { Height = 300 }, Anchor = app.Content };
        app.Screen.CanPresent = true;
        layer.Open(app.Content);
        app.Run.Turn();
        var popup = app.Run.Platform.Windows[1];
        app.Screen.CanPresent = popup.CanPresent = false;
        popup.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(3, 3), Time = app.Now });
        layer.Close();
        app.Run.Turn();
        app.Move(10);
        app.Free();
        app.AssertLog("PointerMoved 10");
    }

    private sealed class Shown : IDisposable
    {
        private readonly TestClock _clock = new();

        public Shown()
        {
            _clock.MoveTo(TimeSpan.FromSeconds(1));
            Content = new Listener(Log, "");
            Window = new Window("Test") { Width = 300, Height = 100, Content = Content };
            Run = new ScriptedRun(new ScriptedPlatform { Features = PlatformFeatures.Popups }, Window, _clock);
            Run.Turn();
            Content.Focus();
            Run.Turn();
            Screen.CanPresent = false;
        }

        public List<string> Log { get; } = [];

        public Listener Content { get; }

        public Window Window { get; }

        public ScriptedRun Run { get; }

        public ScriptedWindow Screen => Run.Platform.Windows[0];

        public TimeSpan Now => _clock.Now;

        public void Move(double x, bool isHeld = false)
        {
            _clock.MoveTo(_clock.Now + TimeSpan.FromMilliseconds(1));
            Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(x, 5), HeldButtons = isHeld ? PointerButtons.Left : 0, Time = Now });
        }

        public void Press(double x) => Screen.Sink.Input(new InputEvent
        {
            Kind = InputEventKind.PointerPressed, Position = new PointF64(x, 5), Button = PointerButton.Left, HeldButtons = PointerButtons.Left, Time = Now,
        });

        public void Pen(double x) => Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, PointerKind = PointerKind.Pen, Position = new PointF64(x, 5), Time = Now });

        public void Wait(double milliseconds)
        {
            _clock.MoveTo(Now + TimeSpan.FromMilliseconds(milliseconds));
            _clock.RunDueTimers();
        }

        /// <summary>The display has taken the last frame.</summary>
        public void Free()
        {
            Screen.CanPresent = true;
            if (Screen.IsFrameWanted)
            {
                Screen.TellFrame(Now.TotalMilliseconds);
            }

            Run.Turn();
        }

        public void AssertLog(params string[] expected) => CollectionAssert.AreEqual(expected, Log, string.Join(", ", Log));

        public void Dispose() => Run.Dispose();
    }

    /// <summary>Writes down what it gets.</summary>
    private sealed partial class Listener(List<string> log, string name) : Visual
    {
        [Bindable]
        public partial LiveState<int>? Shown { get; set; }

        public int Drawn { get; private set; }

        protected override void OnRender(Rendering.DrawContext context)
        {
            Drawn = Shown?.Value ?? 0;
            context.Fill(new RectF64(0, 0, Drawn, 10), ThemeColor.Ink);
        }

        protected internal override bool IsPointerTarget => true;

        protected internal override bool IsFocusable => true;

        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => new(new SizeF64(100, 30));

        protected internal override void OnPointerMoved(ref PointerEvent e) => Add("PointerMoved", e);

        protected internal override void OnPointerPressed(ref PointerEvent e) => Add("PointerPressed", e);

        protected internal override void OnPointerReleased(ref PointerEvent e) => Add("PointerReleased", e);

        protected internal override void OnPointerScrolled(ref PointerEvent e) => Add("PointerScrolled", e);

        protected internal override void OnKeyDown(ref KeyEvent e) => log.Add($"{name}KeyDown");

        protected internal override void OnTextInput(in TextInputEvent e) => log.Add($"{name}Text");

        private void Add(string kind, in PointerEvent e) => log.Add(FormattableString.Invariant($"{name}{kind} {e.GetPosition(this).X}"));
    }
}
