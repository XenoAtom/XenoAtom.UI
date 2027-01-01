// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Sheets.Views;

/// <summary>Shows a <see cref="Sheet"/> in a grid, and gives the document what somebody does there.</summary>
internal sealed class SheetSource : CellSource
{
    private static readonly string[] s_pasteFormats = [ClipboardCells.Format];

    public SheetSource(Sheet sheet) : base(sheet.Rows, sheet.Columns)
    {
        Sheet = sheet;
        sheet.Changed += Invalidate;
    }

    /// <summary>Gets the sheet.</summary>
    public Sheet Sheet { get; }

    public override CellMerges Merges => Sheet.Merges;

    // An empty range says that there is nothing. Null would mean that nobody knows it.
    public override CellRange? UsedRange => Sheet.UsedRange ?? default(CellRange);

    public override IReadOnlyList<string> PasteFormats => s_pasteFormats;

    public override void Show(CellPosition cell, in CellWriter writer)
    {
        var found = Sheet.Cells.Find(cell);
        var look = Sheet.GetLook(cell, found);
        if (look.Ground != SheetColor.None)
        {
            writer.Fill(writer.Theme.GetTint(SheetHues.Get(look.Ground)));
        }

        if (look.Edges != CellEdges.None)
        {
            writer.Border(look.Edges, ThemeColor.InkSoft, look.Line);
        }

        if (found is not { Value: { IsEmpty: false } value })
        {
            return;
        }

        var style = new CellTextStyle
        {
            Align = look.Align,
            Weight = look.IsBold || look.IsTitle ? 600 : 0,
            Kind = look.IsTitle ? TextKind.Subheading : TextKind.Body,
            Color = look.Ink == SheetColor.None ? ThemeColor.Inherited : SheetHues.GetInk(look.Ink),
            Long = look.Wraps ? LongText.Wrap : LongText.OverEmpty,
        };
        if (value.Kind != CellValueKind.Number)
        {
            var isError = value.Kind == CellValueKind.Error;
            writer.Text(value.ToString(), isError ? style with { Color = ThemeColor.FaultInk } : value.Kind == CellValueKind.Truth ? style with { Align = look.Align ?? TextAlign.Center } : style);
            return;
        }

        Span<char> text = stackalloc char[64];
        var length = look.Number.Write(value.Number, CultureInfo.CurrentCulture, text);
        style = style with
        {
            Align = look.Align ?? TextAlign.End,
            Kind = look.IsTitle ? TextKind.Subheading : TextKind.Numeric,
            Long = LongText.Hashes,
            Color = look is { Number.Kind: NumberKind.Money, Ink: SheetColor.None } ? value.Number switch { < 0 => ThemeColor.FaultInk, 0 => ThemeColor.InkFaint, _ => style.Color } : style.Color,
        };
        writer.Text(length >= 0 ? text[..length] : value.ToString(), style);
    }

    public override string GetText(CellPosition cell) => Sheet.GetText(cell);

    public override string GetEditText(CellPosition cell) => Sheet.GetEditText(cell);

    public override bool IsEmpty(CellPosition cell) => !Sheet.Cells.IsFilled(cell);

    public override CellPosition? FindEdge(CellPosition start, CellDirection direction, bool toFilled)
        => Sheet.Cells.FindEdge(start, direction, toFilled, direction is CellDirection.Up or CellDirection.Down ? Rows.Count : Columns.Count);

    public override bool CanWrite(CellPosition cell) => true;

    public override CellEditor CreateEditor(CellPosition cell, CellEditStart start) => new FormulaEditor(Sheet, start.Text ?? GetEditText(cell));

    public override string? Write(CellChange change) => ChangeWriter.Write(Sheet, change, (change.OriginSource as SheetSource)?.Sheet);

    public override bool CanMoveLines(CellAxis axis) => true;

    public override string? MoveLines(CellAxis axis, int first, int count, int newIndex)
    {
        var isRow = ReferenceEquals(axis, Rows);
        using var edit = Sheet.Book.Edit((isRow, count) switch { (true, 1) => "Move a row", (true, _) => "Move rows", (_, 1) => "Move a column", _ => "Move columns" });
        edit.Place = (Sheet, isRow ? CellRange.Rows(first, count) : CellRange.Columns(first, count));
        edit.MoveLines(Sheet, isRow, first, count, newIndex);
        _ = edit.Commit();
        return null;
    }

    public override bool ResizeLines(CellAxis axis, int first, int count, double size)
    {
        using var edit = Sheet.Book.Edit(ReferenceEquals(axis, Rows) ? "Row height" : "Column width");
        edit.Place = (Sheet, ReferenceEquals(axis, Rows) ? CellRange.Rows(first, count) : CellRange.Columns(first, count));
        edit.SetSize(axis, first, count, size);
        return edit.Commit();
    }
}
