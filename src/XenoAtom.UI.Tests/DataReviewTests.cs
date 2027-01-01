// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the reviews of the lists, the grid and the log have found: mostly items, lines and answers that change while somebody works with them.</summary>
[TestClass]
public sealed class DataReviewTests
{
    private static readonly TimeSpan s_frame = TimeSpan.FromMilliseconds(17);

    [TestMethod]
    public void ACheckBox_WritesNothing_WhenItsItemGoesWithTheSelection()
    {
        var items = GridSample.CreateItems(7);
        var grid = GridSample.Create(items);
        grid.OnSelectionChanged(_ => items.RemoveAt(1));
        using var app = Show(grid, 560);
        var auto = app.Find(Role.ColumnHeader, "Auto").Bounds;
        var row = grid.Rows.Find(1)!;
        var place = new PointF64(auto.Center.X, row.GetPositionInWindow().Y + (row.Size.Height / 2));
        app.MovePointer(place);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });
        app.Turn();
        Assert.HasCount(6, items);
        Assert.AreSequenceEqual(GridSample.CreateItems(7).Where(static (_, i) => i != 1), items);
    }

    [TestMethod]
    public void Tab_DoesNotGoOnInAnotherItem()
    {
        var items = GridSample.CreateItems(4);
        var grid = CreateWithTwoFields(items, (item, _) => items.Remove(item));
        using var app = Show(grid, 560);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.F2);
        app.Type("one");
        app.PressKey(Key.Tab);
        Assert.HasCount(3, items);
        Assert.IsFalse(grid.IsEditing);
        Assert.IsTrue(grid.IsFocused);
    }

    [TestMethod]
    public void Tab_GoesOn_WhenTheItemHasAnotherKey()
    {
        var items = GridSample.CreateItems(4);
        var grid = CreateWithTwoFields(items, (item, value) =>
        {
            items[items.IndexOf(item)] = item with { Name = value };
            items.Insert(0, item with { Name = "new" });
        });
        using var app = Show(grid, 560);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.F2);
        app.Type("one");
        app.PressKey(Key.Tab);
        Assert.IsTrue(grid.IsEditing);
        app.Type("two");
        app.PressKey(Key.Enter);
        Assert.AreEqual(("one", "two"), (items[1].Name, items[1].State));
    }

    [TestMethod]
    public void Copy_WritesWhatIsThere_WhenTheItemsHaveJustChanged()
    {
        var items = GridSample.CreateItems(4);
        var grid = GridSample.Create(items);
        grid.PreviewKeyDown += (_, ref e) =>
        {
            if (e.Key == Key.C)
            {
                items.Clear();
            }
        };
        using var app = Show(grid, 560);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("", app.System.Clipboard.Text ?? "");
    }

    [TestMethod]
    public void Copy_KeepsEmptyRows()
    {
        var items = new BindableList<string>(["", "b", ""]);
        var grid = new DataGrid<string, string>(items, static item => item) { Columns = { new TextColumn<string>("Name", static item => item) }, SelectionMode = SelectionMode.Several };
        using var app = Show(grid);
        app.Run(() =>
        {
            grid.Focus();
            grid.Selection.SetAll();
        });
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("\nb\n", app.System.Clipboard.Text);
    }

    [TestMethod]
    public void AnAnswerThatNobodyWaitsFor_ChangesNothing()
    {
        var server = PageServer.Create(1000);
        server.EndsCanceled = false;
        var items = new PagedItems<string>(server.Ask());
        var list = CreateList(items);
        using var app = Show(list);
        server.AnswerAll(app);
        ScrollToRow(250);
        var old = server.Get(200);
        ScrollToRow(450);
        ScrollToRow(250);
        Assert.IsTrue(old.IsCanceled);
        server.Get(200).Answer(app);
        app.Turn();
        old.Answer(app, new Page<string>([], 0));
        app.Turn();
        Assert.AreEqual(1000, items.Count);
        Assert.AreEqual("n250", app.Find(Role.ListItem, "n250").Name);

        void ScrollToRow(int row)
        {
            app.Run(() => list.ScrollPart.Offset = new PointF64(0, 24 * row));
            app.Turn();
        }
    }

    [TestMethod]
    public void AnItemThatComesLater_IsNotSelected_WhenTheAppHasSelectedSomethingElse()
    {
        var server = PageServer.Create(1000);
        var list = CreateList(new PagedItems<string>(server.Ask()) { PageSize = 10 });
        using var app = Show(list);
        server.AnswerAll(app);
        app.Find(Role.ListItem, "n2").Click();
        app.PressKey(Key.End);
        app.Turn();
        app.Run(() => list.Selection.Set("n7"));
        server.AnswerAll(app);
        Assert.AreSequenceEqual(["n7"], list.Selection.Keys);
    }

    [TestMethod]
    public void ARangeThatComesLater_IsNotSelected_WhenAHandlerHasSelectedSomethingElse()
    {
        var server = PageServer.Create(1000);
        var list = CreateList(new PagedItems<string>(server.Ask()) { PageSize = 10 });
        list.SelectionMode = SelectionMode.Several;
        using var app = Show(list);
        server.AnswerAll(app);
        app.Find(Role.ListItem, "n2").Click();
        var isFirst = true;
        list.OnSelectionChanged(_ =>
        {
            if (isFirst)
            {
                isFirst = false;
                list.Selection.Set("n7");
            }
        });
        app.PressKey(Key.End, KeyModifiers.Shift);
        server.AnswerAll(app);
        Assert.AreSequenceEqual(["n7"], list.Selection.Keys);
    }

    [TestMethod]
    public void ARange_IsOneOfThreeRequests()
    {
        var server = PageServer.Create(1000);
        var list = CreateList(new PagedItems<string>(server.Ask()) { PageSize = 3 });
        list.SelectionMode = SelectionMode.Several;
        using var app = Show(list);
        server.AnswerAll(app);
        app.Find(Role.ListItem, "n2").Click();
        app.PressKey(Key.End, KeyModifiers.Shift);
        for (var i = 0; i < 100; i++)
        {
            app.Turn();
            Assert.IsLessThanOrEqualTo(3, server.Waiting.Length);
            if (server.Calls.Find(static call => call.IsWaiting) is { } call)
            {
                call.Answer(app);
            }
        }

        Assert.IsEmpty(server.Waiting);
        Assert.HasCount(998, list.Selection.Keys);
    }

    [TestMethod]
    public void ARange_WaitsForAPlace_AndPagesWaitForTheRange()
    {
        var server = PageServer.Create(1000);
        var items = new PagedItems<string>(server.Ask()) { PageSize = 3 };
        using var app = Show(CreateList(items));
        app.Turn();
        server.AnswerAll(app);
        Task<IReadOnlyList<string>?>[] ranges = [];
        app.Run(() => ranges = [.. Enumerable.Range(0, 5).Select(i => items.LoadRangeAsync(i * 100, 50, CancellationToken.None))]);
        Assert.AreSequenceEqual([0, 100, 200], server.Waiting);
        server.Get(100).Answer(app);
        Assert.AreSequenceEqual([0, 200, 300], server.Waiting);
        app.Run(items.Reload);
        app.Turn();
        Assert.HasCount(3, server.Waiting);
        server.AnswerAll(app);
        app.Turn();
        Assert.IsTrue(ranges.All(static range => range.IsCompletedSuccessfully));
        Assert.IsFalse(items.IsLoading);
    }

    [TestMethod]
    public void ARange_IsCanceled_WhenTheListGoesAway()
    {
        var server = PageServer.Create(1000);
        server.EndsCanceled = false;
        var list = CreateList(new PagedItems<string>(server.Ask()) { PageSize = 10 });
        list.SelectionMode = SelectionMode.Several;
        using var app = Show(list);
        server.AnswerAll(app);
        app.Find(Role.ListItem, "n2").Click();
        app.PressKey(Key.End, KeyModifiers.Shift);
        app.Turn();
        var range = server.Calls.Single(static call => call.Request.Count > 10);
        var count = list.Selection.Keys.Count;
        app.Run(() => app.Window.Content = null);
        app.Turn();
        Assert.IsTrue(range.IsCanceled);
        range.Answer(app);
        Assert.HasCount(count, list.Selection.Keys);
    }

    [TestMethod]
    [DataRow(TestThreads.One)]
    [DataRow(TestThreads.Two)]
    public void AFullLog_CountsItsNewLines_WhenTheOldestGo(TestThreads threads)
    {
        var log = new LogDocument { Limit = 256 * 1024 };
        var view = new LogView(log) { Name = "Log", RowHeight = 28 };
        using var app = Show(view, 300, threads);
        Add(28);
        app.Run(() => view.IsFollowing = false);
        app.Advance(s_frame);
        var offset = view.ScrollPart.Offset.Y;
        Assert.AreEqual(0, view.NewLineCount);
        Add(7);
        Assert.IsLessThan(offset, view.ScrollPart.Offset.Y, "The oldest lines have gone.");
        Assert.AreEqual(7, view.NewLineCount);

        void Add(int count)
        {
            LogViewTests.AddLines(log, count, new string('x', 4094));
            app.Advance(s_frame);
            app.Turn();
        }
    }

    [TestMethod]
    public void FindPrevious_GoesBack_WhenTheMatchIsHidden()
    {
        var hides = new State<bool>(false);
        var view = new LogView(new LogDocument()) { Name = "Log", SearchText = "hit" }.Filter(() =>
        {
            var hidden = hides.Value;
            return line => !hidden || !line.Text.SequenceEqual("hit 1");
        });
        LogViewTests.AddLines(view.Document, 3, "hit");
        using var app = Show(view);
        app.Run(() => Assert.IsTrue(view.FindNext()));
        while (view.CurrentIndex != 1)
        {
            app.Run(() => Assert.IsTrue(view.FindNext()));
        }

        app.Run(() => hides.Value = true);
        app.Turn();
        Assert.AreEqual(2, view.ItemCount);
        app.Run(() => Assert.IsTrue(view.FindPrevious()));
        Assert.AreEqual(0, view.CurrentIndex);
    }

    [TestMethod]
    public void TheSelectionOfALog_CutsNoCharacter()
    {
        var log = new LogDocument();
        log.Add(LogSeverity.Info, LogViewTests.Start, "test", "a");
        log.Add(LogSeverity.Info, LogViewTests.Start, "test", "\U0001F600 b");
        var view = new LogView(log) { Name = "Log", SearchText = "a" };
        using var app = Show(view);
        app.Run(() =>
        {
            view.Focus();
            Assert.IsTrue(view.FindNext());
        });
        app.PressKey(Key.Down, KeyModifiers.Shift);
        var text = "";
        app.Run(() => text = view.GetSelectedText());
        Assert.IsFalse(text.EnumerateRunes().Any(static rune => rune == System.Text.Rune.ReplacementChar), text);
    }

    [TestMethod]
    public void ALargePicture_GoesAway_WhileSmallOnesAreRecorded()
    {
        var pool = new SegmentPool();
        Record(20_000);
        Assert.IsGreaterThan(500_000, pool.FreeSize);
        for (var i = 0; i < 512; i++)
        {
            Record(1);
            pool.EndScene();
        }

        Assert.AreEqual(0, pool.UsedSize);
        Assert.IsLessThanOrEqualTo(64 * 1024, pool.FreeSize);

        void Record(int count)
        {
            var segment = pool.Rent();
            for (var i = 0; i < count; i++)
            {
                segment.Recorder.FillRect(RectF64.FromSize(i, 0, 1, 1), Colors.Black);
            }

            pool.Fit(segment).Release();
        }
    }

    [TestMethod]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void BusyApp_ShowsTheHeaderOfTheGroupBefore(double scale)
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 2000)), static item => item)
        {
            ItemContent = static (item, _) => new TextBlock(() => item.Value.ToString(CultureInfo.InvariantCulture)),
            RowHeight = 24,
            ItemGroup = static item => item < 1000 ? "a" : "b",
        };
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 240, Content = list }, new TestOptions { Threads = TestThreads.Two, Scale = scale });
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, list.Rows.GetPlace(1001).Top + 6));
        app.Turn();
        app.Turn();
        var place = list.ScrollPart.GetPositionInWindow();
        app.Run(() =>
        {
            // The app is busy as long as this runs, and the window thread scrolls alone.
            app.Platform.Send(app.Platform.Windows[0], new InputEvent
            {
                Kind = InputEventKind.PointerScrolled,
                Position = new PointF64(100, 120),
                Scroll = new ScrollDelta(0, -60) { Source = ScrollSource.Fingers, Phase = ScrollPhase.Touching },
            });
            Assert.IsTrue(app.Platform.CanLook(TimeSpan.FromSeconds(30)));
            var number = 0;
            using var isDone = new ManualResetEventSlim();
            app.Platform.Do(() =>
            {
                number = app.Window.View!.Scenes.Shown.HitTest(new PointF64(place.X + 20, place.Y + 5), isFinger: false, out _);
                isDone.Set();
            });
            Assert.IsTrue(isDone.Wait(TimeSpan.FromSeconds(30)));
            var row = list.Rows.Rows.ToArray().Single(row => row.Number == number);
            Assert.AreEqual((true, 0), (row.IsHeader, row.Bind.Index.Peek()));
        });
    }

    [TestMethod]
    public void ANewTerm_IsThereWhenTheAppHearsOfEnter_AndWhenTheAppWrites()
    {
        var box = new SearchBox { Name = "Search" };
        var term = "";
        box.OnCommitted(_ => term = box.Term);
        using var app = Show(box);
        app.Run(() => box.Focus());
        app.Type("abc");
        Assert.AreEqual("", box.Term);
        app.PressKey(Key.Enter);
        Assert.AreEqual("abc", term);

        app.Type("d");
        Assert.AreEqual("abc", box.Term);
        app.Run(() => box.Text = "other");
        Assert.AreEqual("other", box.Term);

        // The next keys wait again, with this term.
        app.PressKey(Key.End);
        app.Type("s");
        Assert.AreEqual(("others", "other"), (box.Text, box.Term));
        app.Advance(TimeSpan.FromMilliseconds(200));
        Assert.AreEqual("others", box.Term);
    }

    [TestMethod]
    public void OtherHeaders_AreThereInTheNextFrame()
    {
        var list = new ListView<string, string>(new BindableList<string>(["a1", "a2", "b1"]), static s => s)
        {
            ItemContent = static (s, _) => new TextBlock(() => s.Value),
            ItemGroup = static s => s[..1],
            GroupHeader = static group => new TextBlock(() => $"old {group.Value.Name}"),
        };
        using var app = Show(list);
        AssertHeaders("OLD A, OLD B");
        app.Run(() => list.GroupHeader = static group => new TextBlock(() => $"new {group.Value.Name}"));
        app.Turn();
        AssertHeaders("NEW A, NEW B");
        app.Run(() => list.GroupHeader = null);
        app.Turn();
        Assert.HasCount(2, app.FindAll(Role.Heading));
        Assert.DoesNotContain("NEW", string.Join(", ", app.FindAll(Role.Heading).Select(static node => node.Name)));

        void AssertHeaders(string names) => Assert.AreEqual(names, string.Join(", ", app.FindAll(Role.Heading).Select(static node => node.Name)));
    }

    [TestMethod]
    public void Space_ChangesNoItemThatHasGone()
    {
        var items = GridSample.CreateItems(4);
        var written = new List<string>();
        var grid = new DataGrid<GridItem, string>(items, static item => item.Name) { Columns = { new CheckColumn<GridItem>("Auto", static item => item.IsAutomatic) { Write = (item, _) => written.Add(item.Name) } } };
        using var app = Show(grid);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.Right);
        var next = items[1].Name;
        grid.PreviewKeyDown += (_, ref e) =>
        {
            if (e.Key == Key.Space && items.Count == 4)
            {
                items.RemoveAt(0);
            }
        };
        app.PressKey(Key.Space);
        Assert.AreSequenceEqual([next], written);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Tab_DoesNotGoToAColumnThatHasGone(bool isRemoved)
    {
        var items = GridSample.CreateItems(4);
        var editors = 0;
        DataGrid<GridItem, string> grid = null!;
        grid = new DataGrid<GridItem, string>(items, static item => item.Name)
        {
            Columns =
            {
                new TextColumn<GridItem>("Name", static item => item.Name) { Write = (_, _) => TakeOut() },
                new TextColumn<GridItem>("State", static item => item.State)
                {
                    Write = static (_, _) => { },
                    Editor = value =>
                    {
                        editors++;
                        return new TextBox().Text(value);
                    },
                },
            },
        };
        using var app = Show(grid, 560);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.F2);
        app.Type("one");
        app.PressKey(Key.Tab);
        Assert.AreEqual((0, false), (editors, grid.IsEditing));
        Assert.IsTrue(grid.IsFocused);

        void TakeOut()
        {
            if (isRemoved)
            {
                grid.Columns.RemoveAt(1);
            }
            else
            {
                grid.Columns[1].IsVisible = false;
            }
        }
    }

    [TestMethod]
    [DataRow(Key.PageDown, KeyModifiers.None)]
    [DataRow(Key.PageUp, KeyModifiers.None)]
    [DataRow(Key.Down, KeyModifiers.Shift)]
    [DataRow(Key.Down, KeyModifiers.Control)]
    [DataRow(Key.Home, KeyModifiers.Control)]
    public void NoKey_LeavesACellWithAWrongValue(Key key, KeyModifiers modifiers)
    {
        var items = GridSample.CreateItems(20);
        var grid = new DataGrid<GridItem, string>(items, static item => item.Name)
        {
            Columns = { new TextColumn<GridItem>("Name", static item => item.Name) { Write = static (_, _) => { }, Validate = static value => value == "wrong" ? "Not this one." : null } },
        };
        using var app = Show(grid);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.F2);
        app.Type("wrong");
        app.PressKey(key, modifiers);
        Assert.IsTrue(grid.IsEditing);
        Assert.AreEqual(0, grid.CurrentIndex);
    }

    [TestMethod]
    public void AColumnThatStays_StillStays_WhenItGoesPastOneWithoutRoom()
    {
        var grid = new DataGrid<GridItem, string>(GridSample.CreateItems(4), static item => item.Name)
        {
            FrozenColumns = 2,
            Columns =
            {
                new TextColumn<GridItem>("A", static item => item.Name) { Width = Track.Fixed(100) },
                new TextColumn<GridItem>("B", static item => item.State) { Width = Track.Fixed(100) },
                new TextColumn<GridItem>("C", static item => item.State) { Width = Track.Fixed(300), Priority = 1 },
                new TextColumn<GridItem>("D", static item => item.State) { Width = Track.Fixed(200) },
            },
        };
        using var app = Show(grid, 420);
        Assert.HasCount(3, app.FindAll(Role.ColumnHeader));
        app.Run(() => grid.HeaderPart!.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.Right, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.AreEqual("B A C D", string.Join(' ', grid.Columns.Select(static column => column.Name)));
        Assert.AreEqual(2, ((IDataGrid)grid).Columns.Bind.Places.Peek()!.Frozen);
    }

    [TestMethod]
    public void Tab_ComesToTheColumnsThatStayFirst()
    {
        var grid = new DataGrid<GridItem, string>(GridSample.CreateItems(2), static item => item.Name)
        {
            FrozenColumns = 1,
            Columns =
            {
                new VisualColumn<GridItem>("One", static _ => new Button("Frozen"), static _ => ""),
                new VisualColumn<GridItem>("Two", static _ => new Button("Scrolled"), static _ => ""),
            },
        };
        using var app = Show(grid, 560);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.Tab);
        Assert.IsTrue(app.FindAll(Role.Button)[0] is { Name: "Frozen", IsFocused: true });
    }

    [TestMethod]
    public void AColumn_DoesNotMove_WhenItMayNotAnyMore()
    {
        var grid = GridSample.Create(GridSample.CreateItems(4));
        using var app = Show(grid, 560);
        var names = string.Join(' ', grid.Columns.Select(static column => column.Name));
        var (from, to) = (app.Find(Role.ColumnHeader, "State").Bounds.Center, app.Find(Role.ColumnHeader, "Priority").Bounds.Center);
        app.MovePointer(from);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = from, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(to.X + 5, to.Y), HeldButtons = PointerButtons.Left });
        app.Turn();
        app.Run(() => grid.Columns.Single(static column => column.Name == "State").CanMove = false);
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(to.X + 5, to.Y), Button = PointerButton.Left });
        app.Turn();
        Assert.AreEqual(names, string.Join(' ', grid.Columns.Select(static column => column.Name)));
    }

    [TestMethod]
    public void AFilterOfANumber_FindsWhatIsNoNumber()
    {
        var items = GridSample.CreateItems(3);
        items[1] = items[1] with { Memory = double.NaN };
        var grid = new DataGrid<GridItem, string>(items, static item => item.Name) { Columns = { new NumberColumn<GridItem, double>("Memory", static item => item.Memory) { Filter = "= NaN" } } };
        using var app = Show(grid);
        Assert.AreEqual(1, grid.ItemCount);
    }

    [TestMethod]
    public void ALampWithAText_IsInTheMiddleTogetherWithIt()
        => StateSheet.Capture(static () => new DataGrid<GridItem, string>(GridSample.CreateItems(5), static item => item.Name)
        {
            Name = "Centered",
            Width = 420,
            Height = 170,
            Columns =
            {
                new LampColumn<GridItem>("State", static item => item.Lamp, static item => item.State) { Width = Track.Share(1), Align = TextAlign.Center },
                new CheckColumn<GridItem>("Auto", static item => item.IsAutomatic) { Width = Track.Share(1) },
                new TextColumn<GridItem>("Narrow", static item => item.State) { Width = Track.Fixed(50), Align = TextAlign.Center, Lamp = static item => item.Lamp },
            },
        }, new StateSheetOptions
        {
            Scale = 1,
            States = [ControlState.Normal, new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft)],
        }).Verify();

    [TestMethod]
    public void HeadersAreRight_AfterAnOrderThatFails()
    {
        var items = new BindableList<string>(["a1", "b1", "b2"]);
        var fails = true;
        var view = new ViewedItems<string>(new ListItems<string>(items));
        view.Set(new ItemsQuery<string>(null, (a, b) => fails && a[0] == 'b' ? throw new NotSupportedException() : string.CompareOrdinal(a, b), static s => s[..1], null, null, 0), closed: null);
        var position = 0L;
        Assert.ThrowsExactly<InvalidOperationException>(() => view.TryGetChanges(ref position, out _));
        for (var i = 0; i < view.Count; i++)
        {
            Assert.IsFalse(view.IsHeader(i));
            Assert.IsNull(view.FindGroup(i));
        }

        fails = false;
        view.TryGetChanges(ref position, out _);
        Assert.AreEqual((5, true, true), (view.Count, view.IsHeader(0), view.IsHeader(2)));
    }

    [TestMethod]
    public void ARange_HasOnlyItemsThatAreStillThere()
    {
        var server = PageServer.Create(100);
        var list = CreateList(new PagedItems<string>(server.Ask()) { PageSize = 10 });
        list.SelectionMode = SelectionMode.Several;
        using var app = Show(list);
        server.AnswerAll(app);
        app.Find(Role.ListItem, "n0").Click();
        app.PressKey(Key.End, KeyModifiers.Shift);
        app.Turn();
        var range = server.Calls.Single(static call => call.Request.Count > 10);
        string[] old = [.. server.Names];
        server.Names = [.. old.Take(20)];
        server.Calls.Find(static call => call.IsWaiting && call.Request.Count == 10)!.Answer(app, new Page<string>([], 20));
        range.Answer(app, new Page<string>(old, 100));
        server.AnswerAll(app);
        Assert.IsTrue(list.Selection.Contains("n19"));
        Assert.HasCount(20, list.Selection.Keys);
    }

    [TestMethod]
    public void ARowThatIsAskedForAgain_ShowsIt()
    {
        var server = PageServer.Create(100);
        var items = new PagedItems<string>(server.Ask()) { PageSize = 5 };
        var list = CreateList(items);
        using var app = Show(list);
        app.Turn();
        server.Get(0).Answer(app);
        server.Get(5).Fail(app, "The server is asleep.");
        app.Turn();
        Assert.IsTrue(((WaitingRow)list.Rows.Find(5)!).HasFailed);
        app.Run(items.Retry);
        app.Turn();
        Assert.IsTrue(items.IsLoading);
        Assert.IsFalse(((WaitingRow)list.Rows.Find(5)!).HasFailed);
    }

    [TestMethod]
    public void TheError_IsTheOneOfWhatCanBeSeen()
    {
        var server = PageServer.Create(100);
        var items = new PagedItems<string>(server.Ask()) { PageSize = 10 };
        var list = CreateList(items);
        using var app = Show(list);
        server.AnswerAll(app);
        app.Run(items.Reload);
        app.Turn();
        server.Get(0).Fail(app, "The server is asleep.");
        app.Turn();
        Assert.IsNotNull(items.Error);
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 24 * 50));
        app.Turn();
        server.AnswerAll(app);
        Assert.IsNull(items.Error);
    }

    [TestMethod]
    public void AFullLogThatDoesNotFollow_HasNewLines()
    {
        var view = new LogView(new LogDocument()) { Name = "Log", IsFollowing = false };
        using var app = Show(view);
        LogViewTests.AddLines(view.Document, 100);
        app.Advance(s_frame);
        app.Advance(s_frame);
        Assert.IsTrue(view.NewLineCount is > 50 and < 100, $"{view.NewLineCount}");
        Assert.IsTrue(view.MorePart.IsVisible);
    }

    [TestMethod]
    public void Down_GoesToTheResultsOfWhatIsWritten()
    {
        var results = new ListView<string, string>(new BindableList<string>(["a"]), static s => s) { ItemContent = static (s, _) => new TextBlock(() => s.Value) };
        var box = new SearchBox { Name = "Search", Results = results };
        using var app = Show(new VStack(box, results));
        app.Run(() => box.Focus());
        app.Type("abc");
        app.PressKey(Key.Down);
        Assert.IsTrue(results.IsFocused);
        Assert.AreEqual("abc", box.Term);
    }

    [TestMethod]
    public void ASearchBoxThatHasGone_IsNotKeptByItsTimer()
    {
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 240 });
        app.ExpectCollected(Use(app));

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference Use(TestApplication app)
        {
            app.Run(() => app.Window.Content = new SearchBox { Name = "Search", Delay = TimeSpan.FromHours(1) });
            app.Run(() => app.Window.Content!.Focus());
            app.Type("a");
            var gone = new WeakReference(app.Window.Content);
            app.Run(() => app.Window.Content = null);
            app.Turn();
            return gone;
        }
    }

    private static DataGrid<GridItem, string> CreateWithTwoFields(BindableList<GridItem> items, Action<GridItem, string> write)
        => new(items, static item => item.Name)
        {
            Columns =
            {
                new TextColumn<GridItem>("Name", static item => item.Name) { Write = write },
                new TextColumn<GridItem>("State", static item => item.State) { Write = (item, value) => items[items.IndexOf(item)] = item with { State = value } },
            },
        };

    private static ListView<string, string> CreateList(PagedItems<string> items) => new(items, static s => s) { ItemContent = static (s, _) => new TextBlock(() => s.Value), RowHeight = 24 };

    private static TestApplication Show(Visual content, double width = 300, TestThreads threads = TestThreads.One)
        => new(() => new Window("Test") { Width = width, Height = 240, Content = content }, new TestOptions { Threads = threads, KeyboardStyle = KeyboardStyle.Windows, Culture = CultureInfo.InvariantCulture });
}
