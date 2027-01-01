// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>What the page of the cell grid shows.</summary>
internal static class CellSheets
{
    private static readonly CellTextStyle s_title = new() { Align = TextAlign.Center, Color = ThemeColor.InkSoft, Weight = 600 };

    /// <summary>Makes a thousand million cells. None of them is kept: each one is computed when somebody sees it.</summary>
    public static CellGrid CreateSea(CultureInfo culture)
    {
        var sea = new Sea(culture);
        return new CellGrid(sea) { Name = "Water temperature", ColumnTitles = new SeaTitles(sea.Columns), RowTitles = new HourTitles(sea.Rows, culture) };
    }

    /// <summary>Makes the plan of a day, in which a talk has as many rows as it lasts.</summary>
    public static CellGrid CreateTimetable()
    {
        var talks = new Talks();
        return new CellGrid(talks) { Name = "Timetable", ColumnTitles = new RoomTitles(talks.Columns), RowTitles = new TimeTitles(talks.Rows) };
    }

    /// <summary>Makes a table in which the rows and the columns are in groups, each with a sum.</summary>
    public static CellGrid CreatePivot(CultureInfo culture)
    {
        var visits = new Visits(culture);
        visits.Columns.Outlines.Close(0, level: 1);
        return new CellGrid(visits)
        {
            Name = "Visitors of museums",
            RowTitles = new PlaceTitles(visits.Rows),
            ColumnTitles = new QuarterTitles(visits.Columns),
            Frozen = new CellPanes(RowsAtEnd: 1, ColumnsAtEnd: 1),
        };
    }

    /// <summary>The temperature of the water at a thousand buoys, in each hour of 114 years. It follows the place, the season and the time of the day.</summary>
    private sealed class Sea(CultureInfo culture) : CellSource(new CellAxis(1_000_000, 22), new CellAxis(1000, 58))
    {
        public override void Show(CellPosition cell, in CellWriter writer)
        {
            var value = GetValue(cell);
            var warm = Math.Clamp((value - 2) / 26, 0, 1);

            // From blue over green to orange, and clear enough that the text can be read in each theme.
            writer.Fill(Color.FromOklch(.68, .16, 260 - (215 * warm), .15 + (.4 * Math.Abs((2 * warm) - 1))));
            Span<char> text = stackalloc char[16];
            value.TryFormat(text, out var length, "0.0", culture);
            writer.Text(text[..length], new CellTextStyle { Kind = TextKind.Numeric, Align = TextAlign.End });
        }

        public override string GetText(CellPosition cell) => GetValue(cell).ToString("0.0", culture);

        public override bool IsEmpty(CellPosition cell) => false;

        private static double GetValue(CellPosition cell)
        {
            var (place, hour) = (cell.Column / 999d, cell.Row);
            var season = Math.Sin(Math.Tau * ((hour / 8766d) - .35));
            var day = Math.Sin(Math.Tau * ((hour / 24d) - .4));
            var noise = Math.Sin((hour * .037) + (cell.Column * 1.7)) + Math.Sin((hour * .011) - (cell.Column * .9));
            var value = 5 + (20 * place) + (season * (6 - (4 * place))) + (.4 * day) + (.5 * noise);
            return Math.Round(value, 1) + 0d;
        }
    }

    /// <summary>Two lines: a sea, and the buoys in it.</summary>
    private sealed class SeaTitles : CellSource
    {
        private static readonly string[] s_seas = ["Barents Sea", "Norwegian Sea", "North Sea", "Celtic Sea", "Bay of Biscay", "Alboran Sea", "Tyrrhenian Sea", "Ionian Sea", "Aegean Sea", "Levantine Sea"];
        private readonly CellMerges _merges;

        public SeaTitles(CellAxis columns) : base(new CellAxis(2, 24), columns)
        {
            _merges = new CellMerges(Rows, Columns);
            for (var i = 0; i < 100; i++)
            {
                _merges.Add(new CellRange(0, i * 10, 1, 10));
            }
        }

        public override CellMerges Merges => _merges;

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell), cell.Row == 0 ? s_title with { Align = TextAlign.Start } : s_title with { Weight = 0 });

        public override string GetText(CellPosition cell) => cell.Row == 0 ? s_seas[cell.Column / 100] : string.Create(CultureInfo.InvariantCulture, $"B {cell.Column + 1}");
    }

    private sealed class HourTitles(CellAxis rows, CultureInfo culture) : CellSource(rows, new CellAxis(1, 158))
    {
        private static readonly DateTime s_first = new(1913, 1, 1);

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell), new CellTextStyle { Kind = TextKind.Numeric, Color = ThemeColor.InkSoft, Align = TextAlign.End });

        public override string GetText(CellPosition cell) => s_first.AddHours(cell.Row).ToString("g", culture);
    }

    private sealed class Talks : CellSource
    {
        private static readonly (int Row, int Column, int Rows, int Columns, string Text, ThemeColor Fill)[] s_talks =
        [
            (0, 0, 2, 3, "Welcome, with coffee", ThemeColor.AccentSoft),
            (2, 0, 3, 1, "Text that everybody can read", ThemeColor.OkSoft), (2, 1, 2, 1, "Drawing with a GPU", ThemeColor.SignalSoft), (2, 2, 4, 1, "Workshop: a first window", ThemeColor.CautionSoft),
            (4, 1, 2, 1, "Small programs", ThemeColor.SignalSoft), (5, 0, 1, 1, "Questions", ThemeColor.OkSoft),
            (6, 0, 2, 3, "Lunch in the garden", ThemeColor.AccentSoft),
            (8, 0, 2, 2, "What a screen reader says", ThemeColor.OkSoft), (8, 2, 3, 1, "Workshop: tests without a screen", ThemeColor.CautionSoft), (10, 0, 1, 2, "Short talks", ThemeColor.SignalSoft),
        ];

        private readonly CellMerges _merges;

        public Talks() : base(new CellAxis(11, 26), new CellAxis(3, 170))
        {
            _merges = new CellMerges(Rows, Columns);
            foreach (var talk in s_talks)
            {
                if (talk.Rows * talk.Columns > 1)
                {
                    _merges.Add(new CellRange(talk.Row, talk.Column, talk.Rows, talk.Columns));
                }
            }
        }

        public override CellMerges Merges => _merges;

        public override void Show(CellPosition cell, in CellWriter writer)
        {
            foreach (var talk in s_talks)
            {
                if ((talk.Row, talk.Column) == (cell.Row, cell.Column))
                {
                    writer.Fill(talk.Fill);
                    writer.Border(CellEdges.All, ThemeColor.Plate, CellLine.Medium);
                    writer.Text(talk.Text, new CellTextStyle { Align = TextAlign.Center, Long = LongText.Wrap });
                }
            }
        }

        public override string GetText(CellPosition cell) => s_talks.FirstOrDefault(talk => (talk.Row, talk.Column) == (cell.Row, cell.Column)).Text ?? "";
    }

    private sealed class RoomTitles(CellAxis columns) : CellSource(new CellAxis(1, 28), columns)
    {
        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell), s_title);

        public override string GetText(CellPosition cell) => cell.Column switch
        {
            0 => "Hall",
            1 => "Library",
            _ => "Workshop",
        };
    }

    private sealed class TimeTitles(CellAxis rows) : CellSource(rows, new CellAxis(1, 60))
    {
        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell), new CellTextStyle { Kind = TextKind.Numeric, Color = ThemeColor.InkSoft, Align = TextAlign.Center, Place = CellTextPlace.Top });

        public override string GetText(CellPosition cell) => string.Create(CultureInfo.InvariantCulture, $"{9 + (cell.Row / 2):00}:{cell.Row % 2 * 30:00}");
    }

    /// <summary>The visitors of museums, in thousands. After the cities of a country and after the quarters of a year comes their sum, and at the end the sum of all.</summary>
    private sealed class Visits : CellSource
    {
        private const int Years = 3;
        private readonly CultureInfo _culture;

        public Visits(CultureInfo culture) : base(new CellAxis(s_places.Length, 25), new CellAxis((Years * 5) + 1, 64))
        {
            _culture = culture;
            for (var (row, first) = (0, 0); row < s_places.Length - 1; row++)
            {
                if (s_places[row].Visits == 0)
                {
                    Rows.Outlines.Group(first, row - first);
                    first = row + 1;
                }
            }

            for (var year = 0; year < Years; year++)
            {
                Columns.Outlines.Group(year * 5, 4);
            }
        }

        /// <summary>The cities with the visitors of a usual quarter. Those without any are sums.</summary>
        public static readonly (string Country, string City, int Visits)[] s_places =
        [
            ("Italy", "Florence", 540), ("Italy", "Milan", 210), ("Italy", "Rome", 1310), ("Italy", "All", 0),
            ("Japan", "Kyoto", 260), ("Japan", "Tokyo", 890), ("Japan", "All", 0),
            ("Norway", "Bergen", 48), ("Norway", "Oslo", 330), ("Norway", "Trondheim", 41), ("Norway", "All", 0),
            ("All countries", "", 0),
        ];

        public override void Show(CellPosition cell, in CellWriter writer)
        {
            var isSum = s_places[cell.Row].Visits == 0 || cell.Column % 5 == 4 || cell.Column == Columns.Count - 1;
            if (isSum)
            {
                writer.Fill(ThemeColor.PlateLow);
            }

            writer.Text(GetText(cell), new CellTextStyle { Kind = TextKind.Numeric, Align = TextAlign.End, Weight = isSum ? 600 : 0 });
        }

        public override string GetText(CellPosition cell) => Sum(cell.Row, cell.Column).ToString("N0", _culture);

        private int Sum(int row, int column)
        {
            if (column == Columns.Count - 1)
            {
                return Enumerable.Range(0, Years).Sum(year => Sum(row, (year * 5) + 4));
            }

            if (column % 5 == 4)
            {
                return Enumerable.Range(column - 4, 4).Sum(quarter => Sum(row, quarter));
            }

            var (country, _, visits) = s_places[row];
            if (visits == 0)
            {
                return Enumerable.Range(0, s_places.Length).Where(other => s_places[other].Visits > 0 && (row == s_places.Length - 1 || s_places[other].Country == country)).Sum(other => Sum(other, column));
            }

            // More come in the summer, and a few more each year.
            return (int)Math.Round(visits * (1 + (.35 * Math.Sin((column % 5 * 1.7) - 1.2 + (row * .2)))) * (1 + (.04 * (column / 5))));
        }
    }

    /// <summary>A country that is merged over its cities, and the cities.</summary>
    private sealed class PlaceTitles : CellSource
    {
        private readonly CellMerges _merges;

        public PlaceTitles(CellAxis rows) : base(rows, new CellAxis(2, 84))
        {
            _merges = new CellMerges(Rows, Columns);
            for (var (row, first) = (1, 0); row <= Visits.s_places.Length; row++)
            {
                if (row == Visits.s_places.Length)
                {
                    _merges.Add(new CellRange(first, 0, 1, 2));
                }
                else if (Visits.s_places[row].Country != Visits.s_places[first].Country)
                {
                    _merges.Add(new CellRange(first, 0, row - first, 1));
                    first = row;
                }
            }
        }

        public override CellMerges Merges => _merges;

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell), s_title with { Align = TextAlign.Start, Weight = cell.Column == 0 ? 600 : 0 });

        public override string GetText(CellPosition cell) => cell.Column == 0 ? Visits.s_places[cell.Row].Country : Visits.s_places[cell.Row].City;
    }

    /// <summary>A year that is merged over its quarters, and the quarters.</summary>
    private sealed class QuarterTitles : CellSource
    {
        private readonly CellMerges _merges;

        public QuarterTitles(CellAxis columns) : base(new CellAxis(2, 24), columns)
        {
            _merges = new CellMerges(Rows, Columns);
            for (var column = 0; column < columns.Count - 1; column += 5)
            {
                _merges.Add(new CellRange(0, column, 1, 5));
            }

            _merges.Add(new CellRange(0, columns.Count - 1, 2, 1));
        }

        public override CellMerges Merges => _merges;

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell), cell.Row == 0 ? s_title : s_title with { Weight = 0 });

        public override string GetText(CellPosition cell) => cell switch
        {
            _ when cell.Column == Columns.Count - 1 => "All",
            (0, _) => (2024 + (cell.Column / 5)).ToString(CultureInfo.InvariantCulture),
            _ when cell.Column % 5 == 4 => "Year",
            _ => $"Q{(cell.Column % 5) + 1}",
        };
    }
}
