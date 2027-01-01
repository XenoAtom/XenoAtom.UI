// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Tests.CellEditingTests;

namespace XenoAtom.UI.Tests;

/// <summary>A <see cref="CellGrid"/> whose cells come late.</summary>
[TestClass]
public sealed class CellLoadingTests
{
    /// <summary>A server that answers when the test says so.</summary>
    internal sealed class CellServer
    {
        public List<Call> Calls { get; } = [];

        public Call[] Waiting => [.. Calls.Where(static call => call.IsWaiting)];

        /// <summary>Gets or sets whether each answer is there at once.</summary>
        public bool IsFast { get; set; }

        public Task<IReadOnlyList<string>> Load(CellRange range, CancellationToken token)
        {
            var call = new Call(range, token);
            Calls.Add(call);
            token.Register(call.Cancel);
            if (IsFast)
            {
                call.Answer();
            }

            return call.Task;
        }

        public void AnswerAll(TestApplication app)
        {
            for (var i = 0; i < 200; i++)
            {
                app.Turn();
                if (Waiting is not [var call, ..])
                {
                    return;
                }

                app.Run(call.Answer);
            }

            Assert.Fail("The grid asks again and again.");
        }

        internal sealed class Call(CellRange range, CancellationToken token)
        {
            private readonly TaskCompletionSource<IReadOnlyList<string>> _answer = new();

            public CellRange Range => range;

            public bool IsCanceled => token.IsCancellationRequested;

            public bool IsWaiting => !_answer.Task.IsCompleted;

            public Task<IReadOnlyList<string>> Task => _answer.Task;

            public void Answer() => _answer.TrySetResult([.. from row in Enumerable.Range(range.Row, range.RowCount) from column in Enumerable.Range(range.Column, range.ColumnCount) select GetValue(new CellPosition(row, column))]);

            public void Answer(params string[] values) => _answer.TrySetResult(values);

            public void Fail(string message) => _answer.TrySetException(new IOException(message));

            public void Cancel() => _answer.TrySetCanceled(token);
        }
    }

    /// <summary>A sheet of a server. The third column is empty.</summary>
    internal sealed class Remote : CellSource
    {
        public Remote(CellServer server, int rows, int columns, int keptPages = 256) : base(new CellAxis(rows, 24), new CellAxis(columns, 88))
            => Pages = new CellPages<string>(Rows, Columns, server.Load) { PageRows = 20, PageColumns = 5, KeptPages = keptPages };

        public CellPages<string> Pages { get; }

        public List<CellRange> Asked { get; } = [];

        public override bool IsLoaded(CellPosition cell) => Pages.IsLoaded(cell);

        public override ValueTask LoadAsync(CellRange range, CancellationToken cancellationToken)
        {
            Asked.Add(range);
            return Pages.LoadAsync(range, cancellationToken);
        }

        public override string GetText(CellPosition cell) => Pages.TryGet(cell, out var value) ? value : throw new InvalidOperationException($"Nobody may ask for {cell}. It is not here.");

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell));

        public override bool CanWrite(CellPosition cell) => true;

        public override string? SetText(CellPosition cell, string text) => Pages.TrySet(cell, text) ? null : throw new InvalidOperationException($"Nobody may write into {cell}.");
    }

    private static string GetValue(CellPosition cell) => cell.Column == 2 ? "" : $"{cell.Row}/{cell.Column}";

    private static (CellServer Server, Remote Source, CellGrid Grid) Create(int rows = 100_000, int columns = 1000, int keptPages = 256)
    {
        var server = new CellServer();
        var source = new Remote(server, rows, columns, keptPages);
        return (server, source, new CellGrid(source));
    }

    private static void ScrollTo(TestApplication app, CellGrid grid, int row, int column = 0)
    {
        app.Run(() => grid.ScrollTo(new CellRange(row, column, 1, 1)));
        app.Turn();
    }

    private static bool IsAllThere(CellGrid grid) => grid.VisibleRanges.All(range => grid.Source.FindMissing(range.Clamp(grid.Source.Rows, grid.Source.Columns)) is null);

    // ---- What is near the view comes

    [TestMethod]
    [DataRow(TestThreads.One)]
    [DataRow(TestThreads.Two)]
    public void TheCellsNearTheView_ComeWithOneRequest(TestThreads threads)
    {
        var (server, source, grid) = Create();
        using var app = TestApplication.Show(grid, new TestOptions { Threads = threads });
        app.Turn();
        Assert.IsTrue(grid.IsLoading);
        Assert.IsLessThanOrEqualTo(3, source.Asked.Count, string.Join("; ", source.Asked));
        Assert.AreEqual(default, source.Asked[0].Start);
        server.AnswerAll(app);
        Assert.IsFalse(grid.IsLoading);
        Assert.IsNull(grid.LoadError);
        Assert.IsTrue(IsAllThere(grid));
        Assert.IsTrue(source.Asked.TrueForAll(static range => range.RowEnd < 300), "Nobody needs what is far away.");
    }

    [TestMethod]
    public void WhatIsScrolledAway_IsCanceled()
    {
        var (server, _, grid) = Create();
        using var app = TestApplication.Show(grid);
        server.AnswerAll(app);
        ScrollTo(app, grid, 20_000);
        var calls = server.Waiting;
        Assert.IsNotEmpty(calls);
        ScrollTo(app, grid, 60_000);
        Assert.IsTrue(Array.TrueForAll(calls, static call => call.IsCanceled));
        Assert.IsTrue(grid.IsLoading);
        server.AnswerAll(app);
        Assert.IsTrue(IsAllThere(grid));
        Assert.IsFalse(grid.IsLoading);
    }

    [TestMethod]
    public void AGridThatLeavesItsWindow_AsksForNothingMore_AndAsksAgainWhenItIsBack()
    {
        var (server, _, grid) = Create();
        using var app = TestApplication.Show(grid);
        app.Turn();
        var calls = server.Waiting;
        Assert.IsNotEmpty(calls);
        app.Run(() => app.Window.Content = new TextBlock("Nothing"));
        app.Turn();
        Assert.IsTrue(Array.TrueForAll(calls, static call => call.IsCanceled));
        Assert.IsFalse(grid.IsLoading);
        app.Run(() => app.Window.Content = grid);
        server.AnswerAll(app);
        Assert.IsTrue(IsAllThere(grid));
    }

    [TestMethod]
    public void HiddenRows_AreNotAsked()
    {
        var (server, source, grid) = Create();
        source.Rows.Hide(3, 90_000);
        using var app = TestApplication.Show(grid);
        server.AnswerAll(app);
        Assert.IsTrue(server.Calls.TrueForAll(static call => call.Range.RowEnd <= 20 || call.Range.Row >= 90_000), string.Join("; ", source.Asked));
        Assert.IsTrue(source.IsLoaded(new CellPosition(90_003, 0)));
    }

    [TestMethod]
    public void TitlesCanComeLate()
    {
        var (server, titles) = (new CellServer { IsFast = true }, new CellServer());
        var source = new Remote(server, 1000, 50);
        var names = new Titles(titles, source.Columns);
        var grid = new CellGrid(source) { ColumnTitles = names };
        using var app = TestApplication.Show(grid);
        app.Turn();
        Assert.IsTrue(grid.IsLoading);
        titles.AnswerAll(app);
        Assert.IsFalse(grid.IsLoading);
        Assert.IsTrue(names.IsLoaded(default));
    }

    private sealed class Titles : CellSource
    {
        private readonly CellPages<string> _pages;

        public Titles(CellServer server, CellAxis columns) : base(new CellAxis(1, 24), columns) => _pages = new CellPages<string>(Rows, Columns, server.Load);

        public override bool IsLoaded(CellPosition cell) => _pages.IsLoaded(cell);

        public override ValueTask LoadAsync(CellRange range, CancellationToken cancellationToken) => _pages.LoadAsync(range, cancellationToken);

        public override string GetText(CellPosition cell) => _pages.TryGet(cell, out var value) ? value : "";

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell));
    }

    /// <summary>A source that gets its cells by itself, and one that never has them.</summary>
    private sealed class Pushed : CellSource
    {
        public Pushed() : base(new CellAxis(50, 24), new CellAxis(5, 88))
        {
        }

        public HashSet<CellPosition> Known { get; } = [];

        public int Asked { get; private set; }

        public override bool IsLoaded(CellPosition cell) => Known.Contains(cell);

        public override ValueTask LoadAsync(CellRange range, CancellationToken cancellationToken)
        {
            Asked++;
            return default;
        }

        public override string GetText(CellPosition cell) => "x";

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell));
    }

    [TestMethod]
    public void ASourceThatStillHasNoCells_IsNotAskedAgain_UntilItNamesThem()
    {
        var source = new Pushed();
        var grid = new CellGrid(source);
        using var app = TestApplication.Show(grid);
        app.Turn();
        var asked = source.Asked;
        Assert.IsInRange(1, 3, asked);
        Assert.IsFalse(grid.IsLoading, "Nobody is asked any more.");
        app.Advance(TimeSpan.FromSeconds(5));
        app.Turn();
        Assert.AreEqual(asked, source.Asked);
        app.Run(() =>
        {
            source.Known.Add(new CellPosition(0, 0));
            source.Invalidate(new CellPosition(0, 0));
        });
        app.Turn();
        Assert.IsInRange(asked + 1, asked + 3, source.Asked);
        Assert.AreEqual("x", app.Find(Role.Grid).GetCellText(0, 0));
        Assert.IsNull(app.Find(Role.Grid).GetCellText(0, 1));
    }

    // ---- What goes wrong

    [TestMethod]
    public void WhatCannotBeLoaded_SaysSo_AndAPressAsksAgain()
    {
        var (server, _, grid) = Create(rows: 30, columns: 4);
        using var app = TestApplication.Show(grid);
        app.Turn();
        FailAll();
        Assert.IsInstanceOfType<IOException>(grid.LoadError);
        Assert.AreEqual("The server sleeps.", grid.LoadError.Message);
        Assert.IsFalse(grid.IsLoading);
        var count = server.Calls.Count;
        app.Advance(TimeSpan.FromSeconds(5));
        app.Turn();
        Assert.AreEqual(count, server.Calls.Count, "Nobody asks by itself again.");

        Click(app, At(grid, 1, 1));
        app.Turn();
        Assert.AreEqual(new CellPosition(1, 1), grid.Selection.Active);
        Assert.IsGreaterThan(count, server.Calls.Count);
        Assert.IsTrue(grid.IsLoading);
        Assert.IsNull(grid.LoadError);
        server.AnswerAll(app);
        Assert.AreEqual("1/1", app.Find(Role.Cell).Value);

        void FailAll()
        {
            while (server.Waiting is [var call, ..])
            {
                app.Run(() => call.Fail("The server sleeps."));
                app.Turn();
            }
        }
    }

    [TestMethod]
    public void Enter_AsksAgain_ForACellThatCouldNotBeLoaded()
    {
        var (server, _, grid) = Create(rows: 10, columns: 4);
        using var app = Start(grid);
        app.Turn();
        app.Run(() => server.Waiting[0].Fail("No."));
        app.Turn();
        Assert.IsNotNull(grid.LoadError);
        app.PressKey(Key.Enter);
        server.AnswerAll(app);
        Assert.IsNull(grid.LoadError);
        Assert.IsTrue(IsAllThere(grid));
        Assert.IsNull(grid.Editor);
    }

    [TestMethod]
    public void AnAnswerWithAnotherNumberOfValues_IsAnError()
    {
        var (server, _, grid) = Create(rows: 10, columns: 4);
        using var app = TestApplication.Show(grid);
        app.Turn();
        app.Run(() => server.Waiting[0].Answer("one"));
        app.Turn();
        Assert.Contains("There should be 40.", grid.LoadError!.Message);
    }

    // ---- Nobody knows what is in them

    [TestMethod]
    public void AReader_HearsThatACellIsOnItsWay_AndThenWhatIsInIt()
    {
        var (server, _, grid) = Create(rows: 30, columns: 4);
        using var app = Start(grid, row: 1, column: 1);
        app.Turn();
        var cell = app.Find(Role.Cell);
        Assert.AreEqual("Loading", cell.Value);
        Assert.AreNotEqual(SemanticStates.None, cell.States & SemanticStates.Busy);
        Assert.ThrowsExactly<TestFailedException>(() => cell.Fill("x"));
        server.AnswerAll(app);
        cell = app.Find(Role.Cell);
        Assert.AreEqual("1/1", cell.Value);
        Assert.AreEqual(SemanticStates.None, cell.States & SemanticStates.Busy);
        cell.Fill("x");
        Assert.AreEqual("x", app.Find(Role.Cell).Value);
    }

    [TestMethod]
    public void NobodyWrites_WhereNobodyKnowsWhatIsThere()
    {
        var (server, source, grid) = Create(rows: 2000, columns: 4);
        var refused = new List<string>();
        grid.Refused += (_, e) => refused.Add(e.Message);
        using var app = Start(grid);
        Assert.ThrowsExactly<TestFailedException>(() => app.Type("x"));
        app.PressKey(Key.F2);
        app.PressKey(Key.Delete);
        Assert.IsNull(grid.Editor);
        server.AnswerAll(app);

        // The rows from 1000 on are not here.
        app.Run(() => Assert.IsFalse(grid.MoveTo(new CellPosition(1000, 0), copies: true)));
        app.Run(() => Assert.IsFalse(grid.Fill(new CellRange(0, 0, 1000, 1))));
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 1000, 1)));
        app.Run(() => Assert.IsFalse(grid.Clear()));
        app.Run(() => grid.Selection.Set(new CellRange(1000, 0, 1, 1)));
        app.Run(() => Assert.IsFalse(grid.MoveTo(default, copies: true)));
        app.Run(() => Assert.IsFalse(grid.Fill(new CellRange(1000, 0, 2, 1))));
        Assert.AreSequenceEqual(Enumerable.Repeat("These cells are not loaded yet.", 5), refused);
        Assert.AreEqual("0/0", source.GetText(default));
    }

    [TestMethod]
    public void CtrlAndAnArrow_StopWhereNobodyKnowsWhatComes()
    {
        var (server, source, grid) = Create(rows: 2000, columns: 4);
        using var app = Start(grid);
        server.AnswerAll(app);
        var end = Enumerable.Range(0, 2000).First(row => !source.IsLoaded(new CellPosition(row, 0)));
        app.PressKey(Key.Down, KeyModifiers.Control);
        Assert.IsInRange(end - 1, end, grid.Selection.Active!.Value.Row);
    }

    [TestMethod]
    public void WhatSomebodyWrites_IsInThePage()
    {
        var (server, source, grid) = Create(rows: 30, columns: 4);
        using var app = Start(grid);
        server.AnswerAll(app);
        app.Type("new");
        app.PressKey(Key.Enter);
        Assert.AreEqual("new", source.GetText(default));
    }

    // ---- Copying

    [TestMethod]
    public void ACopy_WaitsForTheCellsThatAreNotHere()
    {
        var (server, source, grid) = Create(rows: 100_000, columns: 4);
        using var app = Start(grid);
        server.AnswerAll(app);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 50_000, 2)));
        app.Run(() => source.Rows.Hide(10, 100));
        app.PressKey(Key.C, KeyModifiers.Control);
        server.IsFast = true;
        server.AnswerAll(app);
        app.WaitUntil(() => app.System.Clipboard.Text is not null);
        var lines = app.System.Clipboard.Text!.Split('\n');
        Assert.HasCount(49_900, lines);
        Assert.AreEqual("0/0\t0/1", lines[0]);
        Assert.AreEqual("110/0\t110/1", lines[10]);
        Assert.AreEqual("49999/0\t49999/1", lines[^1]);
    }

    [TestMethod]
    public void ACopy_EndsWhenRowsComeInTheMeantime_AndFailsWithTheServer()
    {
        var (server, source, grid) = Create(rows: 1000, columns: 4);
        using var app = Start(grid);
        server.AnswerAll(app);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 1000, 1)));
        Task<bool>? copy = null;
        app.Run(() => copy = grid.CopyAsync());
        app.Turn();
        app.Run(() =>
        {
            source.Rows.Insert(0, 20);
            source.Pages.Clear();
            source.Invalidate();
        });
        server.AnswerAll(app);
        app.WaitUntil(() => copy!.IsCompleted);
        Assert.IsFalse(copy!.Result);
        Assert.IsNull(app.System.Clipboard.Text);

        app.Run(source.Pages.Clear);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 1000, 1)));
        app.Run(() => copy = grid.CopyAsync());
        app.Turn();
        while (server.Waiting is [var call, ..])
        {
            app.Run(() => call.Fail("It is gone."));
            app.Turn();
        }

        app.WaitUntil(() => copy!.IsCompleted);
        Assert.IsInstanceOfType<IOException>(copy!.Exception!.InnerException);
    }

    [TestMethod]
    public void CellsThatAreNotHere_CannotBeCut()
    {
        var (server, _, grid) = Create(rows: 1000, columns: 4);
        var refused = new List<string>();
        grid.Refused += (_, e) => refused.Add(e.Message);
        using var app = Start(grid);
        server.AnswerAll(app);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 1000, 1)));
        app.PressKey(Key.X, KeyModifiers.Control);
        Assert.AreSequenceEqual(["These cells are not loaded yet."], refused);
        Assert.IsNull(app.System.Clipboard.Text);
    }

    // ---- The pages

    [TestMethod]
    public void OldPages_AreForgotten_AndComeAgain()
    {
        var (server, source, grid) = Create(keptPages: 40);
        server.IsFast = true;
        using var app = TestApplication.Show(grid);
        for (var row = 0; row < 40_000; row += 1000)
        {
            ScrollTo(app, grid, row);
            Assert.IsTrue(IsAllThere(grid), $"{row}");
        }

        Assert.IsFalse(source.IsLoaded(default));
        ScrollTo(app, grid, 0);
        Assert.IsTrue(IsAllThere(grid));
        Assert.IsTrue(source.IsLoaded(default));
    }

    [TestMethod]
    public void TwoWhoWait_ShareAPage_AndItIsCanceledWhenBothHaveLeft()
    {
        var server = new CellServer();
        var pages = new CellPages<string>(new CellAxis(100, 24), new CellAxis(10, 88), server.Load) { PageRows = 20, PageColumns = 5 };
        using var app = TestApplication.Show(new TextBlock("Pages"));
        using var first = new CancellationTokenSource();
        using var second = new CancellationTokenSource();
        Task? a = null, b = null;
        app.Run(() => a = pages.LoadAsync(new CellRange(0, 0, 5, 5), first.Token).AsTask());
        app.Run(() => b = pages.LoadAsync(new CellRange(3, 3, 1, 1), second.Token).AsTask());
        Assert.HasCount(1, server.Calls);
        app.Run(first.Cancel);
        app.WaitUntil(() => a!.IsCompleted);
        Assert.IsTrue(a!.IsCanceled);
        Assert.IsFalse(server.Calls[0].IsCanceled);
        app.Run(second.Cancel);
        app.WaitUntil(() => b!.IsCompleted);
        Assert.IsTrue(server.Calls[0].IsCanceled);

        app.Run(() => a = pages.LoadAsync(new CellRange(0, 0, 5, 5)).AsTask());
        Assert.HasCount(2, server.Calls);
        server.AnswerAll(app);
        app.WaitUntil(() => a!.IsCompleted);
        Assert.IsTrue(a!.IsCompletedSuccessfully);
        Assert.IsTrue(pages.IsLoaded(new CellPosition(19, 4)));
        Assert.IsFalse(pages.IsLoaded(new CellPosition(20, 0)));
        Assert.IsFalse(pages.IsLoaded(new CellPosition(-1, 0)));
        Assert.IsFalse(pages.TrySet(new CellPosition(20, 0), "x"));
    }

    [TestMethod]
    public void WhoWaitsWhileAllIsForgotten_GetsTheNewValues()
    {
        var server = new CellServer();
        var pages = new CellPages<string>(new CellAxis(100, 24), new CellAxis(10, 88), server.Load) { PageRows = 20, PageColumns = 5 };
        using var app = TestApplication.Show(new TextBlock("Pages"));
        Task? load = null;
        app.Run(() => load = pages.LoadAsync(new CellRange(0, 0, 1, 1)).AsTask());
        app.Run(pages.Clear);
        app.Turn();
        Assert.IsTrue(server.Calls[0].IsCanceled);
        Assert.IsFalse(load!.IsCompleted);
        server.AnswerAll(app);
        app.WaitUntil(() => load!.IsCompleted);
        Assert.IsTrue(load.IsCompletedSuccessfully);
        Assert.IsTrue(pages.IsLoaded(default));
        Assert.HasCount(2, server.Calls);
    }

    [TestMethod]
    public void MoreRowsAtTheEnd_MakeTheLastPageLarger()
    {
        var (server, source, grid) = Create(rows: 30, columns: 4);
        server.IsFast = true;
        using var app = TestApplication.Show(grid);
        app.Turn();
        Assert.IsTrue(source.IsLoaded(new CellPosition(29, 0)));
        app.Run(() => source.Rows.Insert(30, 5));
        app.Turn();
        ScrollTo(app, grid, 34);
        Assert.IsTrue(source.IsLoaded(new CellPosition(34, 0)));
        Assert.IsTrue(source.IsLoaded(new CellPosition(21, 0)));
    }

    // ---- All together

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void WhateverSomebodyDoes_InTheEndAllIsThere(int seed)
    {
        var random = new Random(seed);
        var (server, source, grid) = Create(rows: 5000, columns: 60, keptPages: 30);
        using var app = Start(grid);
        for (var i = 0; i < 120; i++)
        {
            switch (random.Next(8))
            {
                case 0 or 1 or 2:
                    ScrollTo(app, grid, random.Next(source.Rows.Count), random.Next(60));
                    break;
                case 3 when server.Waiting is { Length: > 0 } calls:
                    app.Run(calls[random.Next(calls.Length)].Answer);
                    break;
                case 4 when server.Waiting is { Length: > 0 } calls:
                    app.Run(() => calls[random.Next(calls.Length)].Fail("No."));
                    break;
                case 5:
                    app.Run(() =>
                    {
                        source.Rows.Insert(random.Next(source.Rows.Count), 3);
                        source.Pages.Clear();
                        source.Invalidate();
                    });
                    break;
                case 6:
                    app.Run(() => source.Rows.Hide(random.Next(source.Rows.Count - 50), 30));
                    break;
                default:
                    app.PressKey(random.Next(2) == 0 ? Key.PageDown : Key.Down, random.Next(3) == 0 ? KeyModifiers.Control : KeyModifiers.None);
                    break;
            }
        }

        server.AnswerAll(app);
        app.Run(source.Invalidate);
        server.AnswerAll(app);
        Assert.IsTrue(IsAllThere(grid));
        Assert.IsFalse(grid.IsLoading);
        Assert.IsNull(grid.LoadError);
    }

    [TestMethod]
    public void CellsThatComeLate_LookLikeTimbre()
        => StateSheet.Capture(static () => new HStack(CreateLate(fails: false), CreateLate(fails: true)) { Spacing = 12 }).Verify();

    private static CellGrid CreateLate(bool fails) => new(new Late(fails)) { Width = 300, Height = 180 };

    /// <summary>The first two rows are here. The others are on their way, or could not be loaded.</summary>
    private sealed class Late(bool fails) : CellSource(new CellAxis(6, 24), new CellAxis(3, 84))
    {
        public override bool IsLoaded(CellPosition cell) => cell.Row < 2;

        public override ValueTask LoadAsync(CellRange range, CancellationToken cancellationToken) => fails ? throw new IOException("No.") : default;

        public override string GetText(CellPosition cell) => GetValue(cell);

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell));
    }
}

/// <summary>What the frames of a <see cref="CellGrid"/> cost when its cells have come from a server.</summary>
[TestClass]
[DoNotParallelize]
public sealed class CellLoadingFrameTests
{
    [TestMethod]
    [DataRow(0, 3, DisplayName = "Up and down")]
    [DataRow(3, 0, DisplayName = "To the side")]
    public void ScrollingOverPagesThatAreHere_AllocatesNothing(int x, int y)
    {
        var server = new CellLoadingTests.CellServer { IsFast = true };
        var grid = new CellGrid(new CellLoadingTests.Remote(server, 100_000, 1000));
        using var app = new TestApplication(() => new Window("Test") { Width = 700, Height = 600, Content = grid }, new TestOptions { Threads = TestThreads.Two, Culture = CultureInfo.InvariantCulture });

        // Away from the corner, and with everything around it loaded before the counting begins.
        app.Run(() => grid.ScrollTo(new CellRange(2000, 200, 1, 1)));
        app.Turn();
        var step = 0;
        for (var i = 0; i < 160; i++)
        {
            Scroll();
            app.Turn();
        }

        var calls = server.Calls.Count;
        app.Allocations(Scroll);
        var bytes = app.AllocationsByThread(Scroll);
        Assert.AreEqual((0, 0), (bytes.UIThread, bytes.WindowThread));
        Assert.HasCount(calls, server.Calls, "All pages were here.");
        Assert.IsFalse(grid.IsLoading);

        void Scroll()
        {
            var sign = ++step % 40 < 20 ? 1 : -1;
            app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(300, 300), Scroll = new ScrollDelta(x * sign, y * sign) });
            app.FinishMotion();
        }
    }
}
