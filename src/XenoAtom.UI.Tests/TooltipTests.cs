// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Hints, in the window of the owner and in a window of their own.</summary>
[TestClass]
public sealed class TooltipTests
{
    private readonly Button _cut = new Button("Cut").Tooltip("Cut the selection");
    private readonly Button _copy = new Button("Copy").Tooltip("Copy the selection");
    private readonly Button _plain = new("Paste");

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Mouse_OpensIt_AndTheNextComesAtOnce(bool hasWindows)
    {
        using var app = Show(hasWindows);
        _plain.Focus();
        Hover(app, "Cut");
        app.Advance(TimeSpan.FromMilliseconds(200));
        Assert.IsNull(GetHint(app));
        app.Advance(TimeSpan.FromMilliseconds(60));
        Assert.AreEqual("Cut the selection", GetHint(app));
        Assert.IsTrue(_plain.IsFocused, "It never takes the keyboard.");
        Hover(app, "Copy");
        Assert.AreEqual("Copy the selection", GetHint(app), "The user reads what the buttons do.");
        Hover(app, "Paste");
        Assert.IsNull(GetHint(app));
        app.Advance(TimeSpan.FromMilliseconds(600));
        Hover(app, "Cut");
        Assert.IsNull(GetHint(app), "The last one is long gone.");
        app.LeavePointer();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsNull(GetHint(app));
    }

    [TestMethod]
    [DataRow("press")]
    [DataRow("key")]
    [DataRow("wheel")]
    [DataRow("other window")]
    [DataRow("modal window")]
    [DataRow("dialog")]
    [DataRow("goes")]
    [DataRow("hidden")]
    public void ItClosesWhenTheUserDoesSomething(string what)
    {
        foreach (var isOpen in new[] { true, false })
        {
            using var app = Show(hasWindows: false);
            app.Activate();
            Hover(app, "Cut");
            app.Advance(TimeSpan.FromMilliseconds(isOpen ? 300 : 100));
            Assert.AreEqual(isOpen, GetHint(app) is not null);
            switch (what)
            {
                case "press":
                    app.Find(Role.Button, "Cut").Click();
                    break;
                case "key":
                    app.PressKey(Key.A);
                    break;
                case "wheel":
                    app.Find(Role.Button, "Cut").Wheel(0, 10);
                    break;
                case "other window":
                    app.Run(() => app.Application.Show(new Window("Other")));
                    app.FindWindow("Other").Activate();
                    break;
                case "modal window":
                    app.Run(() => app.Application.Show(new Window("Other") { Owner = app.Window, IsModal = true }));
                    break;
                case "dialog":
                    app.Run(() => _ = Dialog.AskAsync(app.Window, "Cut?"));
                    break;
                case "goes":
                    app.Run(() => ((VStack)_cut.Parent!).Remove(_cut));
                    break;
                case "hidden":
                    app.Run(() => _cut.IsVisible = false);
                    break;
            }

            app.Turn();
            Assert.IsNull(GetHint(app), what);
            app.Advance(TimeSpan.FromSeconds(1));

            // Without the button the next one is under the pointer, and shows its own.
            Assert.AreNotEqual("Cut the selection", GetHint(app), $"{what}: it does not come again by itself.");
            _cut.IsVisible = true;
            (_cut.Parent as VStack)?.Remove(_cut);
            (_copy.Parent as VStack)?.Remove(_copy);
            (_plain.Parent as VStack)?.Remove(_plain);
        }
    }

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    [DataRow(false, true)]
    public void PopupThatCloses_DoesNotBringItBack(bool isOpen, bool hasWindows)
    {
        using var app = Show(hasWindows);
        app.Activate();
        var popup = new Popup(new Button("Undo"));
        _cut.Click(() => popup.Open(_cut));
        Hover(app, "Cut");
        app.Advance(TimeSpan.FromMilliseconds(isOpen ? 300 : 100));
        app.Find(Role.Button, "Cut").Click();
        Assert.IsTrue(popup.IsOpen);
        app.Advance(TimeSpan.FromMilliseconds(100));
        app.PressKey(Key.Escape);
        Assert.IsFalse(popup.IsOpen);
        Assert.IsNull(GetHint(app), "The mouse has not moved.");
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsNull(GetHint(app));

        Hover(app, "Paste");
        Hover(app, "Cut");
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual("Cut the selection", GetHint(app), "The mouse has come back.");
    }

    [TestMethod]
    public void FingerAndKeyboard_OpenNone()
    {
        using var app = Show(hasWindows: false);
        _cut.Focus();
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        var place = _cut.GetPositionInWindow();
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, PointerKind = PointerKind.Touch, Position = new PointF64(place.X + 4, place.Y + 4) });
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsNull(GetHint(app));
        Assert.AreEqual("Cut the selection", app.Find(Role.Button, "Cut").Node.Help, "A tool and a screen reader get it without the mouse.");
    }

    [TestMethod]
    public void Command_ShowsItsDescriptionAndItsKeys()
    {
        var save = new Command("Save", static () => { }) { Gesture = KeyGesture.Primary(Key.S), Description = "Saves the file" };
        using var app = TestApplication.Show(new VStack(new Button(save), new Button(new Command("Help", static () => { }))));
        Hover(app, "Save");
        app.Advance(TimeSpan.FromMilliseconds(300));
        StringAssert.StartsWith(GetHint(app), "Saves the file ");
        save.Description = "Saves the picture";
        app.Turn();
        StringAssert.StartsWith(GetHint(app), "Saves the picture ");
        Hover(app, "Help");
        Assert.IsNull(GetHint(app), "The button says all of it.");
        save.Description = null;
        Hover(app, "Save");
        Assert.IsNotNull(GetHint(app), "The keys are new.");
    }

    [TestMethod]
    public void Text_ThatIsNull_OpensNone()
    {
        var text = new State<string?>(null);
        using var app = TestApplication.Show(new VStack(new Button("Cut").Tooltip(() => text.Value)));
        Hover(app, "Cut");
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsNull(GetHint(app));
        app.LeavePointer();
        text.Value = "Now";
        Hover(app, "Cut");
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual("Now", GetHint(app));
    }

    [TestMethod]
    public void OwnerThatIsOff_StillSaysWhatItIs()
    {
        _cut.IsEnabled = false;
        using var app = Show(hasWindows: false);
        Hover(app, "Cut");
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual("Cut the selection", GetHint(app));
    }

    [TestMethod]
    public void LargeOwner_HasItsHintAtThePointer()
    {
        var plate = new Plate { Width = 300, Height = 200, Content = new TextBlock("Waves") }.Tooltip("Drag to move the view");
        using var app = TestApplication.Show(plate);
        app.MovePointer(new PointF64(120, 40));
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual("Drag to move the view", GetHint(app));
        var place = app.Window.Layers.Single().Content.GetPositionInWindow();
        Assert.AreEqual((120.0, true), (place.X, place.Y is > 40 and < 70), $"{place}");
    }

    [TestMethod]
    public void SecretOwner_HidesItsHint()
    {
        var secret = new Secret(new Button("Show").Tooltip("It is 1234"));
        using var app = TestApplication.Show(new VStack(secret));
        app.MovePointer(new PointF64(8, 8));
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual("It is 1234", GetHint(app));
        Assert.DoesNotContain("1234", app.GetTree());
    }

    [TestMethod]
    public void Question_IsNeverCovered()
    {
        using var app = Show(hasWindows: false);
        using var seen = app.Window.WatchSeen();
        Hover(app, "Cut");
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsNull(GetHint(app));
    }

    [TestMethod]
    public void QuestionThatComesLater_ClosesTheHint()
    {
        using var app = Show(hasWindows: false);
        Hover(app, "Cut");
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.IsNotNull(GetHint(app));
        SeenWatch? seen = null;
        app.Run(() => seen = app.Window.WatchSeen());
        Assert.IsNull(GetHint(app));
        app.Run(() => seen!.Dispose());
    }

    [TestMethod]
    [DataRow("wheel", false)]
    [DataRow("wheel", true)]
    [DataRow("app", false)]
    [DataRow("app", true)]
    public void Scrolling_ClosesTheHint(string who, bool isLarge)
    {
        // The window thread keeps the wheel for itself, so the window hears only that something has moved.
        var owner = new Button("Row") { Width = 120, Height = isLarge ? 400 : 30 }.Tooltip("What it is");
        var viewer = new ScrollViewer(new VStack(owner, new VStack { Width = 120, Height = 900 })) { Width = 200, Height = 160 };
        using var app = TestApplication.Show(viewer);
        app.Activate();
        app.MovePointer(new PointF64(40, 20));
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual("What it is", GetHint(app));
        if (who == "wheel")
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(40, 20), Scroll = new ScrollDelta(0, 1) { Source = ScrollSource.Wheel } });
        }
        else
        {
            app.Run(() => viewer.Offset = new PointF64(0, 60));
        }

        app.FinishMotion();
        Assert.IsTrue(viewer.Offset.Y > 0);
        Assert.IsNull(GetHint(app));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsNull(GetHint(app), "It does not come again by itself.");
    }

    [TestMethod]
    public void ScrollingElsewhere_LeavesTheHint()
    {
        var log = new ScrollViewer(new VStack { Width = 120, Height = 900 }) { Width = 200, Height = 100 };
        using var app = TestApplication.Show(new VStack(new Button("Row").Tooltip("What it is"), log));
        app.Activate();
        app.MovePointer(new PointF64(20, 15));
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual("What it is", GetHint(app));
        app.Run(() => log.Offset = new PointF64(0, 60));
        app.FinishMotion();
        Assert.IsTrue(log.Offset.Y > 0);
        Assert.AreEqual("What it is", GetHint(app));
    }

    [TestMethod]
    public void Hint_CoversNothingForATool()
    {
        using var app = Show(hasWindows: false);
        Hover(app, "Cut");
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.IsNotNull(GetHint(app));
        app.Find(Role.Button, "Copy").Click();
        Assert.IsNull(GetHint(app));
    }

    [TestMethod]
    [DoNotParallelize]
    public void Waiting_AllocatesNothing()
    {
        using var app = Show(hasWindows: false);
        var (cut, plain) = (GetCenter(_cut), GetCenter(_plain));
        for (var i = 0; i < 3; i++)
        {
            Move();
        }

        Assert.AreEqual(0, app.Allocations(Move));

        void Move()
        {
            app.MovePointer(cut);
            app.MovePointer(plain);
        }
    }

    [TestMethod]
    [DataRow("Nocturne")]
    [DataRow("Aubade")]
    [DataRow("Marcato")]
    public void Tooltip_LooksLikeTimbre(string name)
    {
        var save = new Command("Save", static () => { }) { Gesture = KeyGesture.Primary(Key.S), Description = "Writes the piece to the disk" };
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 120, Content = new VStack(new Button(save)) { Padding = new InsetsF64(20) } });
        app.Window.Use(new[] { Theme.Nocturne, Theme.Aubade, Theme.Marcato }.Single(theme => theme.Name == name));
        Hover(app, "Save");
        app.Advance(TimeSpan.FromMilliseconds(300));
        app.FinishMotion();
        app.Verify(name);
    }

    private static void Hover(TestApplication app, string name)
    {
        app.Find(Role.Button, name).Hover();
        app.Turn();
    }

    private static PointF64 GetCenter(Visual visual)
    {
        var place = visual.GetPositionInWindow();
        return new PointF64(place.X + (visual.Size.Width / 2), place.Y + (visual.Size.Height / 2));
    }

    private static string? GetHint(TestApplication app)
    {
        app.Turn();
        var texts = new List<string>();
        foreach (var layer in app.Window.Layers.Where(static layer => layer.IsPassive))
        {
            Collect(layer);
        }

        return texts.Count == 0 ? null : string.Join(' ', texts);

        void Collect(Visual visual)
        {
            if (visual is TextBlock text)
            {
                texts.Add(text.Text ?? "");
            }

            foreach (var child in visual.UntrackedChildren)
            {
                Collect(child);
            }
        }
    }

    private TestApplication Show(bool hasWindows)
        => new(() => new Window("Test") { Width = hasWindows ? 60 : 500, Height = hasWindows ? 110 : 300, Content = new VStack(_cut, _copy, _plain) }, new TestOptions { Features = hasWindows ? PlatformFeatures.Popups | PlatformFeatures.Transparency : PlatformFeatures.SeveralWindows });

    private sealed class Secret : Visual
    {
        public Secret(Visual content) => AddChild(content);

        protected internal override void Describe(ref Semantics semantics) => semantics.IsSecret = true;
    }
}
