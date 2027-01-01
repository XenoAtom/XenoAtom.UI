# Write in a cell grid

`CanWrite` says which cells, and `SetText` takes the text. It returns `null`, or the error that the grid shows at the cell.

```csharp
sealed class Costs(double[,] costs) : CellSource(
    new CellAxis(costs.GetLength(0), 26), new CellAxis(costs.GetLength(1), 90))
{
    public override void Show(CellPosition cell, in CellWriter writer)
        => writer.Text(GetText(cell), new CellTextStyle { Align = TextAlign.End });

    public override string GetText(CellPosition cell) => costs[cell.Row, cell.Column].ToString("N2");

    public override string GetEditText(CellPosition cell) => costs[cell.Row, cell.Column].ToString();      // all digits

    public override bool CanWrite(CellPosition cell) => cell.Column > 0;

    public override string? SetText(CellPosition cell, string text)
    {
        if (!double.TryParse(text.Length == 0 ? "0" : text, out var value))      // an empty text is Delete
        {
            return "Write a number, such as 12.5.";
        }

        costs[cell.Row, cell.Column] = value;
        return null;
    }
}
```

```csharp
var bar = new TextArea { Name = "Cell", MinRows = 1, MaxRows = 4 };
var grid = new CellGrid(new Costs(values)) { Name = "Costs", History = new CellHistory(), EditBar = bar };
new EdgeLayout().Top(bar).Center(grid);
```

That is all for typing, F2, Delete, the fill handle, moving, cut and paste, and, with a `History`, undo and redo of each as one step. The grid draws the changed cells by itself. For a simple text grid, `CellSource.Create(rows, columns, getText, setText)` is enough.

| You want | Override or set |
| :--- | :--- |
| Another text to edit than the one shown, such as a formula or all digits | `GetEditText`. Undo and redo write this text too: one that is rounded loses digits |
| Other cells change with one that is written, such as sums | Call `Invalidate(range)` in `SetText` |
| One change of many cells, all or nothing | `Write(CellChange)` instead of `SetText` |
| A cell that is a check box or a button | `Press(cell, in press)`, and `writer.Check(isOn, canChange: true)` in `Show` |
| An own editor, such as a list | `CreateEditor`, derived from `CellTextEditor` or `CellEditor` |
| A bar above the sheet with the text of the cell | `EditBar = textArea` |
| To refuse or extend a copy | The event `Copying` |

- Tab goes to the next cell, and Esc then Tab leaves the grid. In a form set `AcceptsTab = false`.
- From code: `BeginEdit()`, `EndEdit(keeps: true)`, `Clear()`, `Fill(range)`, `CopyAsync()`, `PasteAsync()`.
- Events: `EditEnded`, `Refused`.

More: <https://xenoatom.github.io/ui/docs/cell-grids.md#let-the-user-write>
