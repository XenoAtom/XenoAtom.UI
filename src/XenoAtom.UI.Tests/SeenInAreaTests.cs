// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A question that nobody could see never counts as seen, whatever cuts it off, hides it or lies over it in a window with other windows in it.</summary>
[TestClass]
public sealed class SeenInAreaTests
{
    private static readonly TimeSpan s_second = TimeSpan.FromSeconds(1);

    private readonly WindowArea _area = new();
    private readonly Button _allow = new("Allow");

    [TestMethod]
    public void WhatTheWindowCutsOff_IsNotSeen()
    {
        using var app = Start(_area);
        var text = new TextBlock("Delete everything?") { Margin = new InsetsF64(0, 130, 0, 0) };
        var question = new Window("Question") { TitleBar = null, Content = new VStack(_allow, text) };
        var seen = Show(app, question, RectF64.FromSize(20, 20, 200, 100));
        Assert.IsFalse(Bounds(question).IntersectsWith(Bounds(text)), "It is below the edge of its window, and in the window of the system.");
        Assert.AreEqual(TimeSpan.Zero, Wait(app, seen));
        app.Run(() => _area.SetPlace(question, RectF64.FromSize(20, 20, 200, 300)));
        Assert.AreEqual(s_second, Wait(app, seen));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatIsHiddenWithWhatIsAroundIt_IsNotSeen(bool hidesTheWindow)
    {
        var host = new VStack(new Plate(_area) { Height = 300 });
        using var app = Start(new VStack(new Button("Outside"), host));
        var question = CreateQuestion();
        var seen = Show(app, question, RectF64.FromSize(20, 20, 200, 120));
        Assert.AreEqual(s_second, Wait(app, seen));
        var hidden = hidesTheWindow ? (Visual)question : host;
        app.Run(() => hidden.IsVisible = false);
        Assert.AreEqual(TimeSpan.Zero, Wait(app, seen));
        app.Run(() => { hidden.IsVisible = true; _allow.Focus(); });
        Assert.AreEqual(s_second, Wait(app, seen));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMenuOfAnotherWindow_LiesOverTheQuestion(bool isInner)
    {
        // The question is in the window around the area, or in one of its windows.
        var (text, button) = (new TextBlock("Delete everything?"), new Button("Tools"));
        var content = new VStack(text, _allow);
        using var app = Start(isInner ? _area : new Grid().Rows(Track.Auto, Track.Share(1)).Columns(Track.Share(1)).Cell(0, 0, content).Cell(1, 0, _area));
        app.Run(() => _area.Show(new Window("Other") { Content = button }));
        app.Run(() => _area.SetPlace(_area.Windows[0], RectF64.FromSize(300, 200, 200, 100)));
        SeenWatch seen = null!;
        if (isInner)
        {
            seen = Show(app, new Window("Question") { TitleBar = null, Content = content }, RectF64.FromSize(20, 20, 200, 120));
        }
        else
        {
            app.Run(() => { seen = app.Window.WatchSeen(); _allow.Focus(); });
        }

        Assert.AreEqual(s_second, Wait(app, seen));

        // It takes no keyboard, so the window with the question stays the active one.
        var menu = new Layer { Anchor = text, Side = PopupSide.Over, IsPassive = true, Content = new Plate { Width = 150, Height = 30 } };
        app.Run(() => menu.Open(button));
        Assert.IsTrue(Bounds(menu.Content).IntersectsWith(Bounds(text)));
        Assert.AreEqual(TimeSpan.Zero, Wait(app, seen));
        app.Run(menu.Close);
        Assert.AreEqual(s_second, Wait(app, seen), "It begins again, and does not count the time below the menu.");
    }

    [TestMethod]
    public void AnAreaThatComesBack_BeginsAgain()
    {
        // Nothing in the question takes the keyboard, so no change of the focus begins the time again.
        using var app = Start(_area);
        var question = new Window("Question") { TitleBar = null, Content = new TextBlock("Delete everything? Press Enter.") };
        var seen = Show(app, question, RectF64.FromSize(20, 20, 200, 120));
        bool? isAnswered = null;
        question.KeyDown += (_, ref e) =>
        {
            if (e.Key == Key.Enter)
            {
                isAnswered = seen.IsAnsweredByPerson(2 * s_second);
            }
        };

        app.Advance(TimeSpan.FromMilliseconds(100));
        app.Run(() => app.Window.Content = null);
        app.Advance(5 * s_second);
        app.Run(() => app.Window.Content = _area);
        app.Run(question.Activate);
        app.Advance(TimeSpan.FromMilliseconds(100));
        app.PressKey(Key.Enter);
        Assert.IsFalse(isAnswered);
    }

    [TestMethod]
    public void AMessageOfTheWindowItself_LiesOverTheQuestion()
    {
        using var app = Start(_area);
        var text = new TextBlock("Delete everything?");
        var seen = Show(app, new Window("Question") { TitleBar = null, Content = new VStack(text, _allow) }, RectF64.FromSize(20, 20, 200, 120));
        var message = new Layer { Content = new Plate { Width = 220, Height = 130 }, IsPassive = true };
        app.Run(() => message.Open(_allow));
        Assert.IsTrue(Bounds(message.Content).IntersectsWith(Bounds(text)));
        Assert.AreEqual(TimeSpan.Zero, Wait(app, seen));
        app.Run(message.Close);
        Assert.AreEqual(s_second, Wait(app, seen));
    }

    [TestMethod]
    public void AWindowWithADrawing_IsNotSeenBelowAnother()
    {
        // Its content says nothing, so only the window itself can tell.
        using var app = Start(_area);
        var question = new Window("Question") { TitleBar = null, Content = new Plate() };
        var other = new Window("Other") { IsAlwaysOnTop = true };
        app.Run(() => _area.Show(other));
        app.Run(() => _area.SetPlace(other, RectF64.FromSize(300, 20, 250, 200)));
        var seen = question.WatchSeen();
        app.Run(() => _area.Show(question));
        app.Run(() => _area.SetPlace(question, RectF64.FromSize(20, 20, 200, 120)));
        Assert.AreEqual(s_second, Wait(app, seen));
        app.Run(() => _area.SetPlace(other, RectF64.FromSize(10, 10, 250, 200)));
        app.Run(question.Activate);
        Assert.AreEqual(TimeSpan.Zero, Wait(app, seen));
    }

    [TestMethod]
    public void AnAreaInAWindowBelow_CoversNothing()
    {
        using var app = Start(_area);
        var inside = new WindowArea();
        app.Run(() => _area.Show(new Window("Below") { TitleBar = null, Content = inside }));
        app.Run(() => _area.SetPlace(_area.Windows[0], RectF64.FromSize(0, 0, 400, 300)));
        app.Run(() => inside.Show(new Window("In it")));
        app.Run(() => inside.SetPlace(inside.Windows[0], RectF64.FromSize(10, 10, 300, 200)));
        var seen = Show(app, CreateQuestion(), RectF64.FromSize(20, 20, 200, 120));
        Assert.AreEqual(s_second, Wait(app, seen));
        app.Run(() => _area.Windows[0].Activate());
        app.Run(() => _allow.Focus());
        Assert.AreEqual(s_second, Wait(app, seen), "It is in front again.");
    }

    [TestMethod]
    public void AnAreaInADialog_KnowsWhichWindowLiesAbove()
    {
        using var app = Start(new Button("Outside"));
        app.Run(() => new Layer { IsModal = true, Content = new Plate(_area) { Width = 500, Height = 350 } }.Open(app.Window));
        var other = new Window("Other") { IsAlwaysOnTop = true };
        app.Run(() => _area.Show(other));
        app.Run(() => _area.SetPlace(other, RectF64.FromSize(300, 200, 150, 100)));
        var seen = Show(app, CreateQuestion(), RectF64.FromSize(20, 20, 200, 120));
        Assert.AreEqual(s_second, Wait(app, seen));
        app.Run(() => _area.SetPlace(other, RectF64.FromSize(20, 20, 150, 100)));
        app.Run(() => _allow.Focus());
        Assert.AreEqual(TimeSpan.Zero, Wait(app, seen));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void APopupWithAWindowOfItsOwn_TellsTheQuestionInAnInnerWindow(bool isOfAnotherWindow)
    {
        var clock = new TestClock();
        var platform = new ScriptedPlatform { Features = PlatformFeatures.SeveralWindows | PlatformFeatures.FrameShown | PlatformFeatures.Covered | PlatformFeatures.Popups };
        using var run = new ScriptedRun(platform, new Window("Main") { Width = 600, Height = 400, TitleBar = null, Content = _area }, clock);
        run.Turn();
        run.Window.Sink.StateChanged(WindowState.Active);
        run.Turn();
        var button = new Button("Tools");
        var other = new Window("Other") { TitleBar = null, Content = button };
        var question = CreateQuestion();
        var seen = question.WatchSeen();
        _area.Show(other);
        _area.Show(question);
        run.Turn();
        _area.SetPlace(other, RectF64.FromSize(20, 0, 200, 40));
        _area.SetPlace(question, RectF64.FromSize(20, 60, 200, 120));
        _allow.Focus();
        run.Turn();
        var layer = new Layer { Anchor = button, IsPassive = isOfAnotherWindow, Content = new Plate { Width = 100, Height = 800 } };
        layer.Open(isOfAnotherWindow ? button : _allow);
        run.Turn();
        Assert.IsTrue(layer.HasWindow);
        var popup = platform.Windows[1];
        TellShown();
        clock.MoveTo(clock.Now + s_second);
        Assert.AreEqual(isOfAnotherWindow ? TimeSpan.Zero : s_second, seen.SeenTime);

        // Nobody can see the popup, which can say a part of the question.
        popup.Sink.StateChanged(WindowState.Covered);
        run.Turn();
        clock.MoveTo(clock.Now + s_second);
        Assert.AreEqual(TimeSpan.Zero, seen.SeenTime);
        layer.Close();
        run.Turn();
        TellShown();
        clock.MoveTo(clock.Now + s_second);
        Assert.AreEqual(s_second, seen.SeenTime);

        void TellShown()
        {
            run.Window.Sink.FrameShown(run.Window.Frames[^1].Id, new FrameTiming(clock.Now, default));
            if (layer.HasWindow)
            {
                popup.Sink.FrameShown(popup.Frames[^1].Id, new FrameTiming(clock.Now, default));
            }

            run.Turn();
        }
    }

    [TestMethod]
    public void SeveralWindowsThatHideADrawingTogether_CoverIt()
    {
        // The window has only one edge left to see at first.
        using var app = Start(_area);
        var (left, right) = (new Window("Left") { IsAlwaysOnTop = true }, new Window("Right") { IsAlwaysOnTop = true });
        var question = new Window("Question") { TitleBar = null, Content = new Plate() };
        var seen = question.WatchSeen();
        app.Run(() => Array.ForEach([left, right, question], _area.Show));
        app.Run(() =>
        {
            _area.SetPlace(question, RectF64.FromSize(100, 100, 200, 120));
            _area.SetPlace(left, RectF64.FromSize(80, 80, 130, 180));
            _area.SetPlace(right, RectF64.FromSize(260, 80, 130, 180));
            question.Activate();
        });
        Assert.AreEqual(s_second, Wait(app, seen));
        app.Run(() => _area.SetPlace(right, RectF64.FromSize(190, 80, 130, 180)));
        Assert.AreEqual(TimeSpan.Zero, Wait(app, seen));
    }

    [TestMethod]
    public void AnErrorOfTheWindowAround_DoesNotLetTheTimeGoOn()
    {
        var clock = new TestClock();
        var main = new Window("Main") { Content = _area };
        using var run = new ScriptedRun(new ScriptedPlatform(), main, clock);
        run.Turn();
        run.Window.Sink.StateChanged(WindowState.Active);
        run.Turn();
        var question = CreateQuestion();
        var seen = question.WatchSeen();
        _area.Show(question);
        run.Turn();
        clock.MoveTo(clock.Now + s_second);
        Assert.AreEqual(s_second, seen.SeenTime);
        Application.Current.Failed += static _ => { };
        main.StateChanged += static (_, _) => throw new InvalidOperationException("State.");
        run.Window.Sink.StateChanged(WindowState.None);
        run.Turn();
        clock.MoveTo(clock.Now + s_second);
        Assert.IsFalse(question.IsActive);
        Assert.AreEqual(TimeSpan.Zero, seen.SeenTime);
    }

    private static TestApplication Start(Visual content)
    {
        var app = new TestApplication(() => new Window("Main") { TitleBar = null, Content = content, Width = 600, Height = 400 });
        app.Activate();
        return app;
    }

    private Window CreateQuestion() => new("Question") { TitleBar = null, Content = new VStack(new TextBlock("Delete everything?"), _allow) };

    private SeenWatch Show(TestApplication app, Window question, RectF64 place)
    {
        var seen = question.WatchSeen();
        app.Run(() => _area.Show(question));
        app.Run(() => { _area.SetPlace(question, place); _allow.Focus(); });
        return seen;
    }

    /// <summary>Lets a second go by, and tells how much of it counts.</summary>
    private static TimeSpan Wait(TestApplication app, SeenWatch seen)
    {
        var time = default(TimeSpan);
        app.Advance(s_second);
        app.Run(() => time = seen.SeenTime);
        return time;
    }

    private static RectF64 Bounds(Visual visual) => new(visual.GetPositionInWindow(), visual.Size);
}
