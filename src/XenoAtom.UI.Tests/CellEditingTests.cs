// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>How somebody writes in the cells of a <see cref="CellGrid"/>: with keys, an input method, the bar above it, and cells that a formula takes.</summary>
[TestClass]
public sealed class CellEditingTests
{
    /// <summary>A sheet of texts in which somebody can write. A cell in the column with the lock cannot be changed, and "wrong" is refused everywhere.</summary>
    internal sealed class Notes : CellSource
    {
        private readonly CellMerges _merges;

        public Notes(int rows, int columns) : base(new CellAxis(rows, 24), new CellAxis(columns, 88)) => _merges = new CellMerges(Rows, Columns);

        public Dictionary<CellPosition, string> Texts { get; } = [];

        public int? LockedColumn { get; set; }

        public Func<CellPosition, CellEditStart, string, CellEditor?>? Editor { get; set; }

        public List<CellChange> Changes { get; } = [];

        public override CellMerges Merges => _merges;

        public override CellRange? UsedRange
        {
            get
            {
                var filled = Texts.Where(static pair => pair.Value.Length > 0).Select(static pair => pair.Key).ToList();
                return filled.Count == 0 ? default(CellRange) : CellRange.FromEnds(0, 0, filled.Max(static cell => cell.Row) + 1, filled.Max(static cell => cell.Column) + 1);
            }
        }

        public string this[int row, int column]
        {
            get => GetText(new CellPosition(row, column));
            set
            {
                Texts[new CellPosition(row, column)] = value;
                Invalidate(new CellPosition(row, column));
            }
        }

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell));

        public override string GetText(CellPosition cell) => Texts.GetValueOrDefault(cell, "");

        public override bool CanWrite(CellPosition cell) => cell.Column != LockedColumn;

        public override CellEditor? CreateEditor(CellPosition cell, CellEditStart start)
            => Editor is null ? base.CreateEditor(cell, start) : Editor(cell, start, start.Text ?? GetText(cell));

        public override string? SetText(CellPosition cell, string text)
        {
            if (text == "wrong")
            {
                return "This is wrong.";
            }

            Texts[cell] = text;
            return null;
        }

        public override string? Write(CellChange change)
        {
            Changes.Add(change);
            return base.Write(change);
        }

        /// <summary>Writes a block: rows with a line break, and cells with a space. A point is an empty cell.</summary>
        public void Fill(int row, int column, string block)
        {
            var lines = block.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var cells = lines[i].Split(' ');
                for (var j = 0; j < cells.Length; j++)
                {
                    this[row + i, column + j] = cells[j] == "." ? "" : cells[j];
                }
            }
        }

        public string Read(int row, int column, int rows, int columns)
            => string.Join("\n", Enumerable.Range(row, rows).Select(i => string.Join(" ", Enumerable.Range(column, columns).Select(j => this[i, j] is { Length: > 0 } text ? text : "."))));
    }

    /// <summary>Takes cells behind =, ( and +, as a formula does.</summary>
    private sealed class FormulaEditor(string text) : CellTextEditor(text)
    {
        private (int Start, int Length)? _last;

        public override bool TakesCells => Text.StartsWith('=') && (_last is not null || Text[^1] is '=' or '(' or '+');

        public List<(CellSource Source, CellRange Range, bool IsNew)> Pointed { get; } = [];

        public override void PointAt(CellSource source, CellRange range, bool isNew)
        {
            Pointed.Add((source, range, isNew));
            var (start, length) = isNew || _last is null ? (Text.Length, 0) : _last.Value;
            var name = string.Create(CultureInfo.InvariantCulture, $"{(char)('A' + range.Column)}{range.Row + 1}");
            name += range.IsOneCell ? "" : string.Create(CultureInfo.InvariantCulture, $":{(char)('A' + range.ColumnEnd - 1)}{range.RowEnd}");
            Replace(start, length, name);
            _last = (start, name.Length);
        }
    }

    internal static TestApplication Show(Visual content, double width = 700, double height = 420, FlowDirection flow = FlowDirection.LeftToRight)
        => new(() => new Window("Test") { Width = width, Height = height, Content = content, FlowDirection = flow }, new TestOptions { Culture = CultureInfo.InvariantCulture });

    /// <summary>Shows a grid with the keyboard in the first cell.</summary>
    internal static TestApplication Start(CellGrid grid, int row = 0, int column = 0)
    {
        var app = Show(grid);
        app.Run(() =>
        {
            grid.Focus();
            grid.Selection.Set(new CellRange(row, column, 1, 1));
        });
        return app;
    }

    internal static PointF64 At(CellGrid grid, int row, int column)
    {
        var bounds = grid.GetBounds(new CellRange(row, column, 1, 1)) ?? throw new AssertFailedException($"Nobody sees the cell {row}:{column}.");
        var origin = grid.GetPositionInWindow();
        return new PointF64(origin.X + ((bounds.Left + bounds.Right) / 2), origin.Y + ((bounds.Top + bounds.Bottom) / 2));
    }

    internal static void Click(TestApplication app, PointF64 place, int count = 1)
    {
        app.MovePointer(place);
        for (var i = 0; i < count; i++)
        {
            app.PointerDown();
            app.PointerUp();
        }

        app.Advance(TimeSpan.FromSeconds(1));
    }

    private static void Compose(TestApplication app, string text) => app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = text, Caret = text.Length });

    private static void Commit(TestApplication app, string text) => app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = text, Caret = text.Length });

    private static string GetShown(CellGrid grid) => DocumentEditorTests.GetShownText(((CellTextEditor)grid.Editor!).Field);

    private static int Find(TestApplication app, string text) => app.FindAll<TextBlock>().Count(node => node.Visual.Text == text);

    private static void IsAt(CellGrid grid, int row, int column) => Assert.AreEqual(new CellPosition(row, column), grid.Selection.Active);

    [TestMethod]
    public void KeepsItsContract_WithCellsToWriteIn() => ControlContract.Verify(static () =>
    {
        var notes = new Notes(100, 20);
        notes.Fill(0, 0, "Item January\nRent 950");
        return new CellGrid(notes) { Name = "Sheet", History = new CellHistory() };
    }, new ContractOptions { WritesTab = true });

    [TestMethod]
    public void EscAndThenTab_LeavesTheCells_AndTheArrowsStillWorkAfterEsc()
    {
        var notes = new Notes(20, 5);
        var (grid, next) = (new CellGrid(notes), new Button("Next"));
        using var app = Show(new VStack(grid, next));
        app.Run(() => grid.Focus());
        app.PressKey(Key.Tab);
        IsAt(grid, 0, 1);
        app.PressKey(Key.Escape);
        app.PressKey(Key.Down);
        IsAt(grid, 1, 1);
        app.PressKey(Key.Tab);
        IsAt(grid, 1, 2);
        app.PressKey(Key.Escape);
        app.PressKey(Key.Tab);
        Assert.IsTrue(next.IsFocused);

        // As in a form.
        app.Run(() =>
        {
            grid.AcceptsTab = false;
            grid.Focus();
        });
        app.Type("a");
        app.PressKey(Key.Tab);
        Assert.IsTrue(next.IsFocused);
        Assert.AreEqual("a", notes[1, 2]);
    }

    // ---- The text in work of an input method goes from the grid to the field

    [TestMethod]
    public void ATextInWork_BeginsInTheCell_AndGoesOnInTheField()
    {
        var notes = new Notes(20, 5) { [0, 0] = "old" };
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        Assert.IsNotNull(app.TextInput, "An input method can begin before there is a field.");
        var session = app.OnlyView().TextSession;
        Compose(app, "に");
        Assert.IsTrue(grid.IsEditing);
        Assert.IsFalse(grid.IsFocused);
        Assert.AreEqual(session, app.OnlyView().TextSession, "The system does not hear that another visual has the text.");
        Assert.AreEqual("に", GetShown(grid));
        Compose(app, "にほ");
        Compose(app, "にほん");
        Assert.AreEqual("にほん", GetShown(grid));
        Assert.AreEqual(session, app.OnlyView().TextSession);
        Assert.AreEqual("old", notes[0, 0], "Nothing is written yet.");
        Commit(app, "日本");
        Assert.AreEqual("日本", GetShown(grid));
        app.Type("!");
        app.PressKey(Key.Enter);
        Assert.AreEqual("日本!", notes[0, 0]);
        IsAt(grid, 1, 0);
        Assert.IsTrue(grid.IsFocused);

        // And the next one begins in the same way.
        Compose(app, "と");
        Commit(app, "東");
        app.PressKey(Key.Tab);
        Assert.AreEqual("東", notes[1, 0]);
        IsAt(grid, 1, 1);
    }

    [TestMethod]
    public void ATextInWork_ThatIsCanceled_KeepsTheValue()
    {
        var notes = new Notes(20, 5) { [0, 0] = "old" };
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        Compose(app, "に");
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Cancel });
        Assert.AreEqual("", GetShown(grid));
        app.PressKey(Key.Enter);
        Assert.AreEqual("old", notes[0, 0], "Nobody wanted to empty the cell.");

        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 1, 1)));
        Compose(app, "に");
        Compose(app, "");
        app.PressKey(Key.Escape);
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual("old", notes[0, 0]);
        Assert.IsTrue(grid.IsFocused);
    }

    [TestMethod]
    public void AResult_ThatComesAfterTheEnd_IsForNobody()
    {
        var notes = new Notes(20, 5);
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        Compose(app, "に");
        var session = app.OnlyView().TextSession;
        app.Run(() =>
        {
            grid.EndEdit(keeps: false);
            app.Window.HandleText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "日" }, session);
        });
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual(0, notes.Texts.Count);
    }

    [TestMethod]
    public void TheListOfAnInputMethod_IsAtTheCell_BeforeAndAfterTheFirstLetter()
    {
        var notes = new Notes(200, 50);
        var grid = new CellGrid(notes);
        using var app = Start(grid, row: 5, column: 2);
        var before = app.TextInput!.Value.Area;
        var cell = grid.GetBounds(new CellRange(5, 2, 1, 1))!.Value;
        Assert.AreEqual(cell, before);
        Compose(app, "に");
        app.Advance(TimeSpan.FromSeconds(1));
        var after = app.TextInput!.Value.Area;
        Assert.IsTrue(after.Top >= cell.Top - 1 && after.Bottom <= cell.Bottom + 1 && after.Left >= cell.Left - 1, $"{after} is not at {cell}.");

        // The sheet can be scrolled while somebody writes. The field goes with its cell.
        app.Run(() => grid.ScrollPart.ScrollBy(0, 48, Motion.None));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(after.Top - 48, app.TextInput!.Value.Area.Top, 1);
        Commit(app, "日");
        app.PressKey(Key.Enter);
        Assert.AreEqual("日", notes[5, 2]);
    }

    [TestMethod]
    public void AKeyOfACommand_GoesToTheApp_AndNoFieldOpens()
    {
        var notes = new Notes(20, 5) { [0, 0] = "old" };
        var saved = 0;
        var grid = new CellGrid(notes);
        using var app = new TestApplication(() =>
        {
            var window = new Window("Test") { Width = 700, Height = 420, Content = grid };
            window.Commands.Add(new Command("Save", () => saved++) { Gesture = new KeyGesture(Key.S, KeyModifiers.Control) });
            return window;
        });
        app.Run(() => grid.Focus());
        app.PressKey(Key.S, KeyModifiers.Control);
        Assert.AreEqual((1, false), (saved, grid.IsEditing));
        app.Type("new");
        app.PressKey(Key.S, KeyModifiers.Control);
        Assert.AreEqual((2, true), (saved, grid.IsEditing), "The edit goes on. The command can end it.");
    }

    // ---- Keys

    [TestMethod]
    public void TypingStartsAnEdit_AndTheArrowsGoOn()
    {
        var notes = new Notes(20, 5) { [0, 0] = "old" };
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        app.Type("12");
        Assert.AreEqual("12", ((CellTextEditor)grid.Editor!).Text);
        Assert.AreEqual(new CellAddress(notes, new CellPosition(0, 0)), grid.EditedCell);
        app.PressKey(Key.Down);
        Assert.AreEqual("12", notes[0, 0]);
        IsAt(grid, 1, 0);
        app.Type("a");
        app.PressKey(Key.Right);
        IsAt(grid, 1, 1);
        Assert.AreEqual("a", notes[1, 0]);

        // With F2 the arrows are for the caret.
        app.PressKey(Key.Left);
        app.PressKey(Key.F2);
        app.Type("b");
        app.PressKey(Key.Left);
        app.PressKey(Key.Left);
        app.Type("-");
        Assert.AreEqual("-ab", ((CellTextEditor)grid.Editor!).Text);
        app.PressKey(Key.F2);
        app.PressKey(Key.Up);
        Assert.AreEqual("-ab", notes[1, 0]);
        IsAt(grid, 0, 0);
    }

    [TestMethod]
    public void EnterAndTab_GoOnAsInASheet()
    {
        var notes = new Notes(20, 5);
        var grid = new CellGrid(notes);
        using var app = Start(grid, column: 1);
        foreach (var text in (string[])["a", "b", "c"])
        {
            app.Type(text);
            app.PressKey(Key.Tab);
        }

        IsAt(grid, 0, 4);
        app.PressKey(Key.Left);
        app.PressKey(Key.Right);
        app.Type("d");
        app.PressKey(Key.Enter);
        IsAt(grid, 1, 4);

        // After a row with Tab, Enter goes below its first cell.
        app.Run(() => grid.Selection.Set(new CellRange(2, 1, 1, 1)));
        app.Type("e");
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        app.Type("f");
        app.PressKey(Key.Enter);
        IsAt(grid, 3, 1);
        app.PressKey(Key.Enter, KeyModifiers.Shift);
        IsAt(grid, 2, 1);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        IsAt(grid, 2, 0);
        Assert.AreEqual(". a b c d\n. . . . .\n. e . f .", notes.Read(0, 0, 3, 5));
    }

    [TestMethod]
    public void AtTheEndOfARow_TabLeavesTheGrid()
    {
        var notes = new Notes(20, 3);
        var (grid, next) = (new CellGrid(notes), new Button("Next"));
        using var app = Show(new VStack(grid, next));
        app.Run(() =>
        {
            grid.Focus();
            grid.Selection.Set(new CellRange(0, 2, 1, 1));
        });
        app.PressKey(Key.Tab);
        Assert.IsTrue(next.IsFocused);
    }

    [TestMethod]
    public void InARange_EnterAndTabStayInIt()
    {
        var notes = new Notes(20, 5);
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        app.Run(() => grid.Selection.Set(new CellRange(1, 1, 2, 2)));
        foreach (var text in (string[])["a", "b", "c", "d", "e"])
        {
            app.Type(text);
            app.PressKey(Key.Tab);
        }

        Assert.AreEqual("e b\nc d", notes.Read(1, 1, 2, 2));
        CollectionAssert.AreEqual(new[] { new CellRange(1, 1, 2, 2) }, grid.Selection.Ranges.ToArray());
        app.PressKey(Key.Enter);
        app.PressKey(Key.Enter);
        IsAt(grid, 1, 1);
        app.PressKey(Key.Enter, KeyModifiers.Shift);
        IsAt(grid, 2, 2);

        // A hidden column and a second range.
        app.Run(() =>
        {
            notes.Columns.Hide(1, 1);
            grid.Selection.Add(new CellRange(5, 0, 1, 1));
        });
        IsAt(grid, 5, 0);
        app.PressKey(Key.Tab);
        IsAt(grid, 1, 2);
        app.PressKey(Key.Tab);
        IsAt(grid, 2, 2);
        app.PressKey(Key.Tab);
        IsAt(grid, 5, 0);
    }

    [TestMethod]
    public void CtrlEnter_WritesIntoAllSelectedCells_AsOneChange()
    {
        var notes = new Notes(20, 5);
        var grid = new CellGrid(notes) { History = new CellHistory() };
        using var app = Start(grid);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 2, 2)));
        app.Run(() => grid.Selection.Add(new CellRange(4, 4, 1, 1)));
        app.Type("x");
        app.PressKey(Key.Enter, KeyModifiers.Control);
        Assert.AreEqual("x x\nx x", notes.Read(0, 0, 2, 2));
        Assert.AreEqual("x", notes[4, 4]);
        Assert.AreEqual(1, notes.Changes.Count);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(". .\n. .", notes.Read(0, 0, 2, 2));
    }

    [TestMethod]
    public void AltEnter_BeginsANewLine_AndTheFieldGrowsOverOtherCells()
    {
        var notes = new Notes(20, 5);
        var grid = new CellGrid(notes);
        using var app = Start(grid, row: 1, column: 1);
        app.Type("one");
        app.Advance(TimeSpan.FromSeconds(1));
        var field = ((CellTextEditor)grid.Editor!).Field;
        var cell = grid.GetBounds(new CellRange(1, 1, 1, 1))!.Value;
        Assert.AreEqual(cell, GetPlace(grid, field), "It has the place of the cell.");
        app.PressKey(Key.Enter, KeyModifiers.Alt);
        app.Type("a line that needs the room of some cells");
        app.Advance(TimeSpan.FromSeconds(1));
        var grown = GetPlace(grid, field);
        Assert.AreEqual(cell.TopLeft, grown.TopLeft);
        Assert.IsTrue(grown.Width > 2 * cell.Width && grown.Height > cell.Height * 1.4, $"{grown}");
        app.PressKey(Key.Enter);
        Assert.AreEqual("one\na line that needs the room of some cells", notes[1, 1]);
    }

    private static RectF64 GetPlace(CellGrid grid, Visual visual)
    {
        var (origin, place) = (grid.GetPositionInWindow(), visual.GetPositionInWindow());
        return RectF64.FromSize(place.X - origin.X, place.Y - origin.Y, visual.Bounds.Width, visual.Bounds.Height);
    }

    [TestMethod]
    public void DeleteAndBackspace_EmptyCells()
    {
        var notes = new Notes(20, 5);
        notes.Fill(0, 0, "a b\nc d");
        var grid = new CellGrid(notes) { History = new CellHistory() };
        using var app = Start(grid);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 2, 1)));
        app.PressKey(Key.Delete);
        Assert.AreEqual(". b\n. d", notes.Read(0, 0, 2, 2));
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("a b\nc d", notes.Read(0, 0, 2, 2));
        app.Run(() => grid.Selection.Set(new CellRange(1, 1, 1, 1)));
        app.PressKey(Key.Backspace);
        Assert.AreEqual("", ((CellTextEditor)grid.Editor!).Text);
        app.PressKey(Key.Enter);
        Assert.AreEqual("a b\nc .", notes.Read(0, 0, 2, 2));
    }

    [TestMethod]
    public void ACellThatIsLocked_StaysAsItIs()
    {
        var notes = new Notes(20, 5) { [0, 1] = "old", LockedColumn = 1 };
        var grid = new CellGrid(notes);
        using var app = Start(grid, column: 1);
        Assert.IsNull(app.TextInput);
        app.PressKey(Key.F2);
        app.PressKey(Key.Delete);
        app.PressKey(Key.Backspace);
        Assert.IsFalse(grid.IsEditing);
        app.Run(() => Assert.IsFalse(grid.BeginEdit()));
        Assert.AreEqual("old", notes[0, 1]);

        // In a range that has one, nothing is done, and somebody hears why.
        var refused = new List<string>();
        grid.Refused += (_, e) => refused.Add(e.Message);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 1, 3)));
        app.Run(() => notes[0, 0] = "first");
        app.PressKey(Key.Delete);
        Assert.AreEqual("first old", notes.Read(0, 0, 1, 2));
        Assert.AreEqual("B1 cannot be changed.", refused.Single());
        Assert.AreEqual(1, Find(app, "B1 cannot be changed."));
        app.Advance(TimeSpan.FromSeconds(6));
        Assert.AreEqual(0, Find(app, "B1 cannot be changed."));
    }

    [TestMethod]
    public void AValueThatIsRefused_KeepsTheFieldOpen()
    {
        var notes = new Notes(20, 5) { [0, 0] = "old" };
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        app.Type("wrong");
        app.PressKey(Key.Enter);
        Assert.IsTrue(grid.IsEditing);
        Assert.AreEqual("old", notes[0, 0]);
        Assert.AreEqual(1, Find(app, "This is wrong."));

        // Another cell does not get the keys before this one is right.
        Click(app, At(grid, 4, 2));
        Assert.IsTrue(grid.IsEditing);
        IsAt(grid, 0, 0);
        app.Type("!");
        app.PressKey(Key.Enter);
        Assert.AreEqual("wrong!", notes[0, 0]);
    }

    // ---- The hand, and who leaves

    [TestMethod]
    public void ADoubleClick_OpensACell_AndAPressElsewhereWritesIt()
    {
        var notes = new Notes(20, 5) { [2, 1] = "abc" };
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        Click(app, At(grid, 2, 1), count: 2);
        Assert.IsTrue(grid.IsEditing);
        app.PressKey(Key.End);
        app.Type("d");
        Click(app, At(grid, 4, 3));
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual("abcd", notes[2, 1]);
        IsAt(grid, 4, 3);
        Assert.IsTrue(grid.IsFocused);
    }

    [TestMethod]
    public void AFinger_ScrollsCellsToWriteIn_AndOpensOneWithTheSecondTap()
    {
        var notes = new Notes(200, 20);
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        var start = At(grid, 8, 2);
        Touch(InputEventKind.PointerPressed, start);
        for (var i = 1; i <= 10; i++)
        {
            Touch(InputEventKind.PointerMoved, start - new SizeF64(0, 12 * i));
        }

        Touch(InputEventKind.PointerReleased, start - new SizeF64(0, 120));
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.IsGreaterThan(40, grid.ScrollPart.Offset.Y);
        IsAt(grid, 0, 0);
        start = At(grid, 12, 2);
        for (var i = 0; i < 2; i++)
        {
            Assert.IsFalse(grid.IsEditing);
            Touch(InputEventKind.PointerPressed, start);
            Touch(InputEventKind.PointerReleased, start);
        }

        Assert.AreEqual(new CellPosition(12, 2), grid.EditedCell?.Cell);

        void Touch(InputEventKind kind, PointF64 place) => app.Send(new InputEvent
        {
            Kind = kind,
            Position = place,
            PointerKind = PointerKind.Touch,
            PointerId = 7,
            Button = kind == InputEventKind.PointerMoved ? default : PointerButton.Left,
            HeldButtons = kind == InputEventKind.PointerReleased ? default : PointerButtons.Left,
        });
    }

    [TestMethod]
    public void WhoGoesToAnotherControl_HasWritten()
    {
        var notes = new Notes(20, 5);
        var (grid, other, part) = (new CellGrid(notes), new TextBox(), new TextBox());
        grid.EditParts.Add(part);
        using var app = Show(new VStack(other, part, grid));
        app.Run(() => grid.Focus());
        app.Type("a");
        app.Run(() => part.Focus());
        Assert.IsTrue(grid.IsEditing, "This control belongs to the edit.");
        app.Run(() => other.Focus());
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual("a", notes[0, 0]);
        Assert.IsTrue(other.IsFocused);
    }

    [TestMethod]
    public void AGridThatLeavesTheWindow_EndsTheEdit()
    {
        var notes = new Notes(20, 5);
        var grid = new CellGrid(notes);
        using var app = Show(grid);
        app.Run(() => grid.Focus());
        app.Type("a");
        app.Run(() => app.Window.Content = null);
        Assert.IsFalse(grid.IsEditing);
        app.Run(() => app.Window.Content = grid);
        app.Run(() => grid.Focus());
        app.Type("b");
        app.PressKey(Key.Enter);
        Assert.AreEqual("b", notes[0, 0]);
    }

    [TestMethod]
    public void RowsThatComeAboveTheCell_MoveTheEditWithIt()
    {
        var notes = new Notes(20, 5);
        var grid = new CellGrid(notes);
        using var app = Start(grid, row: 2);
        app.Type("a");
        app.Run(() => notes.Rows.Insert(0, 3));
        Assert.AreEqual(new CellPosition(5, 0), grid.EditedCell!.Value.Cell);
        app.PressKey(Key.Enter);
        Assert.AreEqual("a", notes[5, 0]);

        // And when its row goes, there is nothing to write.
        app.Type("b");
        app.Run(() => notes.Rows.Remove(grid.Selection.Active!.Value.Row, 1));
        app.PressKey(Key.Enter);
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual(1, notes.Changes.Count);
    }

    [TestMethod]
    [DataRow(false, 0)]
    [DataRow(true, 4000, DisplayName = "With a bar, which takes another text each time")]
    [DoNotParallelize]
    public void KeysInASheet_AllocateNothing(bool hasBar, int limit)
    {
        var notes = new Notes(1000, 50);
        for (var i = 0; i < 400; i++)
        {
            notes[i % 20, i / 20] = $"Note {i}";
        }

        var bar = new TextArea();
        var grid = new CellGrid(notes) { EditBar = hasBar ? bar : null, History = new CellHistory() };
        using var app = Show(new VStack(bar, grid));
        app.Run(() => grid.Focus());
        app.Run(() => grid.GoTo(new CellPosition(3, 3)));
        foreach (var (key, back) in new[] { (Key.Down, Key.Up), (Key.Right, Key.Left), (Key.Tab, Key.Left), (Key.Enter, Key.Up) })
        {
            Work();
            Assert.IsLessThanOrEqualTo(limit, app.Allocations(Work), key.ToString());

            void Work()
            {
                app.PressKey(key);
                app.PressKey(back);
            }
        }
    }

    // ---- A formula takes cells

    private static (Notes Notes, CellGrid Grid) CreateFormulas()
    {
        var notes = new Notes(50, 8) { Editor = static (_, _, text) => new FormulaEditor(text) };
        return (notes, new CellGrid(notes));
    }

    [TestMethod]
    public void AFormula_TakesCellsWithTheArrows()
    {
        var (notes, grid) = CreateFormulas();
        using var app = Start(grid, row: 4, column: 1);
        app.Type("=");
        app.PressKey(Key.Up);
        var editor = (FormulaEditor)grid.Editor!;
        Assert.AreEqual("=B4", editor.Text);
        app.PressKey(Key.Up);
        Assert.AreEqual("=B3", editor.Text);
        app.PressKey(Key.Up, KeyModifiers.Shift);
        Assert.AreEqual("=B2:B3", editor.Text);
        app.Type("+");
        app.PressKey(Key.Right);
        Assert.AreEqual("=B2:B3+C5", editor.Text, "It begins at the cell again.");
        IsAt(grid, 4, 1);
        app.PressKey(Key.Enter);
        Assert.AreEqual("=B2:B3+C5", notes[4, 1]);
    }

    [TestMethod]
    public void AFormula_TakesCellsWithTheHand_AlsoOfAnotherSheet()
    {
        var (notes, grid) = CreateFormulas();
        var other = new Notes(30, 8);
        using var app = Start(grid, row: 4, column: 1);
        app.Type("=");
        app.MovePointer(At(grid, 0, 0));
        app.PointerDown();
        app.MovePointer(At(grid, 2, 1));
        app.PointerUp();
        var editor = (FormulaEditor)grid.Editor!;
        Assert.AreEqual("=A1:B3", editor.Text);
        Assert.IsFalse(grid.IsFocused, "The keys go on with the text.");
        app.Type("+");
        app.Run(() => grid.Source = other);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(grid.IsEditing);
        Click(app, At(grid, 6, 3));
        Assert.AreEqual("=A1:B3+D7", editor.Text);
        Assert.AreSame(other, editor.Pointed[^1].Source);
        app.PressKey(Key.Enter);
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual("=A1:B3+D7", notes[4, 1]);
        Assert.AreEqual(0, other.Changes.Count);
    }

    // ---- The bar above the sheet

    [TestMethod]
    public void TheBar_ShowsTheActiveCell_AndWritesIt()
    {
        var notes = new Notes(20, 5) { [0, 0] = "first", [1, 0] = "second" };
        var bar = new TextArea { MinRows = 1, MaxRows = 3 };
        var grid = new CellGrid(notes) { EditBar = bar };
        using var app = Show(new VStack(bar, grid));
        app.Run(() => grid.Focus());
        Assert.AreEqual("first", DocumentEditorTests.GetShownText(bar));
        app.PressKey(Key.Down);
        Assert.AreEqual("second", DocumentEditorTests.GetShownText(bar));
        app.Run(() => notes[1, 0] = "other");
        Assert.AreEqual("other", DocumentEditorTests.GetShownText(bar));

        // Somebody writes in the cell, and the bar has the same text.
        app.PressKey(Key.F2);
        app.Type("!");
        Assert.AreEqual("other!", DocumentEditorTests.GetShownText(bar));

        // And the other way. The edit goes on.
        app.Run(() => bar.Focus());
        Assert.IsTrue(grid.IsEditing);
        app.PressKey(Key.Home);
        app.Type("an");
        Assert.AreEqual("another!", GetShown(grid));
        app.PressKey(Key.Enter);
        Assert.AreEqual("another!", notes[1, 0]);
        Assert.IsTrue(grid.IsFocused);
        IsAt(grid, 2, 0);
        Assert.AreEqual("", DocumentEditorTests.GetShownText(bar));

        // An edit that begins in the bar.
        app.PressKey(Key.Up);
        app.Run(() => bar.Focus());
        Assert.IsTrue(grid.IsEditing);
        app.PressKey(Key.End);
        app.Type("?");
        app.PressKey(Key.Escape);
        Assert.AreEqual("another!", notes[1, 0]);
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual("another!", DocumentEditorTests.GetShownText(bar));
    }

    [TestMethod]
    public void TheBar_OfALockedCell_OnlyShowsIt()
    {
        var notes = new Notes(20, 5) { [0, 1] = "old", LockedColumn = 1 };
        var bar = new TextArea { MinRows = 1, MaxRows = 3 };
        var grid = new CellGrid(notes) { EditBar = bar };
        using var app = Show(new VStack(bar, grid));
        app.Run(() => grid.Selection.Set(new CellRange(0, 1, 1, 1)));
        Assert.AreEqual("old", DocumentEditorTests.GetShownText(bar));
        app.Run(() => bar.Focus());
        Assert.IsFalse(grid.IsEditing);
        Assert.IsFalse(bar.CanEdit);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 1, 1)));
        Assert.IsTrue(bar.CanEdit);
    }

    // ---- Agents and screen readers

    [TestMethod]
    public void AnAgent_WritesTheActiveCellAndTheBar()
    {
        var notes = new Notes(20, 5);
        var bar = new TextArea { Name = "Formula", MinRows = 1, MaxRows = 3 };
        var grid = new CellGrid(notes) { EditBar = bar, History = new CellHistory() };
        using var app = Show(new VStack(bar, grid));
        app.Run(() => grid.Focus());
        app.Find(Role.Cell, "A1").Fill("from the cell");
        Assert.AreEqual("from the cell", notes[0, 0]);
        app.Find(Role.TextBox, "Formula").Fill("from the bar");
        Assert.AreEqual("from the bar", notes[0, 0]);
        Assert.IsFalse(grid.IsEditing);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("from the cell", notes[0, 0]);
    }

    [TestMethod]
    public void TheFieldInACell_HasItsName()
    {
        var notes = new Notes(20, 5);
        var grid = new CellGrid(notes);
        using var app = Start(grid, row: 6, column: 1);
        app.PressKey(Key.F2);
        Assert.IsTrue(app.Find(Role.TextBox, "B7").IsFocused);
    }
}
