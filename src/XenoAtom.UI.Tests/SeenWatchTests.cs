// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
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
        Assert.IsFalse(app.Screen.Frames[^1].WantsShown, "Its button is still on its way.");
        Assert.IsGreaterThan(20, app.TickToTheEnd(), "It glides.");
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
        app.TellShown();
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

    [TestMethod]
    public void QuestionThatChangesBeforeTheAnswerIsHandled_WasNotSeen()
    {
        using var app = new Asked();
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(5));
        Application.Current.Dispatcher.Post(() => app.Question.Value = "Delete all your files?");
        app.PressEnter();
        Assert.AreEqual(1, app.Answers);
        Assert.IsFalse(app.Answer, "The person has seen the question before.");

        // The first key changes the question, and the second one was on its way.
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(5));
        Application.Current.PreviewKey = (_, input) =>
        {
            app.Question.Value = input.Key == Key.Tab ? "And your pictures?" : app.Question.Value;
            return false;
        };
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Tab, Time = app.Now });
        app.PressEnter();
        Assert.AreEqual(2, app.Answers);
        Assert.IsFalse(app.Answer);

        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(5));
        app.Question.Value = "And your music?";
        Assert.IsTrue(AppInspector.Get(Application.Current).Perform(app.Allow.GetNodeRef(), SemanticActions.Press, ActionOrigin.VouchedScreenReader(1)));
        Assert.IsFalse(app.Answer);
    }

    [TestMethod]
    public void TextWithANameForScreenReaders_StartsAgainWithAnotherText()
    {
        using var app = new Asked();
        var question = new TextBlock("Read?") { Name = "Question", Width = 200, Height = 40 };
        var label = new TextBlock("Yes") { Width = 100 };
        app.Window.Content = new VStack(question, new Button { Name = "Answer", Content = label });
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.FromSeconds(1), app.Seen.SeenTime);
        question.Text = "Delete?";
        app.Run.Turn();
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(1));
        label.Text = "All";
        app.Run.Turn();
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
    }

    [TestMethod]
    public void QuestionInAPopup_IsSeenInItsOwnWindow()
    {
        using var app = new Asked(All | PlatformFeatures.Popups);
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(1));
        var layer = new Layer { Anchor = app.Allow, Content = new VStack(new TextBlock("Delete?"), new Probe(100, 800)) };
        layer.Open(app.Allow);
        app.Run.Turn();
        Assert.IsTrue(layer.HasWindow);
        var popup = app.Run.Platform.Windows[1];
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime, "Only the owner is on the display.");

        Assert.IsTrue(popup.Frames[^1].WantsShown);
        popup.Sink.FrameShown(popup.Frames[^1].Id, new FrameTiming(app.Now, default));
        app.Run.Turn();
        app.Wait(TimeSpan.FromSeconds(1));
        app.PressEnter();
        Assert.IsTrue(app.Answer);

        popup.Sink.StateChanged(WindowState.Covered);
        app.Run.Turn();
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
        popup.Sink.StateChanged(WindowState.None);
        app.Run.Turn();
        app.Wait(s_half);
        Assert.AreEqual(s_half, app.Seen.SeenTime);
    }

    [TestMethod]
    [DataRow(All)]
    [DataRow(PlatformFeatures.SeveralWindows)]
    public void FrameThatHasNoUse_MeansThatNobodySeesTheWindow(PlatformFeatures features)
    {
        using var app = new Asked(features);
        app.Activate();
        if (features == All)
        {
            app.TellShown();
        }

        app.Wait(TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.FromSeconds(1), app.Seen.SeenTime);
        app.Screen.Answers.Enqueue(PresentResult.Hidden);
        app.Screen.Sink.Exposed();
        app.Run.Turn();
        app.Wait(TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
        app.Screen.Sink.Exposed();
        app.Run.Turn();
        if (features == All)
        {
            app.TellShown();
        }

        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
        app.Wait(TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.FromSeconds(1), app.Seen.SeenTime);
    }

    [TestMethod]
    public void WindowThatTheAppHides_IsNotSeen()
    {
        using var app = new Asked();
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(1));
        app.Window.State = WindowState.Hidden;
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
    }

    [TestMethod]
    public void CodeThatPressesTheButton_IsNoPerson_AlsoWhileAPersonDoesSomethingElse()
    {
        using var app = new Asked();
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(5));
        Application.Current.PreviewKey = (_, input) =>
        {
            if (input is { Key: Key.Tab, Kind: InputEventKind.KeyDown })
            {
                app.Allow.Press();
            }

            return false;
        };
        app.Send(InputEventKind.KeyDown, Key.Tab);
        Assert.AreEqual(1, app.Answers);
        Assert.IsFalse(app.Answer);
        app.Allow.Focus();
        app.PressEnter();
        Assert.IsTrue(app.Answer);
    }

    [TestMethod]
    public void QuestionWithoutAnyPlace_IsNotSeen()
    {
        using var app = new Asked();
        app.Activate();
        app.TellShown();
        var question = new TextBlock("Delete?") { Width = 100, Height = 20 };
        var plate = new VStack(question);
        app.Window.Content = plate;
        Assert.IsTrue(IsSeen());

        plate.Margin = new InsetsF64(5000, 0, 0, 0);
        Assert.IsFalse(IsSeen(), "It is outside of the window.");
        plate.Margin = default;
        Assert.IsTrue(IsSeen());

        question.Margin = new InsetsF64(0, 50, 0, 0);
        (plate.Height, plate.ClipToBounds) = (30, true);
        Assert.IsFalse(IsSeen(), "It is cut off.");
        plate.Height = 60;
        Assert.IsTrue(IsSeen(), "A part of it is there.");

        plate.Opacity = 0;
        Assert.IsFalse(IsSeen());
        plate.Opacity = .5;
        Assert.IsTrue(IsSeen());

        var viewer = new ScrollViewer { Content = new VStack(new Probe(100, 5000), new TextBlock("The end")), Height = 100 };
        plate = new VStack(viewer);
        app.Window.Content = plate;
        Assert.IsTrue(IsSeen(), "The user can scroll.");
        plate.Margin = new InsetsF64(5000, 0, 0, 0);
        Assert.IsFalse(IsSeen(), "The user cannot see where to scroll.");

        bool IsSeen()
        {
            app.Run.Turn();
            app.TickToTheEnd();
            if (app.Screen.Frames[^1].WantsShown)
            {
                app.TellShown();
            }

            app.Wait(TimeSpan.FromSeconds(1));
            return app.Seen.SeenTime == TimeSpan.FromSeconds(1);
        }
    }

    [TestMethod]
    public void QuestionThatFadesIn_IsSeenWhenItIsThere()
    {
        using var app = new Asked(PlatformFeatures.SeveralWindows);
        app.Activate();
        var layer = new Layer { Content = new TextBlock("Delete?") };
        layer.SetTransition(Transition.Fade, Motion.Quarter, Motion.Quarter);
        layer.Open(app.Window);
        app.Run.Turn();
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
        Assert.IsGreaterThan(20, app.TickToTheEnd());
        Assert.IsLessThan(TimeSpan.FromMilliseconds(20), app.Seen.SeenTime);
        app.Wait(TimeSpan.FromSeconds(1));
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(1), app.Seen.SeenTime);
    }

    [TestMethod]
    public void QuestionCutOffInAScrollViewer_IsNotSeen()
    {
        using var app = new Asked();
        var question = new TextBlock("Delete?") { Height = 20, Width = 100, Margin = new InsetsF64(0, 50, 0, 0) };
        var clip = new VStack(question) { Height = 30, ClipToBounds = true };
        var viewer = new ScrollViewer(new VStack(clip)) { Height = 120 };
        var button = new Button("Allow");
        bool? answer = null;
        app.Window.Content = new VStack(viewer, button.Click(() => answer = app.Seen.IsAnsweredByPerson(s_half)));
        app.Activate();
        button.Focus();
        app.Run.Turn();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(5));
        Assert.AreEqual(0, viewer.MaxOffset.Y);
        Assert.IsTrue(question.GetPositionInWindow().Y >= clip.GetPositionInWindow().Y + clip.Size.Height);
        app.PressEnter();
        Assert.AreEqual(false, answer);
    }

    [TestMethod]
    public void QuestionThatIsNoLongerCutOff_StartsAgain()
    {
        using var app = new Asked();
        var question = new TextBlock("Delete?") { Height = 20, Width = 100, Margin = new InsetsF64(0, 50, 0, 0) };
        var clip = new VStack(question) { Height = 30, ClipToBounds = true };
        var viewer = new ScrollViewer(new VStack(clip)) { Height = 120 };
        app.Window.Content = new VStack(viewer);
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(1));
        clip.ClipToBounds = false;
        app.Run.Turn();
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
    }

    [TestMethod]
    public void FrameThatFails_LeavesNoTimeOfTheOldQuestion()
    {
        using var app = new Asked();
        var reply = new Reply { Width = 100, Height = 50 };
        app.Window.Content = new VStack(new TextBlock(() => app.Question.Value), new Button("Answer").Click(() => reply.Answer = app.Seen.IsAnsweredByPerson(s_half)), reply);
        app.Activate();
        app.Window.Content!.Children[1].Focus();
        app.Run.Turn();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(5));
        var errors = 0;
        Application.Current.Failed += _ => errors++;
        reply.Fail = true;
        app.Question.Value = "Delete?";
        app.Run.Turn();
        reply.Fail = false;
        Assert.AreEqual(1, errors);
        app.PressEnter();
        Assert.AreEqual(false, reply.Answer);
    }

    [TestMethod]
    public void FrameThatFailsBeforeAnAnswer_LeavesNoTimeOfTheOldQuestion()
    {
        using var app = new Asked();
        var reply = new Reply { Width = 100, Height = 50 };
        app.Window.Content = new VStack(new TextBlock(() => app.Question.Value), new Button("Answer").Click(() => reply.Answer = app.Seen.IsAnsweredByPerson(s_half)), reply);
        app.Activate();
        app.Window.Content!.Children[1].Focus();
        app.Run.Turn();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(5));
        var errors = 0;
        Application.Current.Failed += _ => (errors, reply.Fail) = (errors + 1, false);
        Application.Current.Dispatcher.Post(() => { reply.Fail = true; app.Question.Value = "Delete?"; });
        app.PressEnter();
        Assert.AreEqual(1, errors);
        Assert.AreEqual(false, reply.Answer);
    }

    [TestMethod]
    public void WindowThatClosesBeforeAnAnswer_DoesNotHideAnotherQuestion()
    {
        var clock = new TestClock();
        var first = new Window("First");
        using var run = new ScriptedRun(new ScriptedPlatform(), first, clock);
        run.Turn();
        var close = new State<bool>(false);
        var second = new Window("Second") { Content = new TextBlock(() =>
        {
            if (close.Value)
            {
                first.Close();
            }

            return "Status";
        }) };
        Application.Current.Show(second);
        var question = new State<string>("Read?");
        bool? answer = null;
        var third = new Window("Question");
        var seen = third.WatchSeen();
        var button = new Button("Allow").Click(() => answer = seen.IsAnsweredByPerson(s_half));
        third.Content = new VStack(new TextBlock(() => question.Value), button);
        Application.Current.Show(third);
        run.Turn();
        var sink = run.Platform.Windows[2].Sink;
        sink.StateChanged(WindowState.Active);
        button.Focus();
        run.Turn();
        clock.MoveTo(TimeSpan.FromSeconds(5));
        Application.Current.Dispatcher.Post(() => { close.Value = true; question.Value = "Delete?"; });
        sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, Time = clock.Now });
        run.Turn();
        Assert.IsNull(first.Application);
        Assert.AreEqual(false, answer);
    }

    [TestMethod]
    public void TextThatAnswersAnotherQuestion_DoesNotCount()
    {
        using var app = new Asked();
        var reply = new Reply { Width = 100, Height = 50, Watch = app.Seen };
        app.Window.Content = new VStack(new TextBlock(() => app.Question.Value), reply);
        app.Activate();
        reply.Focus();
        app.Run.Turn();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(5));
        Application.Current.Dispatcher.Post(() => app.Question.Value = "Delete?");
        app.Screen.Sink.TextInput(new TextInputEvent { Text = "y", Time = app.Now });
        app.Run.Turn();
        Assert.AreEqual(false, reply.Answer);
    }

    [TestMethod]
    public void ButtonWithAnotherNameForScreenReaders_StartsAgain()
    {
        using var app = new Asked();
        app.Activate();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(5));
        app.Allow.Name = "Delete all files";
        app.Run.Turn();
        Assert.IsTrue(AppInspector.Get(Application.Current).Perform(app.Allow.GetNodeRef(), SemanticActions.Press, ActionOrigin.VouchedScreenReader(1)));
        Assert.IsFalse(app.Answer);
    }

    [TestMethod]
    public void PointerThatRests_IsNoPersonThatActs()
    {
        using var app = new Asked();
        var space = new Probe(100, 40);
        bool? answer = null;
        var hover = new Hover(() => answer = app.Seen.IsAnsweredByPerson(s_half));
        app.Window.Content = new VStack(new HStack(space, hover) { Spacing = 0 }, new TextBlock("Allow?"));
        app.Activate();
        app.TellShown();
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(10, 10), Time = app.Now });
        app.Run.Turn();
        Assert.IsNull(answer);
        app.Wait(TimeSpan.FromSeconds(5));
        space.Wanted = new SizeF64(0, 40);
        app.Run.Turn();
        Assert.AreEqual(false, answer);
    }

    [TestMethod]
    public void FrameThatMoves_DoesNotTellOfTheRefusedOneBefore()
    {
        using var app = new Asked();
        using var listen = AppInspector.Get(Application.Current).Frames.Listen();
        app.Activate();
        var room = new Probe(0, 10);
        var moving = new Probe(20, 10);
        app.Window.Content = new VStack(new TextBlock(() => app.Question.Value), new HStack(room, moving.Animate(Motion.Quarter)));
        app.Run.Turn();
        app.TellShown();
        app.Wait(TimeSpan.FromSeconds(1));
        app.Screen.Answers.Enqueue(PresentResult.Later);
        app.Question.Value = "Delete?";
        app.Run.Turn();
        Assert.IsTrue(app.Screen.Frames[^1].WantsShown);
        Assert.IsFalse(app.Window.View!.IsMoving);
        var refused = app.Screen.Frames[^1].Id;
        room.Wanted = new SizeF64(200, 10);
        app.Run.Turn();
        app.Wait(TimeSpan.FromMilliseconds(8));
        app.Screen.TellFrame(app.Now.TotalMilliseconds);
        app.Run.Turn();
        Assert.IsTrue(app.Screen.Frames[^1].Id > refused);
        Assert.IsTrue(app.Window.View!.IsMoving);
        app.TellShown();
        app.Wait(TimeSpan.FromMilliseconds(100));
        Assert.AreEqual(TimeSpan.Zero, app.Seen.SeenTime);
    }

    private sealed class Reply : Visual
    {
        public bool? Answer { get; set; }

        public SeenWatch? Watch { get; set; }

        public bool Fail { get; set; }

        protected internal override bool IsFocusable => true;

        protected internal override void OnTextInput(in TextInputEvent e) => Answer = Watch!.IsAnsweredByPerson(s_half);

        protected internal override void Describe(ref Semantics semantics)
        {
            if (Fail)
            {
                throw new InvalidOperationException("test");
            }
        }
    }

    private sealed class Hover(Action moved) : Visual
    {
        protected internal override bool IsPointerTarget => true;

        protected internal override void OnPointerMoved(ref PointerEvent e) => moved();

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, 40));
    }

    [TestMethod]
    public void QuestionThatALaterWindowChanges_WasNotSeen()
    {
        var trigger = new State<bool>(false);
        var question = new State<string>("May it read your files?");
        var answer = false;
        SeenWatch seen = null!;
        var allow = new Button("Allow").Click(() => answer = seen.IsAnsweredByPerson(s_half));
        var first = new Window("First") { Content = new VStack(new TextBlock(() => question.Value), allow) };
        seen = first.WatchSeen();

        var second = new Window("Second")
        {
            Content = new ClosingProbe(() =>
            {
                if (trigger.Value)
                {
                    question.Value = "Delete all your files?";
                }
            }),
        };

        var clock = new TestClock();
        var platform = new ScriptedPlatform { Features = All };
        using var run = new ScriptedRun(platform, first, clock);
        run.Turn();
        Application.Current.Show(second);
        run.Turn();

        var firstScreen = platform.Windows[0];
        allow.Focus();
        run.Turn();
        firstScreen.Sink.StateChanged(WindowState.Active);
        run.Turn();
        firstScreen.Sink.FrameShown(firstScreen.Frames[^1].Id, new FrameTiming(clock.Now, default));
        run.Turn();
        clock.MoveTo(clock.Now + TimeSpan.FromSeconds(5));

        Application.Current.Dispatcher.Post(() => trigger.Value = true);
        firstScreen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, Time = clock.Now });
        firstScreen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Enter, Time = clock.Now });
        run.Turn();

        Assert.IsFalse(answer, "Second window updated the question during Frame(), so the answer must not count.");
    }

    [TestMethod]
    public void FrameThatFailsBeforeAnEvent_DoesNotLoseTheEvent()
    {
        var shouldThrow = new State<bool>(false);
        var button = new Button("Ok") { Width = 100, Height = 40 };
        var window = new Window("Test")
        {
            Content = new VStack(button, new ClosingProbe(() =>
            {
                if (shouldThrow.Value)
                {
                    throw new InvalidOperationException("Boom");
                }
            })),
        };
        var seen = window.WatchSeen();

        var clock = new TestClock();
        var platform = new ScriptedPlatform { Features = All };
        using var run = new ScriptedRun(platform, window, clock);
        Application.Current.Failed += _ => { };
        run.Turn();
        run.Window.Sink.StateChanged(WindowState.Active);
        run.Turn();

        var pos = new PointF64(20, 20);
        run.Window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerPressed, Position = pos, Button = PointerButton.Left, Time = clock.Now });
        run.Turn();
        Assert.IsTrue(button.IsPressed);

        // Before PointerReleased, a dirty run throws inside UpdateWatches().
        Application.Current.Dispatcher.Post(() => shouldThrow.Value = true);
        run.Window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerReleased, Position = pos, Button = PointerButton.Left, Time = clock.Now });
        run.Turn();

        Assert.IsFalse(button.IsPressed, "PointerReleased must not be dropped when UpdateWatches' frame throws.");
        seen.Dispose();
    }

    [TestMethod]
    public void WindowThatTheAppBringsBack_IsNotSeenBeforeTheSystemHasDoneIt()
    {
        var window = new Window("Question") { Content = new VStack(new TextBlock("Delete?"), new Button("Allow")) };
        var seen = window.WatchSeen();

        var clock = new TestClock();
        var platform = new ScriptedPlatform { Features = All };
        using var run = new ScriptedRun(platform, window, clock);
        run.Turn();
        run.Window.Sink.StateChanged(WindowState.Active);
        run.Turn();
        run.Window.Sink.FrameShown(run.Window.Frames[^1].Id, new FrameTiming(clock.Now, default));
        run.Turn();
        clock.MoveTo(clock.Now + TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.FromSeconds(1), seen.SeenTime);

        // OS minimizes window.
        run.Window.Sink.StateChanged(WindowState.Active | WindowState.Hidden);
        run.Turn();
        Assert.AreEqual(TimeSpan.Zero, seen.SeenTime);

        // App asks to restore, but OS has NOT restored it yet (or refuses).
        window.State = WindowState.None;
        clock.MoveTo(clock.Now + TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.Zero, seen.SeenTime, "Window is still hidden according to the OS.");
    }

    [TestMethod]
    public void PopupThatWasCoveredAndCloses_HidesTheQuestionNoLonger()
    {
        var allow = new Button("Allow");
        var window = new Window("Question") { Width = 200, Height = 100, Content = new VStack(new TextBlock("Delete?"), allow) };
        var seen = window.WatchSeen();

        var clock = new TestClock();
        var platform = new ScriptedPlatform { Features = All | PlatformFeatures.Popups };
        using var run = new ScriptedRun(platform, window, clock);
        run.Turn();
        run.Window.Sink.StateChanged(WindowState.Active);
        run.Turn();
        run.Window.Sink.FrameShown(run.Window.Frames[^1].Id, new FrameTiming(clock.Now, default));
        run.Turn();

        var layer = new Layer { Anchor = allow, Content = new Probe(100, 300) };
        layer.Open(allow);
        run.Turn();
        Assert.IsTrue(layer.HasWindow);
        var popup = platform.Windows[1];
        popup.Sink.StateChanged(WindowState.Covered);
        run.Turn();

        layer.IsVisible = false;
        run.Turn();
        run.Window.Sink.FrameShown(run.Window.Frames[^1].Id, new FrameTiming(clock.Now, default));
        run.Turn();

        // Closing the covered, invisible popup must restore attention.
        layer.Close();
        run.Turn();
        clock.MoveTo(clock.Now + TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.FromSeconds(1), seen.SeenTime, "After the covered popup closed, the active window must be attentive again.");
    }

    [TestMethod]
    public void AnotherTitle_IsAnotherQuestion()
    {
        var window = new Window("Read files?") { Content = new VStack(new Button("Allow")) };
        var seen = window.WatchSeen();

        var clock = new TestClock();
        var platform = new ScriptedPlatform { Features = All };
        using var run = new ScriptedRun(platform, window, clock);
        run.Turn();
        run.Window.Sink.StateChanged(WindowState.Active);
        run.Turn();
        run.Window.Sink.FrameShown(run.Window.Frames[^1].Id, new FrameTiming(clock.Now, default));
        run.Turn();
        clock.MoveTo(clock.Now + TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.FromSeconds(1), seen.SeenTime);

        window.Title = "Delete all your files?";
        run.Turn();
        Assert.AreEqual(TimeSpan.Zero, seen.SeenTime, "Changing Window.Title (in SeenPart.Name) must restart SeenWatch.");
    }

    private sealed class ClosingProbe(Action onMeasure) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context)
        {
            onMeasure();
            return new SizeHints(new SizeF64(10, 10));
        }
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

        /// <summary>Shows frames until nothing moves.</summary>
        public int TickToTheEnd()
        {
            var frames = 0;
            while (Screen.IsFrameWanted)
            {
                Assert.IsLessThan(200, ++frames);
                Wait(TimeSpan.FromMilliseconds(8));
                Screen.TellFrame(Now.TotalMilliseconds);
                Run.Turn();
            }

            return frames;
        }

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
