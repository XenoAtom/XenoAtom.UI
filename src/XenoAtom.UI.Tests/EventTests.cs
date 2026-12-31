// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Events that go through the tree, and what the window makes of a press.</summary>
[TestClass]
public sealed partial class EventTests
{
    private const int Steps = 100;

    private static readonly PointF64 s_middle = new(20, 20);
    private static readonly PointF64 s_outside = new(150, 90);

    [TestMethod]
    public void Pointer_GoesDownAndUpAgain()
    {
        var log = new StringBuilder();
        var inner = new Pad { Name = "inner", Width = 40, Height = 40 };
        var outer = new Pad(inner) { Name = "outer" };
        foreach (var visual in (Visual[])[outer, inner])
        {
            visual.PreviewPointerPressed += (sender, ref e) => log.Append($"down {sender.Name}, ");
            visual.OnPointerPressed((sender, ref e) => log.Append($"up {sender.Name} from {e.Source.Name}, "));
        }

        using var app = Show(outer);
        app.Window.OnPointerPressed((_, ref _) => log.Append("window"));
        Send(app, InputEventKind.PointerPressed, s_middle);
        Assert.AreEqual("down outer, down inner, up inner from inner, up outer from inner, window", log.ToString());
    }

    [TestMethod]
    public void Preview_ThatUsesAKey_KeepsItFromTheOthers()
    {
        var log = "";
        var button = new Button("Go").Click(() => log += "click ");
        var isUsed = true;
        using var app = Show(button);
        button.Focus();
        app.Window.PreviewKeyDown += (_, ref e) =>
        {
            log += $"preview {e.Key} ";
            e.IsHandled = isUsed;
        };
        app.Window.KeyDown += (_, ref e) => log += $"key {e.Key} ";
        app.PressKey(Key.Enter);
        Assert.AreEqual("preview Enter ", log);
        isUsed = false;
        app.PressKey(Key.Enter);
        app.PressKey(Key.A);
        Assert.AreEqual("preview Enter preview Enter click preview A key A ", log);
    }

    [TestMethod]
    public void Handler_ThatRemovesItsParent_DoesNotStopTheEvent()
    {
        var log = "";
        var button = new Button("Go");
        var middle = new VStack(button);
        var outer = new VStack(middle, new Button("Other"));
        button.OnClicked(_ => outer.Remove(middle));
        middle.AddHandler(Button.ClickedEvent, (_, _) => log += "middle ");
        outer.AddHandler(Button.ClickedEvent, (sender, e) => log += $"{sender!.GetType().Name} from {((Button)e.Source!).GetType().Name} ");
        using var app = Show(outer);
        app.Find(Role.Button, "Go").Click();
        Assert.AreEqual("VStack from Button ", log);
        Assert.IsNull(button.Window);
    }

    [TestMethod]
    public void RemovedHandler_IsNotCalled()
    {
        var count = 0;
        var button = new Button("Go");
        EventHandler<RoutedEventArgs> handler = (_, _) => count++;
        button.Clicked += handler;
        button.Clicked += handler;
        button.Clicked -= handler;
        button.Clicked += null;
        button.Press();
        Assert.AreEqual(1, count);
        button.Clicked -= handler;
        button.Clicked -= handler;
        button.Press();
        Assert.AreEqual(1, count);
    }

    [TestMethod]
    [DataRow(RoutingStrategy.Bubble, "inner outer ")]
    [DataRow(RoutingStrategy.Tunnel, "outer inner ")]
    [DataRow(RoutingStrategy.Direct, "inner ")]
    public void EventOfAControl_FollowsItsStrategy(RoutingStrategy strategy, string expected)
    {
        // It is not in a window, and works nevertheless.
        var log = "";
        var inner = new Pad { Name = "inner" };
        var outer = new Pad(inner) { Name = "outer" };
        var routed = strategy switch { RoutingStrategy.Tunnel => Pad.PreviewTurnedEvent, RoutingStrategy.Direct => Pad.StoppedEvent, _ => Pad.TurnedEvent };
        Assert.AreEqual(strategy, routed.Strategy);
        Assert.IsFalse(inner.Tell(routed));
        foreach (var visual in (Visual[])[outer, inner])
        {
            visual.AddHandler(routed, (sender, e) => log += $"{((Visual)sender!).Name} ");
        }

        Assert.IsTrue(inner.Tell(routed));
        Assert.AreEqual(expected, log);
    }

    [TestMethod]
    [DataRow("click")]
    [DataRow("key")]
    [DataRow("action")]
    [DataRow("code")]
    public void EveryHandler_KnowsWhetherAPersonActs(string kind)
    {
        var log = "";
        var panel = new VStack(new Button("Go"));
        panel.AddHandler(Button.ClickedEvent, async (_, e) =>
        {
            log += e.IsFromProgram ? "program " : "person ";
            await Task.Yield();
            log += e.IsFromProgram ? "program " : "person ";
        });
        using var app = Show(panel);
        var button = app.Find(Role.Button);
        var number = button.Target;
        foreach (var isFromProgram in new[] { false, true })
        {
            log = "";
            switch (kind)
            {
                case "click":
                    Send(app, InputEventKind.PointerPressed, button.Bounds.Center, isFromProgram: isFromProgram);
                    Send(app, InputEventKind.PointerReleased, button.Bounds.Center, isFromProgram: isFromProgram);
                    break;
                case "key":
                    ((VStack)app.Window.Content!).Children[0].Focus();
                    app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space, IsFromProgram = isFromProgram });
                    app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Space, IsFromProgram = isFromProgram });
                    break;
                case "action":
                    app.Run(() => app.Inspector.Perform(number, SemanticActions.Press, isFromProgram ? ActionOrigin.Agent : ActionOrigin.VouchedScreenReader(1)));
                    break;
                default:
                    app.Run(((Button)panel.Children[0]).Press);
                    break;
            }

            app.Turn();
            Assert.AreEqual(isFromProgram || kind == "code" ? "program program " : "person person ", log);
        }
    }

    [TestMethod]
    public void PersonWhoLetsGoWhatAProgramHasPressed_DoesNotAct()
    {
        var log = "";
        var button = new Button("Go").OnClicked(e => log += e.IsFromProgram ? "program " : "person ");
        using var app = Show(button);
        var center = app.Find(Role.Button).Bounds.Center;
        Send(app, InputEventKind.PointerPressed, center, isFromProgram: true);
        Send(app, InputEventKind.PointerReleased, center);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space, IsFromProgram = true });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Space });
        Assert.AreEqual("program program ", log);

        // The mark ends with the press.
        app.Find(Role.Button).Click();
        app.PressKey(Key.Space);
        Assert.AreEqual("program program person person ", log);
    }

    [TestMethod]
    public void WhoUsesThePress_GetsAllUntilTheEnd()
    {
        var log = "";
        var pad = new Pad { Width = 40, Height = 40 };
        pad.OnPointerPressed((_, ref e) => e.IsHandled = true)
            .OnPointerMoved((_, ref e) => log += e.IsInside ? "in " : "out ")
            .OnPointerReleased((_, ref e) => log += "up ");
        using var app = Show(new VStack(pad));
        app.MovePointer(s_outside);
        Assert.AreEqual("", log);
        Send(app, InputEventKind.PointerPressed, s_middle);
        app.MovePointer(s_outside);
        app.MovePointer(s_middle);
        Send(app, InputEventKind.PointerReleased, s_outside);
        app.MovePointer(s_outside);
        Assert.AreEqual("out in up ", log);
    }

    [TestMethod]
    [DataRow("remove")]
    [DataRow("hide")]
    [DataRow("disable")]
    [DataRow("disable around")]
    [DataRow("other window")]
    [DataRow("system")]
    [DataRow("dialog")]
    [DataRow("stolen")]
    public void CanceledPress_NeverClicks(string reason)
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        var pad = new Pad(button);
        var stack = new VStack(pad);
        stack.OnPointerClicked((_, ref _) => clicks++);
        using var app = Show(stack);
        app.ChangeState(XenoAtom.UI.Hosting.WindowState.Active);
        var center = app.Find(Role.Button).Bounds.Center;
        Send(app, InputEventKind.PointerPressed, center);
        Assert.IsTrue(button.IsPressed);
        switch (reason)
        {
            case "remove":
                stack.Remove(pad);
                break;
            case "hide":
                pad.IsVisible = false;
                break;
            case "disable":
                button.IsEnabled = false;
                break;
            case "disable around":
                stack.IsEnabled = false;
                break;
            case "other window":
                app.ChangeState(XenoAtom.UI.Hosting.WindowState.None);
                break;
            case "system":
                app.Send(new InputEvent { Kind = InputEventKind.PointerCanceled });
                break;
            case "dialog":
                new Layer { Content = new Button("Yes"), IsModal = true }.Open(stack);
                break;
            case "stolen":
                pad.Steals = true;
                app.MovePointer(new PointF64(center.X + 1, center.Y));
                break;
        }

        app.Turn();
        Assert.IsFalse(button.IsPressed);
        (button.IsEnabled, stack.IsEnabled, pad.IsVisible) = (true, true, true);
        app.Turn();
        Send(app, InputEventKind.PointerReleased, center);
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void HandlerThatFails_LeavesNothingBehind()
    {
        var (clicks, fails) = (0, true);
        var pad = new Pad { Width = 40, Height = 40 };
        pad.OnPointerPressed((_, ref e) => e.IsHandled = fails ? throw new InvalidOperationException("press") : false)
            .OnPointerClicked((_, ref _) => clicks++);
        var button = new Button("Go").Click(() => throw new InvalidOperationException("click"));
        using var app = Show(new VStack(pad, button));
        var failures = new List<string>();
        app.Application.Failed += e => failures.Add(e.Message);
        Send(app, InputEventKind.PointerPressed, s_middle);
        Send(app, InputEventKind.PointerReleased, s_middle);
        Assert.AreEqual(0, clicks, "Nobody knows what the press has done.");
        fails = false;
        Send(app, InputEventKind.PointerPressed, s_middle);
        Send(app, InputEventKind.PointerReleased, s_middle);
        Assert.AreEqual(1, clicks);

        app.Find(Role.Button).Click();
        Assert.IsFalse(button.IsPressed);
        Assert.IsTrue(button.IsHovered);
        CollectionAssert.AreEqual((string[])["press", "click"], failures);
        Assert.IsNull(app.Window.PersonActedAt);
    }

    [TestMethod]
    [DataRow(PointerKind.Mouse)]
    [DataRow(PointerKind.Touch)]
    [DataRow(PointerKind.Pen)]
    public void Clicks_AreCounted(PointerKind kind)
    {
        var counts = new List<int>();
        var pad = new Pad { Width = 80, Height = 80 }.OnPointerClicked((_, ref e) => counts.Add(e.ClickCount));
        using var app = Show(new VStack(pad));
        Click(20);
        Click(21);
        Click(22);
        app.Advance(TimeSpan.FromMilliseconds(501));
        Click(22);

        // It is another place.
        Click(60);
        Click(60);

        // Another button is no part of a double click.
        Click(60, PointerButton.Right);
        Click(60);
        CollectionAssert.AreEqual((int[])[1, 2, 3, 1, 1, 2, 1], counts);

        void Click(double x, PointerButton button = PointerButton.Left)
        {
            Send(app, InputEventKind.PointerPressed, new PointF64(x, 20), button, kind);
            Send(app, InputEventKind.PointerReleased, new PointF64(x, 20), button, kind);
        }
    }

    [TestMethod]
    public void Click_IsWhereTheButtonWentDownAndUp()
    {
        var log = "";
        var (first, second) = (new Pad { Name = "1", Width = 40, Height = 20 }, new Pad { Name = "2", Width = 40, Height = 20 });
        var list = new Pad(new VStack(first, second)) { Name = "list" };
        foreach (var pad in (Pad[])[first, second, list])
        {
            pad.OnPointerClicked((sender, ref e) => log += $"{sender.Name} ");
        }

        using var app = Show(new HStack(list, new Button("Go")));
        Drag(10, 10);
        Assert.AreEqual("1 list ", log);

        // A hand that is not steady: only the list has both.
        log = "";
        Drag(19, 21);
        Assert.AreEqual("list ", log);

        // A drag from one to the other clicks nothing, and one within a visual does.
        log = "";
        Drag(5, 35);
        Assert.AreEqual("", log);
        Drag(5, 15);
        Assert.AreEqual("1 list ", log);

        // The button uses its press itself.
        log = "";
        app.Find(Role.Button).Click();
        Assert.AreEqual("", log);

        void Drag(double from, double to)
        {
            Send(app, InputEventKind.PointerPressed, new PointF64(10, from));
            app.MovePointer(new PointF64(10, to));
            Send(app, InputEventKind.PointerReleased, new PointF64(10, to));
        }
    }

    [TestMethod]
    [DataRow(PointerKind.Mouse, 4)]
    [DataRow(PointerKind.Touch, 16)]
    public void Drag_BeginsAfterAShortWay(PointerKind kind, double limit)
    {
        var drags = new List<bool>();
        PointF64 pressed = default;
        var pad = new Pad { Width = 80, Height = 80 }
            .OnPointerPressed((_, ref e) => (e.IsHandled, pressed) = (true, e.PressPositionInWindow))
            .OnPointerMoved((_, ref e) =>
            {
                drags.Add(e.IsDragging);
                Assert.AreEqual(pressed, e.PressPositionInWindow);
            });
        using var app = Show(new VStack(pad));
        Send(app, InputEventKind.PointerPressed, s_middle, pointer: kind);
        foreach (var way in new[] { 0, limit, limit + 1, 0 })
        {
            Send(app, InputEventKind.PointerMoved, new PointF64(20, 20 + way), PointerButton.None, kind);
        }

        CollectionAssert.AreEqual((bool[])[false, false, true, true], drags);
        Assert.AreEqual(s_middle, pressed);
    }

    [TestMethod]
    public void Context_IsAskedWithThePointerTheKeyAndAScreenReader()
    {
        var log = "";
        var button = new Button("Go");
        var stack = new VStack(button);
        stack.OnContextRequested(e =>
        {
            log += $"{e.Source!.GetType().Name} {e.PositionInWindow?.X} {(e.IsFromProgram ? "program" : "person")}; ";
            e.IsHandled = true;
        });
        using var app = Show(stack);
        var center = app.Find(Role.Button).Bounds.Center;
        app.Find(Role.Button).RightClick();
        app.PressKey(Key.F10, KeyModifiers.Shift);
        app.PressKey(Key.Menu);
        Assert.IsTrue(button.OnAction(new SemanticRequest(SemanticActions.ShowMenu, null, ActionOrigin.Agent)));
        Assert.AreEqual($"Button {center.X} person; Button  person; Button  person; Button  program; ", log);
    }

    [TestMethod]
    public void SecondFinger_CanUseWhatTheFirstOneDoesNotHold()
    {
        var clicks = 0;
        using var app = Show(new HStack(new Button("Go").Click(() => clicks++), new Pad { Width = 50, Height = 50 }));
        var center = app.Find(Role.Button).Bounds.Center;

        // The hand rests on the window.
        Send(app, InputEventKind.PointerPressed, s_outside, pointer: PointerKind.Touch, id: 1);
        Send(app, InputEventKind.PointerPressed, center, pointer: PointerKind.Touch, id: 2);
        Send(app, InputEventKind.PointerMoved, new PointF64(151, 90), PointerButton.None, PointerKind.Touch, id: 1);
        Send(app, InputEventKind.PointerReleased, center, pointer: PointerKind.Touch, id: 2);
        Send(app, InputEventKind.PointerReleased, s_outside, pointer: PointerKind.Touch, id: 1);
        Assert.AreEqual(1, clicks);
        Assert.IsFalse(app.Window.IsHovered, "A finger that is up is nowhere.");
    }

    [TestMethod]
    public void Cursor_IsTheOneOfWhatHasThePointer()
    {
        var isBusy = new State<bool>(false);
        var text = new Pad { Width = 40, Height = 40, Cursor = CursorShape.Text };
        var plain = new Pad { Width = 40, Height = 40 };
        var stack = new HStack(text, plain).Cursor(() => isBusy.Value ? CursorShape.Wait : null);
        text.OnPointerPressed((_, ref e) => e.IsHandled = true);
        using var app = Show(stack);
        Assert.AreEqual(CursorShape.Default, app.Cursor);
        app.MovePointer(s_middle);
        Assert.AreEqual(CursorShape.Text, app.Cursor);
        app.MovePointer(new PointF64(60, 20));
        Assert.AreEqual(CursorShape.Default, app.Cursor);

        // The pointer rests while the app changes its mind.
        isBusy.Value = true;
        app.Turn();
        Assert.AreEqual(CursorShape.Wait, app.Cursor);
        plain.Cursor = CursorShape.Hand;
        app.Turn();
        Assert.AreEqual(CursorShape.Hand, app.Cursor);

        // Who holds the pointer keeps its picture.
        Send(app, InputEventKind.PointerPressed, s_middle);
        app.MovePointer(new PointF64(60, 20));
        Assert.AreEqual(CursorShape.Text, app.Cursor);
        Send(app, InputEventKind.PointerReleased, new PointF64(60, 20));
        Assert.AreEqual(CursorShape.Hand, app.Cursor);
        app.LeavePointer();
        Assert.AreEqual(CursorShape.Default, app.Cursor);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void HitTestVisible_LetsThePointerThrough(bool hasOwnGroup)
    {
        var (above, below) = (new Pad { Width = 40, Height = 40 }, new Pad { Width = 40, Height = 40 });
        var cover = new Pad(above) { Opacity = hasOwnGroup ? .5 : 1 };
        var around = new Pad(cover);
        using var app = Show(new ZStack(below, around));
        app.MovePointer(s_middle);
        Assert.IsTrue(above.IsHovered);
        around.IsHitTestVisible = false;
        app.Turn();
        Assert.IsTrue(below.IsHovered);
        Assert.IsFalse(above.IsHovered);
        around.IsHitTestVisible = true;
        app.Turn();
        Assert.IsTrue(above.IsHovered);
    }

    [TestMethod]
    public void RoundVisual_HasNoCorners()
    {
        var pad = new Pad { Width = 40, Height = 40, Radius = 20 };
        using var app = Show(new VStack(pad));
        foreach (var (x, y, isInside) in new[] { (20, 20, true), (1, 20, true), (20, 39, true), (2, 2, false), (38, 38, false), (7, 7, true) })
        {
            app.MovePointer(new PointF64(x, y));
            Assert.AreEqual(isInside, pad.IsHovered, $"{x}, {y}");
        }
    }

    [TestMethod]
    public void Finger_FindsASmallControlBesideIt()
    {
        var log = "";
        var (small, neighbor) = (new Button { Width = 20, Height = 20 }.Click(() => log += "small "), new Button { Width = 60, Height = 60 }.Click(() => log += "large "));
        var row = new Pad(new HStack(small, neighbor)) { Width = 150, Height = 90 };
        using var app = Show(new VStack(row));
        var bounds = new RectF64(small.GetPositionInWindow(), small.Size);
        Assert.AreEqual(new SizeF64(20, 20), bounds.Size);
        var (below, onNeighbor) = (new PointF64(10, bounds.Bottom + 11), new PointF64(bounds.Right + 2, bounds.Center.Y));
        Tap(below, PointerKind.Touch);
        Assert.AreEqual("small ", log);
        Tap(below, PointerKind.Mouse);
        Tap(new PointF64(10, bounds.Bottom + 13), PointerKind.Touch);
        Assert.AreEqual("small ", log);

        // Another control that is really there comes first.
        Tap(onNeighbor, PointerKind.Touch);
        Assert.AreEqual("small large ", log);

        void Tap(PointF64 place, PointerKind kind)
        {
            Send(app, InputEventKind.PointerPressed, place, pointer: kind);
            Send(app, InputEventKind.PointerReleased, place, pointer: kind);
        }
    }

    [TestMethod]
    [DataRow(DragDirections.Horizontal, 40, 0, true)]
    [DataRow(DragDirections.Horizontal, 0, -40, false)]
    [DataRow(DragDirections.Vertical, 0, -40, true)]
    [DataRow(DragDirections.Both, 0, -40, true)]
    [DataRow(DragDirections.None, 0, -40, false)]
    public void Finger_MovesAControlOrScrolls(DragDirections drags, int x, int y, bool isMoved)
    {
        var handle = new Pad { Width = 60, Height = 60, Drags = drags };
        var viewer = new ScrollViewer(new VStack(handle, new Pad { Height = 500 })) { Height = 100 };
        using var app = Show(viewer);
        var (moves, isUp) = (0, false);
        handle.OnPointerPressed((_, ref e) => e.IsHandled = true).OnPointerMoved((_, ref _) => moves++).OnPointerReleased((_, ref _) => isUp = true);
        var start = new PointF64(30, 50);
        Send(app, InputEventKind.PointerPressed, start, pointer: PointerKind.Touch);
        for (var i = 1; i <= 4; i++)
        {
            Send(app, InputEventKind.PointerMoved, new PointF64(start.X + (x * i / 4.0), start.Y + (y * i / 4.0)), PointerButton.None, PointerKind.Touch);
        }

        Send(app, InputEventKind.PointerReleased, new PointF64(start.X + x, start.Y + y), pointer: PointerKind.Touch);
        app.FinishMotion();
        Assert.AreEqual(isMoved, isUp);
        Assert.AreEqual(isMoved, moves == 4, $"{moves}");
        Assert.AreEqual(isMoved, viewer.Offset.Y == 0, $"{viewer.Offset}");
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void MovesAndKeysWithoutAListener_AllocateNothing()
    {
        var rows = Enumerable.Range(0, 25).Select(static _ => (Visual)new HStack([.. Enumerable.Range(0, 40).Select(static _ => (Visual)new Button { Width = 10, Height = 10 })]));
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 250, Content = new VStack([.. rows]) });
        var step = 0;

        // A button gets what it needs for its states when the pointer comes to it for the first time.
        for (var i = 0; i < 2 * Steps; i++)
        {
            Move();
        }

        Assert.AreEqual(0, app.Allocations(Move));

        void Move()
        {
            step = (step + 1) % Steps;
            app.MovePointer(new PointF64(step * 7 % 400, step * 3 % 250));
            app.PressKey(Key.A);
        }
    }

    [TestMethod]
    [DataRow(true, false, true, DisplayName = "A person presses another key meanwhile")]
    [DataRow(true, true, true, DisplayName = "A person presses the same key meanwhile")]
    [DataRow(false, false, false, DisplayName = "A program presses another key meanwhile")]
    public void KeyThatAProgramHasPressed_IsNoActOfAPerson(bool isFromProgram, bool isSameKey, bool expected)
    {
        var origins = new List<bool>();
        var button = new Button("Allow");
        button.Clicked += (_, e) => origins.Add(e.IsFromProgram);
        using var app = TestApplication.Show(button);
        button.Focus();
        Send(InputEventKind.KeyDown, Key.Space, isFromProgram);
        Send(InputEventKind.KeyDown, isSameKey ? Key.Space : Key.A, !isFromProgram);
        Send(InputEventKind.KeyUp, Key.Space, isFromProgram: false);
        Assert.AreEqual(expected, origins.Single());

        // It is over then.
        app.PressKey(Key.Space);
        Assert.IsFalse(origins[^1]);

        void Send(InputEventKind kind, Key key, bool isFromProgram) => app.Send(new InputEvent { Kind = kind, Key = key, IsFromProgram = isFromProgram });
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void EventsOfTheInputWithListeners_AllocateNothing()
    {
        var count = 0;
        var pad = new Pad { Width = 80, Height = 80, Cursor = CursorShape.Hand };
        pad.OnPointerMoved((_, ref _) => count++).OnKeyDown((_, ref _) => count++).OnPointerClicked((_, ref _) => count++);
        using var app = Show(new VStack(pad));
        app.Window.OnPreviewKeyDown((_, ref _) => count++).OnPreviewPointerMoved((_, ref _) => count++);
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.MovePointer(s_middle);
            app.MovePointer(s_outside);
            Send(app, InputEventKind.PointerPressed, s_middle);
            Send(app, InputEventKind.PointerReleased, s_middle);
            app.PressKey(Key.A);
        }));
        Assert.IsGreaterThan(0, count);
    }

    private static void Send(TestApplication app, InputEventKind kind, PointF64 position, PointerButton button = PointerButton.Left, PointerKind pointer = PointerKind.Mouse, long id = 0, bool isFromProgram = false)
        => app.Send(new InputEvent { Kind = kind, Position = position, Button = button, PointerKind = pointer, PointerId = id, IsFromProgram = isFromProgram });

    private static void Send(TestApplication app, InputEventKind kind, PointF64 position, PointerKind pointer) => Send(app, kind, position, PointerButton.Left, pointer);

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 200, Height = 100, Content = content });

    /// <summary>A visual that takes the pointer.</summary>
    private sealed partial class Pad : Visual
    {
        public Pad(params Visual[] children)
        {
            foreach (var child in children)
            {
                AddChild(child);
            }
        }

        [RoutedEvent]
        public partial event EventHandler<RoutedEventArgs>? Turned;

        [RoutedEvent(RoutingStrategy.Tunnel)]
        public partial event EventHandler<RoutedEventArgs>? PreviewTurned;

        [RoutedEvent(RoutingStrategy.Direct)]
        public partial event EventHandler<RoutedEventArgs>? Stopped;

        [Bindable]
        public partial double Radius { get; set; }

        /// <summary>Gets or sets whether it takes the pointer from what is in it with the next move.</summary>
        public bool Steals { get; set; }

        public DragDirections Drags { get; init; }

        protected internal override bool IsPointerTarget => true;

        protected internal override DragDirections TouchDrag => Drags;

        protected internal override double PointerRadius => Radius;

        public bool Tell(RoutedEvent<EventHandler<RoutedEventArgs>> routed)
        {
            var hasListener = HasListener(routed);
            Raise(routed);
            return hasListener;
        }

        protected override void OnAttached() => PreviewPointerMoved += Steal;

        private void Steal(Visual sender, ref PointerEvent e)
        {
            if (Steals)
            {
                CapturePointer();
                e.IsHandled = true;
            }
        }
    }
}
