// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A drag has one end, of which its source hears once, also when it has left the application, its window closes, or a handler throws.</summary>
[TestClass]
public sealed class DragEndTests
{
    private static readonly PointF64 s_source = new(60, 40);
    private static readonly PointF64 s_between = new(130, 40);
    private static readonly PointF64 s_target = new(160, 40);
    private static readonly PointF64 s_outside = new(-200, 40);

    private readonly List<string> _said = [];

    [TestMethod]
    public void AfterTheButtonIsUp_NothingGoesOut()
    {
        using var app = Show(new Window("Test"));
        Press(app, s_source);
        Move(app, s_between);

        // The user lets go and moves away before the application hears of it.
        Post(app, new InputEvent { Kind = InputEventKind.PointerReleased, Position = s_between, Button = PointerButton.Left }, new InputEvent { Kind = InputEventKind.PointerMoved, Position = s_outside });
        Assert.IsNull(app.System.Drag.Out);
        AssertSaid("ended None");
    }

    [TestMethod]
    public void AnotherFinger_TakesNothingOut()
    {
        using var app = Show(new Window("Test"));
        Press(app, s_source);
        Move(app, s_target);
        Post(app, new InputEvent { Kind = InputEventKind.PointerMoved, Position = s_outside, PointerKind = PointerKind.Touch, PointerId = 7, HeldButtons = PointerButtons.Left });
        Assert.IsNull(app.System.Drag.Out);
        AssertSaid();
    }

    [TestMethod]
    public void AFinger_KeepsItsDragInTheApp()
    {
        using var app = Show(new Window("Test"));
        Send(app, Finger(InputEventKind.PointerPressed, s_source) with { Button = PointerButton.Left });
        app.Advance(TimeSpan.FromSeconds(1));
        Send(app, Finger(InputEventKind.PointerMoved, s_target));
        Send(app, Finger(InputEventKind.PointerMoved, s_outside));
        Assert.IsNotNull(FindOverlay(app.Window) ?? (object?)app.Application.Drags);
        Assert.IsNull(app.System.Drag.Out, "The systems drag on with the mouse.");

        static InputEvent Finger(InputEventKind kind, PointF64 place) => new() { Kind = kind, Position = place, PointerKind = PointerKind.Touch, PointerId = 7, HeldButtons = PointerButtons.Left };
    }

    [TestMethod]
    public void TheWindowOfTheSource_ClosesWhileItsDragIsOverItAgain()
    {
        using var app = Show(new Window("Test"));
        DragOutAndBack(app);
        app.Run(app.Window.Close);
        AssertSaid("ended None");
    }

    [TestMethod]
    public void AnotherWindow_ClosesUnderADragOfTheSystem()
    {
        using var app = Show(new Window("Test"));
        var other = new Window("Other") { Width = 200, Height = 100, Content = Target() };
        app.Run(() => app.Application.Show(other));
        Press(app, s_source);
        Move(app, s_target);
        Move(app, s_outside);
        app.Platform.Do(() => other.View!.Drag(new InputEvent { Kind = InputEventKind.DragEntered, Position = new PointF64(100, 50) }, null));
        app.Turn();
        app.Run(other.Close);
        AssertSaid();
        app.System.Drag.EndOut(DropEffect.Copy);
        AssertSaid("ended Copy");
    }

    [TestMethod]
    public void AnException_EndsADragOfTheSystemOnce()
    {
        var count = 0;
        using var app = Show(new Window("Test"), _ =>
        {
            if (count++ == 0)
            {
                throw new InvalidOperationException("Broken");
            }
        });
        var failure = Assert.Throws<InvalidOperationException>(() => DragOutAndBack(app));
        Assert.AreEqual("Broken", failure.Message);
        AssertSaid("ended None");
        app.System.Drag.EndOut(DropEffect.Copy);
        AssertSaid("ended None");
    }

    [TestMethod]
    public void ADragOfTheSystemThatEndsOverAWindow_LeavesNoMark()
    {
        using var app = Show(new Window("Test"));
        DragOutAndBack(app);
        Assert.IsNotNull(FindOverlay(app.Window));
        app.System.Drag.EndOut(DropEffect.None);
        Assert.IsNull(FindOverlay(app.Window));
        AssertSaid("ended None");
    }

    [TestMethod]
    public void APictureOfTheApp_GoesFromWindowToWindow_AndIntoTheNextDrag()
    {
        var picture = new TextBlock("Picture");
        using var app = Show(new Window("Test"), data: () => new DragData(new object()) { Picture = picture });
        for (var i = 0; i < 2; i++)
        {
            Press(app, s_source);
            Move(app, s_target);
            Assert.AreSame(app.Window, picture.Window);
            Move(app, s_outside);
            Assert.IsNull(picture.Window);
            Move(app, s_target);
            Assert.AreSame(app.Window, picture.Window);
            Send(app, new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(10, 290), Button = PointerButton.Left });
            Assert.IsNull(picture.Window);
            app.Advance(TimeSpan.FromSeconds(1));
        }
    }

    [TestMethod]
    public void AnExceptionInTheEnd_DoesNotKeepAWindowThatCloses()
    {
        var second = new Window("Second") { Width = 400, Height = 300 };
        using var app = Show(new Window("Test"));
        var source = new Plate(new TextBlock("Source")) { Width = 120, Height = 80 }.Drag(() => new DragData("text") { Ended = static _ => throw new InvalidOperationException("Broken") });
        second.Content = new HStack(source);
        app.Run(() => app.Application.Show(second));
        app.Send(app.Inspector.GetNode(second), new InputEvent { Kind = InputEventKind.PointerPressed, Position = s_source, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(app.Inspector.GetNode(second), new InputEvent { Kind = InputEventKind.PointerMoved, Position = s_target, HeldButtons = PointerButtons.Left });
        Assert.Throws<InvalidOperationException>(() => app.Run(second.Close));
        Assert.IsNull(second.Application);
        Assert.IsNull(source.Window?.Application);
    }

    /// <summary>The window thread has just given the drag to the system when the application ends it.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ACancelThatComesTooLate_HearsTheEndOfTheSystem(bool isTaken)
    {
        using var app = Show(new Window("Test"));
        app.Platform.DraggingOut = () =>
        {
            app.Window.View!.PostToApplication(() => app.Application.Drags!.Cancel(app.Window, isClosing: false));
            return isTaken;
        };
        Press(app, s_source);
        Move(app, s_target);
        Move(app, s_outside);
        if (!isTaken)
        {
            AssertSaid("ended None");
            return;
        }

        AssertSaid();
        app.System.Drag.EndOut(DropEffect.Move);
        AssertSaid("ended Move");
    }

    [TestMethod]
    public void WhatIsDraggedInAPopup_GoesToItsWindow_AndOut()
    {
        using var app = Show(new Window("Test"));
        var source = new Plate(new TextBlock("In a popup")) { Width = 100, Height = 40 }.Drag(Data);
        var popup = new Popup(source) { IsDismissedOutside = false };
        app.Run(() => popup.Open(app.Window.Content!));
        var place = app.Find<Plate>(plate => ReferenceEquals(plate, source)).Node.Bounds.Center;
        Press(app, place);
        Move(app, new PointF64(place.X + 20, place.Y));
        Move(app, s_target);
        Assert.AreSame(app.Find<Button>(static _ => true).Visual, FindOverlay(app.Window)?.Target);
        Move(app, s_outside);
        Assert.IsNotNull(app.System.Drag.Out);
        app.System.Drag.EndOut(DropEffect.Copy);
        AssertSaid("ended Copy");
    }

    /// <summary>The button is down again when the pointer leaves, but not for this drag.</summary>
    [TestMethod]
    public void AfterTheNextPress_NothingOfTheLastDragGoesOut()
    {
        using var app = Show(new Window("Test"));
        Press(app, s_source);
        Move(app, s_target);
        var time = TimeSpan.FromSeconds(100);
        Post(
            app,
            new InputEvent { Kind = InputEventKind.PointerReleased, Position = s_target, Button = PointerButton.Left, Time = time },
            new InputEvent { Kind = InputEventKind.PointerPressed, Position = s_target, Button = PointerButton.Left, HeldButtons = PointerButtons.Left, Time = time + TimeSpan.FromMilliseconds(1) },
            new InputEvent { Kind = InputEventKind.PointerMoved, Position = s_outside, HeldButtons = PointerButtons.Left, Time = time + TimeSpan.FromMilliseconds(2) });
        Assert.IsNull(app.System.Drag.Out);
        AssertSaid("ended Move");
    }

    [TestMethod]
    public void APopupThatClosesDuringADragOfTheSystem_DoesNotTakeTheEndWithIt()
    {
        using var app = Show(new Window("Test"));

        // It is higher than the window, so it has a window of its own.
        var source = new Plate(new TextBlock("In a popup")) { Width = 100, Height = 500 }.Drag(Data);
        var popup = new Popup(source) { IsDismissedOutside = false };
        app.Run(() => popup.Open(app.Window.Content!));
        var view = app.Window.Layers.Single().View!;
        Input(InputEventKind.PointerPressed, new PointF64(50, 50), PointerButton.Left);
        Input(InputEventKind.PointerMoved, new PointF64(60, 50));
        Input(InputEventKind.PointerMoved, new PointF64(3000, 50));
        Assert.IsNotNull(app.System.Drag.Out);
        app.Run(popup.Close);
        app.System.Drag.EndOut(DropEffect.Copy);
        AssertSaid("ended Copy");

        void Input(InputEventKind kind, PointF64 place, PointerButton button = PointerButton.None)
        {
            app.Platform.Do(() => view.Input(new InputEvent { Kind = kind, Position = place, Button = button, HeldButtons = PointerButtons.Left }));
            app.Turn();
        }
    }

    [TestMethod]
    public void AnExceptionOfThePicture_DoesNotTakeTheEndWithIt()
    {
        using var app = Show(new Window("Test"), data: () => new DragData(new object()) { Picture = new BrokenPicture(), Ended = effect => _said.Add($"ended {effect}") });
        Press(app, s_source);
        Move(app, s_target);
        Assert.Throws<InvalidOperationException>(() => app.PressKey(Key.Escape));
        AssertSaid("ended None");
    }

    [TestMethod]
    public void AfterItsEnd_ADragKeepsNoVisual()
    {
        using var app = Show(new Window("Test"));
        var reference = DragOverSomething(app);
        app.Run(static () => { });
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(reference.IsAlive);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference DragOverSomething(TestApplication app)
    {
        var other = new Window("Other") { Width = 200, Height = 100, Content = new Button("Other").Drop(static (DropEvent _, string _) => { }) };
        app.Run(() => app.Application.Show(other));
        app.System.Drag.MoveTo(app.FindWindow("Other"), ((Button)other.Content).GetPositionInWindow() is var place ? new PointF64(place.X + 5, place.Y + 5) : default);
        Assert.IsNotNull(other.Layers.Select(static layer => layer.Content).OfType<DragOverlay>().Single().Target);
        app.System.Drag.Leave();
        app.Run(other.Close);
        return new WeakReference(other.Content);
    }

    private TestApplication Show(Window window, Action<DropEvent>? over = null, Func<DragData>? data = null)
    {
        var source = new Plate(new TextBlock("Source")) { Width = 120, Height = 80 }.Drag(data ?? Data);
        return new(() =>
        {
            (window.Width, window.Height, window.Content) = (400, 300, new HStack(source, Target(over)) { Spacing = 20 });
            return window;
        });
    }

    private DragData Data() => new("text") { Ended = effect => _said.Add($"ended {effect}") };

    private static Button Target(Action<DropEvent>? over = null) => over is null
        ? new Button("Target").Drop(static (DropEvent _, string _) => { })
        : new Button("Target").Drop((DropEvent e, string? _) => over(e), static (DropEvent _, string _) => { });

    private void AssertSaid(params string[] expected) => Assert.AreEqual(string.Join("\n", expected), string.Join("\n", _said));

    private static void DragOutAndBack(TestApplication app)
    {
        Press(app, s_source);
        Move(app, new PointF64(100, 40));
        Move(app, s_outside);
        Assert.IsNotNull(app.System.Drag.Out);
        Move(app, s_target);
    }

    private static void Press(TestApplication app, PointF64 place)
    {
        Send(app, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place });
        Send(app, new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
    }

    private static void Move(TestApplication app, PointF64 place)
        => Send(app, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place, HeldButtons = PointerButtons.Left });

    private static void Send(TestApplication app, in InputEvent input) => app.Send(app.Inspector.GetNode(app.Window), input);

    /// <summary>The window system says several things before the application hears of the first one.</summary>
    private static void Post(TestApplication app, params InputEvent[] events)
    {
        app.Platform.Do(() =>
        {
            foreach (var input in events)
            {
                app.Window.View!.Input(input);
            }
        });
        app.Turn();
    }

    private static DragOverlay? FindOverlay(Window window) => window.Layers.Select(static layer => layer.Content).OfType<DragOverlay>().SingleOrDefault();

    private sealed class BrokenPicture : Visual
    {
        protected override void OnDetached() => throw new InvalidOperationException("Broken");
    }
}
