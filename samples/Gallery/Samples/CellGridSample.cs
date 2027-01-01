// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The rain of a year, in which somebody can write. A class says what is in a cell, and the grid draws only those that somebody sees.</summary>
internal static class CellGridSample
{
    private static readonly (string City, int[] Rain)[] s_cities =
    [
        ("Bergen", [255, 190, 200, 140, 105, 135, 165, 230, 285, 290, 280, 285]),
        ("Dublin", [63, 49, 54, 51, 60, 57, 56, 73, 60, 79, 73, 76]),
        ("Lisbon", [100, 85, 53, 68, 54, 16, 4, 6, 33, 101, 128, 127]),
        ("Nice", [69, 45, 39, 69, 45, 34, 12, 18, 73, 133, 104, 93]),
        ("Vienna", [38, 40, 51, 45, 69, 70, 70, 72, 61, 38, 49, 48]),
        ("Mumbai", [1, 0, 0, 0, 11, 537, 920, 561, 384, 91, 11, 2]),
    ];

    private sealed class RainSheet() : CellSource(new CellAxis(s_cities.Length + 1, 26), new CellAxis(13, 56))
    {
        /// <summary>The sum reads it, so it is right after each change.</summary>
        public State<int> Changes { get; } = new(0);

        public override void Show(CellPosition cell, in CellWriter writer)
        {
            if (cell.Row == 0 || cell.Column == 0)
            {
                writer.Text(GetText(cell), new CellTextStyle { Weight = 600, Align = cell.Column == 0 ? TextAlign.Start : TextAlign.Center });
                return;
            }

            var rain = s_cities[cell.Row - 1].Rain[cell.Column - 1];
            if (rain >= 50)
            {
                writer.Fill(Color.FromOklch(.65, .17, 250, Math.Min(.8, rain / 400d)));
            }

            writer.Text(GetText(cell), new CellTextStyle { Kind = TextKind.Numeric, Align = TextAlign.End });
        }

        public override string GetText(CellPosition cell) => cell switch
        {
            (0, 0) => "mm",
            (0, _) => CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(cell.Column),
            (_, 0) => s_cities[cell.Row - 1].City,
            _ => s_cities[cell.Row - 1].Rain[cell.Column - 1].ToString(CultureInfo.InvariantCulture),
        };

        public override bool CanWrite(CellPosition cell) => cell is { Row: > 0, Column: > 0 };

        /// <summary>Also for what somebody pastes, fills, moves and takes back.</summary>
        public override string? SetText(CellPosition cell, string text)
        {
            if (!int.TryParse(text.Length == 0 ? "0" : text, NumberStyles.None, CultureInfo.InvariantCulture, out var rain) || rain > 9999)
            {
                return "Write the rain in millimeters, from 0 to 9999.";
            }

            s_cities[cell.Row - 1].Rain[cell.Column - 1] = rain;
            Changes.Value++;
            return null;
        }
    }

    public static Visual Create()
    {
        var sheet = new RainSheet();
        sheet.Columns.SetSize(0, 1, 90);

        // The months and the cities stay while the others are scrolled.
        var grid = new CellGrid(sheet) { Name = "Rain", Frozen = new CellPanes(Rows: 1, Columns: 1), Height = 230, History = new CellHistory() };
        grid.Selection.Set(new CellRange(row: 2, column: 1, rowCount: 2, columnCount: 3));
        var sum = new TextBlock(() => $"{Sum(grid, sheet.Changes.Value):N0} mm in the selected cells") { Margin = new InsetsF64(8, 4) };
        return new Plate(new VStack(grid, sum)) { Padding = new InsetsF64(4), HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    /// <summary>Runs again after each change of the selection and of the rain, because it reads both.</summary>
    private static int Sum(CellGrid grid, int _)
    {
        var sum = 0;
        foreach (var selected in grid.Selection.Ranges)
        {
            // A whole column goes up to the last row, however many there are.
            var range = selected.Clamp(grid.Source.Rows, grid.Source.Columns);
            for (var row = Math.Max(1, range.Row); row < range.RowEnd; row++)
            {
                sum += s_cities[row - 1].Rain.Skip(Math.Max(0, range.Column - 1)).Take(range.ColumnEnd - Math.Max(1, range.Column)).Sum();
            }
        }

        return sum;
    }
}
