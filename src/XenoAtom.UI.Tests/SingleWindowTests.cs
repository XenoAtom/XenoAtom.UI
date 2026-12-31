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

/// <summary>An app with several windows on a system that shows only one: the others stand over the content of the first one.</summary>
[TestClass]
public sealed class SingleWindowTests
{
    private readonly List<string> _log = [];
    private readonly TextBox _field = new() { Name = "Field", VerticalAlignment = VerticalAlignment.Top };
    private Window _first = null!;

    [TestMethod]
    public void AnotherWindow_LiesOverTheContent_WhichIsStillUsed()
    {
        using var app = Start();
        var second = Show(app, "Second", 200, 120);
        Assert.IsTrue(second.IsOpen);
        Assert.IsTrue(second.IsActive);
        CollectionAssert.AreEqual(new[] { _first, second }, app.Application.OpenWindows.ToArray());
        Assert.HasCount(1, app.Application.Windows.Where(static window => !window.IsInner).ToArray());
        Assert.AreEqual(new PointF64(300, 200), Bounds(second).Center, "In the middle of the content.");
        Assert.AreSame(_field, _first.Content);

        // Beside the window the content gets the pointer, and below the window it does not.
        app.Find(Role.TextBox, "Field").Click();
        app.Type("one");
        Assert.AreEqual("one", _field.Text);
        Assert.IsFalse(second.IsActive);
        app.Run(() => _field.VerticalAlignment = VerticalAlignment.Stretch);
        app.MovePointer(Bounds(second).Center);
        app.PointerDown();
        app.PointerUp();
        Assert.IsTrue(second.IsActive);

        // The title moves it, and it stays in the window.
        app.MovePointer(new PointF64(Bounds(second).Left + 40, Bounds(second).Top + 8));
        app.PointerDown();
        app.MovePointer(new PointF64(-300, -300));
        app.PointerUp();
        Assert.AreEqual(default, Bounds(second).TopLeft);
        app.Run(second.Close);
        Assert.AreEqual("Second", string.Join(" ", _log));
        app.Type("two");
        Assert.AreEqual("onetwo", _field.Text, "The user goes on where they were.");
    }

    [TestMethod]
    public void AModalWindow_KeepsTheFirstOneFromBeingUsed()
    {
        using var app = Start();
        var other = Show(app, "Other", 100, 80);
        var question = new Window("Question") { Owner = _first, IsModal = true, Width = 200, Height = 100, Content = new Button("Yes") };
        app.Run(() => app.Application.Show(question));
        Assert.IsTrue(question.IsActive);
        app.MovePointer(new PointF64(20, 10));
        app.PointerDown();
        app.PointerUp();
        Assert.IsFalse(_field.IsFocused);
        Assert.IsTrue(question.IsActive);
        app.RequestClose();
        Assert.IsTrue(_first.IsOpen, "The question comes first.");
        app.Run(question.Close);
        app.Find(Role.TextBox, "Field").Click();
        app.Type("two");
        Assert.AreEqual("two", _field.Text);
        Assert.IsTrue(other.IsOpen);
    }

    [TestMethod]
    public void Kinds_MeanTheSame()
    {
        using var app = Start();
        var top = new Window("Top") { IsAlwaysOnTop = true, Width = 100, Height = 80 };
        var tool = new Window("Tool") { Owner = _first, IsTool = true, Width = 120, Height = 90 };
        var note = new Window("Note") { FrameKind = WindowFrameKind.None, TitleBar = null, Width = 90, Height = 60, Content = new TextBlock("Milk") };
        app.Run(() =>
        {
            app.Application.Show(top);
            app.Application.Show(tool);
            app.Application.Show(note);
        });
        Assert.AreEqual("Note Tool Top", string.Join(" ", Area.Windows.OrderBy(static window => window.Title).Select(static window => window.Title)));
        Assert.AreEqual("Top", Area.Windows[^1].Title);
        Assert.IsNull(note.TitleBar);
        Assert.IsNotNull(tool.TitleBar);
        app.Run(note.Activate);
        Assert.AreEqual("Top", Area.Windows[^1].Title);
        foreach (var window in (ReadOnlySpan<Window>)[top, tool, note])
        {
            window.Closed += (_, _) => _log.Add(window.Title);
        }

        app.Run(_first.Close);
        Assert.AreEqual("Note Tool Top First", string.Join(" ", _log), "The last one that was opened goes first.");
    }

    [TestMethod]
    public void AWindow_GoesFromAnAreaOverTheContent_AndBack()
    {
        var desk = new WindowArea();
        using var app = Start(desk);
        var box = new TextBox { Name = "Letter" };
        var window = new Window("Letter") { Width = 200, Height = 120, Content = box };
        window.Closed += (_, _) => _log.Add("Letter");
        app.Run(() =>
        {
            desk.Show(window);
            box.Focus();
        });
        app.Type("one");
        app.Run(() => app.Application.Show(window));
        Assert.IsEmpty(desk.Windows);
        CollectionAssert.AreEqual(new[] { window }, Area.Windows.ToArray());
        app.Type("two");
        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(() => app.Application.Show(window)));
        app.Run(() => desk.Show(window));
        app.Type("three");
        Assert.AreEqual("onetwothree", box.Text);
        CollectionAssert.AreEqual(new[] { window }, desk.Windows.ToArray());
        Assert.IsEmpty(Area.Windows);
        Assert.IsEmpty(_log);
    }

    [TestMethod]
    public void WhatLiesOverWhat_IsKnown()
    {
        var desk = new WindowArea();
        using var app = Start(desk);
        var (below, above) = (new Button("Below"), new Button("Above"));
        app.Run(() =>
        {
            desk.Show(new Window("In the content") { Width = 200, Height = 120, Content = below });
            app.Application.Show(new Window("Over it") { Width = 200, Height = 120, Content = above });
        });
        app.Run(() =>
        {
            Assert.AreEqual("Over it", (SnapshotBuilder.FindOver(below, Bounds(below)) as Window)?.Title);
            Assert.IsNull(SnapshotBuilder.FindOver(above, Bounds(above)));
            List<RectF64>? places = null;
            _first.Inner!.AddAbove(below, ref places);
            Assert.HasCount(1, places!);
            places = null;
            _first.Inner.AddAbove(above, ref places);
            Assert.IsNull(places, "The window in the content lies below.");
        });
    }

    [TestMethod]
    public void TheFirstWindow_CanGetAnotherContentAndTitle()
    {
        using var app = Start();
        var second = Show(app, "Second", 200, 120);
        var next = new TextBox { Name = "Next", VerticalAlignment = VerticalAlignment.Stretch };
        app.Run(() => _first.Content = next);
        Assert.AreSame(next, _first.Content);
        app.Run(() => _first.Content = null);
        Assert.IsNull(_first.Content);
        app.Run(() => _first.TitleBar = new TitleBar());
        Assert.IsNull(_first.Content);
        app.Run(() => _first.Content = next);
        Assert.AreSame(next, _first.Content);
        Assert.IsTrue(second.IsOpen);
        app.MovePointer(Bounds(second).Center);
        app.PointerDown();
        app.PointerUp();
        Assert.IsTrue(second.IsActive, "It still lies above.");
    }

    [TestMethod]
    public void AWindow_OpensWhileTheFirstOneDoes()
    {
        var second = new Window("Second") { Width = 200, Height = 120 };
        var hook = new Hook(() => Application.Current.Show(second));
        using var app = Start(hook);
        Assert.IsTrue(second.IsOpen);
        CollectionAssert.AreEqual(new[] { second }, Area.Windows.ToArray());
        Assert.AreEqual(new SizeF64(200, 120), Bounds(second).Size);
    }

    [TestMethod]
    public void NewCode_KeepsTheWindows()
    {
        using var app = StartWithNewContent();
        var box = new TextBox { Name = "Letter" };
        var second = Show(app, "Second", 200, 120, box);
        app.Run(() => box.Focus());
        app.Type("one");
        var before = _first;
        app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
        Assert.AreNotSame(before, _first);
        CollectionAssert.AreEqual(new[] { second }, Area.Windows.ToArray());
        app.Type("two");
        Assert.AreEqual("onetwo", box.Text);
        Assert.IsEmpty(_log);
    }

    [TestMethod]
    public void NewCode_OpensItsOwnWindowOnce()
    {
        using var app = new TestApplication(() =>
        {
            var window = new Window("First") { Width = 600, Height = 400, TitleBar = null };
            window.Content = new Hook(() => Application.Current.Show(new Window("Tool") { Owner = window, PlacementKey = "tool", Content = new TextBox() }));
            return _first = window;
        }, Options);
        app.Activate();
        app.Run(() => Area.Windows[0].Content!.Focus());
        app.Type("one");
        for (var i = 0; i < 2; i++)
        {
            app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
            Assert.HasCount(1, Area.Windows);
            Assert.AreSame(_first, Area.Windows[0].Owner);
            Assert.AreEqual("one", ((TextBox)Area.Windows[0].Content!).Text);
        }
    }

    [TestMethod]
    public void NewCode_ClosesTheWindowBefore()
    {
        using var app = StartWithNewContent();
        var before = _first;
        bool? isOpen = null;
        before.Closed += (_, _) => isOpen = before.IsOpen;
        app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
        Assert.AreEqual(false, isOpen);
    }

    [TestMethod]
    public void NewCode_KeepsAWindowPutAway()
    {
        using var app = StartWithNewContent();
        var second = Show(app, "Second", 200, 120);
        app.Run(() => second.State = WindowState.Hidden);
        app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
        Assert.IsTrue(second.State.HasFlag(WindowState.Hidden));
        CollectionAssert.AreEqual(new[] { second }, Area.Windows.ToArray());
    }

    [TestMethod]
    public void AWindowBeforeTheFirstOne_StandsOverIt()
    {
        var most = 0;
        ScriptedPlatform platform = null!;
        platform = new ScriptedPlatform { Features = PlatformFeatures.None, Created = _ => most = Math.Max(most, platform.Windows.Count) };
        var splash = new Window("Splash") { Width = 100, Height = 80 };
        using var runner = new ApplicationRunner(platform, () =>
        {
            Application.Current.Show(splash);
            return _first = new Window("First");
        });
        runner.Turn();
        Assert.HasCount(1, platform.Windows);
        Assert.AreEqual(1, most, "There are never two at the same time.");
        CollectionAssert.AreEqual(new[] { splash }, Area.Windows.ToArray());
        Assert.IsTrue(splash.IsOpen);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheNextFirstWindow_ComesAfterTheOneBefore(bool isWhileItLeaves)
    {
        var most = 0;
        ScriptedPlatform platform = null!;
        platform = new ScriptedPlatform { Features = PlatformFeatures.None, Created = _ => most = Math.Max(most, platform.Windows.Count) };
        var (next, last) = (new Window("Next"), new Window("Last"));
        var isDone = false;
        var hook = new LeaveHook(() =>
        {
            if (isWhileItLeaves)
            {
                ShowNext();
            }
        });
        using var run = new ScriptedRun(platform, _first = new Window("First") { Content = hook }, new TestClock());
        run.Turn();
        var child = new Window("Child");
        child.Closed += (_, _) =>
        {
            if (!isWhileItLeaves)
            {
                ShowNext();
            }
        };
        Application.Current.Show(child);
        run.Turn();
        _first.Close();
        run.Turn();
        Assert.IsTrue(isDone);
        Assert.HasCount(1, platform.Windows);
        Assert.AreEqual(1, most, "There are never two at the same time.");
        Assert.IsTrue(next.IsOpen);
        CollectionAssert.AreEqual(new[] { last }, ((WindowArea)next.Over!).Windows.ToArray());

        void ShowNext()
        {
            isDone = true;
            Application.Current.Show(next);
            Application.Current.Show(last);
        }
    }

    [TestMethod]
    public void AQuestion_NeedsNoWindowOfTheSystem()
    {
        using var app = Start();
        Task<DialogButton>? answer = null;
        var yes = new DialogButton("Yes");
        app.Run(() => answer = new Dialog("Sure?", "Really?", yes, DialogButton.Cancel).ShowAsync());
        app.Find(Role.Button, "Yes").Click();
        app.Turn();
        Assert.IsTrue(answer!.IsCompleted);
        Assert.AreSame(yes, answer.Result);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatAlwaysComesBack_DoesNotStopTheEnd(bool isInArea)
    {
        var desk = new WindowArea();
        var app = Start(desk);
        var count = 0;
        try
        {
            app.Run(Again);
            Assert.AreEqual(1, count);
            if (isInArea)
            {
                app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(_first.Close));
                Assert.IsEmpty(app.Application.OpenWindows);
            }
            else
            {
                // It belongs to nobody, so it takes the place of the first one, as it stays where there are several.
                app.Run(_first.Close);
                Assert.AreEqual(2, count);
                Assert.HasCount(1, app.Application.OpenWindows);
            }

            Assert.IsFalse(_first.IsOpen);
        }
        finally
        {
            app.Dispose();
        }

        void Again()
        {
            count++;
            var window = new Window("Tool");
            window.Closed += (_, _) => Again();
            if (isInArea)
            {
                desk.Show(window);
            }
            else
            {
                Application.Current.Show(window);
            }
        }
    }

    [TestMethod]
    public void NewCode_OpensAWindowBeforeTheFirstOneOnce()
    {
        using var app = new TestApplication(() =>
        {
            Application.Current.Show(new Window("Splash") { PlacementKey = "splash" });
            return _first = new Window("First");
        }, Options);
        app.Activate();
        app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
        Assert.HasCount(1, Area.Windows);
        Assert.HasCount(2, app.Application.OpenWindows);
    }

    [TestMethod]
    public void NewCode_LeavesWhatClosesOnTheWayClosed()
    {
        using var app = StartWithNewContent();
        var old = _first;
        old.Closed += (_, _) => _log.Add("First");
        var sibling = new Window("Sibling");
        sibling.Closed += (_, _) => _log.Add("Sibling");
        Show(app, "Mine", 200, 100, new LeaveHook(() => { sibling.Close(); old.Close(); }));
        app.Run(() => app.Application.Show(sibling));
        app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
        Assert.AreEqual("Sibling First", string.Join(" ", _log));
        Assert.AreEqual("Mine", Area.Windows.Single().Title);
        Assert.IsTrue(_first.IsOpen);
        app.Find(Role.TextBox).Click();
        app.Type("one");
        Assert.AreEqual("one", ((TextBox)_first.Content!).Text, "The window of the system is still there.");
    }

    [TestMethod]
    public void NewCode_ComesAlsoWhenAClosedWindowAlwaysOpensAnother()
    {
        using var app = new TestApplication(() => _first = new Window("First") { Content = new Hook(static () => Application.Current.Show(new Window("Tool"))) }, Options);
        app.Activate();
        var (old, count) = (Area, 0);
        old.Windows[0].Closed += OpenNext;
        app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
        Assert.IsLessThan(40, count);
        Assert.IsEmpty(old.Windows);
        Assert.AreEqual("Tool", Area.Windows.Single().Title);

        void OpenNext(object? sender, EventArgs e)
        {
            // Without an end the reload would have none.
            if (++count < 40)
            {
                var next = new Window("Next");
                next.Closed += OpenNext;
                old.Show(next);
            }
        }
    }

    [TestMethod]
    public void SeveralWindowsBeforeTheFirstOne_StandOverIt_AndTheSystemShowsOne()
    {
        var most = 0;
        ScriptedPlatform platform = null!;
        platform = new ScriptedPlatform { Features = PlatformFeatures.None, Created = _ => most = Math.Max(most, platform.Windows.Count) };
        var (next, onTheWay) = (new Window("Next"), new Window("OnTheWay"));
        var splash = new Window("Splash") { Content = new LeaveHook(() => ShowOnce(onTheWay)) };
        using var runner = new ApplicationRunner(platform, () =>
        {
            Application.Current.Show(splash);
            Application.Current.Show(next);
            return _first = new Window("First");
        });
        runner.Turn();
        Assert.AreEqual(1, most);
        Assert.HasCount(3, Area.Windows);
        splash.Close();
        runner.Turn();
        Assert.IsTrue(next.IsOpen);
        Assert.IsTrue(onTheWay.IsOpen);

        static void ShowOnce(Window window)
        {
            if (!window.IsOpen)
            {
                Application.Current.Show(window);
            }
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheNextFirstWindow_ThatDoesNotCome_IsNeverCreated(bool fails)
    {
        var platform = new ScriptedPlatform { Features = PlatformFeatures.None };
        var area = new WindowArea();
        var next = new Window("Next") { Content = new Hook(() => { if (fails) { throw new InvalidOperationException("On the way."); } }) };
        _first = new Window("First")
        {
            Content = new LeaveHook(() =>
            {
                if (fails)
                {
                    Assert.ThrowsExactly<InvalidOperationException>(() => Application.Current.Show(next));
                }
                else
                {
                    Application.Current.Show(next);
                    area.Show(next);
                }
            }),
        };
        using var run = new ScriptedRun(platform, _first, new TestClock());
        run.Turn();
        _first.Close();
        run.Turn();
        Assert.IsEmpty(platform.Windows);
        Assert.AreEqual(!fails, next.IsOpen);
    }

    [TestMethod]
    public void CtrlF6_StaysInAModalWindow()
    {
        using var app = Start();
        var other = Show(app, "Other", 150, 100);
        var yes = new Button("Yes");
        var question = new Window("Question") { Owner = _first, IsModal = true, Width = 200, Height = 100, Content = yes };
        app.Run(() => { app.Application.Show(question); yes.Focus(); });
        app.PressKey(Key.F6, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.IsTrue(yes.IsFocused);
        app.Run(other.Activate);
        Assert.IsTrue(question.IsActive);
        Assert.AreSame(question, Area.Windows[^1]);
    }

    private static TestOptions Options => new() { Features = new TestOptions().Features & ~PlatformFeatures.SeveralWindows };

    private WindowArea Area => (WindowArea)_first.Over!;

    private TestApplication Start(Visual? content = null)
    {
        var app = new TestApplication(() => _first = new Window("First") { Width = 600, Height = 400, TitleBar = null, Content = content ?? _field }, Options);
        _first.Closed += (_, _) => _log.Add("First");
        app.Activate();
        return app;
    }

    /// <summary>Starts an app that can be created again.</summary>
    private TestApplication StartWithNewContent()
    {
        var app = new TestApplication(() => _first = new Window("First") { Width = 600, Height = 400, TitleBar = null, Content = new TextBox() }, Options);
        app.Activate();
        return app;
    }

    private Window Show(TestApplication app, string title, double width, double height, Visual? content = null)
    {
        var window = new Window(title) { Width = width, Height = height, Content = content ?? new TextBlock("Text") };
        window.Closed += (_, _) => _log.Add(title);
        app.Run(() => app.Application.Show(window));
        return window;
    }

    private static RectF64 Bounds(Visual visual) => new(visual.GetPositionInWindow(), visual.Size);

    private sealed class LeaveHook(Action onDetach) : Visual
    {
        protected override void OnDetached() => onDetach();
    }

    private sealed class Hook(Action onAttach) : Visual
    {
        protected override void OnAttached() => onAttach();
    }
}
