// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

partial class HeldMoveTests
{
    [TestMethod]
    public void AMoveThatWaits_IsNoLongPress()
    {
        using var app = new Shown();
        app.Content.OnPointerHeld((_, ref _) => app.Log.Add("held"));
        app.Press(9);
        app.Run.Turn();
        app.Wait(495);
        app.Move(40, isHeld: true);
        app.Wait(10);
        app.Run.Turn();
        app.Run.Turn();
        app.AssertLog("PointerPressed 9", "PointerMoved 40");
        app.Wait(1000);
        app.Run.Turn();
        app.AssertLog("PointerPressed 9", "PointerMoved 40");
    }

    [TestMethod]
    public void ALongPress_ComesWhileTheDisplayHasNoRoom()
    {
        using var app = new Shown();
        app.Content.OnPointerHeld((_, ref _) => app.Log.Add("held"));
        app.Press(9);
        app.Run.Turn();
        app.Wait(490);
        app.Move(9, isHeld: true);
        app.Wait(20);
        app.Run.Turn();
        app.Run.Turn();
        app.Run.Turn();
        app.AssertLog("PointerPressed 9", "PointerMoved 9", "held");
    }

    [TestMethod]
    public void APen_GivesEachPoint_AlsoWhenTheAppIsBusy()
    {
        using var app = new Shown();
        app.Pen(10);
        app.Pen(11);
        app.Pen(12);
        app.Run.Turn();
        app.AssertLog("PointerMoved 10", "PointerMoved 11", "PointerMoved 12");
    }

    [TestMethod]
    public void AClosingWindow_KnowsTheMoveBefore()
    {
        using var app = new Shown();
        app.Window.Closing += e =>
        {
            app.Log.Add("closing");
            e.IsCanceled = true;
            return default;
        };
        app.Move(10);
        app.Screen.Sink.CloseRequested(CloseReason.User);
        app.Run.Turn();
        app.AssertLog("PointerMoved 10", "closing");
    }

    [TestMethod]
    public void AMoveToNowhere_LeavesTheOneBefore()
    {
        using var app = new Shown();
        app.Move(10);
        app.Move(double.NaN);
        app.Free();
        app.AssertLog("PointerMoved 10");
    }

    [TestMethod]
    public void MovesOverAHint_AreOneMoveOfItsOwner()
    {
        using var app = new Shown();
        app.Screen.CanPresent = true;
        var layer = new Layer { Content = new Listener(app.Log, "hint ") { Height = 300 }, Anchor = app.Content, IsPassive = true };
        layer.Open(app.Content);
        app.Run.Turn();
        var hint = app.Run.Platform.Windows[1];
        app.Log.Clear();
        app.Screen.CanPresent = hint.CanPresent = false;
        app.Move(10);
        for (var x = 10; x < 13; x++)
        {
            hint.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(x, 5), Time = app.Now });
        }

        app.Run.Turn();
        app.AssertLog();
        app.Free();
        app.AssertLog("PointerMoved 12");
    }

    [TestMethod]
    public void AWindowThatClosesDuringAFrame_KnowsTheMoveBefore()
    {
        using var app = new Shown();
        app.Window.Closing += e =>
        {
            app.Log.Add("closing");
            e.IsCanceled = true;
            return default;
        };
        app.Screen.CanPresent = true;
        app.Screen.Presenting = () =>
        {
            app.Screen.Presenting = null;
            app.Move(10);
            app.Screen.Sink.CloseRequested(CloseReason.User);
        };
        app.Screen.Sink.Exposed();
        app.Run.Turn();
        app.AssertLog("PointerMoved 10", "closing");
    }

    [TestMethod]
    public void AWindowThatIsHidden_HasNoLongPress()
    {
        using var app = new Shown();
        app.Content.OnPointerHeld((_, ref _) => app.Log.Add("held"));
        app.Press(9);
        app.Run.Turn();
        app.Wait(510);

        // Some systems take the focus only after this.
        app.Screen.Sink.StateChanged(WindowState.Active | WindowState.Hidden);
        app.Run.Turn();
        app.Run.Turn();
        app.AssertLog("PointerPressed 9");
    }

    [TestMethod]
    public void AMoveToNowhere_LeavesThePointerOverAHint()
    {
        using var app = new Shown();
        app.Screen.CanPresent = true;
        var layer = new Layer { Content = new Listener(app.Log, "hint ") { Height = 300 }, Anchor = app.Content, IsPassive = true };
        layer.Open(app.Content);
        app.Run.Turn();
        var hint = app.Run.Platform.Windows[1];
        hint.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(10, 5), Time = app.Now });
        app.Run.Turn();
        Assert.IsTrue(app.Content.IsHovered);
        app.Move(double.NaN);
        hint.Sink.Input(new InputEvent { Kind = InputEventKind.PointerLeft, Time = app.Now });
        app.Run.Turn();
        Assert.IsFalse(app.Content.IsHovered);
    }
}
