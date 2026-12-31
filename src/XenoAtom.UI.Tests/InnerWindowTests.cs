// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A window is the same in an area and on the screen: its owner, its dialogs, its end, and the way from one place to the other.</summary>
[TestClass]
public sealed class InnerWindowTests
{
    private readonly WindowArea _area = new();
    private readonly TextBox _outside = new() { Name = "Outside" };
    private readonly List<string> _log = [];

    [TestMethod]
    public void ShowAsync_WaitsForTheEnd()
    {
        using var app = new TestApplication(static () => new Window("Around") { Content = new Button("Go") });
        var (answer, isDone) = (0, false);
        var question = new Window("Question") { Owner = app.Window, IsModal = true };
        Task? asking = null;
        app.Run(() => asking = AskAsync());
        Assert.IsFalse(isDone);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = app.Application.ShowAsync(question));
        app.Run(() =>
        {
            answer = 3;
            question.Close();
        });
        Assert.AreEqual(TaskStatus.RanToCompletion, asking!.Status, $"{asking.Exception}");
        Assert.IsTrue(isDone);

        async Task AskAsync()
        {
            await app.Application.ShowAsync(question);
            Assert.AreEqual(3, answer);
            Assert.IsFalse(question.IsOpen);
            isDone = true;
        }
    }

    [TestMethod]
    public void AWindow_GoesToTheScreenAndBack_WithAllThatIsInIt()
    {
        using var app = Start();
        var box = new TextBox { Name = "Letter", Text = "One" };
        var list = new ScrollViewer(new VStack([.. Enumerable.Range(0, 40).Select(static i => (Visual)new TextBlock($"Line {i}"))])) { Height = 60 };
        var window = Log(new Window("A") { Width = 220, Height = 200, Content = new VStack(box, list) });
        var owned = Log(new Window("Owned") { Width = 80, Height = 60, Owner = window });
        app.Run(() => _area.Show(window));
        app.Run(() => _area.Show(owned));
        app.Run(() => { window.Activate(); box.Focus(); });
        app.PressKey(Key.End);
        app.Type(" two");
        app.Run(() => ((TextBlock)((VStack)list.Content!).Children[39]).ScrollIntoView());
        var offset = list.Offset.Y;
        Assert.IsGreaterThan(0, offset);
        var place = _area.GetPlace(window);
        _log.Clear();

        app.Run(() => app.Application.Show(window));
        Assert.IsEmpty(_area.Windows);
        CollectionAssert.AreEqual(new[] { app.Window, window, owned }, app.Application.Windows.ToArray());
        Assert.AreSame(window, window.SystemWindow);
        Assert.AreSame(owned, owned.SystemWindow);
        Assert.AreEqual("One two", box.Text);
        Assert.AreEqual(offset, list.Offset.Y);
        app.FindWindow("A").Activate();
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("One", box.Text, "It goes on where it was, with the keyboard and what can be undone.");

        app.Run(() => _area.Show(window));
        CollectionAssert.AreEquivalent(new[] { window, owned }, _area.Windows.ToArray());
        Assert.AreSame(app.Window, box.SystemWindow);
        Assert.AreSame(window, box.Window);
        Assert.AreEqual(offset, list.Offset.Y);
        Assert.AreEqual(place.Size, _area.GetPlace(window).Size);
        app.Activate();
        app.Run(window.Activate);
        Assert.IsTrue(box.IsFocused);
        app.PressKey(Key.Y, KeyModifiers.Control);
        Assert.AreEqual("One two", box.Text);
        Assert.IsFalse(_log.Exists(static line => line.Contains("lose") || line.Contains("losing")), string.Join("|", _log));
    }

    [TestMethod]
    public void Closing_AsksTheInnerOnesFirst()
    {
        using var app = Start();
        var (a, b) = (Log(new Window("A")), Log(new Window("B")));
        var owned = Log(new Window("Owned") { Owner = a });
        app.Run(() => { _area.Show(a); _area.Show(b); _area.Show(owned); });
        Log(app.Window);
        _log.Clear();
        a.Closing += Refuse;
        app.RequestClose();
        Assert.AreEqual("Owned closing, B closing, A closing", string.Join(", ", _log));
        Assert.IsTrue(a.IsOpen && b.IsOpen && owned.IsOpen);
        a.Closing -= Refuse;
        _log.Clear();
        app.RequestClose();
        Assert.AreEqual("Owned closing, B closing, A closing, Around closing, B closed, Owned closed, A closed, Around closed", string.Join(", ", _log));
        Assert.IsFalse(app.IsRunning);

        static ValueTask Refuse(WindowClosingEvent e)
        {
            e.IsCanceled = true;
            return ValueTask.CompletedTask;
        }
    }

    [TestMethod]
    public void ADialog_KeepsOnlyItsOwnWindow()
    {
        using var app = Start();
        var (box, other) = (new TextBox { Name = "In A" }, new TextBox { Name = "In B" });
        var (a, b) = (new Window("A") { Width = 240, Height = 160, Content = box }, new Window("B") { Width = 200, Height = 120, Content = other });
        app.Run(() => { _area.Show(b); _area.Show(a); _area.SetPlace(a, RectF64.FromSize(10, 10, 240, 160)); _area.SetPlace(b, RectF64.FromSize(380, 260, 200, 120)); box.Focus(); });
        Task<DialogButton> answer = null!;
        app.Run(() => answer = Dialog.AskAsync(box, "Really?", DialogButton.Yes, DialogButton.No));
        app.Turn();
        var question = app.Find(Role.Dialog).Find(Role.Text, "Really?").Bounds;
        Assert.IsLessThan(100, question.Left, "It stands over its window.");

        app.Find(Role.TextBox, "In B").Click();
        app.Type("b");
        Assert.AreEqual("b", other.Text, "The neighbor goes on.");
        Assert.IsTrue(b.IsActive);
        app.Find(Role.TextBox, "Outside").Click();
        app.Type("o");
        Assert.AreEqual("o", _outside.Text);

        // A press on its own window goes to the dialog.
        app.MovePointer(new PointF64(20, 150));
        app.PointerDown();
        app.PointerUp();
        Assert.IsTrue(a.IsActive);
        Assert.IsFalse(box.IsFocused);
        app.PressKey(Key.Escape);
        Assert.AreSame(DialogButton.No, answer.Result);
        Assert.IsTrue(box.IsFocused);
    }

    [TestMethod]
    public void AModalWindow_KeepsOnlyItsOwner()
    {
        using var app = Start();
        var (box, other) = (new TextBox { Name = "In A" }, new TextBox { Name = "In B" });
        var (a, b) = (new Window("A") { Width = 200, Height = 120, Content = box }, new Window("B") { Width = 200, Height = 120, Content = other });
        app.Run(() => { _area.Show(a); _area.Show(b); _area.SetPlace(a, RectF64.FromSize(10, 10, 200, 120)); _area.SetPlace(b, RectF64.FromSize(380, 260, 200, 120)); });
        var question = new Window("Question") { Width = 100, Height = 80, Owner = a, IsModal = true, Content = new TextBox { Name = "Answer" } };
        app.Run(() => app.Application.Show(question));
        Assert.IsTrue(question.IsInner, "It opens where its owner is.");
        app.Find(Role.TextBox, "In B").Click();
        app.Type("b");
        Assert.AreEqual("b", other.Text);

        app.MovePointer(new PointF64(20, 20));
        app.PointerDown();
        app.PointerUp();
        Assert.IsTrue(question.IsActive);
        app.Run(() => box.Focus());
        Assert.IsFalse(box.IsFocused);
        app.Run(question.Close);
        Assert.IsTrue(a.IsActive);
        app.Find(Role.TextBox, "In A").Click();
        Assert.IsTrue(box.IsFocused);
    }

    [TestMethod]
    public void AMenu_LiesOverOtherWindows()
    {
        using var app = Start();
        var chosen = 0;
        var button = new Button("Menu");
        var menu = new Menu([.. Enumerable.Range(0, 5).Select(i => (Visual)new MenuItem($"Item {i}", () => chosen = i))]);
        button.Click(() => menu.Open(button));
        var (a, b) = (new Window("A") { Width = 200, Height = 100, Content = button }, new Window("B") { Width = 200, Height = 120 });
        app.Run(() => { _area.Show(a); _area.Show(b); _area.SetPlace(a, RectF64.FromSize(10, 10, 200, 100)); _area.SetPlace(b, RectF64.FromSize(10, 120, 200, 120)); });
        app.Find(Role.Button, "Menu").Click();
        Assert.IsTrue(a.IsActive, "Its menu is a part of it.");
        app.Find(Role.MenuItem, "Item 4").Click();
        Assert.AreEqual(4, chosen);
        Assert.IsTrue(a.IsActive);
    }

    [TestMethod]
    public void AHiddenArea_KeepsItsWindowsOpen()
    {
        using var app = Start(new State<bool>(true) is var isThere ? isThere : null!);
        var window = Log(new Window("A") { Content = new TextBox { Text = "Text" } });
        app.Run(() => _area.Show(window));
        _log.Clear();
        app.Run(() => isThere.Value = false);
        Assert.IsTrue(window.IsOpen);
        Assert.IsNull(window.Application);
        CollectionAssert.AreEqual(new[] { app.Window }, app.Application.Windows.ToArray());
        app.Run(() => isThere.Value = true);
        Assert.AreSame(app.Application, window.Application);
        CollectionAssert.AreEqual(new[] { app.Window, window }, app.Application.Windows.ToArray());
        app.Run(() => isThere.Value = false);
        app.Run(window.Close);
        CollectionAssert.Contains(_log, "A closed");
        Assert.IsEmpty(_area.Windows);
    }

    [TestMethod]
    public void AWindowThatIsNotShown_OpensWithTheOneAroundIt()
    {
        var window = Log(new Window("A") { Width = 200, Height = 120, Content = new Button("Go") });
        _area.Show(window);
        Assert.IsTrue(window.IsOpen);
        using var app = Start();
        Assert.IsTrue(app.Exists(Role.Button, "Go"));
        Assert.AreEqual(RectF64.FromSize(200, 140, 200, 120), _area.GetPlace(window));
    }

    [TestMethod]
    public void AQuestion_KnowsWhatLiesOverIt()
    {
        using var app = Start();
        var allow = new Button("Allow");
        var answers = new List<bool>();
        var question = new Window("May it?") { Width = 200, Height = 120, Content = new VStack(new TextBlock("May it read your files?"), allow) };
        var seen = question.WatchSeen();
        allow.Click(() => answers.Add(seen.IsAnsweredByPerson(TimeSpan.FromSeconds(.5))));
        var other = new Window("Other") { Width = 100, Height = 60 };
        app.Run(() => { _area.Show(other); _area.Show(question); _area.SetPlace(other, RectF64.FromSize(10, 10, 100, 60)); allow.Focus(); });
        Answer(app);
        Assert.IsFalse(answers[^1], "It was too short.");
        app.Advance(TimeSpan.FromSeconds(1));
        Answer(app);
        Assert.IsTrue(answers[^1]);

        // Another window comes over it, and the keyboard stays where it is.
        app.Run(() => { other.IsAlwaysOnTop = true; _area.SetPlace(other, RectF64.FromSize(210, 180, 100, 60)); });
        app.Advance(TimeSpan.FromSeconds(1));
        Answer(app);
        Assert.IsFalse(answers[^1], "It lies over the question.");
        app.Run(() => _area.SetPlace(other, RectF64.FromSize(10, 10, 100, 60)));
        Answer(app);
        Assert.IsFalse(answers[^1], "The time begins again.");
        app.Advance(TimeSpan.FromSeconds(1));
        Answer(app);
        Assert.IsTrue(answers[^1]);
        app.Run(() => _outside.Focus());
        app.Advance(TimeSpan.FromSeconds(1));
        app.Run(() => allow.Focus());
        Answer(app);
        Assert.IsFalse(answers[^1], "Nobody has worked with it meanwhile.");
    }

    [TestMethod]
    public void AQuestionOfTheWindowAround_KnowsWhatLiesOverIt()
    {
        var allow = new Button("Allow");
        _area.Content = new VStack(new TextBlock("May it read your files?"), allow);
        using var app = Start();
        var answers = new List<bool>();
        var seen = default(SeenWatch);
        app.Run(() => seen = app.Window.WatchSeen());
        allow.Click(() => answers.Add(seen!.IsAnsweredByPerson(TimeSpan.FromSeconds(.5))));
        var clock = new State<int>(0);
        var other = new Window("Other") { Width = 100, Height = 60, Content = new TextBlock(() => $"{clock.Value}") };
        app.Run(() => { _area.Show(other); allow.Focus(); });
        app.Advance(TimeSpan.FromSeconds(1));
        app.Run(() => clock.Value++);
        Answer(app);
        Assert.IsTrue(answers[^1], "What another window says is no part of the question.");
        app.Run(() => _area.SetPlace(other, RectF64.FromSize(0, 0, 100, 60)));
        app.Run(() => allow.Focus());
        app.Advance(TimeSpan.FromSeconds(1));
        Answer(app);
        Assert.IsFalse(answers[^1]);
    }

    private static void Answer(TestApplication app) => app.PressKey(Key.Enter);

    private Window Log(Window window)
    {
        window.Closing += _ =>
        {
            _log.Add($"{window.Title} closing");
            return ValueTask.CompletedTask;
        };
        window.Closed += (_, _) => _log.Add($"{window.Title} closed");
        return window;
    }

    private TestApplication Start(State<bool>? isThere = null)
    {
        var place = isThere is null ? (Visual)_area : new If(isThere, () => _area);
        var app = new TestApplication(() => new Window("Around") { Width = 600, Height = 440, TitleBar = null, Content = new Grid().Columns(Track.Share(1)).Rows(Track.Share(1), Track.Fixed(40)).Cell(0, 0, place).Cell(1, 0, _outside) });
        app.Resize(new SizeF64(600, 440));
        app.Activate();
        return app;
    }
}
