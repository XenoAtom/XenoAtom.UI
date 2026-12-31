// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Cases of the input and of what floats at the end of its life, each one found in a review.</summary>
[TestClass]
public sealed class InputLifeTests
{
    [TestMethod]
    public void APopupThatIsOpenedElsewhereWhileItMoves_IsOpen()
    {
        var b1 = new Button("One");
        var b2 = new Button("Two");
        var b3 = new Button("Three");
        var popup = new Popup(new Button("P"));
        var reopenOnce = true;
        popup.Closed += (_, _) =>
        {
            if (reopenOnce)
            {
                reopenOnce = false;
                popup.Open(b3);
            }
        };

        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 300, Content = new VStack(b1, b2, b3) });
        app.Run(() => popup.Open(b1));
        app.Turn();

        app.Run(() => popup.Open(b2));
        Assert.IsTrue(popup.IsOpen);
    }

    [TestMethod]
    public void ASubmenuThatClosesItsMenu_KeepsTheNextOneClosed()
    {
        var button = new Button("File");
        var sub1 = new MenuItem("Sub1", new MenuItem("A", static () => { }));
        var sub2 = new MenuItem("Sub2", new MenuItem("B", static () => { }));
        var menu = new Menu(sub1, sub2);
        sub1.Submenu!.Closed += (_, _) => menu.Close();

        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 300, Content = new VStack(button) });
        app.Run(() => menu.Open(button));
        app.Turn();

        var sub2Center = app.Find(Role.MenuItem, "Sub2").Bounds.Center;
        app.Find(Role.MenuItem, "Sub1").Click();
        app.Turn();
        Assert.IsTrue(sub1.Submenu.IsOpen);

        // Press directly on Sub2 (e.g. touch tap without prior mouse move):
        // OnPointerPressed -> Choose(Sub2) closes Sub1.Submenu -> Closed closes menu -> OpenSubmenu(Sub2) throws because Sub2 is detached!
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, PointerKind = PointerKind.Touch, Position = sub2Center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        Assert.IsFalse(menu.IsOpen);
    }

    [TestMethod]
    public void APopupWhoseContentFailsToLeave_OpensAgain()
    {
        var button = new Button("Open");
        var inner = new ThrowingOnDetach();
        var popup = new Popup(inner);
        var closed = 0;
        popup.Closed += (_, _) => closed++;

        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 300, Content = new VStack(button) });
        app.Application.Failed += static _ => { };
        button.Focus();
        app.Run(() => popup.Open(button));
        app.Turn();

        inner.ShouldThrow = true;
        try
        {
            app.Run(popup.Close);
        }
        catch (InvalidOperationException)
        {
        }

        inner.ShouldThrow = false;
        Assert.AreEqual(1, closed, "Popup.Closed was not called after OnDetached threw.");
        Assert.IsTrue(button.IsFocused, "Focus was not restored after OnDetached threw.");

        app.Run(() => popup.Open(button));
        Assert.IsTrue(popup.IsOpen);
    }

    [TestMethod]
    public void AnAnswerFromAnotherThread_LeavesTheDialogOpen()
    {
        var button = new Button("Open");
        var dialog = new Dialog("Sure?", null, DialogButton.Ok, DialogButton.Cancel);
        Task<DialogButton>? task = null;

        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 300, Content = new VStack(button) });
        app.Run(() => task = dialog.ShowAsync(button));
        app.Turn();

        Exception? wrongThreadException = null;
        var thread = new Thread(() =>
        {
            try
            {
                dialog.Answer(DialogButton.Ok);
            }
            catch (Exception ex)
            {
                wrongThreadException = ex;
            }
        });
        thread.Start();
        thread.Join();

        Assert.IsInstanceOfType<InvalidOperationException>(wrongThreadException);

        // Now on UI thread, user tries to close with Escape or click Cancel
        app.PressKey(Key.Escape);
        app.Turn();

        Assert.IsFalse(dialog.IsOpen, "Dialog is permanently bricked after a wrong-thread Answer call.");
        Assert.IsTrue(task!.IsCompleted);
    }

    [TestMethod]
    public void AnErrorInTheLastTurn_ComesOutOfDispose()
    {
        var platform = new ScriptedPlatform();
        Window window = null!;
        using var runner = new ApplicationRunner(platform, () => window = new Window("Test") { Content = new Button("A") });
        window.Closing += async e =>
        {
            await Dialog.AskAsync(window, "Save?");
            throw new InvalidOperationException("Boom in Closing during RunLast");
        };
        runner.Turn();

        // Start async Closing (opens dialog)
        window.RequestClose();
        runner.Turn();

        // Close window directly after last Turn, then Dispose runner without calling Turn again.
        // Closing continuation throws -> CloseAsync calls application.Loop.Fail -> stores _failure,
        // and ApplicationRunner.Dispose() never calls _ui.ThrowIfFailed().
        window.Close();
        Assert.ThrowsExactly<InvalidOperationException>(() => runner.Dispose());
    }

    [TestMethod]
    public void TabAfterEscapeInTheLastFieldOfARow_GoesOn()
    {
        var field = new LeafField();
        var next = new Button("Next");
        using var app = new TestApplication(() => new Window("Test")
        {
            Width = 400,
            Height = 300,
            Content = new VStack(new HStack(field), next),
        });
        field.Focus();
        Assert.IsTrue(field.IsFocused);

        app.PressKey(Key.Escape);
        Assert.IsNull(app.Window.FocusedVisual);

        app.PressKey(Key.Tab);
        Assert.AreSame(next, app.Window.FocusedVisual, $"Expected Tab to move to Next, but focused {app.Window.FocusedVisual}.");
    }

    [TestMethod]
    public void ARepeatOfAKeyOfAProgram_IsNotOfAPerson()
    {
        var results = new List<bool>();
        var button = new Button("A");
        button.KeyDown += (_, ref e) => results.Add(e.IsFromProgram);

        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 300, Content = button });
        button.Focus();

        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.X, PhysicalKey = PhysicalKey.X, IsFromProgram = true });
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.X, PhysicalKey = PhysicalKey.X, IsRepeat = true, IsFromProgram = false });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.X, PhysicalKey = PhysicalKey.X, IsFromProgram = false });

        Assert.IsTrue(results[1], "Repeat KeyDown of a key held by a program had IsFromProgram = false.");
    }

    [TestMethod]
    public void APointerThatLeavesTheWindowOfAHint_IsStillOverItsOwner()
    {
        var button = new Button("Cut").Tooltip("Cut the selection");
        using var app = new TestApplication(
            () => new Window("Test") { Width = 60, Height = 60, Content = new VStack(button) },
            new TestOptions { Features = PlatformFeatures.Popups | PlatformFeatures.Transparency });
        app.Find(Role.Button, "Cut").Hover();
        app.Advance(TimeSpan.FromMilliseconds(300));
        app.Turn();

        var tooltipLayer = app.Window.Layers.Single();
        Assert.IsTrue(tooltipLayer.HasWindow, "Tooltip should have its own window.");
        Assert.IsTrue(button.IsHovered);

        // Simulate OS delivering PointerLeft on the tooltip window while pointer is over the owner window.
        tooltipLayer.View!.Input(new InputEvent { Kind = InputEventKind.PointerLeft, PointerKind = PointerKind.Mouse });
        app.Turn();

        Assert.IsTrue(button.IsHovered, "PointerLeft on tooltip window was forwarded to owner and unhovered the button.");
    }

    [TestMethod]
    public void ADialogOfASecretThatClosesAtOnce_IsNotInTheLog()
    {
        var secret = new SecretPlate();
        using var app = TestApplication.Show(new VStack(secret));
        using var listening = app.Inspector.Changes.Listen();

        app.Run(() =>
        {
            var dialog = new Dialog("Secret PIN 4321", null, DialogButton.Ok);
            _ = dialog.ShowAsync(secret);
            dialog.Close();
        });

        var log = app.Inspector.Changes.ToString();
        Assert.DoesNotContain("4321", log, $"Secret dialog title leaked in ChangeLog:\n{log}");
    }

    [TestMethod]
    public void AHintInTheTitle_LeavesTheTitle()
    {
        var title = new TextBlock("My Document") { Width = 100, Height = 30 }.Tooltip("Full path");
        var bar = new TitleBar(title) { Width = 300, Height = 40 };
        var platform = new ScriptedPlatform();
        using var test = HostingTests.Start(platform, new Window("Test") { Width = 300, Height = 200, FrameKind = WindowFrameKind.Content, Content = new VStack(bar) });
        test.Turn();

        var parts = platform.Windows[0].Parts;
        var hasContentOverTitle = parts.Any(p => p.Part == WindowPart.Content && p.Bounds.Width > 0);
        Assert.IsFalse(hasContentOverTitle, "TextBlock with Tooltip emitted WindowPart.Content over WindowPart.Title, blocking window dragging.");
    }

    [TestMethod]
    public void TheWindowOfAMenu_IsNotKeptByThePointer()
    {
        var button = new Button("Menu");
        using var app = new TestApplication(
            () => new Window("Test") { Width = 120, Height = 60, Content = new VStack(button) },
            new TestOptions { Features = PlatformFeatures.Popups | PlatformFeatures.Transparency });

        var weakLayer = OpenHoverAndClose(app, button);
        Collect();

        Assert.IsFalse(weakLayer.TryGetTarget(out _), "Window._pointerView still keeps closed popup's WindowView and Layer alive.");

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference<Layer> OpenHoverAndClose(TestApplication app, Button button)
        {
            var menu = new Menu(new MenuItem("One", static () => { }), new MenuItem("Two", static () => { }), new MenuItem("Three", static () => { }));
            app.Run(() => menu.Open(button));
            app.Turn();
            var layer = app.Window.Layers.Single();
            Assert.IsTrue(layer.HasWindow);
            app.Find(Role.MenuItem, "One").Hover();
            app.PressKey(Key.Escape);
            app.Turn();
            return new WeakReference<Layer>(layer);
        }
    }

    [TestMethod]
    public void ADialogThatIsKept_DoesNotKeepItsWindow()
    {
        var dialog = new Dialog("Ask", null, DialogButton.Ok, DialogButton.Cancel);
        using var app = new TestApplication(() => new Window("Main") { Width = 400, Height = 300, Content = new Button("A") });

        var weakWindow = OpenAndClose(app, dialog);
        Collect();

        var alive = weakWindow.TryGetTarget(out _);
        GC.KeepAlive(dialog);
        Assert.IsFalse(alive, "Closed Dialog._release keeps its closed standalone Window alive.");

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference<Window> OpenAndClose(TestApplication app, Dialog dialog)
        {
            app.Run(() => _ = dialog.ShowAsync());
            app.Turn();
            var w = app.Application.Windows.Single(x => x.Title == "Ask");
            app.Run(dialog.Close);
            app.Turn();
            return new WeakReference<Window>(w);
        }
    }

    [TestMethod]
    public void AMessage_GoesWithItsWindow()
    {
        using var app = new TestApplication(() => new Window("Main") { Width = 400, Height = 300, Content = new Button("A") });
        var weakToast = ShowToastAndCloseWindow(app);
        Collect();

        Assert.IsFalse(weakToast.TryGetTarget(out _), "Toast timer stayed alive in Application.Timers after its window closed.");

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference<Toast> ShowToastAndCloseWindow(TestApplication app)
        {
            var other = new Window("Other") { Width = 400, Height = 300, Content = new Button("B") };
            app.Run(() => app.Application.Show(other));
            app.Turn();
            Toast toast = null!;
            app.Run(() => toast = Toast.Show(other, "Saved"));
            app.Turn();
            app.Run(other.Close);
            app.Turn();
            return new WeakReference<Toast>(toast);
        }
    }

    [TestMethod]
    public void APressThatIsHeld_DoesNotKeepItsWindow()
    {
        using var app = new TestApplication(() => new Window("Main") { Width = 400, Height = 300, Content = new Button("A") });
        var weakWindow = PressAndClose(app);
        Collect();

        Assert.IsFalse(weakWindow.TryGetTarget(out _), "Long-press UITimer kept closed Window alive when PointerPressed was unhandled.");

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference<Window> PressAndClose(TestApplication app)
        {
            var text = new TextBlock("Hold me") { Width = 100, Height = 40 };
            text.PointerHeld += static (Visual _, ref PointerEvent _) => { };
            var other = new Window("Other") { Width = 200, Height = 200, Content = new VStack(text) };
            app.Run(() => app.Application.Show(other));
            app.Turn();
            other.View!.Input(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(20, 20), Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
            app.Turn();
            app.Run(other.Close);
            app.Turn();
            return new WeakReference<Window>(other);
        }
    }

    [TestMethod]
    public void AGroup_DoesNotKeepWhatHadTheKeyboard()
    {
        var group = new VStack().FocusScope(FocusScope.Group);
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 200, Content = group });
        var weakScroller = FocusShrinkAndRemove(app, group);
        Collect();

        Assert.IsFalse(weakScroller.TryGetTarget(out _), "VisualInput.LastFocused still references removed ScrollViewer because IsFocusable became false.");

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference<ScrollViewer> FocusShrinkAndRemove(TestApplication app, VStack group)
        {
            var probe = new Probe(100, 500);
            var sv = new ScrollViewer(probe) { Width = 150, Height = 100 };
            group.Add(sv);
            app.Turn();
            Assert.IsTrue(sv.Focus());
            Assert.AreSame(sv, group.Input!.LastFocused);
            probe.Wanted = new SizeF64(100, 50);
            app.Turn();
            Assert.IsFalse(sv.IsFocusable);
            group.Remove(sv);
            app.Turn();
            return new WeakReference<ScrollViewer>(sv);
        }
    }

    [TestMethod]
    public void AMessageThatComesDuringADialog_IsBehindIt()
    {
        var owner = new Button("Open");
        using var app = TestApplication.Show(new VStack(owner));
        app.Run(() => _ = Dialog.AskAsync(owner, "Sure?"));
        app.Run(() => Toast.Show(owner, "Saved"));
        Assert.IsTrue(app.Window.Layers[^1].IsModal);
        Assert.HasCount(2, app.Window.Layers);
    }

    [TestMethod]
    public void AHandlerInTheTitle_TakesThePress()
    {
        var title = new TextBlock("My Document") { Width = 100, Height = 30 }.Tooltip("Full path");
        var bar = new TitleBar(title) { Width = 300, Height = 40 };
        var platform = new ScriptedPlatform();
        using var test = HostingTests.Start(platform, new Window("Test") { Width = 300, Height = 200, FrameKind = WindowFrameKind.Content, Content = new VStack(bar) });
        test.Turn();
        title.PointerClicked += static (Visual _, ref PointerEvent _) => { };
        test.Turn();
        Assert.IsTrue(platform.Windows[0].Parts.Any(static part => part.Part == WindowPart.Content && part.Bounds.Width > 0));
    }

    private static void Collect()
    {
        for (var i = 0; i < 4; i++)
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
        }
    }

    private sealed class LeafField : Visual
    {
        protected internal override bool IsFocusable => true;

        protected internal override bool IsTextTarget => true;

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(100, 24));
    }

    private sealed class ThrowingOnDetach : Visual
    {
        public bool ShouldThrow { get; set; }

        protected internal override bool IsFocusable => true;

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(50, 30));

        protected override void OnDetached()
        {
            if (ShouldThrow)
            {
                throw new InvalidOperationException("Detach failed");
            }
        }
    }

    private sealed class SecretPlate : Visual
    {
        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.Group, true);

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(60, 30));
    }

    private sealed class TitleBar : Visual
    {
        public TitleBar(Visual content) => AddChild(content);

        protected internal override bool IsPointerTarget => true;

        protected internal override WindowPart? WindowPart => Hosting.WindowPart.Title;
    }
}
