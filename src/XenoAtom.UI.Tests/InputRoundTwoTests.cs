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

/// <summary>What the repairs after the first two reviews of the input left open or brought in. The allocations are counted, so nothing else runs beside them.</summary>
[TestClass]
[DoNotParallelize]
public sealed class InputRoundTwoTests
{
    private readonly Button _owner = new("Owner");

    private TestApplication Show() => TestApplication.Show(new VStack(_owner));

    [TestMethod]
    public void KeyPreviewOpeningDialogCancelsSpace()
    {
        using var app = Show();
        var dialog = new Dialog("Question", null);
        _owner.Focus();
        _owner.PreviewKeyDown += (Visual sender, ref KeyEvent e) => { _ = dialog.ShowAsync(_owner); };
        app.PressKey(Key.Space);
        app.Run(dialog.Close);
        Assert.IsFalse(_owner.IsPressed);
    }

    [TestMethod]
    [Timeout(10000)]
    public void RepeatingButtonStopsWhenFirstClickOpensDialog()
    {
        using var app = Show();
        var dialog = new Dialog("Question", null);
        var count = 0;
        _owner.IsRepeating = true;
        _owner.Clicked += (_, _) =>
        {
            if (++count == 1)
            {
                _ = dialog.ShowAsync(_owner);
            }
        };
        var down = new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left,
            HeldButtons = PointerButtons.Left, Position = app.Find(Role.Button).Bounds.Center };
        app.Send(down);
        app.Send(down with { Kind = InputEventKind.PointerReleased, HeldButtons = PointerButtons.None });
        app.Advance(TimeSpan.FromMilliseconds(500));
        Assert.AreEqual((1, false), (count, _owner.IsPressed));
    }

    [TestMethod]
    [Timeout(10000)]
    public void DueLeftHoldDoesNotFireForRightPress()
    {
        var time = new ManualTime();
        var count = 0;
        _owner.OnPointerHeld((_, ref _) => count++);
        using var run = new ScriptedRun(new ScriptedPlatform(), new Window("Test") { Content = _owner }, time);
        run.Turn();
        var down = new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left,
            HeldButtons = PointerButtons.Left, Position = new PointF64(20, 20) };
        run.Window.Sink.Input(down);
        run.Turn();
        time.Advance(TimeSpan.FromMilliseconds(500));
        run.Window.Sink.Input(down with { Kind = InputEventKind.PointerReleased, HeldButtons = PointerButtons.None });
        run.Window.Sink.Input(down with { Button = PointerButton.Right, HeldButtons = PointerButtons.Right, Time = TimeSpan.FromMilliseconds(500) });
        run.Turn();
        Assert.AreEqual(0, count);
    }

    [TestMethod]
    [Timeout(10000)]
    public void DisposeAnswersFirstWindowDespiteFailureInSecond()
    {
        Task<DialogButton>? pending = null;
        Exception? reported = null;
        using (var app = Show())
        {
            app.Application.Failed += error => reported = error;
            app.Run(() => pending = Dialog.AskAsync(_owner, "Save?", DialogButton.Save, DialogButton.Cancel));
            app.Run(() => app.Application.Show(new Window("Second") { Content = new Probe { Left = () => throw new FormatException() } }));
        }
        Assert.IsInstanceOfType<FormatException>(reported);
        Assert.IsTrue(pending?.IsCompletedSuccessfully == true);
        Assert.AreSame(DialogButton.Cancel, pending.Result);
    }

    [TestMethod]
    public void RemainingDialogStillAcceptsEscape()
    {
        using var app = Show();
        _owner.Focus();
        var first = new Dialog("First", null);
        var next = new Dialog("Next", null);
        app.Run(() => _ = first.ShowAsync(_owner));
        app.Run(() => _ = next.ShowAsync(_owner));
        app.PressKey(Key.Escape);
        Assert.AreNotEqual(first.IsOpen, next.IsOpen);
        app.PressKey(Key.Escape);
        Assert.IsEmpty(app.Window.Layers);
        Assert.IsTrue(_owner.IsFocused);
    }

    [TestMethod]
    public void ProgramPressInNestedWindowActionHasProgramOrigin()
    {
        using var app = Show();
        var middle = new Button("Second");
        var target = new Button("Third");
        app.Run(() => app.Application.Show(new Window("Other") { Content = new VStack(middle, target) }));
        bool? fromProgram = null;
        target.Clicked += (_, e) => fromProgram = e.IsFromProgram;
        middle.Clicked += (_, _) => target.Press();
        _owner.Clicked += (_, _) => app.Inspector.Perform(middle.GetNodeRef(), SemanticActions.Press, null, ActionOrigin.VouchedScreenReader(1));
        _owner.Focus();
        app.FindWindow("Test").Activate();
        app.PressKey(Key.Enter);
        Assert.AreEqual(true, fromProgram);
    }

    [TestMethod]
    [Timeout(10000)]
    public void ReopenedDialogSurvivesFirstOpenThrowing()
    {
        var before = new Probe();
        using var app = TestApplication.Show(new VStack(before));
        var dialog = new Dialog("Question", null);
        Task<DialogButton>? inner = null;
        before.Focus();
        before.Lost = () =>
        {
            before.Lost = null;
            dialog.Close();
            inner = dialog.ShowAsync(before);
            throw new FormatException();
        };
        app.Run(() => Assert.ThrowsExactly<FormatException>(() => { _ = dialog.ShowAsync(before); }));
        Assert.IsNotNull(inner);
        app.PressKey(Key.Escape);
        app.Turn();
        Assert.IsTrue(inner.IsCompletedSuccessfully);
        Assert.IsEmpty(app.Window.Layers);
    }

    [TestMethod]
    [Timeout(10000)]
    public void ShutdownDoesNotFollowEveryReplacementWindow()
    {
        using var app = Show();
        var count = 0;
        void Open()
        {
            // Stop the otherwise unbounded chain before it exhausts the window system.
            if (++count < 100)
            {
                app.Application.Show(new Window("Replacement") { Content = new Probe { Left = Open } });
            }
        }
        app.Run(Open);
        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(app.Application.Shutdown));
        Assert.IsLessThan(100, count);
        Assert.IsEmpty(app.Application.Windows);
    }

    [TestMethod]
    public void AFailedOpeningDoesNotCloseTheRetry()
    {
        using var app = Show();
        var window = new Window("Retry");
        window.Content = new Probe { Entered = () => { window.Close(); throw new FormatException(); } };
        Assert.ThrowsExactly<FormatException>(() => app.Application.Show(window));
        window.Content = new Button("Ready");
        app.Run(() => app.Application.Show(window));
        Assert.Contains(window, app.Application.Windows);
    }

    [TestMethod]
    public void MenuTracksPenAfterTheMouseRests()
    {
        using var app = Show();
        var first = new MenuItem("First", static () => { });
        var next = new MenuItem("Next", static () => { });
        var menu = new Menu(first, next);
        app.Run(() => menu.Open(_owner));
        app.FinishMotion();
        var mouse = new InputEvent { Kind = InputEventKind.PointerMoved, Position = app.Find(Role.MenuItem, "First").Bounds.Center };
        app.Send(mouse);
        app.Send(mouse);
        Assert.IsTrue(first.IsFocused);
        app.Send(mouse with { PointerKind = PointerKind.Pen, Position = app.Find(Role.MenuItem, "Next").Bounds.Center });
        Assert.IsTrue(next.IsFocused);
    }

    [TestMethod]
    public void AReopenedWindowForgetsProgramKeys()
    {
        using var app = Show();
        var button = new Button("Press");
        var window = new Window("Other") { Content = button };
        app.Run(() => app.Application.Show(window));
        button.Focus();
        var key = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter };
        app.Run(() => window.HandleInput(window.View!, key with { IsFromProgram = true }));
        app.Run(window.Close);
        app.Run(() => app.Application.Show(window));
        button.Focus();
        bool? fromProgram = null;
        button.Clicked += (_, e) => fromProgram = e.IsFromProgram;
        app.Run(() => window.HandleInput(window.View!, key));
        Assert.AreEqual(false, fromProgram);
    }

    [TestMethod]
    public void ADialogThatCannotFocusItsStandaloneContentCloses()
    {
        using var app = Show();
        var last = new Probe { Lost = () => throw new FormatException() };
        last.Entered = () => last.Focus();
        var dialog = new Dialog("Question", new VStack(new Button("First"), last));
        Assert.ThrowsExactly<FormatException>(() => { _ = dialog.ShowAsync(); });
        Assert.IsFalse(dialog.IsOpen);
        Assert.HasCount(1, app.Application.Windows);
    }

    [TestMethod]
    public void ReloadKeepsTheOriginOfAHeldKey()
    {
        using var app = new HotReloadTests.Reloaded(static () => new Window("Test") { Content = new Button("Press") });
        app.Window.Content!.Focus();
        var key = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.X, PhysicalKey = PhysicalKey.X };
        app.Screen.Sink.Input(key with { IsFromProgram = true });
        app.Turn();
        Assert.IsTrue(app.Reload());
        app.Turn();
        bool? fromProgram = null;
        app.Window.KeyDown += (_, ref e) => fromProgram = e.IsFromProgram;
        app.Screen.Sink.Input(key with { IsRepeat = true });
        app.Turn();
        Assert.AreEqual(true, fromProgram);
    }

    [TestMethod]
    public void SecretFieldNoteProtectsItsDialog()
    {
        var box = new PasswordBox();
        box.Set("Private1234");
        var field = new Field("Password", box) { Error = "Invalid Private1234" };
        using var app = TestApplication.Show(new Form(field));
        var note = app.Inspector.Capture(new SnapshotOptions { Target = field.NotePart.GetNodeRef() }).Nodes[0];
        Assert.IsTrue(note.IsSecret);
        var dialog = new Dialog(field.Error!, null);
        app.Run(() => _ = dialog.ShowAsync(field.NotePart));
        var layer = app.Window.Layers.Single();
        var node = app.Inspector.Capture(new SnapshotOptions { Target = layer.GetNodeRef() }).Nodes[0];
        Assert.DoesNotContain("Private1234", node.Name ?? "");
    }

    [TestMethod]
    public void NewlyFocusedPopupButtonIsVisible()
    {
        var button = new Button("Save");
        var popup = new Popup(new VStack(new TextBlock("Instructions") { Height = 200 }, button));
        using var app = new TestApplication(() => new Window("Test") { Width = 180, Height = 100, Content = _owner },
            new TestOptions { Features = PlatformFeatures.None });
        app.Run(() => popup.Open(_owner));
        app.FinishMotion();
        Assert.IsTrue(button.IsFocused);
        AssertVisible(app, button);
    }

    [TestMethod]
    public void TabReachesCancelInShortDialog()
    {
        using var app = new TestApplication(() => new Window("Test") { Width = 164, Height = 100, Content = _owner });
        app.Run(() => _ = new Dialog("Save?", null, DialogButton.Save, DialogButton.Discard, DialogButton.Cancel).ShowAsync(_owner));
        for (var i = 0; i < 3; i++)
        {
            app.PressKey(Key.Tab);
            app.FinishMotion();
            AssertVisible(app, app.Window.FocusedVisual!);
        }
    }

    private static void AssertVisible(TestApplication app, Visual visual)
    {
        var node = app.Inspector.Capture(new SnapshotOptions { Target = visual.GetNodeRef() }).Nodes[0];
        var window = new RectF64(default, app.Window.Size);
        var seen = RectF64.Intersect(node.Bounds, window);
        Assert.IsTrue(node.IsVisible && seen.Width >= 40 && seen.Height >= 20, $"{visual} at {node.Bounds} in {window}");
    }

    [TestMethod]
    [Timeout(10000)]
    public void ClosingFromDetachRaisesClosedOnce()
    {
        using var app = Show();
        var probe = new Probe();
        var popup = new Popup(probe);
        var count = 0;
        popup.Closed += (_, _) => count++;
        app.Run(() => popup.Open(_owner));
        probe.Left = popup.Close;
        app.Run(popup.Close);
        Assert.AreEqual(1, count);
    }

    [TestMethod]
    [Timeout(10000)]
    public void ReopenedInnerPopupCannotOutliveItsOwner()
    {
        using var app = Show();
        var anchor = new Button("Inside");
        var outer = new Popup(anchor);
        var inner = new Popup(new Button("More"));
        app.Run(() => outer.Open(_owner));
        app.Run(() => inner.Open(anchor));
        var again = true;
        inner.Closed += (_, _) =>
        {
            if (again)
            {
                again = false;
                inner.Open(anchor);
            }
        };
        app.Run(outer.Close);
        Assert.IsNull(anchor.Window);
        Assert.IsFalse(inner.IsOpen);
        Assert.IsEmpty(app.Window.Layers);
    }

    [TestMethod]
    public void AnotherButtonReleaseCannotChooseAMenuItem()
    {
        using var app = Show();
        var count = 0;
        var menu = new Menu(new MenuItem("Go", () => count++));
        var popup = new Popup(new Button("Other"));
        popup.Closed += (_, _) => menu.Open(_owner);
        app.Run(() => popup.Open(_owner));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left,
            HeldButtons = PointerButtons.Left, Position = new PointF64(400, 400) });
        app.FinishMotion();
        var position = app.Find(Role.MenuItem).Bounds.Center;
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Right,
            HeldButtons = PointerButtons.Left | PointerButtons.Right, Position = position });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Button = PointerButton.Left,
            HeldButtons = PointerButtons.Right, Position = position });
        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public void ReleasingRightBeforeLeftLeavesButtonUp()
    {
        using var app = Show();
        var down = new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Right,
            HeldButtons = PointerButtons.Right, Position = app.Find(Role.Button).Bounds.Center };
        app.Send(down);
        app.Send(down with { Button = PointerButton.Left, HeldButtons = PointerButtons.Right | PointerButtons.Left });
        app.Send(down with { Kind = InputEventKind.PointerReleased, HeldButtons = PointerButtons.Left });
        app.Send(down with { Kind = InputEventKind.PointerReleased, Button = PointerButton.Left, HeldButtons = PointerButtons.None });
        Assert.IsFalse(_owner.IsPressed);
    }

    [TestMethod]
    public void DeactivationClosesMenuDespiteSiblingFailure()
    {
        using var app = Show();
        app.Activate();
        var menu = new Menu(new MenuItem("Item", static () => { }));
        var popup = new Popup(new Button("Top"));
        app.Run(() => menu.Open(_owner));
        app.Run(() => popup.Open(_owner));
        popup.Closed += (_, _) => throw new FormatException();
        Exception? reported = null;
        app.Application.Failed += error => reported = error;
        app.ChangeState(WindowState.None);
        Assert.IsInstanceOfType<FormatException>(reported);
        Assert.IsFalse(menu.IsOpen);
    }

    [TestMethod]
    [Timeout(10000)]
    public void PopupThatFailedToAttachReleasesItsOwner()
    {
        using var app = Show();
        var popup = new Popup(new Probe { Entered = () => throw new FormatException() });
        var weak = TryOpening(app, popup);
        app.Advance(TimeSpan.FromSeconds(1));
        app.ExpectCollected(weak);
        GC.KeepAlive(popup);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference TryOpening(TestApplication app, Popup popup)
        {
            var owner = new Button("Other");
            var window = new Window("Other") { Content = owner };
            app.Run(() => app.Application.Show(window));
            Assert.ThrowsExactly<FormatException>(() => popup.Open(owner));
            app.Run(window.Close);
            return new WeakReference(window);
        }
    }

    [TestMethod]
    public void MenuNavigationStillAllocatesNothing()
    {
        using var app = Show();
        var menu = new Menu(new MenuItem("First", static () => { }), new MenuItem("Last", static () => { }));
        app.Run(() => menu.Open(_owner));
        var window = app.Window;
        var view = window.View!;
        var key = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Down };
        for (var i = 0; i < 50; i++) window.HandleInput(view, key);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) window.HandleInput(view, key);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(0L, bytes);
    }

    [TestMethod]
    public void OwnerFocusRestoredAfterSelectAndMenuCloseForDialog()
    {
        var select = new Select<string>("One", ["One", "Two"]);
        using var app = TestApplication.Show(new VStack(select));
        var menu = new Menu(new MenuItem("Go", static () => { }));
        select.Focus();
        app.PressKey(Key.Enter);
        app.Type("t");
        Assert.IsTrue(select.IsOpen);
        app.Run(() => menu.Open(select));
        app.Run(() => _ = Dialog.AskAsync(select, "Question"));
        Assert.IsFalse(menu.IsOpen);
        Assert.IsFalse(select.IsOpen);
        app.PressKey(Key.Escape);
        Assert.IsTrue(select.IsFocused);
    }

    [TestMethod]
    public void ToastWaitsBehindDialogAndEscapeReturnsFocus()
    {
        using var app = Show();
        _owner.Focus();
        var undo = new Command("Undo", static () => { });
        app.Run(() => _ = Dialog.AskAsync(_owner, "Question"));
        app.Run(() => Toast.Show(_owner, "First", undo));
        app.Run(() => Toast.Show(_owner, "Second", undo));
        app.Advance(TimeSpan.FromSeconds(6));
        Assert.IsTrue(app.Window.Layers[^1].IsModal);
        app.PressKey(Key.Escape);
        app.PressKey(Key.F6);
        Assert.AreNotSame(_owner, app.Window.FocusedVisual);
        app.PressKey(Key.Escape);
        Assert.IsTrue(_owner.IsFocused);
    }

    [TestMethod]
    public void WatchStopsPendingSecretHintAndLogHidesDialog()
    {
        var box = new PasswordBox().Tooltip("Private1234");
        box.Set("Private1234");
        using var app = TestApplication.Show(new VStack(box));
        app.Find(Role.PasswordBox).Hover();
        app.Advance(TimeSpan.FromMilliseconds(100));
        using var watch = app.Window.WatchSeen();
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.IsEmpty(app.Window.Layers);
        Assert.DoesNotContain("Private1234", app.Find(Role.PasswordBox).Node.Help ?? "");
        using var listening = app.Inspector.Changes.Listen();
        app.Run(() =>
        {
            var dialog = new Dialog("Private1234", null);
            _ = dialog.ShowAsync(box);
            dialog.Close();
        });
        Assert.DoesNotContain("Private1234", app.Inspector.Changes.ToString());
    }

    [TestMethod]
    public void DisabledLinkLosesSpacePress()
    {
        var link = new Link("Example");
        using var app = TestApplication.Show(new VStack(link));
        link.Focus();
        var key = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space };
        app.Send(key);
        Assert.IsTrue(link.IsPressed);
        app.Run(() => link.IsEnabled = false);
        app.Send(key with { Kind = InputEventKind.KeyUp });
        app.Run(() => link.IsEnabled = true);
        Assert.IsFalse(link.IsPressed);
    }

    [TestMethod]
    public void MenuPointerAndScrollDispatchAllocateNothing()
    {
        using var app = new TestApplication(() => new Window("Test") { Width = 260, Height = 110, Content = _owner },
            new TestOptions { Features = PlatformFeatures.None });
        var item = new MenuItem("First", static () => { });
        var menu = new Menu(item, new MenuItem("Second", static () => { }), new MenuItem("Third", static () => { }),
            new MenuItem("Fourth", static () => { }), new MenuItem("Fifth", static () => { }));
        app.Run(() => menu.Open(_owner));
        app.FinishMotion();
        var window = app.Window;
        var view = window.View!;
        var move = new InputEvent { Kind = InputEventKind.PointerMoved, Target = window.GetNumber(item), Position = new PointF64(20, 20) };
        var scroll = move with { Kind = InputEventKind.PointerScrolled };
        for (var i = 0; i < 50; i++) Dispatch(i);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) Dispatch(i);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(0L, bytes);

        void Dispatch(int i)
        {
            window.HandleInput(view, move with { Position = new PointF64(20 + i % 2, 20) });
            window.HandleInput(view, scroll with { Scroll = new ScrollDelta(0, i % 2 == 0 ? 1 : -1) });
        }
    }

    [TestMethod]
    public void ReentrantMoveDoesNotResetTheNewMenuSelection()
    {
        var second = new Button("Second");
        var third = new Button("Third");
        using var app = TestApplication.Show(new VStack(_owner, second, third));
        var last = new MenuItem("Last", static () => { });
        var menu = new Menu(new MenuItem("First", static () => { }), last);
        var again = true;
        menu.Closed += (_, _) =>
        {
            if (again)
            {
                again = false;
                menu.Open(third);
                last.Focus();
            }
        };
        app.Run(() => menu.Open(_owner));
        app.Run(() => menu.Open(second));
        Assert.IsTrue(menu.IsOpen);
        Assert.IsTrue(last.IsFocused);
    }

    [TestMethod]
    public void SubmenuClosedHandlerKeepsTheNewMenuFocused()
    {
        using var app = Show();
        var parent = new MenuItem("Files", new MenuItem("More", static () => { }));
        var wrongItemUsed = false;
        var sibling = new MenuItem("Edit", () => wrongItemUsed = true);
        var menu = new Menu(parent, sibling);
        var replacement = new Menu(new MenuItem("Next", static () => { }));
        app.Run(() => menu.Open(_owner));
        app.Find(Role.MenuItem, "Files").Click();
        Assert.IsTrue(parent.Submenu!.IsOpen);
        parent.Submenu.Closed += (_, _) => replacement.Open(_owner);
        app.PressKey(Key.Down);
        Assert.IsTrue(replacement.IsOpen);
        app.PressKey(Key.Enter);
        Assert.IsFalse(wrongItemUsed);
    }

    [TestMethod]
    public void LongPressInFieldDoesNotChooseItsContextMenu()
    {
        var box = new TextBox { Text = "Sample" };
        using var app = TestApplication.Show(new VStack(box));
        app.System.Clipboard.Text = "Other";
        var down = new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left,
            PointerKind = PointerKind.Touch, HeldButtons = PointerButtons.Left, Position = app.Find(Role.TextBox).Bounds.Center };
        app.Send(down);
        app.Advance(TimeSpan.FromMilliseconds(550));
        var paste = app.Find(Role.MenuItem, "Paste");
        app.Send(down with { Kind = InputEventKind.PointerReleased, HeldButtons = PointerButtons.None, Position = paste.Bounds.Center });
        Assert.AreEqual("Sample", box.Text);
        Assert.IsTrue(app.Exists(Role.MenuItem, "Paste"));
        app.PressKey(Key.Escape);
        Assert.IsTrue(box.IsFocused);
    }

    [TestMethod]
    [Timeout(10000)]
    public void LastTurnStillAnswersASecondDialog()
    {
        Task<DialogButton>? second = null;
        using (var app = Show())
        {
            app.Run(Ask);
            app.Run(app.Window.Close);

            async void Ask()
            {
                await Dialog.AskAsync(_owner, "First");
                second = new Dialog("Next", null, DialogButton.Save, DialogButton.Cancel).ShowAsync();
            }
        }
        Assert.IsTrue(second?.IsCompletedSuccessfully == true);
        Assert.AreSame(DialogButton.Cancel, second.Result);
    }

    [TestMethod]
    [Timeout(10000)]
    public void HintMotionQueuedDuringDrawingStillOwnsThePointer()
    {
        var time = new ManualTime();
        _owner.Tooltip("Long tooltip that needs its own window");
        var window = new Window("Test") { Width = 70, Height = 50, Content = _owner };
        var platform = new ScriptedPlatform { Features = PlatformFeatures.Popups };
        using var run = new ScriptedRun(platform, window, time);
        run.Turn();
        var move = new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(10, 10) };
        run.Window.Sink.Input(move);
        run.Turn();
        time.Advance(TimeSpan.FromMilliseconds(300));
        run.Turn();
        Assert.HasCount(2, platform.Windows);
        var hint = platform.Windows[1].Sink;
        var moved = false;
        run.Window.Presenting = () =>
        {
            run.Window.Presenting = null;
            hint.Input(move);
            moved = true;
        };
        run.Window.Sink.Exposed();
        run.Turn();
        Assert.IsTrue(moved);
        Assert.IsTrue(_owner.IsHovered);
        run.Window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerLeft });
        run.Turn();
        Assert.IsTrue(_owner.IsHovered);
    }

    [TestMethod]
    [Timeout(10000)]
    public void AWatchStartedWhileResolvingTheHintPreventsItOpening()
    {
        var time = new ManualTime();
        var window = new Window("Question") { Content = _owner };
        SeenWatch? watch = null;
        _owner.Tooltip(() =>
        {
            watch ??= window.WatchSeen();
            return "Hint";
        });
        using var run = new ScriptedRun(new ScriptedPlatform(), window, time);
        run.Turn();
        run.Window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(10, 10) });
        run.Turn();
        Assert.IsNull(watch);
        time.Advance(TimeSpan.FromMilliseconds(300));
        run.Turn();
        using (watch)
        {
            Assert.IsNotNull(watch);
            Assert.IsEmpty(window.Layers);
        }
    }

    [TestMethod]
    public void ProgramSequenceAndNestedCommandKeepTheirOrigin()
    {
        using var app = Show();
        bool? sequence = null;
        bool? nested = null;
        var command = new Command("Nested", () => nested = app.Window.PersonActedAt is null);
        app.Window.Commands.Add(new Command("Sequence", c => sequence = c.IsFromProgram)
            { Gesture = KeyGesture.Primary(Key.K).Then(new(Key.Y)) });
        _owner.Focus();
        var key = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.K, Modifiers = KeyModifiers.Control, IsFromProgram = true };
        app.Send(key);
        app.Send(key with { Kind = InputEventKind.KeyUp });
        app.PressKey(Key.Y);
        _owner.Clicked += (_, _) => command.Execute();
        app.PressKey(Key.Enter);
        Assert.AreEqual(true, sequence);
        Assert.AreEqual(true, nested);
    }

    [TestMethod]
    [Timeout(10000)]
    public void HiddenOwnerDoesNotFeedRepeatedFrameClosures()
    {
        using var app = Show();
        var popup = new Popup(new Button("Contents"));
        var count = 0;
        popup.Closed += (_, _) =>
        {
            // Stop before TestApplication reaches its own turn limit.
            if (++count < 100 && _owner.Window is not null)
            {
                popup.Open(_owner);
            }
        };
        app.Run(() => popup.Open(_owner));
        app.Run(() => _owner.IsVisible = false);
        Assert.IsLessThan(100, count);
        Assert.IsFalse(popup.IsOpen);
    }

    [TestMethod]
    public void RepeatingButtonWhoseFirstClickFails_IsUp()
    {
        using var app = Show();
        var count = 0;
        _owner.IsRepeating = true;
        _owner.Clicked += (_, _) =>
        {
            count++;
            throw new FormatException();
        };
        app.Application.Failed += static _ => { };
        app.Send(Down(app.Find(Role.Button).Bounds.Center));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual((1, false), (count, _owner.IsPressed));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void KeyWhosePreviewOpensSomething_IsNotForTheButtonBehindIt(bool isDialog)
    {
        using var app = Show();
        var (field, count) = (new TextBox(), 0);
        var dialog = new Dialog("Question", field);
        var menu = new Menu(new MenuItem("Item", static () => { }));
        _owner.IsRepeating = isDialog;
        _owner.Clicked += (_, _) => count++;
        _owner.Focus();
        app.Window.PreviewKeyDown += (Visual sender, ref KeyEvent e) =>
        {
            if (isDialog)
            {
                _ = dialog.ShowAsync(_owner);
            }
            else
            {
                menu.Open(_owner);
            }
        };
        app.PressKey(Key.Space);
        Assert.AreEqual((0, false, ""), (count, _owner.IsPressed, field.Text));
    }

    [TestMethod]
    public void CommandBehindADialogThatItsKeyHasOpened_DoesNotRun()
    {
        using var app = Show();
        var count = 0;
        app.Window.Commands.Add(new Command("Save", () => count++) { Gesture = KeyGesture.Primary(Key.S) });
        _owner.KeyDown += (Visual sender, ref KeyEvent e) => _ = Dialog.AskAsync(_owner, "Question");
        _owner.Focus();
        app.PressKey(Key.S, KeyModifiers.Control);
        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public void ButtonThatIsStillDownWhenTheFirstOneGoesUp_IsCanceled()
    {
        var log = new List<string>();
        var held = new Holder(log);
        using var app = TestApplication.Show(new VStack(held));
        var down = Down(new PointF64(5, 5)) with { Button = PointerButton.Right, HeldButtons = PointerButtons.Right };
        app.Send(down);
        app.Send(down with { Button = PointerButton.Left, HeldButtons = PointerButtons.Right | PointerButtons.Left });
        app.Send(down with { Kind = InputEventKind.PointerReleased, HeldButtons = PointerButtons.Left });
        app.Send(down with { Kind = InputEventKind.PointerReleased, Button = PointerButton.Left, HeldButtons = PointerButtons.None });
        Assert.AreEqual("down Right, down Left, up Right, canceled", string.Join(", ", log));
    }

    [TestMethod]
    public void PopupInTheSecondOfTwoDialogs_IsAboveIt()
    {
        using var app = Show();
        var inside = new Button("Inside");
        var popup = new Popup(new Button("More"));
        app.Run(() => _ = Dialog.AskAsync(_owner, "First"));
        app.Run(() => _ = new Dialog("Next", inside).ShowAsync(_owner));
        app.Run(() => popup.Open(inside));
        Assert.AreSame(inside, app.Window.Layers[^1].Anchor);
        app.PressKey(Key.Escape);
        Assert.IsFalse(popup.IsOpen);
        Assert.IsTrue(inside.IsFocused);
        Assert.HasCount(2, app.Window.Layers);
    }

    [TestMethod]
    [Timeout(10000)]
    public void DialogThatLeavingContentOpens_IsAnswered()
    {
        using var app = Show();
        var probe = new Probe();
        Task<DialogButton>? next = null;
        probe.Left = () => next ??= Dialog.AskAsync(probe, "Next", DialogButton.OK, DialogButton.Cancel);
        var first = new Dialog("First", probe);
        app.Run(() => _ = first.ShowAsync(_owner));
        app.PressKey(Key.Escape);
        app.Turn();
        Assert.IsEmpty(app.Window.Layers);
        Assert.IsTrue(next is { IsCompletedSuccessfully: true });
        Assert.AreSame(DialogButton.Cancel, next.Result);
    }

    [TestMethod]
    public void DialogInTheWindowThatCannotTakeTheKeyboard_Closes()
    {
        using var app = Show();
        var last = new Probe { Lost = static () => throw new FormatException() };
        last.Entered = () => last.Focus();
        var dialog = new Dialog("Question", new VStack(new Button("First"), last));
        app.Run(() => Assert.ThrowsExactly<FormatException>(() => { _ = dialog.ShowAsync(_owner); }));
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsEmpty(app.Window.Layers);
        last.Lost = null;
        app.Run(() => _ = dialog.ShowAsync(_owner));
        app.PressKey(Key.Escape);
        Assert.IsFalse(dialog.IsOpen);
    }

    [TestMethod]
    public void Shutdown_ClosesTheOthersWhenOneFails()
    {
        using var app = Show();
        app.Run(() => app.Application.Show(new Window("Second") { Content = new Probe { Left = static () => throw new FormatException() } }));
        app.Run(() => Assert.ThrowsExactly<FormatException>(app.Application.Shutdown));
        Assert.IsEmpty(app.Application.Windows);
    }

    [TestMethod]
    public void PressBesideAMenuInAPopupThatFails_ClosesBoth()
    {
        using var app = Show();
        var menu = new Menu(new MenuItem("Item", static () => { }));
        var popup = new Popup(new Button("Top"));
        app.Run(() => menu.Open(_owner));
        app.Run(() => popup.Open(_owner));
        popup.Closed += static (_, _) => throw new FormatException();
        app.Application.Failed += static _ => { };
        app.Send(Down(new PointF64(400, 400)));
        Assert.IsEmpty(app.Window.Layers);
    }

    [TestMethod]
    public void FloatsOfAHiddenOwner_DoNotOpen()
    {
        using var app = Show();
        var popup = new Popup(new Button("More"));
        var menu = new Menu(new MenuItem("Item", static () => { }));
        app.Run(() =>
        {
            _owner.IsVisible = false;
            popup.Open(_owner);
            menu.Open(_owner);
        });
        Assert.AreEqual((false, false), (popup.IsOpen, menu.IsOpen));
        app.Run(() =>
        {
            _owner.IsVisible = true;
            menu.Open(_owner);
        });
        Assert.IsTrue(menu.IsOpen);
    }

    [TestMethod]
    public void FirstControlOfADialogBelowALongText_IsVisible()
    {
        var button = new Button("Browse");
        using var app = new TestApplication(() => new Window("Test") { Width = 240, Height = 160, Content = _owner });
        app.Run(() => _ = new Dialog("Question", new VStack(new TextBlock("Instructions") { Height = 200 }, button)).ShowAsync(_owner));
        app.FinishMotion();
        Assert.IsTrue(button.IsFocused);
        AssertVisible(app, button);
    }

    private static InputEvent Down(PointF64 position)
        => new() { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left, HeldButtons = PointerButtons.Left, Position = position };

    private sealed class Holder(List<string> log) : Visual
    {
        protected internal override bool IsPointerTarget => true;

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, 40));

        protected internal override void OnPointerPressed(ref PointerEvent e)
        {
            e.IsHandled = true;
            log.Add($"down {e.Button}");
        }

        protected internal override void OnPointerReleased(ref PointerEvent e) => log.Add($"up {e.Button}");

        protected internal override void OnPointerCanceled() => log.Add("canceled");
    }

    private sealed class Probe : Visual
    {
        public Action? Entered { get; set; }

        public Action? Lost { get; set; }

        public Action? Left { get; set; }

        protected internal override bool IsFocusable => true;

        protected override void OnAttached() => Entered?.Invoke();

        protected internal override void OnFocusLost() => Lost?.Invoke();

        protected override void OnDetached() => Left?.Invoke();
    }
}
