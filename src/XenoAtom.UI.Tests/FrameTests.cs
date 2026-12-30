// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Tests;

/// <summary>When the window thread draws, with a window system and a clock that the test moves.</summary>
[TestClass]
public sealed class FrameTests
{
    private readonly State<string> _text = new("a");
    private readonly Probe _room = new(0, 10);

    [TestMethod]
    public void Again_IsTriedOnceAndThenWaits()
    {
        using var test = Start();
        for (var i = 0; i < 3; i++)
        {
            test.Window.Answers.Enqueue(PresentResult.Again);
        }

        var frames = test.Window.Frames.Count;
        _text.Value = "b";
        test.Turn();
        TurnTwice(test);
        Assert.HasCount(frames + 2, test.Window.Frames);
        Assert.AreEqual(1, test.Window.Requests);
        Assert.IsFalse(View.NeedsFrame, "It must not spin.");

        // The third Again is the first one of a new frame.
        test.Window.TellFrame(8);
        TurnTwice(test);
        Assert.HasCount(frames + 4, test.Window.Frames);
        Assert.IsFalse(test.Window.IsFrameWanted);
    }

    [TestMethod]
    public void Later_WaitsForTheNextFrame_WithTheNewestSize()
    {
        using var test = Start();
        test.Window.Answers.Enqueue(PresentResult.Later);
        var frames = test.Window.Frames.Count;
        _text.Value = "b";
        test.Turn();
        _text.Value = "c";
        test.Window.Resize(300, 200);
        test.Turn();
        Assert.HasCount(frames + 1, test.Window.Frames);
        Assert.AreEqual(1, test.Window.Requests);
        test.Window.TellFrame(8);
        test.Turn();
        Assert.HasCount(frames + 2, test.Window.Frames);
        Assert.AreEqual(new SizeF64(300, 200), test.Window.Frames[^1].Metrics.Size);
        TurnTwice(test);
        Assert.HasCount(frames + 2, test.Window.Frames);
        Assert.IsFalse(test.Window.IsFrameWanted);
    }

    [TestMethod]
    public void Later_DoesNotStopTheDragOfAnEdge()
    {
        using var test = Start();
        test.Window.Answers.Enqueue(PresentResult.Later);
        _text.Value = "b";
        test.Turn();
        var frames = test.Window.Frames.Count;
        test.Window.Resize(300, 200);
        test.Window.Sink.DrawNow();
        Assert.IsGreaterThan(frames, test.Window.Frames.Count);
        Assert.AreEqual(new SizeF64(300, 200), test.Window.Frames[^1].Metrics.Size);
    }

    [TestMethod]
    public void DrawNow_IsNeverInsideOfItself()
    {
        using var test = Start();
        var frames = test.Window.Frames.Count;
        var isIn = false;
        test.Window.Presenting = () =>
        {
            Assert.IsFalse(isIn);
            isIn = true;

            // The user goes on to drag while the driver shows a frame.
            if (test.Window.Frames.Count == frames)
            {
                test.Window.Resize(320, 200);
                test.Window.Sink.DrawNow();
            }

            isIn = false;
        };
        test.Window.Resize(300, 200);
        test.Window.Sink.DrawNow();
        Assert.HasCount(frames + 1, test.Window.Frames);
        Assert.AreEqual(new SizeF64(300, 200), test.Window.Frames[^1].Metrics.Size);

        // The size that came meanwhile is not lost.
        test.Turn();
        Assert.AreEqual(new SizeF64(320, 200), test.Window.Frames[^1].Metrics.Size);
        frames = test.Window.Frames.Count;
        TurnTwice(test);
        Assert.HasCount(frames, test.Window.Frames);
    }

    [TestMethod]
    public void HiddenBeforeTheFrame_AsksAgainWhenItIsSeen()
    {
        using var test = Start();
        test.Window.Answers.Enqueue(PresentResult.Later);
        _text.Value = "b";
        test.Turn();
        var frames = test.Window.Frames.Count;
        test.Window.Sink.StateChanged(WindowState.Hidden);

        // A frame that is late does nothing.
        test.Window.TellFrame(8);
        TurnTwice(test);
        Assert.HasCount(frames, test.Window.Frames);
        test.Window.Sink.StateChanged(WindowState.None);
        test.Turn();
        Assert.HasCount(frames + 1, test.Window.Frames);
    }

    [TestMethod]
    public void HiddenAsAnAnswer_WaitsForTheState()
    {
        using var test = Start();
        test.Window.Answers.Enqueue(PresentResult.Hidden);
        _text.Value = "b";
        test.Turn();
        var frames = test.Window.Frames.Count;
        _text.Value = "c";
        TurnTwice(test);
        Assert.HasCount(frames, test.Window.Frames);
        Assert.AreEqual(0, test.Window.Requests);
        test.Window.Sink.StateChanged(WindowState.None);
        test.Turn();
        Assert.HasCount(frames + 1, test.Window.Frames);
    }

    [TestMethod]
    public void Motion_AsksForOneFrameAtATime()
    {
        using var test = Start();
        StartMotion(test, _room);
        var frames = test.Window.Frames.Count;
        TurnTwice(test);
        Assert.HasCount(frames, test.Window.Frames, "Nothing is drawn before it is time.");
        for (var i = 1; i <= 10; i++)
        {
            Assert.AreEqual(i, test.Window.Requests);
            test.Window.TellFrame(i * 8);
            TurnTwice(test);
            Assert.HasCount(frames + i, test.Window.Frames);
            Assert.AreEqual(TimeSpan.FromMilliseconds(i * 8), View.Timing.Time);
        }

        test.Window.TellFrame(60_000);
        TurnTwice(test);
        Assert.HasCount(frames + 11, test.Window.Frames);
        Assert.IsFalse(test.Window.IsFrameWanted, "Nothing moves, so nobody asks.");
    }

    [TestMethod]
    public void Motion_StopsWhileTheWindowIsHidden()
    {
        using var test = Start();
        StartMotion(test, _room);
        test.Window.Sink.StateChanged(WindowState.Hidden);
        var (frames, requests) = (test.Window.Frames.Count, test.Window.Requests);
        for (var i = 0; i < 10; i++)
        {
            test.Runner.Turn();
        }

        Assert.AreEqual((frames, requests), (test.Window.Frames.Count, test.Window.Requests));
        Assert.IsFalse(test.Platform.IsWoken);
        test.Window.Sink.StateChanged(WindowState.None);
        Assert.AreEqual(requests + 1, test.Window.Requests);
        test.Window.TellFrame(8);
        test.Turn();
        Assert.HasCount(frames + 1, test.Window.Frames);
    }

    [TestMethod]
    public void ChangeOfAValue_DoesNotWaitForTheFrame()
    {
        using var test = Start();
        StartMotion(test, _room);
        var frames = test.Window.Frames.Count;
        _text.Value = "b";
        test.Turn();
        Assert.HasCount(frames + 1, test.Window.Frames);
        Assert.AreEqual(1, test.Window.Requests, "The request from before is still open.");
    }

    [TestMethod]
    public void WindowWithoutAnImage_DoesNotHoldUpAnotherOne()
    {
        using var test = Start();
        Application.Current.Show(new Window("Second") { Content = new TextBlock(() => _text.Value) });
        test.Turn();
        var second = test.Platform.Windows[1];
        test.Window.Answers.Enqueue(PresentResult.Later);
        for (var i = 0; i < 5; i++)
        {
            var frames = second.Frames.Count;
            _text.Value += "b";
            test.Turn();
            Assert.HasCount(frames + 1, second.Frames);
        }

        Assert.IsTrue(test.Window.IsFrameWanted);
    }

    [TestMethod]
    public void ClosedBeforeTheFrame_DrawsNothing()
    {
        using var test = Start();
        var room = new Probe(0, 10);
        var second = new Window("Second") { Content = CreateContent(room) };
        Application.Current.Show(second);
        test.Turn();
        StartMotion(test, room);
        Assert.IsTrue(second.View!.IsMoving);
        var platformWindow = test.Platform.Windows[1];
        var frames = platformWindow.Frames.Count;
        second.Close();
        test.Turn();
        platformWindow.TellFrame(8);
        TurnTwice(test);
        Assert.HasCount(frames, platformWindow.Frames);
        Assert.IsFalse(platformWindow.IsFrameWanted);
    }

    [TestMethod]
    public void Frames_HaveNumbers_AndTellWhenTheyWereSeen()
    {
        using var test = Start();
        var shown = new List<long>();
        View.FrameWasShown = (id, _) => shown.Add(id);
        _text.Value = "b";
        test.Turn();
        var (first, second) = (test.Window.Frames[^2], test.Window.Frames[^1]);
        Assert.AreEqual(first.Id + 1, second.Id);
        Assert.IsFalse(first.WantsShown);
        Assert.IsTrue(second.WantsShown);
        test.Window.Sink.FrameShown(second.Id, default);
        CollectionAssert.AreEqual(new[] { second.Id }, shown);
    }

    [TestMethod]
    public void MetricsOfTheLayout_ComeBackWithTheFrame()
    {
        using var test = Start();
        var metrics = ScriptedPlatform.CreateMetrics(new SizeF64(300, 200)) with { Number = 42 };
        test.Window.Sink.Resized(metrics);
        test.Turn();
        Assert.AreEqual(metrics, test.Window.Frames[^1].Metrics);
    }

    [TestMethod]
    public void EventDuringAFrame_IsNewerThanTheAnswer()
    {
        using var test = Start();
        test.Window.Answers.Enqueue(PresentResult.Hidden);
        test.Window.Presenting = () =>
        {
            test.Window.Presenting = null;
            test.Window.Sink.Exposed();
        };
        var frames = test.Window.Frames.Count;
        _text.Value = "b";
        TurnTwice(test);
        Assert.HasCount(frames + 2, test.Window.Frames);
        test.Window.Answers.Enqueue(PresentResult.Later);
        test.Window.Presenting = () => test.Window.Sink.StateChanged(WindowState.Hidden);
        var requests = test.Window.Requests;
        _text.Value = "c";
        TurnTwice(test);
        Assert.AreEqual(requests, test.Window.Requests, "A hidden window asks for nothing.");
        test.Window.Presenting = null;
        frames = test.Window.Frames.Count;
        test.Window.Sink.StateChanged(WindowState.None);
        test.Turn();
        Assert.IsGreaterThan(frames, test.Window.Frames.Count);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ErrorOfAFrame_IsForTheApplication(bool isHandled)
    {
        using var test = Start();
        var failures = new List<Exception>();
        if (isHandled)
        {
            Application.Current.Failed += failures.Add;
        }

        test.Window.Error = new NotSupportedException("The GPU is gone");
        _text.Value = "b";
        if (!isHandled)
        {
            Assert.AreEqual("The GPU is gone", Assert.ThrowsExactly<NotSupportedException>(test.Turn).Message);
            return;
        }

        test.Turn();
        _text.Value = "c";
        TurnTwice(test);
        Assert.HasCount(1, failures, "Not with each frame.");
        test.Window.Error = null;
        var frames = test.Window.Frames.Count;
        test.Window.Sink.Exposed();
        test.Turn();
        Assert.HasCount(frames + 1, test.Window.Frames);
    }

    private static WindowView View => Application.Current.Windows[0].View!;

    private ScriptedRun Start()
    {
        var run = new ScriptedRun(new ScriptedPlatform(), new Window("Test") { Content = CreateContent(_room) }, new ManualTime());
        run.Turn();
        return run;
    }

    private Visual CreateContent(Probe room) => new HStack(room, new TextBlock(() => _text.Value).Animate(new Motion(TimeSpan.FromSeconds(10))));

    /// <summary>Makes room before the text, so it glides there for a long time.</summary>
    private static void StartMotion(ScriptedRun run, Probe room)
    {
        room.Wanted = new SizeF64(50, 10);
        run.Turn();
    }

    private static void TurnTwice(ScriptedRun run)
    {
        run.Turn();
        run.Turn();
    }
}
