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

/// <summary>Cases at the edges of the input and of what floats, each one found in a review.</summary>
[TestClass]
[DoNotParallelize]
public sealed class InputEdgeTests
{
    private readonly Button _owner = new("Owner");

    private TestApplication Show() => TestApplication.Show(new VStack(_owner));

    [TestMethod]
    public void AMenuThatOpensWhenAnInnerPopupCloses_KeepsTheKeyboard()
    {
        using var app = Show();
        var childOwner = new Button("Child");
        var outer = new Popup(childOwner);
        var child = new Popup(new Button("Inside"));
        var next = new Menu(new MenuItem("Choice", static () => { }));
        var behind = 0;
        app.Window.Commands.Add(new Command("Behind", () => behind++) { Gesture = new KeyGesture(Key.F5) });
        _owner.Focus();
        app.Run(() => outer.Open(_owner));
        app.Run(() => child.Open(childOwner));
        child.Closed += (_, _) => next.Open(_owner);
        app.Run(outer.Close);
        Assert.IsTrue(next.IsOpen);
        app.PressKey(Key.F5);
        Assert.AreEqual(0, behind);
    }

    [TestMethod]
    public void AnInnerPopupThatFails_LetsTheOuterOneClose()
    {
        using var app = Show();
        var childOwner = new Button("Child");
        var outer = new Popup(childOwner);
        var child = new Popup(new Button("Inside"));
        var closed = 0;
        outer.Closed += (_, _) => closed++;
        _owner.Focus();
        app.Run(() => outer.Open(_owner));
        app.Run(() => child.Open(childOwner));
        child.Closed += (_, _) => throw new FormatException();
        Assert.ThrowsExactly<FormatException>(outer.Close);
        Assert.AreEqual((1, true, true), (closed, _owner.IsFocused, childOwner.Window is null));
        outer.Open(_owner);
    }

    [TestMethod]
    public void ADialogThatCannotTakeTheKeyboard_IsNotOpen()
    {
        var before = new BadFocus();
        using var app = TestApplication.Show(new VStack(before));
        var dialog = new Dialog("Question", null);
        before.Focus();
        Assert.ThrowsExactly<FormatException>(() => { _ = dialog.ShowAsync(before); });
        dialog.Close();
        app.Turn();
        Assert.IsEmpty(app.Window.Layers);
    }

    private sealed class BadFocus : Visual
    {
        protected internal override bool IsFocusable => true;
        protected internal override void OnFocusLost() => throw new FormatException();
    }

    [TestMethod]
    public void ADialogThatOpensWhileItOpens_IsOpenOnce()
    {
        using var app = Show();
        var dialog = new Dialog("Question", null);
        var popup = new Popup(new Button("Inside"));
        Task<DialogButton>? inner = null;
        popup.Closed += (_, _) => inner = dialog.ShowAsync(_owner);
        app.Run(() => popup.Open(_owner));
        app.Run(() =>
        {
            try { _ = dialog.ShowAsync(_owner); }
            catch (InvalidOperationException) { }
        });
        app.PressKey(Key.Escape);
        app.Turn();
        Assert.IsTrue(inner?.IsCompletedSuccessfully == true);
        Assert.IsEmpty(app.Window.Layers);
    }

    [TestMethod]
    public void ADialogInTheLastTurn_HasAnAnswer()
    {
        var next = new Dialog("Next", null);
        Task<DialogButton>? pending = null;
        using (var app = Show())
        {
            app.Run(Ask);
            app.Run(app.Window.Close);
            async void Ask()
            {
                await Dialog.AskAsync(_owner, "First");
                pending = next.ShowAsync();
            }
        }
        Assert.IsNotNull(pending);
        Assert.IsTrue(pending.IsCompletedSuccessfully);
    }

    [TestMethod]
    public void ADialogOfASecretInAPopup_TellsNothing()
    {
        using var app = Show();
        var secret = new Secret();
        var popup = new Popup(secret);
        app.Run(() => popup.Open(_owner));
        app.Run(() => _ = Dialog.AskAsync(secret, "Private1234"));
        Assert.DoesNotContain("Private1234", app.GetTree());
    }

    private sealed class Secret : Visual
    {
        protected internal override void Describe(ref Semantics semantics) => semantics.IsSecret = true;
    }

    [TestMethod]
    public void ASequenceThatAProgramBegins_IsNotOfAPerson()
    {
        using var app = Show();
        app.Activate();
        using var seen = app.Window.WatchSeen();
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(2));
        (bool, bool)? result = null;
        app.Window.Commands.Add(new Command("Allow", c => result = (c.IsFromProgram, seen.IsAnsweredByPerson(TimeSpan.Zero)))
            { Gesture = KeyGesture.Primary(Key.K).Then(new(Key.Y)) });
        var key = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.K, Modifiers = KeyModifiers.Control, IsFromProgram = true };
        app.Send(key);
        app.Send(key with { Kind = InputEventKind.KeyUp });
        app.PressKey(Key.Y);
        Assert.AreEqual((true, false), result);
    }

    [TestMethod]
    public void ACommandFromCode_IsNotOfThePersonWhoClicked()
    {
        using var app = Show();
        app.Activate();
        using var seen = app.Window.WatchSeen();
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(2));
        (bool, bool)? result = null;
        var cmd = new Command("Allow", c => result = (c.IsFromProgram, seen.IsAnsweredByPerson(TimeSpan.Zero)));
        _owner.Clicked += (_, _) => cmd.Execute();
        _owner.Focus();
        app.PressKey(Key.Enter);
        Assert.AreEqual((true, false), result);
    }

    [TestMethod]
    public void APreviewOfAKey_CanCloseTheWindow()
    {
        using var app = Show();
        _owner.Focus();
        _owner.PreviewKeyDown += (Visual _, ref KeyEvent e) => { e.IsHandled = true; app.Window.Close(); };
        app.PressKey(Key.F5);
        Assert.IsFalse(app.IsRunning);
    }

    [TestMethod]
    public void AButtonThatIsTurnedOffUnderAKey_IsNotPressed()
    {
        using var app = Show();
        _owner.Focus();
        var key = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space };
        app.Send(key);
        app.Run(() => _owner.IsEnabled = false);
        app.Send(key with { Kind = InputEventKind.KeyUp });
        app.Run(() => _owner.IsEnabled = true);
        Assert.IsFalse(_owner.IsPressed);
    }

    [TestMethod]
    public void EscapeInOneOfTwoToasts_GivesTheKeyboardBack()
    {
        using var app = Show();
        _owner.Focus();
        var undo = new Command("Undo", static () => { });
        app.Run(() => Toast.Show(_owner, "One", undo));
        app.Run(() => Toast.Show(_owner, "Two", undo));
        app.PressKey(Key.F6);
        app.PressKey(Key.Escape);
        app.Turn();
        Assert.IsTrue(_owner.IsFocused);
    }

    [TestMethod]
    public void ALongPress_IsForItsOwnPress()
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
        run.Window.Sink.Input(down with { Time = TimeSpan.FromMilliseconds(500) });
        run.Turn();
        var immediate = count;
        time.Advance(TimeSpan.FromMilliseconds(500));
        run.Turn();
        Assert.AreEqual((0, 1), (immediate, count));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void LettingGoAfterALongPress_ChoosesNothing(bool fromProgram)
    {
        bool? program = null;
        var menu = new Menu(new MenuItem(new Command("Go", c => program = c.IsFromProgram)));
        _owner.ContextMenu(menu);
        using var app = Show();
        var down = new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left,
            IsFromProgram = fromProgram, PointerKind = PointerKind.Touch, HeldButtons = PointerButtons.Left, Position = new PointF64(10, 10) };
        app.Send(down);
        app.Advance(TimeSpan.FromMilliseconds(510));
        Assert.IsTrue(menu.IsOpen);
        app.Send(down with { Kind = InputEventKind.PointerReleased, HeldButtons = PointerButtons.None,
            IsFromProgram = false, Position = new PointF64(20, 22) });
        Assert.IsNull(program);
    }

    [TestMethod]
    public void AHintThatWaits_DoesNotCoverAQuestion()
    {
        _owner.Tooltip("Hint");
        using var app = Show();
        app.Find(Role.Button).Hover();
        app.Advance(TimeSpan.FromMilliseconds(100));
        using var seen = app.Window.WatchSeen();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsEmpty(app.Window.Layers);
    }

    [TestMethod]
    public void ADialogInAPreviewOfThePointer_LeavesNothingPressed()
    {
        using var app = Show();
        var dialog = new Dialog("Close?", null);
        app.Window.PreviewPointerPressed += (Visual sender, ref PointerEvent e) => { _ = dialog.ShowAsync(_owner); };
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left,
            HeldButtons = PointerButtons.Left, Position = app.Find(Role.Button).Bounds.Center });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Button = PointerButton.Left, Position = new PointF64(10, 10) });
        app.Run(dialog.Close);
        Assert.IsFalse(_owner.IsPressed);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AClosedPopup_DoesNotKeepItsWindow(bool isMenu)
    {
        using var app = Show();
        var menu = new Menu(new MenuItem("Choice", static () => { }));
        var popup = new Popup(new Button("Inside"));
        var gone = Use(app, isMenu, menu, popup);
        app.Advance(TimeSpan.FromSeconds(10));
        app.ExpectCollected(gone);
        GC.KeepAlive(menu);
        GC.KeepAlive(popup);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference Use(TestApplication app, bool isMenu, Menu menu, Popup popup)
        {
            var owner = new Button("File");
            var second = new Window("Second") { Content = owner };
            app.Run(() => app.Application.Show(second));
            if (isMenu)
            {
                app.Run(() => menu.Open(owner));
                app.Run(menu.Close);
            }
            else
            {
                app.Run(() => popup.Open(owner));
                app.Run(popup.Close);
            }
            app.Run(second.Close);
            return new WeakReference(second);
        }
    }

    [TestMethod]
    public void KeysInAMenu_AllocateNothing()
    {
        var menu = new Menu(new MenuItem("First", static () => { }), new MenuItem("Last", static () => { }));
        using var app = Show();
        app.Run(() => menu.Open(_owner));
        var key = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Down };
        var window = app.Window;
        var view = window.View!;
        for (var i = 0; i < 50; i++) window.HandleInput(view, key);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) window.HandleInput(view, key);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(0L, bytes);
    }

    [TestMethod]
    public void AnEventOfAHintThatHasGone_IsForNobody()
    {
        var time = new ManualTime();
        var clicks = 0;
        _owner.Click(() => clicks++).Tooltip("Long tooltip that needs its own window");
        var window = new Window("Test") { Width = 70, Height = 50, Content = _owner };
        var platform = new ScriptedPlatform
        {
            Features = PlatformFeatures.Popups,
            GetMetrics = request => ScriptedPlatform.CreateMetrics(request.Size) with
            {
                PlaceInOwner = request.Kind == WindowKind.Popup ? new PointF64(0, 60) : default,
            },
        };
        using var run = new ScriptedRun(platform, window, time);
        run.Turn();
        var position = new PointF64(10, 10);
        run.Window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = position });
        run.Turn();
        time.Advance(TimeSpan.FromMilliseconds(300));
        run.Turn();
        Assert.HasCount(2, run.Platform.Windows);
        var sink = run.Platform.Windows[1].Sink;
        window.Layers.Single().Close();
        run.Turn();
        Assert.HasCount(1, run.Platform.Windows);
        sink.Input(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        sink.Input(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });
        run.Turn();
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void EachAnswerOfADialog_KnowsWhoHasGivenIt()
    {
        using var app = Show();
        var dialog = new Dialog("Save?", null, DialogButton.Save, DialogButton.Cancel);
        _owner.Focus();
        _owner.Clicked += (_, _) => { _ = dialog.ShowAsync(_owner); };
        (DialogButton, bool)? result = null;
        app.Run(Ask);
        app.PressKey(Key.Tab);
        var view = app.Window.View!;
        var enter = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, IsFromProgram = true };
        view.Input(enter);
        view.Input(enter with { Kind = InputEventKind.KeyUp });
        view.Input(enter with { IsFromProgram = false });
        view.Input(enter with { Kind = InputEventKind.KeyUp, IsFromProgram = false });
        view.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Escape });
        app.Turn();
        Assert.AreEqual((DialogButton.Save, false), result);

        async void Ask()
        {
            var choice = await dialog.ShowAsync(_owner);
            result = (choice, dialog.IsAnsweredByPerson);
        }
    }

    [TestMethod]
    public void TheHintOfASecret_IsNotTold()
    {
        var secret = new PasswordBox().Tooltip("Private1234");
        secret.Set("Private1234");
        using var app = TestApplication.Show(new VStack(secret));
        Assert.DoesNotContain("Private1234", app.Find(Role.PasswordBox).Node.Help ?? "");
    }

    [TestMethod]
    public void APressBesideAPopup_LeavesTheMenuThatOpensForIt()
    {
        using var app = Show();
        var popup = new Popup(new Button("Inside"));
        var next = new Menu(new MenuItem("Choice", static () => { }));
        popup.Closed += (_, _) => next.Open(_owner);
        app.Run(() => popup.Open(_owner));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left,
            HeldButtons = PointerButtons.Left, Position = new PointF64(400, 400) });
        Assert.IsTrue(next.IsOpen);
    }

    [TestMethod]
    public void ADialogThatIsOpenAtTheEnd_HasAnAnswer()
    {
        Task<DialogButton>? answer = null;
        using (var app = Show())
        {
            app.Run(() => answer = Dialog.AskAsync(_owner, "Save?", DialogButton.Save, DialogButton.Cancel));
        }
        Assert.IsTrue(answer?.IsCompletedSuccessfully == true);
    }

    [TestMethod]
    public void ADialogOfASecretInAPopup_IsCovered()
    {
        using var app = Show();
        var secret = new Secret();
        var popup = new Popup(secret);
        var text = new TextBlock("Private1234") { Width = 180 };
        var dialog = new Dialog("Question", text);
        app.Run(() => popup.Open(_owner));
        app.Run(() => _ = dialog.ShowAsync(secret));
        app.FinishMotion();
        var before = app.Inspector.Render(default).Bitmap!;
        app.Run(() => text.Text = "Private5678");
        app.FinishMotion();
        Assert.IsTrue(BitmapComparison.Compare(before, app.Inspector.Render(default).Bitmap!).IsEqual);
    }

    [TestMethod]
    [Timeout(10_000)]
    public void AShutdownInAWindowThatOpens_Ends()
    {
        using var app = Show();
        app.Run(() => _ = new Dialog("Question", new Probe { Attached = app.Application.Shutdown }).ShowAsync());
        app.Turn();
        Assert.IsFalse(app.IsRunning);
    }

    [TestMethod]
    [Timeout(10_000)]
    public void AShutdownInAWindowThatCloses_Ends()
    {
        using var app = TestApplication.Show(new VStack(new Probe { Detached = () => Application.Current.Shutdown() }));
        app.Run(app.Window.Close);
        app.Turn();
        Assert.IsFalse(app.IsRunning);
    }

    [TestMethod]
    [Timeout(10_000)]
    public void AShutdownInAWindowThatFailsToOpen_Ends()
    {
        using var app = Show();
        var window = new Window("Second") { Content = new Probe { Attached = () => { app.Application.Shutdown(); throw new FormatException(); } } };
        app.Run(() => Assert.ThrowsExactly<FormatException>(() => app.Application.Show(window)));
        app.Turn();
        Assert.IsFalse(app.IsRunning);
    }

    [TestMethod]
    [Timeout(10_000)]
    [DataRow("dialog")]
    [DataRow("deactivate")]
    public void APopupThatOpensAgainEachTime_HasAnEnd(string why)
    {
        using var app = Show();
        app.Activate();
        var popup = new Popup(new Button("Inside"));
        var count = 0;
        popup.Closed += (_, _) =>
        {
            if (count++ < 1000 && _owner.Window is not null)
            {
                popup.Open(_owner);
            }
        };
        app.Run(() => popup.Open(_owner));
        switch (why)
        {
            case "dialog":
                app.Run(() => _ = Dialog.AskAsync(_owner, "Question"));
                break;
            default:
                app.ChangeState(XenoAtom.UI.Hosting.WindowState.None);
                break;
        }

        Assert.IsTrue(count is > 0 and < 100, $"{count}");
        count = 1000;
    }

    [TestMethod]
    public void AClickAfterAClickOfAProgram_IsNoDoubleClick()
    {
        var counts = new List<int>();
        _owner.PreviewPointerPressed += (Visual _, ref PointerEvent e) => counts.Add(e.ClickCount);
        using var app = Show();
        var down = new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left, HeldButtons = PointerButtons.Left, Position = new PointF64(10, 10) };
        foreach (var isFromProgram in new[] { true, false, false })
        {
            app.Send(down with { IsFromProgram = isFromProgram });
            app.Send(down with { Kind = InputEventKind.PointerReleased, HeldButtons = PointerButtons.None, IsFromProgram = isFromProgram });
        }

        CollectionAssert.AreEqual(new[] { 1, 1, 2 }, counts);
    }

    [TestMethod]
    public void ACommandForAnotherWindow_IsNotOfThePersonWhoClicked()
    {
        using var app = Show();
        var other = new Button("Other");
        app.Run(() => app.Application.Show(new Window("Second") { Content = other }));
        (bool IsFromProgram, TimeSpan? ActedAt, TimeSpan? ActedInOther)? result = null;
        var command = new Command("Allow", c => result = (c.IsFromProgram, app.Window.PersonActedAt, other.Window!.PersonActedAt));
        TimeSpan? after = null;
        _owner.Clicked += (_, _) =>
        {
            command.Execute(other);
            after = app.Window.PersonActedAt;
        };
        _owner.Focus();
        app.Run(() => app.Window.HandleInput(app.Window.View!, new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter }));
        Assert.AreEqual((true, null, null), result);
        Assert.IsNotNull(after, "The click itself goes on as the act of the person.");
    }

    [TestMethod]
    [DataRow(264, 97)]
    [DataRow(120, 60)]
    public void TabInAPopupWithoutRoom_ShowsTheControl(int width, int height)
    {
        var (field, button) = (new TextBox(), new Button("Save"));
        var popup = new Popup(new VStack(new TextBlock("Name"), field, button) { Spacing = 8 });
        using var app = new TestApplication(() => new Window("Test") { Width = width, Height = height, Content = new VStack(_owner) }, new TestOptions { Features = PlatformFeatures.None });
        app.Run(() => popup.Open(_owner));
        for (var i = 0; i < 4; i++)
        {
            app.PressKey(Key.Tab);
            app.FinishMotion();
            AssertIsSeen(app, app.Window.FocusedVisual!);
        }
    }

    [TestMethod]
    [DataRow(181, 121, "It cannot be undone.")]
    [DataRow(110, 200, "It cannot be undone.")]
    [DataRow(181, 121, null)]
    [DataRow(320, 90, "It cannot be undone.")]
    [DataRow(110, 90, "It cannot be undone.")]
    [DataRow(181, 60, "It cannot be undone.")]
    [DataRow(110, 60, null)]
    public void TabInADialogWithoutRoom_ShowsTheControl(int width, int height, string? details)
    {
        using var app = new TestApplication(() => new Window("Test") { Width = width, Height = height, Content = new VStack(_owner) });
        app.Run(() => _ = new Dialog("Really?", details is null ? null : new TextBlock(details), DialogButton.Ok, DialogButton.Cancel).ShowAsync(_owner));
        for (var i = 0; i < 4; i++)
        {
            app.PressKey(Key.Tab);
            app.FinishMotion();
            AssertIsSeen(app, app.Window.FocusedVisual!);
        }
    }

    private static void AssertIsSeen(TestApplication app, Visual visual)
    {
        var node = app.Inspector.Capture(new SnapshotOptions { Target = visual.GetNodeRef() }).Nodes[0];
        var window = new RectF64(default, app.Window.Size);
        var seen = RectF64.Intersect(node.Bounds, window);
        Assert.IsTrue(node.IsVisible && seen.Width >= Math.Min(node.Bounds.Width, 40) && seen.Height >= Math.Min(node.Bounds.Height, 20), $"{visual} at {node.Bounds} in {window}");
    }

    private sealed class Probe : Visual
    {
        public Action? Attached { get; init; }

        public Action? Detached { get; init; }

        protected override void OnAttached() => Attached?.Invoke();

        protected override void OnDetached() => Detached?.Invoke();
    }
}
