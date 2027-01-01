# Sheets

A small spreadsheet: several sheets as tabs, formulas that follow the cells they read, formats, borders and colors, merged cells, filling, sorting, rows and columns that come and go, CSV files, the sum and a chart of what is selected, and charts that lie on a sheet. It opens a household budget with its loan and the weather of a year. It adds no control to XenoAtom.UI: all cells are one `CellGrid`.

```sh
dotnet run --project samples/Sheets/Sheets.Desktop
```

`--renderer software` draws with the CPU. The terminal is free again when the window is open. `--wait` keeps it, and shows what the app writes.

| Project | What it has |
| :--- | :--- |
| `Sheets.Views` | The document with its formulas, and the views. It knows no window system, so each app can take it |
| `Sheets.Desktop` | The program for Windows, macOS and Linux |
| `../../src/Sheets.Tests` | The tests |

## What to try

- Type into a cell, or `=` and click on the cells that the formula should read, also in another sheet. Enter goes back.
- Drag the corner of the selection: numbers, days and months go on, and formulas read the cells beside them.
- Cut cells and paste them somewhere else. All formulas that read them follow. Ctrl+Z takes back each step.
- Click with the right button on cells to insert or delete rows and columns. The formulas of all sheets go on reading the same cells.
- Select whole rows or columns, and drag them by their titles to another place. Formulas and charts follow.
- Go to a cell of a list and sort it. Its titles stay where they are, and the grid knows nothing of it: the order of a sheet is a part of the document.
- Open a CSV file with Ctrl+O. It becomes a new sheet, whatever sign is between its cells. Ctrl+S writes the sheet that is shown.
- Click with the right button on a tab to rename, color or delete its sheet.
- Select numbers with their titles, and click on the pin beside their chart: it lies on the sheet then. Drag its head or its corner. It shows what its cells have now, and follows them when rows come and go.
- Write `D20` or `Loan!B7` into the field before the formula to go there. Ctrl+K finds each command.

## Formulas

Numbers in a formula have a point and arguments a comma, in each language: `=ROUND(SUM(B5:M5)/12, 2)`. A semicolon works too. References are relative, or fixed with a dollar sign: `$B$5`.

## How it works

- **`SheetSource`** is all that the grid knows of a sheet: how a cell looks, what can be written, and where the next filled cell is. An empty cell costs nothing, so a sheet has a million rows.
- **`CellStore`** keeps the filled cells in blocks of 32 rows and 16 columns.
- **`Calculator`** calculates only what depends on a change, and names the cells of a circle.
- **`BookEdit`** is one step of somebody, with what was there before. `BookHistory` takes it back.
- **`BookEdit.Lines`** inserts, deletes and moves rows and columns, and rewrites the formulas that read them.
- **`SheetSort`** and **`CsvFile`** know only the document, so they are tested without a window.
- **`ChartCard`** is a visual in a `CellPin`, which gives it a place on the cells. `SheetChart` is what the document knows of it.
- **`ChangeWriter`** makes such a step of each `CellChange` of the grid: typing, clearing, pasting, filling and moving.
- **`SheetsWindow`** has the tabs. While somebody writes a formula, a click on a tab shows the other sheet, and the edit goes on.

## What it does not do

A document has no file of its own: what you change is gone when the window closes, and a CSV file has only the values of one sheet.
