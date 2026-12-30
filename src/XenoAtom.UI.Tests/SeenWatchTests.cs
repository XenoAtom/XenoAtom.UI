// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Whether a person has seen a question before the answer, with a window system and a clock that the test moves.</summary>
[TestClass]
public sealed class SeenWatchTests
{
    private const PlatformFeatures All = PlatformFeatures.SeveralWindows | PlatformFeatures.FrameShown | PlatformFeatures.Covered;

    private static readonly TimeSpan s_half = TimeSpan.FromSeconds(0.5);

    [TestMethod]
    public void Answer_CountsAfterThePersonHasSeenTheQuestion()
    {
        using var app = new Asked();
        app.Activate();
        app.Wait(TimeSpan.FromSeconds(5));
        app.PressEnter();
        Assert.IsFalse(app.Answer, "The display has not shown it.");

        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(0.4));
        app.PressEnter();
        Assert.IsFalse(app.Answer, "It was too short.");

        app.Wait(TimeSpan.FromSeconds(0.1));
        app.PressEnter();
        Assert.IsTrue(app.Answer);
        Assert.AreEqual(PlatformFeatures.None, app.Seen.MissingFeatures);
        Assert.IsFalse(app.Seen.IsAnsweredByPerson(TimeSpan.Zero), "Nobody answers now.");
    }

    [TestMethod]
    public void AnswerThatWaited_CountsFromTheTimeOfTheKey()
    {
        using var app = new Asked();
        app.Activate();
        app.TellShown();
        var pressed = app.Now;
        app.Wait(TimeSpan.FromSeconds(3));
        app.PressEnter(pressed);
        Assert.IsFalse(app.Answer, "The app was busy, and the key is older than what the person has seen.");
    }

    [TestMethod]
    public void AnswerOfAProgram_DoesNotCount()
    {
        using var app = new Asked();
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(5));
        app.PressEnter(isFromProgram: true);
        Assert.IsFalse(app.Answer);
        app.Allow.Press();
        Assert.IsFalse(app.Answer);

        var inspector = AppInspector.Get(Application.Current);
        var target = app.Allow.GetNodeRef();
        Assert.IsTrue(inspector.Perform(target, SemanticActions.Press, ActionOrigin.Agent));
        Assert.IsFalse(app.Answer);
        Assert.IsTrue(inspector.Perform(target, SemanticActions.Press, ActionOrigin.ScreenReader));
        Assert.IsFalse(app.Answer);
        Assert.IsTrue(inspector.Perform(target, SemanticActions.Press, ActionOrigin.VouchedScreenReader(1)));
        Assert.IsTrue(app.Answer);
        Assert.AreEqual(5, app.Answers);
    }

    [TestMethod]
    [DataRow(WindowState.None)]
    [DataRow(WindowState.Active | WindowState.Covered)]
    [DataRow(WindowState.Active | WindowState.Hidden)]
    public void WindowThatNobodyLooksAt_StartsAgain(WindowState state)
    {
        using var app = new Asked();
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(5));
        Assert.AreEqual(TimeSpan.FromSeconds(5), app.Seen.SeenTime);
        app.Screen.Sink.StateChanged(state);
        app.Run.Turn();
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
        app.Wait(TimeSpan.FromSeconds(5));
        app.Activate();
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
        app.Wait(TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.FromSeconds(1), app.Seen.SeenTime);
    }

    [TestMethod]
    public void AnotherQuestion_StartsAgain()
    {
        using var app = new Asked();
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(5));
        var old = app.Screen.Frames[^1].Id;
        app.Question.Value = "May it delete your files?";
        app.Run.Turn();
        app.PressEnter();
        Assert.IsFalse(app.Answer);

        // This is the frame with the question before.
        app.Screen.Sink.FrameShown(old, new FrameTiming(app.Now, default));
        app.Run.Turn();
        app.Wait(TimeSpan.FromSeconds(5));
        app.PressEnter();
        Assert.IsFalse(app.Answer);

        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(1));
        app.PressEnter();
        Assert.IsTrue(app.Answer);
    }

    [TestMethod]
    public void FocusAndButtonThatGoesDown_AreTheSameQuestion()
    {
        using var app = new Asked();
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(1));
        app.Send(InputEventKind.KeyDown, Key.Tab);
        app.Allow.Focus();
        app.Send(InputEventKind.KeyDown, Key.Space);
        Assert.IsTrue(app.Allow.IsPressed);
        app.Send(InputEventKind.KeyUp, Key.Space);
        Assert.IsTrue(app.Answer);
    }

    [TestMethod]
    public void QuestionThatGlides_IsTheSameOneAtTheEnd()
    {
        using var app = new Asked();
        app.Activate();
        app.Allow.Animate(Motion.Quarter);
        app.Run.Turn();
        app.Question.Value = "Two\nlines";
        app.Run.Turn();
        app.TellShown();
        var frames = 0;
        while (app.Screen.IsFrameWanted)
        {
            Assert.IsLessThan(200, ++frames);
            app.Wait(TimeSpan.FromMilliseconds(8));
            app.Screen.TellFrame(app.Now.TotalMilliseconds);
            app.Run.Turn();
        }

        Assert.IsGreaterThan(20, frames, "It glides.");
        app.Wait(TimeSpan.FromSeconds(5));
        app.Send(InputEventKind.KeyDown, Key.Space);
        app.Send(InputEventKind.KeyUp, Key.Space);
        Assert.IsTrue(app.Answer);
    }

    [TestMethod]
    public void PlatformThatCannotTell_SaysSo_AndTheTimeStartsWithTheFrame()
    {
        using var app = new Asked(PlatformFeatures.SeveralWindows);
        app.Activate();
        Assert.AreEqual(PlatformFeatures.FrameShown | PlatformFeatures.Covered, app.Seen.MissingFeatures);
        Assert.IsFalse(app.Screen.Frames.Exists(frame => frame.WantsShown));
        app.Wait(s_half);
        app.PressEnter();
        Assert.IsTrue(app.Answer);
    }

    [TestMethod]
    public void FrameThatIsRefused_WasNotSeen()
    {
        using var app = new Asked(PlatformFeatures.SeveralWindows);
        app.Activate();
        app.Screen.Answers.Enqueue(PresentResult.Later);
        app.Question.Value = "Another one?";
        app.Run.Turn();
        app.Wait(TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
        app.Screen.TellFrame(1500);
        app.Run.Turn();
        app.Wait(TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.FromSeconds(1), app.Seen.SeenTime);
    }

    [TestMethod]
    public void WatchOfAnOpenWindow_BeginsWithItsNextFrame()
    {
        using var app = new Asked();
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(1));
        app.Seen.Dispose();
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);

        var frames = app.Screen.Frames.Count;
        var second = app.Window.WatchSeen();
        app.Run.Turn();
        Assert.HasCount(frames + 1, app.Screen.Frames);
        Assert.AreEqual(TimeSpan.Zero, second.SeenTime);
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.FromSeconds(1), second.SeenTime);

        // When it was seen, the next frames do not ask any more.
        app.Send(InputEventKind.KeyDown, Key.Space);
        Assert.IsFalse(app.Screen.Frames[^1].WantsShown);
    }

    [TestMethod]
    public void ClosedWindow_IsNotSeen()
    {
        using var app = new Asked();
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(1));
        app.Window.Close();
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
        Assert.IsFalse(app.Seen.IsAnsweredByPerson(TimeSpan.Zero));
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Seen.MissingFeatures);
    }

    private sealed class Asked : IDisposable
    {
        public Asked(PlatformFeatures features = All)
        {
            Allow = new Button("Allow").Click(() =>
            {
                Answers++;
                Answer = Seen!.IsAnsweredByPerson(s_half);
            });
            Window = new Window("Question") { Content = new VStack(new TextBlock(() => Question.Value), Allow) };
            Seen = Window.WatchSeen();
            Run = new ScriptedRun(new ScriptedPlatform { Features = features }, Window, Clock);
            Run.Turn();
            Allow.Focus();
            Run.Turn();
        }

        public State<string> Question { get; } = new("May it read your files?");

        public TestClock Clock { get; } = new();

        public TimeSpan Now => Clock.Now;

        public Window Window { get; }

        public Button Allow { get; }

        public SeenWatch Seen { get; }

        public ScriptedRun Run { get; }

        public ScriptedWindow Screen => Run.Window;

        public bool Answer { get; private set; }

        public int Answers { get; private set; }

        public void Activate()
        {
            Screen.Sink.StateChanged(WindowState.Active);
            Run.Turn();
        }

        public void Wait(TimeSpan time) => Clock.MoveTo(Clock.Now + time);

        public void TellShown()
        {
            Assert.IsTrue(Screen.Frames[^1].WantsShown);
            Screen.Sink.FrameShown(Screen.Frames[^1].Id, new FrameTiming(Now, default));
            Run.Turn();
        }

        public void PressEnter(TimeSpan? time = null, bool isFromProgram = false)
        {
            Screen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, Time = time ?? Now, IsFromProgram = isFromProgram });
            Screen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Enter, Time = time ?? Now, IsFromProgram = isFromProgram });
            Run.Turn();
        }

        public void Send(InputEventKind kind, Key key)
        {
            Screen.Sink.Input(new InputEvent { Kind = kind, Key = key, Time = Now });
            Run.Turn();
        }

        public void Dispose() => Run.Dispose();
    }
}
