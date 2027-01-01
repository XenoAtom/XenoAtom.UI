---
title: "Sheets"
layout: sample
---
## What to try

- Write `=` into a cell and click on the cells that the formula should read, also in another sheet.
- Drag the corner of the selection. Numbers, days and months go on.
- Select some rows: their sum and their chart are at the side. Click on the pin of the chart, and it lies on the sheet.
- Click on cells with the right button to insert or delete rows and columns, and drag whole rows by their titles.
- Open a CSV file with Ctrl+O. It becomes a new sheet that you can sort.
- Cut cells and paste them somewhere else. The formulas that read them follow.
- Write `Loan!B7` into the field before the formula to go there.

## The grid asks for the cells in view

The control `CellGrid` knows nothing of formulas. It asks a `CellSource` for each cell that somebody can see, so a sheet can have a million rows. An empty cell costs nothing:

<!-- file: samples/Sheets/Sheets.Views/Views/SheetSource.cs -->
```csharp
internal sealed class SheetSource : CellSource
{
    private static readonly string[] s_pasteFormats = [ClipboardCells.Format];

    public SheetSource(Sheet sheet) : base(sheet.Rows, sheet.Columns)
    {
        Sheet = sheet;
        sheet.Changed += Invalidate;
    }
```

`Show` then writes the text, the fill and the borders of one cell:

<!-- file: samples/Sheets/Sheets.Views/Views/SheetSource.cs -->
```csharp
public override void Show(CellPosition cell, in CellWriter writer)
{
    var found = Sheet.Cells.Find(cell);
    var look = Sheet.GetLook(cell, found);
    if (look.Ground != SheetColor.None)
    {
        writer.Fill(writer.Theme.GetTint(SheetHues.Get(look.Ground)));
    }
```

## An editor of its own

The source also says what opens when somebody writes. Here it is a field that colors the references of a formula:

<!-- file: samples/Sheets/Sheets.Views/Views/SheetSource.cs -->
```csharp
public override CellEditor CreateEditor(CellPosition cell, CellEditStart start)
    => new FormulaEditor(Sheet, start.Text ?? GetEditText(cell));
```

## Only what depends on a change

After a change, the app marks the formulas that read the cell, directly or through others, and calculates only these:

<!-- file: samples/Sheets/Sheets.Views/Model/Calculator.cs -->
```csharp
public void Run(IReadOnlyCollection<SheetPlace> changed)
{
    LastCount = 0;
    var waiting = Mark(changed);
    foreach (var place in waiting)
    {
        Calculate(place);
    }
}
```

## Read more

- [Cell grids](../docs/cell-grids.md)
- [Charts](../docs/charts.md)
- [Lists with many items](../docs/many-items.md)
