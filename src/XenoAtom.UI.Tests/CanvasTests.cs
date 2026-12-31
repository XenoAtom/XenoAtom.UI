// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a person does on a <see cref="Canvas"/>, and what an app draws on it.</summary>
[TestClass]
public sealed class CanvasTests
{
    [TestMethod]
    public void Canvas_KeepsTheContract()
        => ControlContract.Verify(static probe => CreateBoard(probe), new ContractOptions { Change = static canvas => ((Canvas)canvas).Zoom = ((Canvas)canvas).Zoom == 1 ? 1.5 : 1 });

    [TestMethod]
    public void Canvas_ShowsWhatTheAppDraws()
    {
        StateSheet.Capture(Create, new StateSheetOptions
        {
            States =
            [
                ControlState.Normal,
                new("Near", static (app, _) => { app.Find<Canvas>().Visual.Zoom = 2; }),
                new("Far", static (app, _) => { app.Find<Canvas>().Visual.Zoom = .5; }),
                new("All", static (app, _) => { app.Find<Canvas>().Visual.ShowsAll = true; }),
                new("Node", static (app, _) => app.PressKey(Key.Tab)),
            ],
        }).Verify();

        static Canvas Create()
        {
            var canvas = CreateBoard();
            canvas.Overlay = static context => context.Outline(new RectF64(20, 20, 300, 200), 4, context.Hairline, ThemeColor.Accent);
            return canvas;
        }
    }

    /// <summary>One unit is one unit of the window, and the zoom and the origin change that.</summary>
    [TestMethod]
    public void Places_FollowTheView()
    {
        using var app = Show(CreateBoard(), out var canvas);
        Assert.AreEqual(new PointF64(30, 40), canvas.ToPlane(new PointF64(30, 40)));
        AssertPlace(new RectF64(40, 40, 140, 100), app, "One");
        (canvas.Zoom, canvas.Origin) = (2, new PointF64(30, 10));
        app.Turn();
        AssertPlace(new RectF64(20, 60, 220, 180), app, "One");
        Assert.AreEqual(new PointF64(20, 60), canvas.ToView(new PointF64(40, 40)));
        Assert.AreEqual(new PointF64(40, 40), canvas.ToPlane(new PointF64(20, 60)));
        Assert.AreEqual(new RectF64(30, 10, 230, 160), canvas.Seen);
    }

    /// <summary>What is under the pointer stays there, also when several steps come before a frame.</summary>
    [TestMethod]
    public void TheWheel_ZoomsAroundThePointer()
    {
        using var app = Show(CreateBoard(), out var canvas);
        var place = new PointF64(120, 90);
        app.MovePointer(InWindow(canvas, place));
        var point = canvas.ToPlane(place);
        for (var i = 0; i < 3; i++)
        {
            app.Platform.Send(app.Platform.Windows[0], new InputEvent { Kind = InputEventKind.PointerScrolled, Position = InWindow(canvas, place), Scroll = new ScrollDelta(0, -1) { Source = ScrollSource.Wheel } });
        }

        app.Turn();
        Assert.AreEqual(Math.Pow(1.25, 3), canvas.Zoom, 1e-9);
        AssertNear(point, canvas.ToPlane(place), 1);

        // It does not go away with many steps, although the plane always stands on a whole pixel.
        for (var i = 0; i < 40; i++)
        {
            app.Find<Canvas>().Wheel(0, i % 8 < 4 ? 1 : -1);
        }

        AssertNear(place, canvas.ToView(point), 1);
        for (var i = 0; i < 40; i++)
        {
            app.Find<Canvas>().Wheel(0, -1);
        }

        Assert.AreEqual(8, canvas.Zoom);
        for (var i = 0; i < 40; i++)
        {
            app.Find<Canvas>().Wheel(0, 1);
        }

        Assert.AreEqual(.1, canvas.Zoom, 1e-9);
    }

    /// <summary>Fingers on a touch pad move the plane, and zoom only with the key.</summary>
    [TestMethod]
    public void Fingers_MoveThePlane()
    {
        using var app = Show(CreateBoard(), out var canvas);
        Scroll(KeyModifiers.None);
        Assert.AreEqual((1d, new PointF64(25, 50)), (canvas.Zoom, canvas.Origin));
        Scroll(KeyModifiers.Control);
        Assert.IsLessThan(1, canvas.Zoom);

        void Scroll(KeyModifiers modifiers)
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = InWindow(canvas, new PointF64(300, 200)), Modifiers = modifiers, Scroll = new ScrollDelta(.5, 1) { Source = ScrollSource.Fingers, Phase = ScrollPhase.Touching } });
        }
    }

    /// <summary>A drag on the ground moves the plane, and never so far that all nodes are gone.</summary>
    [TestMethod]
    public void ADragOnTheGround_MovesThePlane()
    {
        using var app = Show(CreateBoard(), out var canvas);
        var clicks = 0;
        canvas.PointerClicked += (_, ref _) => clicks++;
        Drag(app, canvas, new PointF64(300, 200), new PointF64(260, 170));
        Assert.AreEqual(new PointF64(40, 30), canvas.Origin);
        Assert.AreEqual(0, clicks);
        Drag(app, canvas, new PointF64(300, 200), new PointF64(-5000, 200));
        Assert.AreEqual(280 - 40, canvas.Origin.X, "40 units of the last node are still there");
        Click(app, canvas, new PointF64(300, 250));
        Assert.AreEqual(1, clicks);
    }

    /// <summary>An app that takes the press has the left button for itself, such as for a pen. The middle button still moves the plane, also over a node.</summary>
    [TestMethod]
    public void APressOfTheApp_IsNoMoveOfThePlane()
    {
        using var app = Show(CreateBoard(), out var canvas);
        var points = new List<PointF64>();
        canvas.PointerPressed += (_, ref e) => e.IsHandled = e.Button == PointerButton.Left;
        canvas.PointerMoved += (_, ref e) =>
        {
            if ((e.HeldButtons & PointerButtons.Left) != 0)
            {
                points.Add(canvas.ToPlane(e.GetPosition(canvas)));
            }
        };
        Drag(app, canvas, new PointF64(300, 200), new PointF64(260, 170));
        Assert.AreEqual(default, canvas.Origin);
        Assert.AreEqual(new PointF64(260, 170), points[^1]);
        Drag(app, canvas, new PointF64(60, 60), new PointF64(40, 50), PointerButton.Middle);
        Assert.AreEqual(new PointF64(20, 10), canvas.Origin);
        Assert.AreEqual(new RectF64(40, 40, 140, 100), canvas.Nodes[0].Area);
    }

    /// <summary>A node stays under the pointer at each zoom, comes above the others, and tells once.</summary>
    [TestMethod]
    public void ADragOfANode_MovesIt()
    {
        using var app = Show(CreateBoard(), out var canvas);
        var moves = new List<(RectF64 From, RectF64 To)>();
        canvas.Zoom = 2;
        app.Turn();
        var one = canvas.Nodes[0];
        one.Moved += (_, e) => moves.Add((e.From, e.To));
        Drag(app, canvas, new PointF64(100, 100), new PointF64(130, 160));
        Assert.AreEqual(new RectF64(55, 70, 155, 130), one.Area);
        Assert.AreSequenceEqual([(new RectF64(40, 40, 140, 100), new RectF64(55, 70, 155, 130))], moves);
        Assert.AreSame(one, canvas.Nodes[^1]);
        Assert.IsTrue(one.IsFocused);

        // On the lines of the grid.
        canvas.Grid = 20;
        Drag(app, canvas, new PointF64(130, 160), new PointF64(136, 170));
        Assert.AreEqual(new RectF64(60, 80, 160, 140), one.Area);

        // Escape brings it back, and nobody hears of it.
        moves.Clear();
        Send(app, canvas, InputEventKind.PointerPressed, new PointF64(130, 180), PointerButton.Left);
        Send(app, canvas, InputEventKind.PointerMoved, new PointF64(230, 180), PointerButton.None);
        Assert.IsTrue(one.IsMoving);
        app.PressKey(Key.Escape);
        Send(app, canvas, InputEventKind.PointerReleased, new PointF64(230, 180), PointerButton.Left);
        Assert.AreEqual(new RectF64(60, 80, 160, 140), one.Area);
        Assert.IsFalse(one.IsMoving);
        Assert.IsEmpty(moves);
    }

    /// <summary>While all is seen, the plane follows its nodes. It must not do so under a node that somebody moves.</summary>
    [TestMethod]
    public void ANodeThatIsMoved_HoldsThePlane()
    {
        using var app = Show(CreateBoard(), out var canvas);
        canvas.Extent = null;
        canvas.ShowsAll = true;
        app.Turn();
        var (zoom, seen, one) = (canvas.ActualZoom, canvas.Seen, canvas.Nodes[0]);
        var place = canvas.ToView(new PointF64(60, 60));
        Drag(app, canvas, place, new PointF64(place.X - 100, place.Y - 50));
        Assert.IsFalse(canvas.ShowsAll);
        Assert.AreEqual((zoom, seen), (canvas.Zoom, canvas.Seen));
        Assert.AreEqual(40 - (100 / zoom), one.Area.Left, 1e-6);
    }

    [TestMethod]
    public void Keys_GoToANode_AndMoveIt()
    {
        using var app = Show(CreateBoard(), out var canvas);
        var clicked = new List<string>();
        canvas.AddHandler(CanvasNode.ClickedEvent, (_, e) => clicked.Add(e.Source!.Name!));
        foreach (var node in canvas.Nodes)
        {
            node.Clicked += static (_, _) => { };
        }

        app.PressKey(Key.Tab);
        Assert.IsTrue(canvas.Nodes[0].IsFocused);
        app.PressKey(Key.Right);
        Assert.IsTrue(canvas.Nodes[1].IsFocused);
        app.PressKey(Key.Enter);
        app.Find(Role.Button, "Two").Press();
        Assert.AreSequenceEqual(["Two", "Two"], clicked);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.PressKey(Key.Left, KeyModifiers.Alt | KeyModifiers.Shift);
        Assert.AreEqual(new RectF64(179, 128, 279, 188), canvas.Nodes[1].Area);

        // The plane.
        app.PressKey(Key.Plus);
        Assert.AreEqual(1.25, canvas.Zoom);
        app.PressKey(Key.D0);
        Assert.IsTrue(canvas.ShowsAll);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Assert.IsFalse(canvas.ShowsAll);

        // The group is one stop.
        app.PressKey(Key.Tab);
        Assert.IsFalse(canvas.Nodes[1].IsFocused);
    }

    /// <summary>The keyboard and a screen reader reach a node that is somewhere else on the plane.</summary>
    [TestMethod]
    public void ANodeOutOfView_ComesIntoView()
    {
        using var app = Show(CreateBoard(), out var canvas);
        canvas.Origin = new PointF64(2000, 2000);
        app.Turn();
        Assert.IsFalse(app.Find(Role.Group, "One").IsVisible);
        app.PressKey(Key.Tab);
        app.Turn();
        AssertPlace(new RectF64(16, 16, 116, 76), app, "One");
        Assert.IsTrue(app.Find(Role.Group, "One").IsVisible);
    }

    /// <summary>A node draws again when it changes, and the ground when a node has moved to which it draws a line.</summary>
    [TestMethod]
    public void OnlyWhatHasChanged_DrawsAgain()
    {
        var (grounds, canvas) = (0, CreateBoard());
        canvas.Ground = context =>
        {
            grounds++;
            context.Line(canvas.Nodes[0].Area.Center, canvas.Nodes[1].Area.Center, 2, ThemeColor.Ink);
        };
        using var app = Show(canvas, out _);
        var (one, two) = ((Card)canvas.Nodes[0], (Card)canvas.Nodes[1]);
        (grounds, one.Draws, two.Draws) = (0, 0, 0);
        one.Text.Value = "Other";
        app.Turn();
        Assert.AreEqual((0, 1, 0), (grounds, one.Draws, two.Draws));
        one.Area = one.Area.Offset(new SizeF64(5, 0));
        app.Turn();
        Assert.AreEqual((1, 1, 0), (grounds, one.Draws, two.Draws));
        canvas.Origin = new PointF64(3, 3);
        app.Turn();
        Assert.AreEqual((2, 1, 0), (grounds, one.Draws, two.Draws));
        canvas.Zoom = 1.5;
        app.Turn();
        Assert.AreEqual((3, 2, 1), (grounds, one.Draws, two.Draws));
    }

    /// <summary>The steady state: a node that is moved, a plane that is moved and one that is zoomed need no memory.</summary>
    [TestMethod]
    [DoNotParallelize]
    public void Moves_AllocateNothing()
    {
        using var app = Show(CreateBoard(), out var canvas);
        var step = 0;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            step++;
            canvas.Nodes[0].Area = RectF64.FromSize(40 + (step % 7), 40, 100, 60);
            canvas.Origin = new PointF64(step % 5, step % 3);
            canvas.Zoom = 1 + (step % 4 * .25);
            app.Turn();
        }));

        // A drag brings its node to the top.
        var move = () => canvas.Nodes.MoveToTop(canvas.Nodes[0]);
        Assert.AreEqual(0, app.Allocations(() => app.Run(move)));
    }

    /// <summary>The app can take a node away from the user in the middle of a move.</summary>
    [TestMethod]
    [DataRow("move")]
    [DataRow("cancel")]
    [DataRow("escape")]
    [DataRow("release")]
    public void ANodeThatFollowsAFunctionDuringADrag_StaysThere(string next)
    {
        using var app = Show(CreateBoard(), out var canvas);
        var (one, place, count) = (canvas.Nodes[0], RectF64.FromSize(200, 100, 100, 60), 0);
        one.Moved += (_, _) => count++;
        Send(app, canvas, InputEventKind.PointerPressed, new PointF64(60, 60), PointerButton.Left);
        Send(app, canvas, InputEventKind.PointerMoved, new PointF64(90, 90), PointerButton.None);
        Assert.IsTrue(one.IsMoving);
        app.Run(() => one.Area(() => place));
        switch (next)
        {
            case "move":
                Send(app, canvas, InputEventKind.PointerMoved, new PointF64(120, 90), PointerButton.None);
                break;
            case "cancel":
                app.ChangeState(WindowState.None);
                break;
            case "release":
                break;
            default:
                app.PressKey(Key.Escape);
                break;
        }

        Send(app, canvas, InputEventKind.PointerReleased, new PointF64(120, 90), PointerButton.Left);
        Assert.AreEqual((place, false), (one.Area, one.IsMoving));
        Assert.AreEqual(0, count, "The user has not moved it there.");
    }

    /// <summary>A person cannot change what follows a function, and nothing fails when they try.</summary>
    [TestMethod]
    public void WhatFollowsAFunction_StaysAsItIs()
    {
        var (isAll, zoom, place) = (new State<bool>(true), new State<double>(1), new State<double>(40));
        var create = CreateBoard().ShowsAll(() => isAll.Value).Zoom(() => zoom.Value);
        create.Nodes[0].Area(() => RectF64.FromSize(place.Value, 40, 100, 60));
        using var app = Show(create, out var canvas);
        Try();
        isAll.Value = false;
        app.Turn();
        Try();
        Assert.AreEqual((1d, default, RectF64.FromSize(40, 40, 100, 60)), (canvas.Zoom, canvas.Origin, canvas.Nodes[0].Area));

        void Try()
        {
            app.Find<Canvas>().Wheel(0, -1);
            Drag(app, canvas, new PointF64(350, 40), new PointF64(300, 90));
            Drag(app, canvas, canvas.ToView(new PointF64(80, 70)), new PointF64(200, 90));
            Drag(app, canvas, canvas.ToView(new PointF64(220, 150)), new PointF64(250, 190));
            app.PressKey(Key.Tab);
            app.PressKey(Key.Right, KeyModifiers.Alt);
            app.PressKey(Key.Plus);
            app.PressKey(Key.D0);
            app.PressKey(Key.Left, KeyModifiers.Shift);
        }
    }

    /// <summary>A function for <c>ShowsAll</c> that says no does not lock the plane: the keyboard would go to a node that nobody sees.</summary>
    [TestMethod]
    public void AFunctionThatShowsAll_HoldsThePlaneOnlyWhileItSaysYes()
    {
        var isAll = new State<bool>(false);
        using var app = Show(CreateBoard().ShowsAll(() => isAll.Value), out var canvas);
        canvas.Nodes[1].Area = RectF64.FromSize(2000, 40, 100, 60);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Right);
        Assert.IsTrue(canvas.Nodes[1].IsFocused);
        Assert.IsTrue(canvas.Seen.Contains(canvas.Nodes[1].Area.Center));

        isAll.Value = true;
        app.Turn();
        var origin = canvas.Origin;
        app.PressKey(Key.Left, KeyModifiers.Shift);
        Assert.AreEqual(origin, canvas.Origin);
    }

    /// <summary>The smallest zoom is a limit for the user, and not for <c>ShowsAll</c>.</summary>
    [TestMethod]
    public void ShowsAll_GoesBelowTheSmallestZoom()
    {
        using var app = Show(CreateBoard(), out var canvas);
        (canvas.Extent, canvas.MinZoom, canvas.ShowsAll) = (null, .5, true);
        canvas.Nodes[1].Area = RectF64.FromSize(5000, 40, 100, 60);
        app.Turn();
        Assert.IsTrue(canvas.Seen.Left < canvas.Nodes[0].Area.Left && canvas.Seen.Right > canvas.Nodes[1].Area.Right);
    }

    [TestMethod]
    [DataRow(1e6)]
    [DataRow(1e15)]
    [DataRow(1e300)]
    public void ShowsAll_ShowsAnExtentOfAnySize(double length)
    {
        using var app = Show(CreateBoard(), out var canvas);
        (canvas.Extent, canvas.ShowsAll) = (new RectF64(0, 0, length, length), true);
        app.Turn();
        Assert.IsTrue(canvas.Seen is { Left: < 0, Top: < 0 } seen && seen.Right > length && seen.Bottom > length, $"{canvas.Seen}");
    }

    /// <summary>There is nothing smaller to see, so the page can have the wheel.</summary>
    [TestMethod]
    public void TheWheelAtTheSmallestZoom_LeavesShowsAll()
    {
        using var app = Show(CreateBoard(), out var canvas);
        (canvas.Extent, canvas.MinZoom, canvas.ShowsAll) = (new RectF64(0, 0, 5000, 5000), .2, true);
        app.Turn();
        app.Find<Canvas>().Wheel(0, 1);
        Assert.IsTrue(canvas.ShowsAll);
        app.Find<Canvas>().Wheel(0, -1);
        Assert.IsFalse(canvas.ShowsAll);
    }

    [TestMethod]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NaN)]
    public void AGridThatIsNoNumber_IsNone(double grid)
    {
        using var app = Show(CreateBoard(), out var canvas);
        canvas.Grid = grid;
        app.PressKey(Key.Tab);
        app.PressKey(Key.Right, KeyModifiers.Alt);
        Assert.AreEqual(RectF64.FromSize(48, 40, 100, 60), canvas.Nodes[0].Area);
    }

    /// <summary>Its lines have numbers that are too large, so there is nothing to go to.</summary>
    [TestMethod]
    public void AGridThatIsTooFine_LeavesTheNodeAtThePointer()
    {
        using var app = Show(CreateBoard(), out var canvas);
        var one = canvas.Nodes[0];
        canvas.Grid = double.Epsilon;
        Drag(app, canvas, new PointF64(60, 60), new PointF64(75, 80));
        Assert.AreEqual(RectF64.FromSize(55, 60, 100, 60), one.Area);
    }

    /// <summary>Values that are no numbers draw nothing, and nothing fails.</summary>
    [TestMethod]
    public void BadNumbers_AreNoReasonToFail()
    {
        using var app = Show(CreateBoard(), out var canvas);
        canvas.Nodes[0].Area = new RectF64(double.NaN, 0, 10, 10);
        (canvas.Zoom, canvas.Origin, canvas.Grid) = (0, new PointF64(double.PositiveInfinity, 0), double.NaN);
        app.Turn();
        Assert.AreEqual(1, canvas.ActualZoom);
        canvas.ShowsAll = true;
        app.Turn();
        canvas.Nodes.Clear();
        app.Turn();
        app.PressKey(Key.D0);
        Assert.AreEqual(1, canvas.ActualZoom);
    }

    [TestMethod]
    public void Nodes_AreInOneCanvas()
    {
        var canvas = CreateBoard();
        var (one, two) = (canvas.Nodes[0], canvas.Nodes[1]);
        Assert.ThrowsExactly<InvalidOperationException>(() => new Canvas().Nodes.Add(one));
        canvas.Nodes.MoveToTop(one);
        Assert.AreSequenceEqual([two, one], canvas.Nodes);
        Assert.IsTrue(canvas.Nodes.Remove(one));
        Assert.IsFalse(canvas.Nodes.Remove(one));
        Assert.ThrowsExactly<ArgumentException>(() => canvas.Nodes.MoveToTop(one));
        canvas.Nodes.Insert(0, one);
        Assert.AreSequenceEqual([one, two], canvas.Nodes);
    }

    private static Canvas CreateBoard(ActionProbe? probe = null)
    {
        var canvas = new Canvas
        {
            Name = "Plan",
            Description = "Two steps",
            Width = 400,
            Height = 300,
            CanNavigate = true,
            Nodes = { new Card("One") { Area = RectF64.FromSize(40, 40, 100, 60) }, new Card("Two") { Area = RectF64.FromSize(180, 120, 100, 60) } },
        };
        canvas.Ground = context =>
        {
            if (canvas.Nodes.Count > 1)
            {
                context.Line(canvas.Nodes[0].Area.Center, canvas.Nodes[^1].Area.Center, 2, ThemeColor.InkFaint);
            }
        };
        for (var i = 0; i < canvas.Nodes.Count && probe is not null; i++)
        {
            canvas.Nodes[i].Clicked += (_, e) => probe.Acted(e);
        }

        return canvas;
    }

    private static TestApplication Show(Canvas create, out Canvas canvas)
    {
        canvas = create;
        create.HorizontalAlignment = HorizontalAlignment.Start;
        create.VerticalAlignment = VerticalAlignment.Top;
        create.Margin = new InsetsF64(20);
        return TestApplication.Show(new VStack(create, new Button("After")));
    }

    private static void AssertPlace(RectF64 expected, TestApplication app, string name)
    {
        var (canvas, node) = (app.Find<Canvas>().Bounds, app.Find(Role.Group, name).Bounds);
        Assert.AreEqual(expected, node.Offset(new SizeF64(-canvas.Left, -canvas.Top)));
    }

    private static void AssertNear(PointF64 expected, PointF64 actual, double room)
    {
        Assert.AreEqual(expected.X, actual.X, room);
        Assert.AreEqual(expected.Y, actual.Y, room);
    }

    private static PointF64 InWindow(Canvas canvas, PointF64 place)
    {
        var corner = canvas.GetPositionInWindow();
        return new PointF64(corner.X + place.X, corner.Y + place.Y);
    }

    private static void Send(TestApplication app, Canvas canvas, InputEventKind kind, PointF64 place, PointerButton button)
        => Send(app, canvas, kind, place, button, kind == InputEventKind.PointerPressed ? Get(button) : PointerButtons.None);

    private static void Send(TestApplication app, Canvas canvas, InputEventKind kind, PointF64 place, PointerButton button, PointerButtons held)
        => app.Send(new InputEvent { Kind = kind, Position = InWindow(canvas, place), Button = button, HeldButtons = held });

    private static PointerButtons Get(PointerButton button) => button == PointerButton.Left ? PointerButtons.Left : PointerButtons.Middle;

    private static void Click(TestApplication app, Canvas canvas, PointF64 place)
    {
        Send(app, canvas, InputEventKind.PointerPressed, place, PointerButton.Left);
        Send(app, canvas, InputEventKind.PointerReleased, place, PointerButton.Left);
    }

    private static void Drag(TestApplication app, Canvas canvas, PointF64 from, PointF64 to, PointerButton button = PointerButton.Left)
    {
        Send(app, canvas, InputEventKind.PointerMoved, from, PointerButton.None);
        Send(app, canvas, InputEventKind.PointerPressed, from, button);
        Send(app, canvas, InputEventKind.PointerMoved, new PointF64((from.X + to.X) / 2, (from.Y + to.Y) / 2), PointerButton.None, Get(button));
        Send(app, canvas, InputEventKind.PointerMoved, to, PointerButton.None, Get(button));
        Send(app, canvas, InputEventKind.PointerReleased, to, button);
        app.Turn();
    }

    /// <summary>A node with a title.</summary>
    private sealed class Card : CanvasNode
    {
        public Card(string name) => (Name, Text, CanMove, CornerRadius) = (name, new State<string>(name), true, 8);

        public State<string> Text { get; }

        public int Draws { get; set; }

        protected override void OnDraw(CanvasContext context)
        {
            Draws++;
            context.Surface(context.Bounds, 8, ThemeColor.Float, Relief.Float);
            context.Text(Text.Value, context.Bounds.Deflate(10), TextKind.LabelStrong, ThemeColor.Ink);
        }
    }
}
