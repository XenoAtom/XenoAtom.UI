// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Sheets.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Sheets.Views;

/// <summary>What the selected cells are together: their sum and their chart, or the parts of one formula.</summary>
internal sealed class SelectionPane
{
    private readonly BookView _view;
    private readonly Command _pin;

    /// <param name="view">What it shows the selection of.</param>
    /// <param name="pin">Puts the chart on the sheet.</param>
    public SelectionPane(BookView view, Command pin)
    {
        (_view, _pin) = (view, pin);
        var hasOne = new Computed<bool>(() => view.Facts.Ranges is [{ IsOneCell: true }] or [] || view.IsMerged);
        Visual = new ScrollViewer(new VStack(
            new VStack(
                new TextBlock { Kind = TextKind.Heading, MaxLines = 1 }.Text(() => view.SelectionName),
                new TextBlock { Color = ThemeColor.InkFaint, Kind = TextKind.BodySmall }.Text(() => GetDescription(view.Facts, hasOne.Value))) { Spacing = 3, HorizontalAlignment = HorizontalAlignment.Stretch },
            new If(() => hasOne.Value, CreateCell, CreateCells) { HorizontalAlignment = HorizontalAlignment.Stretch }) { Spacing = 18, HorizontalAlignment = HorizontalAlignment.Stretch }.Margin(new InsetsF64(18, 18, 18, 18)))
        {
            Name = "Selection",
        };
    }

    public Visual Visual { get; }

    private static string GetDescription(SelectionFacts facts, bool isOne)
    {
        if (isOne)
        {
            return facts.Filled == 0 ? "Empty" : facts.Ranges is [var range] && facts.Sheet.GetFormula(range.Start) is not null ? "Formula" : facts.Numbers > 0 ? facts.Look.Kind == NumberKind.Date ? "Date" : "Number" : "Text";
        }

        return facts.Filled == 0 ? "No cell has something in it" : $"{facts.Filled:N0} cells with something in them";
    }

    private static void AddRow(Grid rows, int row, string name, Func<string> get, bool isStrong = false)
    {
        var isThere = new Computed<bool>(() => get().Length > 0);
        rows.Cell(row, 0, new TextBlock(name) { Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Center }.IsVisible(() => isThere.Value));
        rows.Cell(row, 1, new TextBlock { Kind = isStrong ? TextKind.Heading : TextKind.Numeric, MaxLines = 1, HorizontalAlignment = HorizontalAlignment.End, VerticalAlignment = VerticalAlignment.Center }.Text(get).IsVisible(() => isThere.Value));
    }

    private static VStack CreatePart(string title, Visual content, Button? action = null)
    {
        Visual head = new TextBlock(title.ToUpperInvariant()) { Kind = TextKind.Overline, Color = ThemeColor.InkFaint, VerticalAlignment = VerticalAlignment.Center };
        if (action is not null)
        {
            action.Kind = ButtonKind.Quiet;
            head = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }.Right(action).Center(head);
        }

        return new VStack(head, content) { Spacing = action is null ? 10 : 4, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private VStack CreateCells()
    {
        var facts = new Grid { ColumnSpacing = 16, RowSpacing = 9, HorizontalAlignment = HorizontalAlignment.Stretch }.Columns(Track.Auto, Track.Share(1));
        AddRow(facts, 0, "Sum", () => _view.Facts is { HasSum: true } all ? all.Write(all.Sum) : "", isStrong: true);
        AddRow(facts, 1, "Average", () => _view.Facts is { HasSum: true } all ? all.Write(all.Mean) : "");
        AddRow(facts, 2, "Min", () => _view.Facts is { Numbers: > 0 } all ? all.Write(all.Smallest) : "");
        AddRow(facts, 3, "Max", () => _view.Facts is { Numbers: > 0 } all ? all.Write(all.Largest) : "");
        AddRow(facts, 4, "Count", () => _view.Facts is { Numbers: > 0 } all ? all.Numbers.ToString("N0", CultureInfo.CurrentCulture) : "");
        return new VStack(facts, new If(() => _view.Chart is not null, () => CreatePart("Chart", new ComputedVisual(() => SheetCharts.Create(_view.Chart, "Chart of the selection", 210)) { HorizontalAlignment = HorizontalAlignment.Stretch }, Button.IconOnly(_pin))) { HorizontalAlignment = HorizontalAlignment.Stretch })
        {
            Spacing = 22,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
    }

    private VStack CreateCell() => new(
        new TextBlock { Kind = TextKind.Title, Wrapping = TextWrapping.Wrap, MaxLines = 4 }.Text(() => _view.Active.Text).IsVisible(() => _view.Active.Text.Length > 0),
        new If(() => _view.Active.Formula is { References.Count: > 0 }, () => CreatePart("Reads", new ComputedVisual(CreateReads) { HorizontalAlignment = HorizontalAlignment.Stretch })) { HorizontalAlignment = HorizontalAlignment.Stretch },
        new TextBlock("Select several cells to see their sum, their average and a chart.") { Wrapping = TextWrapping.Wrap, Color = ThemeColor.InkFaint }.IsVisible(() => _view.Active.Formula is null))
    {
        Spacing = 22,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    /// <summary>Makes a row for each reference of the formula. A click goes there.</summary>
    private VStack CreateReads()
    {
        var rows = new VStack { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Stretch };
        var own = _view.Sheet;
        foreach (var one in ColoredReference.Find(_view.Active.EditText).DistinctBy(static one => (one.Reference.Sheet, one.Reference.Range)).Take(12))
        {
            if (_view.Book.FindSheet(one.Reference.Sheet, own) is not { } sheet)
            {
                continue;
            }

            var range = one.Reference.Range;
            var facts = SelectionFacts.Read(sheet, [range]);
            var value = range.IsOneCell ? sheet.GetText(range.Start) : facts.HasSum ? $"sum {facts.Write(facts.Sum)}" : $"{facts.Filled:N0} cells";
            rows.Add(new Button(new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
                .Left(new TextBlock(one.Reference.ToString()) { Color = one.Color, Kind = TextKind.Numeric, VerticalAlignment = VerticalAlignment.Center })
                .Right(new TextBlock(value) { Kind = TextKind.Numeric, Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Center })
                .Center(new TextBlock("") { MinWidth = 12 }))
            {
                Kind = ButtonKind.Quiet,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Name = $"Go to {one.Reference}",
            }.Click(() => _view.GoTo(sheet, range)));
        }

        return rows;
    }
}
