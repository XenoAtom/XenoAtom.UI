# Sheets

A small spreadsheet: several sheets as tabs, formulas that follow the cells they read, formats, borders and colors, merged cells, filling, and the sum and a chart of what is selected. It opens a household budget with its loan and the weather of a year. It adds no control to XenoAtom.UI: all cells are one `CellGrid`.

```sh
dotnet run --project samples/Sheets/Sheets.Desktop
```

`--renderer software` draws with the CPU.

| Project | What it has |
| :--- | :--- |
| `Sheets.Views` | The document with its formulas, and the views. It knows no window system, so each app can take it |
| `Sheets.Desktop` | The program for Windows, macOS and Linux |
| `../../src/Sheets.Tests` | The tests |

## What to try

- Type into a cell, or `=` and click on the cells that the formula should read, also in another sheet. Enter goes back.
- Drag the corner of the selection: numbers, days and months go on, and formulas read the cells beside them.
- Cut cells and paste them somewhere else. All formulas that read them follow. Ctrl+Z takes back each step.
- Write `D20` or `Loan!B7` into the field before the formula to go there. Ctrl+K finds each command.

## Formulas

Numbers in a formula have a point and arguments a comma, in each language: `=ROUND(SUM(B5:M5)/12, 2)`. A semicolon works too. References are relative, or fixed with a dollar sign: `$B$5`.

## How it works

- **`SheetSource`** is all that the grid knows of a sheet: how a cell looks, what can be written, and where the next filled cell is. An empty cell costs nothing, so a sheet has a million rows.
- **`CellStore`** keeps the filled cells in blocks of 32 rows and 16 columns.
- **`Calculator`** calculates only what depends on a change, and names the cells of a circle.
- **`BookEdit`** is one step of somebody, with what was there before. `BookHistory` takes it back.
- **`ChangeWriter`** makes such a step of each `CellChange` of the grid: typing, clearing, pasting, filling and moving.
- **`SheetsWindow`** has the tabs. While somebody writes a formula, a click on a tab shows the other sheet, and the edit goes on.
