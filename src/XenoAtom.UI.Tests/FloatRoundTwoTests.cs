// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a second review of popups, menus, dialogs and windows on their way in and out has found, beside <see cref="InputRoundTwoTests"/>.</summary>
[TestClass]
[DoNotParallelize]
public sealed class FloatRoundTwoTests
{
    [TestMethod]
    public void ASecondDialogOwnedByWindow_OpensAboveTheFirstDialog()
    {
        var button = new Button("Open");
        using var app = TestApplication.Show(new VStack(button));
        var confirm = new Dialog("Confirm?", null, DialogButton.Ok, DialogButton.Cancel);
        var openConfirm = new Button("Confirm");
        Task<DialogButton>? confirmTask = null;
        openConfirm.Click(() => confirmTask = confirm.ShowAsync(app.Window));

        var first = new Dialog("First", openConfirm, DialogButton.Cancel);
        Task<DialogButton>? firstTask = null;
        app.Run(() => firstTask = first.ShowAsync(button));
        app.Turn();

        // Open the second dialog owned by the window while the first dialog is open.
        app.Find(Role.Button, "Confirm").Click();
        app.Turn();

        Assert.IsTrue(confirm.IsOpen);
        // Escape should close the newly opened second dialog, not the first one behind it.
        app.PressKey(Key.Escape);
        app.Turn();

        Assert.IsFalse(confirm.IsOpen, "Second dialog was inserted behind the first dialog and did not receive Escape.");
        Assert.IsTrue(confirmTask!.IsCompletedSuccessfully);
        Assert.IsTrue(first.IsOpen, "First dialog should remain open after closing the second dialog.");
        app.Run(first.Close);
        app.Turn();
        Assert.IsTrue(firstTask!.IsCompletedSuccessfully);
    }

    [TestMethod]
    public void ReentrantPopupClose_FiresClosedOnceAndDoesNotOrphanReopenedPopup()
    {
        var owner = new Button("Owner");
        var other = new Button("Other");
        var closedCount = 0;
        Popup popup = null!;
        var content = new CallbackVisual();
        popup = new Popup(content);
        content.Detached = () => popup.Close();

        var reopenOnce = true;
        popup.Closed += (_, _) =>
        {
            closedCount++;
            if (reopenOnce)
            {
                reopenOnce = false;
                popup.Open(other);
            }
        };

        using var app = TestApplication.Show(new VStack(owner, other));
        app.Run(() => popup.Open(owner));
        app.Turn();

        app.Run(popup.Close);
        app.Turn();

        Assert.AreEqual(1, closedCount, "Layer.Close invoked Closed twice on re-entrant Close during OnDetached.");
        Assert.IsTrue(popup.IsOpen, "Reopened popup had its _layer cleared by the duplicate Closed invocation.");
        app.Run(popup.Close);
        Assert.IsEmpty(app.Window.Layers, "Orphaned popup layer remained in Window.Layers.");
    }

    [TestMethod]
    public void ADueLongPress_DoesNotFireOnANextMousePressWithoutHoldListener()
    {
        var time = new ManualTime();
        var button = new Button("Click me");
        var contextCount = 0;
        button.ContextRequested += (_, e) => { contextCount++; e.IsHandled = true; };

        using var run = new ScriptedRun(new ScriptedPlatform(), new Window("Test") { Content = new VStack(button) }, time);
        run.Turn();
        var center = new PointF64(20, 15);

        // Press #1: touch press starts the hold timer (_pressNumber becomes 1).
        var touchDown = new InputEvent
        {
            Kind = InputEventKind.PointerPressed,
            PointerKind = PointerKind.Touch,
            PointerId = 1,
            Button = PointerButton.Left,
            HeldButtons = PointerButtons.Left,
            Position = center,
        };
        run.Window.Sink.Input(touchDown);
        run.Turn();

        // Hold timer becomes due while touch release + a new normal mouse press (no PointerHeld listener) are queued.
        time.Advance(TimeSpan.FromMilliseconds(500));
        run.Window.Sink.Input(touchDown with { Kind = InputEventKind.PointerReleased, HeldButtons = PointerButtons.None });
        var mouseDown = new InputEvent
        {
            Kind = InputEventKind.PointerPressed,
            PointerKind = PointerKind.Mouse,
            PointerId = 0,
            Button = PointerButton.Left,
            HeldButtons = PointerButtons.Left,
            Position = center,
            Time = TimeSpan.FromMilliseconds(500),
        };
        run.Window.Sink.Input(mouseDown);
        run.Turn();

        Assert.AreEqual(0, contextCount, "Stale deferred touch long-press fired on the subsequent mouse press.");
        Assert.IsTrue(button.IsPressed, "Mouse press was wrongly canceled by the stale touch long-press.");
    }

    [TestMethod]
    public void InnerPopupClosedCallingOuterClose_FiresOuterClosedOnce()
    {
        var owner = new Button("Owner");
        var childOwner = new Button("Child");
        var outer = new Popup(childOwner);
        var inner = new Popup(new Button("Inner"));
        var outerClosed = 0;
        outer.Closed += (_, _) => outerClosed++;
        inner.Closed += (_, _) => outer.Close();

        using var app = TestApplication.Show(new VStack(owner));
        app.Run(() => outer.Open(owner));
        app.Run(() => inner.Open(childOwner));
        app.Turn();

        app.Run(outer.Close);
        Assert.AreEqual(1, outerClosed, "Layer.Close fired outer.Closed twice when inner.Closed called outer.Close().");
    }

    [TestMethod]
    public void CommandExecuteDuringWindowClose_IsNotAnsweredByPerson()
    {
        var closeButton = new Button("Close");
        bool? answeredByPerson = null;

        var onDetach = new CallbackVisual();
        closeButton.Click(() => closeButton.Window!.Close());

        using var app = TestApplication.Show(new VStack(closeButton, onDetach));
        app.Activate();
        using var seen = app.Window.WatchSeen();
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(1));

        var cmd = new Command("Act", () => answeredByPerson = seen.IsAnsweredByPerson(TimeSpan.Zero));
        onDetach.Detached = () => cmd.Execute();

        closeButton.Focus();
        app.PressKey(Key.Enter);
        app.Turn();

        Assert.AreEqual(false, answeredByPerson, "Command.Execute() during window close kept PersonActedAt because window was already removed from Application.Windows.");
    }

    [TestMethod]
    public void HintPointerLeftWhileOwnerIsDrawing_IsNotDropped()
    {
        var time = new ManualTime();
        var platform = new ScriptedPlatform
        {
            Features = PlatformFeatures.SeveralWindows | PlatformFeatures.Popups,
            GetMetrics = request => new WindowMetrics(request.Size, new Size32((int)request.Size.Width, (int)request.Size.Height), 1)
            {
                PlaceInOwner = request.Kind == WindowKind.Popup ? new PointF64(5, 5) : default,
            },
        };

        var button = new Button("Hover me").Tooltip("Long tooltip text that forces a popup window");
        using var run = new ScriptedRun(platform, new Window("Test") { Width = 90, Height = 55, Content = new VStack(button) }, time);
        run.Turn();

        // Move mouse onto button and let tooltip open as its own popup window.
        run.Window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(20, 15) });
        run.Turn();
        time.Advance(TimeSpan.FromMilliseconds(300));
        run.Turn();

        Assert.HasCount(2, platform.Windows, "Expected tooltip to open a popup window.");
        var hintWindow = platform.Windows[1];

        // Move mouse into the hint window (over the button in owner coordinates) so owner._pointerHint = hintWindow.
        hintWindow.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(10, 10) });
        run.Turn();
        Assert.IsTrue(button.IsHovered, "Button should still be hovered while pointer is over the hint window above it.");

        // Trigger a frame on owner, and while owner is inside Draw() (_isDrawing == true), deliver PointerLeft on hintWindow.
        var sentDuringDraw = false;
        run.Window.Presenting = () =>
        {
            if (!sentDuringDraw)
            {
                sentDuringDraw = true;
                hintWindow.Sink.Input(new InputEvent { Kind = InputEventKind.PointerLeft });
            }
        };
        button.Content = new TextBlock("Changed");
        run.Turn();
        run.Turn();

        Assert.IsTrue(sentDuringDraw);
        Assert.IsFalse(button.IsHovered, "PointerLeft from hint window during owner Draw() was dropped by HandleWaiting -> Input -> IsPointerFrom(null, PointerLeft).");
    }

    [TestMethod]
    public void PopupOnAttachedClosingWindowWithWatchSeen_DoesNotThrowNullReferenceException()
    {
        var owner = new Button("Owner");
        var closingContent = new CallbackVisual();
        var popup = new Popup(closingContent);
        using var app = TestApplication.Show(new VStack(owner));
        using var seen = app.Window.WatchSeen();
        closingContent.Attached = () => app.Window.Close();

        app.Run(() => popup.Open(owner));
        Assert.IsFalse(app.IsRunning);
    }

    [TestMethod]
    public void ReopenedWindow_ClearsKeysOfProgramAndFirstKey()
    {
        var button = new Button("Close");
        var second = new Window("Second") { Content = new VStack(button) };
        var cmdFired = 0;
        second.Commands.Add(new Command("Seq", () => cmdFired++) { Gesture = KeyGesture.Primary(Key.K).Then(new(Key.Y)) });
        button.Click(() => second.Close());

        using var app = TestApplication.Show(new Button("Main"));
        app.Run(() => app.Application.Show(second));
        app.Turn();

        // Program presses Enter (closes window before KeyUp) AND begins a sequence before close.
        var ctrlK = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.K, Modifiers = KeyModifiers.Control, IsFromProgram = true };
        app.Run(() => second.HandleInput(second.View!, ctrlK));
        app.Run(() => second.HandleInput(second.View!, ctrlK with { Kind = InputEventKind.KeyUp }));

        // Program presses Enter on button to close window before KeyUp(Enter).
        button.Focus();
        app.Run(() => second.HandleInput(second.View!, new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, IsFromProgram = true }));
        app.Turn();
        Assert.IsNull(second.Application);

        // Reopen the same window.
        app.Run(() => app.Application.Show(second));
        app.Turn();

        // Open a dialog and let a PERSON press Enter to answer it.
        var dialog = new Dialog("Confirm", null, new DialogButton("Yes") { IsMain = true }, DialogButton.Cancel);
        Task<DialogButton>? answer = null;
        app.Run(() => answer = dialog.ShowAsync(second));
        app.Turn();

        // Person presses Enter (non-program).
        app.Run(() => second.HandleInput(second.View!, new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, IsFromProgram = false }));
        app.Turn();

        Assert.IsTrue(answer!.IsCompletedSuccessfully);
        Assert.IsTrue(dialog.IsAnsweredByPerson, "Stale _keysOfProgram from before Window.Close caused a person's Enter on the reopened window to count as a program.");
    }

    [TestMethod]
    public void ClosedSecondaryWindow_DoesNotKeepItsWindowViewAlive()
    {
        using var app = TestApplication.Show(new Button("Main"));
        var reusable = new Window("Reusable") { Content = new Button("Hover") };
        var weakView = OpenHoverClose(app, reusable);
        app.Advance(TimeSpan.FromSeconds(5));
        app.ExpectCollected(weakView);
        GC.KeepAlive(reusable);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference OpenHoverClose(TestApplication app, Window reusable)
        {
            app.Run(() => app.Application.Show(reusable));
            app.Turn();
            var viewRef = new WeakReference(reusable.View!);
            app.Run(() => reusable.HandleInput(reusable.View!, new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(10, 10) }));
            app.Run(reusable.Close);
            app.Turn();
            return viewRef;
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void FailedPopupOrMenuOpen_DoesNotKeepWindowAlive(bool isMenu)
    {
        using var app = TestApplication.Show(new Button("Main"));
        var bad = new CallbackVisual { Attached = () => throw new InvalidOperationException("Attach failed") };
        var popup = isMenu ? null : new Popup(bad);
        var menu = isMenu ? new Menu(bad) : null;
        var weakWindow = FailOpen(app, popup, menu);
        app.Advance(TimeSpan.FromSeconds(5));
        app.ExpectCollected(weakWindow);
        GC.KeepAlive(popup);
        GC.KeepAlive(menu);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference FailOpen(TestApplication app, Popup? popup, Menu? menu)
        {
            var owner = new Button("Owner");
            var second = new Window("Second") { Content = owner };
            app.Run(() => app.Application.Show(second));
            app.Turn();
            owner.Focus();
            try
            {
                if (menu is not null)
                {
                    app.Run(() => menu.Open(owner));
                }
                else
                {
                    app.Run(() => popup!.Open(owner));
                }
            }
            catch (InvalidOperationException)
            {
            }

            app.Run(second.Close);
            app.Turn();
            return new WeakReference(second);
        }
    }

    [TestMethod]
    public void CloseLayersOf_DoesNotSkipLayerWhenClosedShowsToastBehindDialog()
    {
        var anchor = new CallbackVisual { Focusable = true };
        var stack = new VStack(anchor);
        var dialog = new Dialog("Modal", stack, DialogButton.Cancel);
        var p1 = new Popup(new Button("P1"));
        var p2 = new Popup(new Button("P2"));
        var p1Closed = false;
        var p1ClosedBeforeAnchorDetached = false;
        p1.Closed += (_, _) => p1Closed = true;
        anchor.Detached = () => p1ClosedBeforeAnchorDetached = p1Closed;
        Window? app_window = null;
        p2.Closed += (_, _) => Toast.Show(app_window!, "Toast behind dialog");

        using var app = TestApplication.Show(new Button("Main"));
        app_window = app.Window;
        app.Run(() => _ = dialog.ShowAsync(app.Window));
        app.Turn();

        app.Run(() => p1.Open(anchor));
        app.Run(() => p2.Open(anchor));
        app.Turn();

        // Remove anchor from dialog's stack: CloseLayersOf(anchor) runs BEFORE anchor.OnDetached().
        // Closing p2 opens a Toast inserted at index 0 (before dialog), shifting p1 up by 1 so CloseLayersOf skips p1!
        app.Run(() => stack.Remove(anchor));
        Assert.IsTrue(p1ClosedBeforeAnchorDetached, "p1 was skipped by CloseLayersOf after p2.Closed inserted a Toast before the dialog (it was still open during anchor.OnDetached).");
    }

    [TestMethod]
    public void TabAfterEscapeInFieldInsideFocusGroup_LeavesField()
    {
        var field = new TextBox();
        var nextInGroup = new Button("InGroup");
        var after = new Button("After");
        var group = new HStack(field, nextInGroup).FocusScope(FocusScope.Group);
        using var app = TestApplication.Show(new VStack(group, after));

        field.Focus();
        app.PressKey(Key.Escape);
        Assert.IsNull(app.Window.FocusedVisual);

        app.PressKey(Key.Tab);
        Assert.AreSame(after, app.Window.FocusedVisual);

        field.Focus();
        app.PressKey(Key.Escape);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.AreSame(field, app.Window.FocusedVisual, "Shift+Tab goes back into the field.");
    }

    [TestMethod]
    public void ButtonOfAGroup_ThatWasHiddenForAMoment_IsTheNextStop()
    {
        var isOn = new State<bool>(true);
        var only = new Button("Run").IsVisible(() => isOn.Value);
        var after = new Button("After") { IsEnabled = false };
        using var app = TestApplication.Show(new VStack(new HStack(only).FocusScope(FocusScope.Group), after));
        only.Focus();
        isOn.Value = false;
        app.Turn();
        Assert.IsNull(app.Window.FocusedVisual);

        (isOn.Value, after.IsEnabled) = (true, true);
        app.Turn();
        app.PressKey(Key.Tab);
        Assert.AreSame(only, app.Window.FocusedVisual, "The user was there, and has not left it.");
    }

    [TestMethod]
    public void MenuPointerMovedAfterSubmenuClosedOuterMenu_DoesNotStartStaleTimer()
    {
        var owner = new Button("Owner");
        var sub1 = new MenuItem("Sub1", new MenuItem("A", static () => { }));
        var sub2 = new MenuItem("Sub2", new MenuItem("B", static () => { }));
        var menu = new Menu(sub1, sub2);
        sub1.Submenu!.Closed += (_, _) => menu.Close();

        using var app = TestApplication.Show(new VStack(owner));
        app.Run(() => menu.Open(owner));
        app.Turn();

        var sub2Center = app.Find(Role.MenuItem, "Sub2").Bounds.Center;
        app.Find(Role.MenuItem, "Sub1").Click();
        app.Turn();
        Assert.IsTrue(sub1.Submenu.IsOpen);

        // Move mouse onto Sub2: Choose(Sub2) closes Sub1 -> Closed closes outer menu -> Wait(Sub2) still runs!
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = sub2Center });
        Assert.IsFalse(menu.IsOpen);

        // Reopen the menu before 250ms and advance time: Sub2's submenu must NOT open on its own.
        app.Run(() => menu.Open(owner));
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.IsFalse(sub2.Submenu!.IsOpen, "Stale timer started by OnPointerMoved after menu closed opened Sub2's submenu after reopen.");
    }

    [TestMethod]
    public void ToastCloseWhenGiveKeyboardBackClosesOtherToast_ClosesLayer()
    {
        var owner = new Button("Owner");
        using var app = TestApplication.Show(new VStack(owner));
        owner.Focus();

        Toast? second = null;
        var undo = new Command("Undo", static () => { });
        app.Run(() =>
        {
            _ = Toast.Show(owner, "First", undo);
            second = Toast.Show(owner, "Second", undo);
        });
        app.Turn();

        // When focus returns to owner, close the second toast.
        var focusWatch = new CallbackVisual { Focusable = true };
        var stack = (VStack)app.Window.Content!;
        // Put a focusable visual that closes `second` on focus got.
        app.Run(() =>
        {
            stack.Add(focusWatch);
            focusWatch.Focus();
        });
        app.Turn();

        focusWatch.FocusGot = () => second?.Close();
        app.PressKey(Key.F6);
        app.PressKey(Key.Escape);
        app.Turn();

        Assert.IsEmpty(app.Window.Layers, "Toast.Close left an empty Toast layer in Window.Layers after GiveKeyboardBack closed the other toast.");
    }

    [TestMethod]
    public void TextInputAfterHidingNonSecretFieldNextToPasswordBox_CountsAsSecretInput()
    {
        var textBox = new TextBox();
        var password = new PasswordBox();
        using var app = TestApplication.Show(new VStack(textBox, password));
        using var log = AppInspector.Get(app.Application).Changes.Listen();

        textBox.Focus();
        app.Turn();

        // Hide textBox without running a frame yet, then immediately send TextInput in the same turn: focus moves to password.
        app.Run(() =>
        {
            textBox.IsVisible = false;
            app.Window.HandleText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "x" });
        });

        Assert.IsTrue(password.IsFocused);
        Assert.AreEqual(1, password.Length);
        Assert.IsGreaterThan(0, app.Application.Changes!.SecretInputs, "HandleText ran BeginText before ReleaseHidden/FocusNeighbor, so secret text input was not counted as secret.");
    }

    [TestMethod]
    public void LongPressWhenPointerHeldRemovesSource_DoesNotThrowInRequestContext()
    {
        var target = new Button("Hold");
        var stack = new VStack(target);
        var menu = new Menu(new MenuItem("Item", static () => { }));
        target.ContextMenu(menu);
        target.OnPointerHeld((_, ref _) => stack.Remove(target));

        using var app = TestApplication.Show(stack);
        var center = app.Find(Role.Button, "Hold").Bounds.Center;
        app.Send(new InputEvent
        {
            Kind = InputEventKind.PointerPressed,
            PointerKind = PointerKind.Touch,
            PointerId = 1,
            Button = PointerButton.Left,
            HeldButtons = PointerButtons.Left,
            Position = center,
        });

        app.Advance(TimeSpan.FromMilliseconds(550));
        Assert.IsFalse(menu.IsOpen);
    }

    [TestMethod]
    public void PointerMovedDuringProgramsPress_IsFromProgram()
    {
        var target = new Probe(100, 40);
        bool? moveIsFromProgram = null;
        target.OnPointerPressed((_, ref e) => e.IsHandled = true);
        target.OnPointerMoved((_, ref e) => moveIsFromProgram = e.IsFromProgram);

        using var app = TestApplication.Show(new VStack(target));
        var center = new PointF64(20, 20);

        // Program starts press.
        app.Send(new InputEvent
        {
            Kind = InputEventKind.PointerPressed,
            Button = PointerButton.Left,
            HeldButtons = PointerButtons.Left,
            Position = center,
            IsFromProgram = true,
        });

        // Person moves pointer while program's press is down.
        app.Send(new InputEvent
        {
            Kind = InputEventKind.PointerMoved,
            HeldButtons = PointerButtons.Left,
            Position = new PointF64(center.X + 10, center.Y),
            IsFromProgram = false,
        });

        Assert.AreEqual(true, moveIsFromProgram, "PointerMoved during a press begun by a program was treated as an act of a person.");
    }

    [TestMethod]
    public void PopupBehindModalDialog_DoesNotOpenPopupWindowOverDialog()
    {
        var platform = new ScriptedPlatform
        {
            Features = PlatformFeatures.SeveralWindows | PlatformFeatures.Popups,
        };
        var owner = new Button("Owner");
        var popup = new Popup(new TextBlock("Tall popup content\nline 2\nline 3\nline 4\nline 5"));
        var dialog = new Dialog("Modal", null, DialogButton.Cancel);

        var appWindow = new Window("Test") { Width = 140, Height = 80, Content = new VStack(owner) };
        using var run = new ScriptedRun(platform, appWindow, new ManualTime());
        run.Turn();

        _ = dialog.ShowAsync(appWindow);
        run.Turn();

        // Open a popup on owner (which is behind the modal dialog).
        popup.Open(owner);
        run.Turn();

        Assert.HasCount(1, platform.Windows, "Popup opened behind a modal dialog created an OS popup window above the dialog.");

        dialog.Close();
        run.Turn();
        Assert.IsTrue(popup.IsOpen);
        Assert.HasCount(2, platform.Windows, "Nothing lies over it any more, so it gets the room that it needs.");
    }

    [TestMethod]
    public void SteadyStateSelectKeys_DoNotAllocate()
    {
        var select = new Select<string>(new State<string>("Alpha"), "Alpha", "Beta", "Gamma");
        using var app = TestApplication.Show(new VStack(select));
        app.Run(select.Open);
        app.Turn();

        var selectAllocated = app.Allocations(() =>
        {
            app.PressKey(Key.Down);
            app.PressKey(Key.Up);
        });
        Assert.AreEqual(0, selectAllocated, $"Steady-state Down/Up keys in an open Select allocated {selectAllocated} bytes.");
    }

    [TestMethod]
    public void FocusLostClosingWindowDuringPointerPressed_DoesNotDispatchPressToClosedWindow()
    {
        var first = new CallbackVisual { Focusable = true };
        var second = new Button("Second");
        var windowPressed = 0;

        using var app = TestApplication.Show(new VStack(first, second));
        app.Window.OnPointerPressed((_, ref _) => windowPressed++);
        first.Focus();
        first.FocusLost = () => app.Window.Close();

        var center = app.Find(Role.Button, "Second").Bounds.Center;
        app.Send(new InputEvent
        {
            Kind = InputEventKind.PointerPressed,
            Button = PointerButton.Left,
            HeldButtons = PointerButtons.Left,
            Position = center,
        });

        Assert.IsFalse(app.IsRunning);
        Assert.AreEqual(0, windowPressed, "PointerPressed was dispatched to the closed Window after FocusFrom closed it.");
    }

    [TestMethod]
    public void ModalWindowClosingInOnAttached_DoesNotDismissOwnerPopups()
    {
        var ownerBtn = new Button("Owner");
        var popup = new Popup(new Button("Inside"));
        using var app = TestApplication.Show(new VStack(ownerBtn));
        app.Run(() => popup.Open(ownerBtn));
        app.Turn();

        var modal = new Window("Modal") { Owner = app.Window, IsModal = true };
        modal.Content = new CallbackVisual { Attached = () => modal.Close() };
        app.Run(() => app.Application.Show(modal));

        Assert.IsNull(modal.Application);
        Assert.IsTrue(popup.IsOpen, "Application.Show called Owner.OnModalOpened() even though modal.HasToClose was already true.");
    }

    private sealed class CallbackVisual : Visual
    {
        public bool Focusable { get; set; }

        public Action? Attached { get; set; }

        public Action? Detached { get; set; }

        public Action? FocusGot { get; set; }

        public Action? FocusLost { get; set; }

        protected internal override bool IsFocusable => Focusable;

        protected override void OnAttached() => Attached?.Invoke();

        protected override void OnDetached() => Detached?.Invoke();

        protected internal override void OnFocusGot() => FocusGot?.Invoke();

        protected internal override void OnFocusLost() => FocusLost?.Invoke();
    }
}
