// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Reactive;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>One sheet of a <see cref="Workbook"/>. What changes it goes through a <see cref="BookEdit"/>, so it can be taken back.</summary>
public sealed class Sheet
{
    /// <summary>The number of rows of a sheet.</summary>
    public const int RowCount = 1_000_000;

    /// <summary>The number of columns.</summary>
    public const int ColumnCount = 1_000;

    private readonly State<string> _name;
    private readonly State<SheetColor> _color;
    private readonly State<CellPanes> _frozen = new(default);

    internal Sheet(Workbook book, string name, SheetColor color)
    {
        (Book, _name, _color) = (book, new State<string>(name), new State<SheetColor>(color));
        (Rows, Columns) = (new CellAxis(RowCount, 24), new CellAxis(ColumnCount, 92));
        Merges = new CellMerges(Rows, Columns);
    }

    /// <summary>Called with each range whose cells show something else now.</summary>
    public event Action<CellRange>? Changed;

    /// <summary>Gets the document.</summary>
    public Workbook Book { get; }

    /// <summary>Gets the name.</summary>
    public string Name => _name.Value;

    /// <summary>Gets the color of its tab.</summary>
    public SheetColor Color => _color.Value;

    /// <summary>Gets the rows and columns that stay while the others scroll.</summary>
    public CellPanes Frozen => _frozen.Value;

    /// <summary>Gets the rows.</summary>
    public CellAxis Rows { get; }

    /// <summary>Gets the columns.</summary>
    public CellAxis Columns { get; }

    /// <summary>Gets the merged cells.</summary>
    public CellMerges Merges { get; }

    /// <summary>Gets the charts on it. The last one is above the others.</summary>
    public IReadOnlyList<SheetChart> Charts => ChartList;

    /// <summary>Gets the cells from the first one to the last that is filled, or <see langword="null"/> when nothing is.</summary>
    public CellRange? UsedRange => Cells.UsedRange;

    /// <summary>Gets how many cells are not empty.</summary>
    public int Count => Cells.Count;

    internal CellStore Cells { get; } = new();

    internal BindableList<SheetChart> ChartList { get; } = [];

    internal Dictionary<int, CellLook> RowLooks { get; } = [];

    internal Dictionary<int, CellLook> ColumnLooks { get; } = [];

    /// <summary>Gets what a cell shows: a value, or the result of its formula.</summary>
    public CellValue GetValue(CellPosition cell) => Cells.Find(cell)?.Value ?? default;

    /// <summary>Gets the formula of a cell, or <see langword="null"/>.</summary>
    public Formula? GetFormula(CellPosition cell) => Cells.Find(cell)?.Formula;

    /// <summary>Gets how a cell looks: its own look, the one of its row, or the one of its column.</summary>
    public CellLook GetLook(CellPosition cell) => GetLook(cell, Cells.Find(cell));

    internal CellLook GetLook(CellPosition cell, SheetCell? found)
        => found?.Look ?? (RowLooks.Count > 0 && RowLooks.TryGetValue(cell.Row, out var row) ? row : ColumnLooks.Count > 0 && ColumnLooks.TryGetValue(cell.Column, out var column) ? column : CellLook.Default);

    /// <summary>Gets what is in a cell, as a step of the history keeps it.</summary>
    public CellContent GetContent(CellPosition cell)
        => Cells.Find(cell) is { } found ? new CellContent(found.Formula is null ? found.Value : default, found.Formula, found.Look) : default;

    /// <summary>Gets the text that a cell shows.</summary>
    public string GetText(CellPosition cell)
    {
        var found = Cells.Find(cell);
        if (found is not { Value: { Kind: CellValueKind.Number } value })
        {
            return found?.Value.ToString() ?? "";
        }

        Span<char> text = stackalloc char[64];
        return GetLook(cell, found).Number.Write(value.Number, CultureInfo.CurrentCulture, text) is >= 0 and var length ? text[..length].ToString() : value.ToString();
    }

    /// <summary>Gets the text with which somebody goes on to write: the formula, or the value as they would write it.</summary>
    public string GetEditText(CellPosition cell)
        => Cells.Find(cell) is not { } found ? "" : found.Formula?.ToString() ?? InputReader.Write(found.Value, GetLook(cell, found).Number, CultureInfo.CurrentCulture);

    internal void SetName(string name) => _name.Value = name;

    internal void SetColor(SheetColor color) => _color.Value = color;

    internal void SetFrozen(CellPanes frozen) => _frozen.Value = frozen;

    internal void Tell(CellRange range) => Changed?.Invoke(range);

    /// <inheritdoc/>
    public override string ToString() => _name.Peek();
}

/// <summary>A cell of a sheet.</summary>
/// <param name="Sheet">The sheet.</param>
/// <param name="Cell">The cell.</param>
public readonly record struct SheetPlace(Sheet Sheet, CellPosition Cell);
