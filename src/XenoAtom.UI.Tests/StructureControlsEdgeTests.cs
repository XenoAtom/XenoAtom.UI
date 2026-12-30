// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Trees, combo boxes, pickers and texts, when the app and the user do something at the same time, and at the ends of what is possible.</summary>
[TestClass]
public sealed class StructureControlsEdgeTests
{
    [TestMethod]
    public void ARemoteAnswer_KeepsWhatSomebodyWritesMeanwhile()
    {
        var (width, written, answers) = (new State<string?>("100"), new List<string?>(), new List<TaskCompletionSource<string?>>());
        using var app = Show(new PropertyGrid(new RemoteProperty("Width", () => width.Value, text =>
        {
            written.Add(text);
            answers.Add(new TaskCompletionSource<string?>());
            return answers[^1].Task;
        })));
        app.Find(Role.TextBox, "Width").Focus();
        app.PressKey(Key.End);
        app.Type("5");
        app.PressKey(Key.Enter);
        app.Type("6");
        app.Run(() =>
        {
            width.Value = "1005";
            answers[0].SetResult(null);
        });
        Assert.AreEqual("10056", GetText());
        app.PressKey(Key.Enter);
        app.Run(() =>
        {
            width.Value = "10056";
            answers[1].SetResult(null);
        });
        CollectionAssert.AreEqual(new[] { "1005", "10056" }, written);
        Assert.AreEqual("10056", GetText());

        // Back to the value of before, while the other side is still thinking about another one.
        app.PressKey(Key.Backspace);
        app.PressKey(Key.Enter);
        app.Type("6");
        app.PressKey(Key.Enter);
        CollectionAssert.AreEqual(new[] { "1005", "10056", "1005", "10056" }, written);
        app.Run(() =>
        {
            width.Value = "1005";
            answers[2].SetResult(null);
        });
        Assert.AreEqual("10056", GetText(), "The last one is still on its way.");
        app.Run(() =>
        {
            width.Value = "10056";
            answers[3].SetResult(null);
        });
        Assert.AreEqual("10056", GetText());

        // What nobody has changed is no text of the user.
        app.Type("7");
        app.Run(() => width.Value = "8");
        app.PressKey(Key.Backspace);
        app.PressKey(Key.Enter);
        Assert.AreEqual("8", GetText());
        Assert.HasCount(4, written);

        string? GetText() => app.Find(Role.TextBox, "Width").Node.Value;
    }

    [TestMethod]
    public void ANewValue_EndsTheSearchOfAComboBox()
    {
        var place = new State<string>("London");
        var combo = new ComboBox<string>(place, "London", "Paris", "Rome") { Name = "Place" };
        using var app = Show(new VStack(combo, new Button("Next")));
        combo.Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("Par");
        app.Run(() => place.Value = "Rome");
        Assert.AreEqual("Rome", app.Find(Role.ComboBox, "Place").Node.Value);
        app.PressKey(Key.Tab);
        Assert.AreEqual("Rome", place.Value);
    }

    [TestMethod]
    public void AReveal_EndsWhenSomebodyGoesSomewhereElse()
    {
        var work = new TaskCompletionSource<IReadOnlyList<Node>>();
        var tree = CreateTree([new("root", new LazyItems<Node>(_ => work.Task)), new("other", null)]);
        using var app = Show(tree);
        Task<bool>? reveal = null;
        app.Run(() => reveal = tree.RevealAsync(["root", "child"]));
        app.Find(Role.TreeItem, "other").Click();
        app.Run(() => work.SetResult([new Node("child", null)]));
        app.WaitUntil(() => reveal!.IsCompleted);
        Assert.IsFalse(reveal!.Result);
        Assert.AreEqual("other", string.Join(", ", tree.Selection.Keys));
    }

    [TestMethod]
    public void AReveal_EndsWithItsTree()
    {
        var work = new TaskCompletionSource<IReadOnlyList<Node>>();
        var tree = CreateTree([new("root", new LazyItems<Node>(_ => work.Task))]);
        var stack = new VStack(tree);
        using var app = Show(stack);
        Task<bool>? reveal = null;
        app.Run(() => reveal = tree.RevealAsync(["root", "child"]));
        app.Run(() => stack.Remove(tree));
        app.Run(() => work.TrySetResult([new Node("child", null)]));
        app.WaitUntil(() => reveal!.IsCompleted);
        Assert.IsFalse(reveal!.Result);
        Assert.IsTrue(tree.Selection.IsEmpty);
    }

    [TestMethod]
    public void WhatIsHiddenInATree_IsNotSelected()
    {
        var tree = CreateTree([new("a", Here(new Node("a1", null), new Node("a2", null))), new("b", null)]);
        tree.SelectionMode = SelectionMode.Several;
        tree.Expanded.Add("a");
        using var app = Show(tree);
        app.WaitUntil(() => app.Exists(Role.TreeItem, "a1"));
        tree.Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        Assert.AreEqual("a, a1, a2, b", GetSelected(tree));
        app.PressKey(Key.Home);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.Left);
        Assert.IsFalse(tree.Selection.Contains("a1"));
        Assert.AreEqual("a, b", GetSelected(tree));

        // The app closes it.
        app.PressKey(Key.Right);
        app.Find(Role.TreeItem, "a1").Click();
        app.Run(() => tree.Expanded.Remove("a"));
        app.Turn();
        Assert.IsFalse(tree.Selection.Contains("a1"));
    }

    [TestMethod]
    public void TryAgain_ReadsAgain_WhatCouldNotBeReadTheSecondTime()
    {
        var calls = 0;
        var items = new LazyItems<Node>(_ => ++calls == 2 ? Task.FromException<IReadOnlyList<Node>>(new IOException("No network")) : Task.FromResult<IReadOnlyList<Node>>([new Node($"child {calls}", null)]));
        var tree = CreateTree([new("root", items)]);
        tree.Expanded.Add("root");
        using var app = Show(tree);
        app.WaitUntil(() => app.Exists(Role.TreeItem, "child 1"));
        app.Run(() => _ = items.ReloadAsync());
        app.WaitUntil(() => app.Exists(Role.Button, "Try again"));
        Assert.IsTrue(app.Exists(Role.TreeItem, "child 1"), "The old ones stay.");
        app.Find(Role.Button, "Try again").Click();
        app.WaitUntil(() => app.Exists(Role.TreeItem, "child 3"));
        Assert.IsFalse(app.Exists(Role.Button, "Try again"));
    }

    [TestMethod]
    public void ATreeThatCloses_LeavesTheOtherOneItsItems()
    {
        var works = new List<TaskCompletionSource<IReadOnlyList<Node>>>();
        var canceled = 0;
        BindableList<Node> roots =
        [
            new("root", new LazyItems<Node>(token =>
            {
                token.Register(() => canceled++);
                works.Add(new());
                return works[^1].Task;
            })),
        ];
        var (first, second) = (CreateTree(roots), CreateTree(roots));
        first.Expanded.Add("root");
        second.Expanded.Add("root");
        using var app = Show(new VStack(first, second));
        app.WaitUntil(() => works.Count == 1);
        Close(first);
        app.Turn();
        Assert.AreEqual(0, canceled, "The second one waits for it.");
        Assert.HasCount(1, works);
        Close(second);
        Assert.AreEqual(1, canceled);

        void Close(TreeView<Node, string> tree)
        {
            tree.Focus();
            app.PressKey(Key.Home);
            app.PressKey(Key.Left);
        }
    }

    [TestMethod]
    public void ARenamedItem_StaysClosed_WhenAllOthersAreOpen()
    {
        var roots = new BindableList<Node> { new("a", Here(new Node("a1", null))) };
        var tree = CreateTree(roots);
        tree.Rename = new TreeRename<Node>(static node => node.Name, (node, name) => roots[roots.IndexOf(node)] = node with { Name = name });
        tree.Expanded.SetAll();
        using var app = Show(tree);
        app.WaitUntil(() => app.Exists(Role.TreeItem, "a1"));
        tree.Focus();
        app.PressKey(Key.Home);
        app.PressKey(Key.Left);
        app.PressKey(Key.F2);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("New");
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.IsFalse(tree.Expanded.Contains("New"));
        Assert.IsFalse(app.Exists(Role.TreeItem, "a1"));
        app.PressKey(Key.Right);
        Assert.IsTrue(tree.Expanded.Contains("New"));
        Assert.IsTrue(app.Exists(Role.TreeItem, "a1"));
    }

    [TestMethod]
    [DataRow("令和 01/01/01")]
    [DataRow("平成 32/01/01")]
    public void ADay_IsInTheEraThatSomebodyHasWritten(string text)
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("ja-JP").Clone();
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        var day = new State<DateOnly?>(new DateOnly(2027, 1, 7));
        using var app = Show(new DatePicker(day) { Name = "Day" }, culture);
        app.PressKey(Key.Tab);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type(text);
        app.PressKey(Key.Enter);
        Assert.AreEqual(new DateOnly(2027, 1, 7), day.Value);
        Assert.IsNotNull(app.Find<DatePicker>().Visual.Error);
    }

    [TestMethod]
    public void AWrittenColor_KeepsTheAlphaOfTheApp()
    {
        var color = new State<Color>(Color.FromSrgb(0x4B, 0xB6, 0xFF, 0x80));
        using var app = Show(new ColorPanel(color) { Name = "Accent", HasAlpha = false });
        Write(app, "#FF0000");
        Assert.AreEqual(Color.FromSrgb(0xFF, 0, 0, 0x80), color.Value);
    }

    [TestMethod]
    public void AColorThatTheAppRefuses_IsNotCommitted()
    {
        var (color, commits) = (new State<Color>(Color.FromSrgb(0, 0, 0xFF)), 0);
        using var app = Show(new ColorPanel(new Binding<Color>(color, new Refusing())) { Name = "Accent" }.OnValueCommitted(_ => commits++));
        Write(app, "#FF0000");
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        app.PressKey(Key.Tab);
        Assert.AreEqual(0, commits);
    }

    [TestMethod]
    public void ADatePicker_WithNothingToChoose_DoesNotOpen()
    {
        using var app = Show(new DatePicker { Name = "Day", Maximum = new DateOnly(1800, 1, 1) }, TestCultures.Get("ar-SA", typeof(UmAlQuraCalendar)));
        var picker = app.Find<DatePicker>().Visual;
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        Assert.IsFalse(picker.IsOpen);
        app.PressKey(Key.Up);
        app.Type("x");
        app.PressKey(Key.Enter);
        Assert.IsNotNull(picker.Error);
        Assert.IsNull(picker.Value);
    }

    [TestMethod]
    public void ADisabledPicker_Closes()
    {
        var (date, time, color) = (new DatePicker { Name = "Date" }, new TimePicker { Name = "Time" }, new ColorPicker { Name = "Color" });
        using var app = Show(new VStack(date, time, color));
        Check(date, date.Open, () => date.IsOpen);
        Check(time, time.Open, () => time.IsOpen);
        Check(color, color.Open, () => color.IsOpen);

        // Nobody can change it any more.
        var fixedDate = new DatePicker { Name = "Fixed" };
        app.Run(() => app.Window.Content = fixedDate);
        app.Run(fixedDate.Open);
        app.Run(() => fixedDate.IsReadOnly = true);
        app.Turn();
        Assert.IsFalse(fixedDate.IsOpen);

        void Check(Visual picker, Action open, Func<bool> isOpen)
        {
            app.Run(open);
            Assert.IsTrue(isOpen());
            app.Run(() => picker.IsEnabled = false);
            app.Turn();
            Assert.IsFalse(isOpen(), picker.ToString());
        }
    }

    [TestMethod]
    public void AnOldAnswer_LeavesTheErrorOfANewerPath()
    {
        var answers = new List<TaskCompletionSource<string?>>();
        var breadcrumb = new Breadcrumb<string>("/", static _ => null, static path => path)
        {
            Name = "Folder",
            GoToPath = _ =>
            {
                answers.Add(new TaskCompletionSource<string?>());
                return answers[^1].Task;
            },
        };
        using var app = Show(breadcrumb);
        app.Run(() => breadcrumb.BeginEdit());
        app.Type("/first");
        app.PressKey(Key.Enter);
        app.Type("2");
        app.PressKey(Key.Enter);
        app.Run(() => answers[1].SetResult("There is no such folder."));
        app.Run(() => answers[0].SetResult(null));
        Assert.IsTrue(breadcrumb.IsEditing);
        Assert.IsTrue(app.GetTree().Contains("There is no such folder.", StringComparison.Ordinal), app.GetTree());
    }

    [TestMethod]
    public void ACopy_KeepsTheColumns_WhenACellIsMissing()
    {
        var grid = new Grid().Columns(Track.Auto, Track.Auto, Track.Auto, Track.Auto);
        foreach (var (row, column, text) in ((int, int, string)[])[(0, 0, "A"), (0, 1, "B"), (0, 3, "C"), (1, 0, "a"), (1, 3, "c"), (2, 1, "b")])
        {
            grid.Cell(row, column, new TextBlock(text));
        }

        // Nobody has a text in this column, so it is none for the copy.
        grid.Cell(0, 2, new Button("Do"));
        var area = new TextSelectionArea(grid);
        using var app = Show(area);
        app.Run(area.SelectAllText);
        Assert.AreEqual("A\tB\tC\na\t\tc\n\tb", area.GetSelectedText());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ATextThatHasGone_IsNotKept(bool wasSelected)
    {
        var area = new TextSelectionArea();
        using var app = Show(area);
        var gone = Use(app, area, wasSelected);
        app.Turn();
        app.ExpectCollected(gone);
        GC.KeepAlive(area);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Use(TestApplication app, TextSelectionArea area, bool wasSelected)
        {
            var text = new TextBlock("Some words");
            app.Run(() => area.Content = text);
            if (wasSelected)
            {
                app.Run(area.SelectAllText);
                app.Run(area.ClearSelection);
            }
            else
            {
                Assert.AreEqual("", area.GetSelectedText());
            }

            app.Run(() => area.Content = null);
            return new WeakReference(text);
        }
    }

    [TestMethod]
    public void ATextInAnotherPlace_DoesNotKeepItsOldArea()
    {
        var text = new TextBlock("Some words");
        var stack = new VStack();
        using var app = Show(stack);
        var gone = Use(app, stack, text);
        app.Turn();
        app.ExpectCollected(gone);
        GC.KeepAlive(text);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Use(TestApplication app, VStack stack, TextBlock text)
        {
            var area = new TextSelectionArea(text);
            app.Run(() => stack.Add(area));
            app.Run(area.SelectAllText);
            app.Run(area.ClearSelection);
            app.Run(() =>
            {
                area.Content = null;
                stack.Remove(area);
                stack.Add(text);
            });
            return new WeakReference(area);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMenu_DoesNotKeepItsSplitButton(bool wasOpen)
    {
        var (stack, menu) = (new VStack(), new Menu(new MenuItem("Choice", static () => { })));
        using var app = Show(stack);
        var gone = Use(app, stack, menu, wasOpen);
        app.Advance(TimeSpan.FromSeconds(10));
        app.ExpectCollected(gone);
        GC.KeepAlive(menu);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Use(TestApplication app, VStack stack, Menu menu, bool wasOpen)
        {
            var button = new SplitButton("Install", menu);
            app.Run(() => stack.Add(button));
            if (wasOpen)
            {
                app.Run(button.OpenMenu);
                Assert.IsTrue(button.IsMenuOpen);
                app.Run(menu.Close);
                Assert.IsFalse(button.IsMenuOpen);
            }

            app.Run(() => stack.Remove(button));
            return new WeakReference(button);
        }
    }

    [TestMethod]
    public void AnAccordionInAnotherOne_HasItsOwnKeys()
    {
        using var app = Show(new Accordion(
            new Collapsible("One", static () => new TextBlock("1")),
            new Accordion(new Collapsible("Inner", static () => new TextBlock("i")), new Collapsible("Inner 2", static () => new TextBlock("j"))),
            new Collapsible("Two", static () => new TextBlock("2"))));
        app.Find(Role.Button, "One").Focus();
        app.PressKey(Key.Down);
        Assert.IsTrue(app.Find(Role.Button, "Two").Node.States.HasFlag(SemanticStates.Focused));
        app.Find(Role.Button, "Inner").Focus();
        app.PressKey(Key.Down);
        Assert.IsTrue(app.Find(Role.Button, "Inner 2").Node.States.HasFlag(SemanticStates.Focused));
    }

    [TestMethod]
    public void AVeryLongStep_HasOneTime()
    {
        var picker = new TimePicker { Name = "Time", Minimum = new TimeOnly(1, 0), Step = TimeSpan.MaxValue };
        using var app = Show(picker);
        app.Run(picker.Open);
        Assert.HasCount(1, app.FindAll(Role.ListItem));
    }

    [TestMethod]
    public void AnOpenPicker_MarksTheNewValueOfTheApp()
    {
        var (day, time) = (new State<DateOnly>(new DateOnly(2026, 6, 15)), new State<TimeOnly>(new TimeOnly(9, 0)));
        var (date, clock) = (new DatePicker(day) { Name = "Day" }, new TimePicker(time) { Name = "Time" });
        using var app = Show(new VStack(date, clock));
        app.Run(date.Open);
        Assert.AreEqual("Monday, June 15, 2026", GetChosen());
        app.Run(() => day.Value = new DateOnly(2026, 6, 18));
        app.Turn();
        Assert.AreEqual("Thursday, June 18, 2026", GetChosen());
        app.Run(date.Close);
        app.Run(clock.Open);
        Assert.AreEqual("9:00 AM", GetChosen());
        app.Run(() => time.Value = new TimeOnly(10, 30));
        app.Turn();
        Assert.AreEqual("10:30 AM", GetChosen());

        string GetChosen() => string.Join("|", app.FindAll(Role.ListItem).Where(static item => item.Node.States.HasFlag(SemanticStates.Selected)).Select(static item => item.Name!.Replace('\u202F', ' ')));
    }

    [TestMethod]
    public void AnAreaOutsideOfAWindow_SelectsNothing()
    {
        var (stack, area) = (new VStack(), new TextSelectionArea(new TextBlock("Some words")));
        using var app = Show(stack);
        app.Run(() => stack.Add(area));
        app.Run(() => stack.Remove(area));
        app.Run(area.SelectAllText);
        Assert.AreEqual("", area.GetSelectedText());
    }

    [TestMethod]
    public void ItemsThatTheAppCancels_AreNotReadAgainByThemselves()
    {
        var calls = 0;
        var items = new LazyItems<Node>(token =>
        {
            calls++;
            return new TaskCompletionSource<IReadOnlyList<Node>>().Task;
        });
        var tree = CreateTree([new("root", items)]);
        tree.Expanded.Add("root");
        using var app = Show(tree);
        app.WaitUntil(() => calls == 1);
        app.Run(items.Cancel);
        app.Turn();
        app.Turn();
        Assert.AreEqual(1, calls);
        tree.Focus();
        app.PressKey(Key.Home);
        app.PressKey(Key.Left);
        app.PressKey(Key.Right);
        app.WaitUntil(() => calls == 2);
    }

    [TestMethod]
    public void ArrowsInAText_GoOverTheScreen()
    {
        var text = new TextBlock("\u05E9\u05DC\u05D5\u05DD \u05E2\u05D5\u05DC\u05DD") { HorizontalAlignment = HorizontalAlignment.Start };
        var area = new TextSelectionArea(text);
        using var app = Show(area);
        app.Activate();
        var place = text.GetPositionInWindow();
        var start = new PointF64(place.X + text.Size.Width - 1, place.Y + 5);
        TextFieldKeyTests.Press(app, start);
        TextFieldKeyTests.Release(app, start);
        app.PressKey(Key.Left, KeyModifiers.Shift);
        app.PressKey(Key.Left, KeyModifiers.Shift);
        Assert.AreEqual("\u05E9\u05DC", area.GetSelectedText());
        app.PressKey(Key.Right, KeyModifiers.Shift);
        Assert.AreEqual("\u05E9", area.GetSelectedText());
    }

    [TestMethod]
    public void APage_IsTheOneOfWhatScrollsTheText()
    {
        var lines = new VStack([.. Enumerable.Range(0, 40).Select(static i => new TextBlock($"Line {i:00}"))]);
        var area = new TextSelectionArea(new VStack(new ScrollViewer(lines) { Height = 120 }, new TextBlock("Below")));
        using var app = Show(area);
        app.Activate();
        var place = lines.Children[2].GetPositionInWindow();
        var start = new PointF64(place.X + 1, place.Y + 5);
        TextFieldKeyTests.Press(app, start);
        TextFieldKeyTests.Release(app, start);
        app.PressKey(Key.PageDown, KeyModifiers.Shift);
        var first = area.GetSelectedText().Split('\n').Length;
        app.PressKey(Key.PageDown, KeyModifiers.Shift);
        var second = area.GetSelectedText().Split('\n').Length;
        Assert.IsTrue(first >= 5, $"{first} lines");
        Assert.AreEqual(first - 1, second - first, 1, "Each page is as long.");
        for (var i = 0; i < 12; i++)
        {
            app.PressKey(Key.PageDown, KeyModifiers.Shift);
        }

        Assert.EndsWith("Below", area.GetSelectedText());
        for (var i = 0; i < 14; i++)
        {
            app.PressKey(Key.PageUp, KeyModifiers.Shift);
        }

        Assert.StartsWith("Line 00", area.GetSelectedText());
    }

    [TestMethod]
    [DataRow("\u05D8\"\u05D5 \u05D1\u05E9\u05D1\u05D8 \u05D4'\u05EA\u05E9\u05E4\"\u05D6")]
    [DataRow("\u05D8\"\u05D5 \u05D1\u05E9\u05D1\u05D8 \u05EA\u05E9\u05E4\"\u05D6")]
    public void AHebrewYear_CanHaveItsThousands(string text)
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("he-IL").Clone();
        culture.DateTimeFormat.Calendar = new HebrewCalendar();
        var dates = new Text.DateText(culture);
        Assert.IsTrue(dates.TryRead(text, new DateOnly(2027, 1, 7), isFinished: true, out var date));
        Assert.AreEqual(new DateOnly(2027, 1, 23), date);
    }

    private static void Write(TestApplication app, string text)
    {
        app.Find(Role.TextBox).Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type(text);
        app.PressKey(Key.Enter);
    }

    private static string GetSelected(TreeView<Node, string> tree) => tree.Selection.HasAll ? "all" : string.Join(", ", tree.Selection.Keys.Order(StringComparer.Ordinal));

    private static LazyItems<Node> Here(params Node[] nodes) => new(_ => Task.FromResult<IReadOnlyList<Node>>(nodes));

    private static TreeView<Node, string> CreateTree(BindableList<Node> roots)
        => new(roots, static node => node.Name, static node => node.Children) { Name = "Tree", ItemText = static node => node.Name, Height = 150 };

    private static TestApplication Show(Visual content, CultureInfo? culture = null) => new(
        () => new Window("Test") { Width = 400, Height = 400, Content = content },
        new TestOptions { KeyboardStyle = KeyboardStyle.Windows, Culture = culture ?? CultureInfo.GetCultureInfo("en-US") });

    /// <summary>A value that can be written, and stays as it is.</summary>
    private sealed class Refusing() : BindingAccessor<Color>("Value", isReadOnly: false, isCorrected: false)
    {
        public override Color GetValue(object owner) => ((State<Color>)owner).Value;

        public override void SetValue(object owner, Color value)
        {
        }
    }

    private sealed record Node(string Name, LazyItems<Node>? Children);
}
