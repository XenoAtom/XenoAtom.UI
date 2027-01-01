// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Gallery.Samples;
using Gallery.Shell;
using Pictures;
using XenoAtom.Drawing.Text;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>What shows many items.</summary>
internal static class DataPages
{
    private const string Group = "Data";
    private static readonly WebPage s_guide = Guide.Lists;

    private static readonly string[] s_months = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

    public static GalleryPage[] All { get; } =
    [
        new("List", Group, Icons.List, "Items from top to bottom, each in a row with any content. A million of them cost no more than a few.")
        {
            Stage = static () =>
            {
                var list = CreateNumbers(100_000);
                list.Height = 200;
                return new Stage(
                    list,
                    Knob.Choice("SelectionMode", list.Bind.SelectionMode),
                    Knob.Number("RowHeight", list.Bind.RowHeight, 20, 80),
                    Knob.Index("CurrentIndex", () => list.CurrentIndex),
                    Knob.Switch("IsEnabled", list.Bind.IsEnabled)) { FillsWidth = true };
            },
            Examples =
            [
                new("Rows of different heights", "A row is as high as its content. The list measures only the rows that it shows.", static () => new ListView<int, int>(
                    new BindableList<int>(Enumerable.Range(1, 1000)),
                    static number => number)
                    {
                        ItemContent = static (number, _) => new VStack(
                            new TextBlock(() => $"Note {number.Value}"),
                            new TextBlock(() => string.Join(' ', Enumerable.Repeat("and more to say", 1 + (number.Value * 7 % 5)))).Color(ThemeColor.InkSoft)),
                        Name = "Notes",
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Height = 180,
                        ItemText = static number => $"Note {number}",
                    }),
                new("Groups", "The header of the group stays at the top until the next one pushes it away. A click on it closes the group.", static () => new ListView<int, int>(
                    new BindableList<int>(Enumerable.Range(1, 1000)),
                    static number => number)
                    {
                        ItemContent = static (number, _) => new TextBlock(() => $"Note {number.Value}"),
                        Name = "Notes in groups",
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Height = 180,
                        ItemText = static number => $"Note {number}",
                        ItemGroup = static number => s_months[(number - 1) / 90],
                        ClosedGroups = new(),
                        GroupOrder = static (a, b) => Array.IndexOf(s_months, a).CompareTo(Array.IndexOf(s_months, b)),
                    }),
                new("Items of a server", "The list asks for a page when somebody looks at it. Until then its rows are empty.", static () => new ListView<int, int>(
                    new PagedItems<int>(LoadAsync),
                    static number => number)
                    {
                        ItemContent = static (number, _) => new TextBlock(() => $"Customer {number.Value:N0}"),
                        Name = "Customers",
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Height = 180,
                        ItemText = static number => $"Customer {number:N0}",
                    }),
                new("Nothing there", "It says what is missing, and what to do about it.", static () => new ListView<string, string>(new BindableList<string>(), static text => text)
                {
                    ItemContent = static (text, _) => new TextBlock(() => text.Value),
                    Name = "Projects",
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Height = 120,
                    EmptyContent = static () => new VStack(new TextBlock("No projects yet").Color(ThemeColor.InkSoft), new Button("New project")) { Spacing = 8 },
                }),
            ],
            Sample = ("ListSample.cs", ListSample.Create),
            Keys =
            [
                ("Up, Down, Page Up, Page Down, Home, End", "Go to a row"),
                ("Letters", "Go to the next row that begins with them"),
                ("Space", "Selects the row"),
                ("Shift, Ctrl or ⌘ with these", "Select more than one"),
                ("A drag with the pointer", "Selects all rows that the rectangle touches"),
                ("Enter", "Opens the row, when it can be opened"),
            ],
            Guide = s_guide,
        },
        new("Tiles", Group, Icons.Grid, "Items side by side, such as the pictures in a folder. The tiles grow to fill the line, or keep the shape of their pictures.")
        {
            Stage = static () =>
            {
                var wall = new State<bool>(false);
                var tiles = CreatePhotos(wall);
                return new Stage(
                    tiles,
                    new Knob("As a wall", new Switch { Name = "As a wall" }.IsOn(wall)),
                    Knob.Number("TileWidth", tiles.Bind.TileWidth, 60, 240),
                    Knob.Number("Spacing", tiles.Bind.Spacing, 0, 24),
                    Knob.Number("RowHeight", tiles.Bind.RowHeight, 64, 200),
                    Knob.Choice("SelectionMode", tiles.Bind.SelectionMode),
                    Knob.Index("CurrentIndex", () => tiles.CurrentIndex),
                    Knob.Switch("IsEnabled", tiles.Bind.IsEnabled)) { FillsWidth = true };
            },
            Examples =
            [
                new("Groups", "The header of a group has a line of its own, and stays at the top.", static () =>
                {
                    var tiles = CreateTiles(400);
                    (tiles.Name, tiles.Height, tiles.HorizontalAlignment) = ("Notes in groups", 220, HorizontalAlignment.Stretch);
                    return tiles.GroupBy(static number => s_months[(number - 1) / 40]);
                }),
            ],
            Sample = ("TileSample.cs", TileSample.Create),
            Keys =
            [
                ("Left, Right", "Go to the tile beside this one"),
                ("Up, Down, Page Up, Page Down", "Go to the tile above or below"),
                ("Home, End", "Go to the first or the last tile"),
                ("Letters", "Go to the next tile that begins with them"),
                ("Space", "Selects the tile"),
                ("Shift, Ctrl or ⌘ with these", "Select more than one"),
                ("A drag from beside a tile", "Selects all tiles that the rectangle touches"),
                ("Enter", "Opens the tile, when it can be opened"),
            ],
            Guide = s_guide,
        },
        new("Tree", Group, Icons.Tree, "Items with others in them, such as projects, files or layers. Each row can have a second line, signs, a time, and buttons that appear when you point at it.")
        {
            Stage = Recording.CreateStage,
            Examples =
            [
                .. TreePage.Examples,
                new("Very deep", "With many levels they move closer together, so that there is always room for the names.", static () =>
                {
                    Entry? inner = null;
                    for (var i = 30; i > 0; i--)
                    {
                        inner = inner is null ? new Entry($"Level {i}") : new Entry($"Level {i}", inner);
                    }

                    var tree = CreateTree("Levels", new BindableList<Entry>([inner!]));
                    tree.Height = 28 * 9;
                    tree.RowHeight = 28;
                    tree.ShowsLines = true;
                    tree.Expanded.SetAll();
                    return tree;
                }),
                new("Millions of rows from a server", "Ten weather stations with a measurement for each hour of 40 years. The tree loads the page that you look at, and forgets it later.", StationArchive.Create),
            ],
            Sample = ("TreeWorkSample.cs", TreeWorkSample.Create),
            StartsWithSample = true,
            Keys =
            [
                ("Right", "Opens the item, or goes to the first one in it"),
                ("Left", "Closes the item, or goes to its parent"),
                ("Alt with Right or Left", "Opens or closes all in it, too"),
                ("F2", "Renames the item, when it can have another name"),
                ("Space", "Checks the item, when it has a check box"),
                ("Tab", "Goes to the buttons of the current row"),
                ("Enter", "Opens what the item stands for"),
            ],
            Guide = Guide.Trees,
        },
        new("Selection list", Group, PageIcons.SelectedRow, "A list with a check box for each item, and one for all of them.")
        {
            Stage = static () =>
            {
                var list = CreateMonths();
                list.Checked.Add(["March", "April"]);
                return new Stage(
                    list,
                    Knob.Switch("ShowsAll", list.Bind.ShowsAll),
                    Knob.Value("Checked", () => list.Checked.IsEmpty ? "None" : string.Join(", ", s_months.Where(list.Checked.Contains))),
                    Knob.Switch("IsEnabled", list.Bind.IsEnabled)) { FillsWidth = true };
            },
            Sample = ("SelectionListSample.cs", SelectionListSample.Create),
            Keys = [("Up, Down", "Goes to another item"), ("Space", "Turns its check on or off"), ("Tab", "Goes from the line for all to the items"), ("A letter", "Goes to the next item that begins with it")],
            Guide = Guide.Lists,
        },
        new("Data grid", Group, PageIcons.DataGrid, "Items in rows, with a column for each value. People can sort and filter them, change the columns, and edit the cells.")
        {
            Stage = static () =>
            {
                var grid = CreateFiles(100_000);
                grid.Height = 230;
                return new Stage(
                    grid,
                    Knob.Choice("SelectionMode", grid.Bind.SelectionMode),
                    Knob.Choice("SelectionUnit", grid.Bind.SelectionUnit),
                    Knob.Switch("ShowsFilters", grid.Bind.ShowsFilters),
                    Knob.Switch("ShowsFooter", grid.Bind.ShowsFooter),
                    Knob.Choice("FrozenColumns", grid.Bind.FrozenColumns, ("None", 0), ("One", 1), ("Two", 2)),
                    Knob.Value("CurrentColumn", () => grid.CurrentColumn?.Name ?? "None"),
                    Knob.Value("Sorts", () => grid.Sorts.Count == 0 ? "None" : string.Join(", ", grid.Sorts.Select(static sort => sort.Column.Name + (sort.IsDescending ? " \u2193" : " \u2191")))),
                    Knob.Switch("IsEnabled", grid.Bind.IsEnabled)) { FillsWidth = true };
            },
            Examples =
            [
                new("Columns without room", "A column with a priority goes when there is no room for it. Those without one stay, and the grid is scrolled to the side.", static () => new WrapStack(
                    CreatePlans("Narrow", 200),
                    CreatePlans("Wide", 340)) { Spacing = 20, LineSpacing = 12 }),
                new("Totals, and a title above several columns", "The footer counts all items that the filters leave. The first and the last column stay, and a month that costs more than 2,000 has a color.", CreateMonthCosts),
                new("Another control in each row", "A column can show each item as another column does: a number, a text, a check box, or nothing.", CreateOptions),
                new("Select cells, copy and paste", "Drag over some cells, or press Shift with the arrows. Copy them, and paste them on other days or into a spreadsheet. A day has at most 12 hours, so nobody can paste 13.", CreateHours),
                new("Controls in a column", "Any visual can be in a cell. It costs more than a text that the grid draws.", static () => new DataGrid<int, int>(new BindableList<int>(Enumerable.Range(1, 200)), static number => number)
                {
                    Name = "Copies",
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Height = 170,
                    Columns =
                    {
                        new TextColumn<int>("File", static number => $"copy-{number}.wav") { Width = Track.Share(1) },
                        new VisualColumn<int>("Progress", static number => new ProgressBar { Name = "Progress", Width = 120 }.Value(() => number.Value * 37 % 100 / 100d), static number => $"{number * 37 % 100} %"),
                        new VisualColumn<int>("Stop", static _ => new Button("Stop") { Kind = ButtonKind.Quiet }, static _ => null) { Title = "" },
                    },
                }),
                new("Groups that close", "The app has the names of the closed ones, and can keep them. The header says how many are in there.", static () =>
                {
                    var grid = CreateFiles(40);
                    (grid.Name, grid.Height, grid.HorizontalAlignment) = ("Files by state", 230, HorizontalAlignment.Stretch);
                    grid.ClosedGroups = new();
                    grid.ClosedGroups.Add("Clipped");
                    return grid.GroupBy(static file => file.State);
                }),
            ],
            Sample = ("DataGridSample.cs", DataGridSample.Create),
            Keys =
            [
                ("Up, Down, Page Up, Page Down, Home, End", "Go to a row"),
                ("Left, Right", "Go to a cell"),
                ("Enter, F2", "Write in the cell"),
                ("Enter, Tab, Escape", "While you write: take it, take it and go on, give it up"),
                ("Space", "Turns a check box on or off, otherwise selects the row"),
                ("At the header of a group: Left, Right, Space", "Close and open the group"),
                ("A drag with the pointer", "Selects all rows that the rectangle touches"),
                ("Ctrl or ⌘ with C", "Copies the selected rows, for a spreadsheet"),
                ("With cells: Shift and an arrow, or a drag", "Select several cells"),
                ("With cells: Ctrl or ⌘ with A, C and V", "Select all, copy and paste"),
                ("In the titles: Space, or Shift with it", "Sort by the column, or by one more"),
                ("In the titles: Ctrl or ⌘ with Left, Right", "Make the column narrower or wider, with Shift move it"),
            ],
            Guide = Guide.Grids,
        },
        new("Tree grid", Group, PageIcons.TreeGrid, "A data grid whose rows open and close: for items with several values and others inside, such as folders with their sizes, or a budget.")
        {
            Stage = static () =>
            {
                var grid = CreateWork();
                grid.Height = 250;
                return new Stage(
                    grid,
                    Knob.Choice("TreeColumn", grid.Bind.TreeColumn, ("First", null), ("Who", grid.Columns[1])),
                    Knob.Switch("ShowsFilters", grid.Bind.ShowsFilters),
                    Knob.Choice("FrozenColumns", grid.Bind.FrozenColumns, ("None", 0), ("One", 1)),
                    Knob.Choice("SelectionMode", grid.Bind.SelectionMode),
                    Knob.Value("Expanded", () => grid.Expanded.HasAll ? "All" : $"{grid.Expanded.Keys.Count}"),
                    Knob.Switch("IsEnabled", grid.Bind.IsEnabled)) { FillsWidth = true };
            },
            Examples =
            [
                new("A search keeps the parents", "The filter of a column opens what is around a find. Without it, the same rows are open as before.", static () =>
                {
                    var grid = CreateWork();
                    (grid.Height, grid.ShowsFilters, grid.HorizontalAlignment) = (190, true, HorizontalAlignment.Stretch);
                    grid.Columns[0].Filter = "tiles";
                    return grid;
                }),
                new("The folders of this computer", "Each one is read when somebody opens it. A click on a title sorts each folder by itself.", DiskFolders.Create),
            ],
            Sample = ("TreeGridSample.cs", TreeGridSample.Create),
            Keys =
            [
                ("Right", "In the column with the arrows: opens the item, or goes to the next cell"),
                ("Left", "In the column with the arrows: closes the item, or goes to the one around it"),
                ("Alt with Right or Left", "Opens or closes all in it, too"),
                ("Up, Down, Page Up, Page Down, Home, End", "Go to a row"),
                ("Enter, F2", "Write in the cell"),
            ],
            Guide = Guide.Grids,
        },
        new("Cell grid", Group, PageIcons.CellGrid, "Cells with the number of a row and a column, as in a spreadsheet. For rows that are items, such as files or people, use a data grid.")
        {
            Stage = static () =>
            {
                var grid = CellSheets.CreateSea(CultureInfo.InvariantCulture);
                grid.Height = 330;
                return new Stage(
                    grid,
                    Knob.Choice("Frozen", grid.Bind.Frozen, ("None", default), ("A row and a column", new CellPanes(1, 1)), ("Also at the end", new CellPanes(1, 1, 1, 1))),
                    Knob.Switch("ShowsLines", grid.Bind.ShowsLines),
                    Knob.Switch("ShowsColumnTitles", grid.Bind.ShowsColumnTitles),
                    Knob.Switch("ShowsRowTitles", grid.Bind.ShowsRowTitles),
                    Knob.Choice("SelectionMode", grid.Bind.SelectionMode),
                    Knob.Value("Cells", static () => "1,000,000,000"),
                    Knob.Value("Selected", () => grid.Selection.CountCells().ToString("N0", CultureInfo.InvariantCulture)),
                    Knob.Switch("IsEnabled", grid.Bind.IsEnabled)) { FillsWidth = true };
            },
            Examples =
            [
                new("Merged cells", "A talk takes as many rows as it lasts, and a break goes over all rooms.", static () =>
                {
                    var grid = CellSheets.CreateTimetable();
                    (grid.Height, grid.HorizontalAlignment) = (328, HorizontalAlignment.Stretch);
                    return grid;
                }),
                new("Groups of rows and columns", "The visitors of museums in thousands. The buttons at the edge show the quarters of a year and the cities of a country, or only their sums.", static () =>
                {
                    var grid = CellSheets.CreatePivot(CultureInfo.InvariantCulture);
                    (grid.Height, grid.HorizontalAlignment) = (404, HorizontalAlignment.Stretch);
                    return grid;
                }),
                new("From a server", "The electricity of 1,000 shops. The grid asks for the cells near the view, and shows bars until they are there.", static () =>
                {
                    var grid = CellSheets.CreateMeters(CultureInfo.InvariantCulture);
                    (grid.Height, grid.HorizontalAlignment) = (260, HorizontalAlignment.Stretch);
                    return grid;
                }),
                new("From a function", "One line is enough for cells that only show a text.", static () =>
                    new CellGrid(CellSource.Create(10_000, 10_000, static cell => ((cell.Row + 1) * (cell.Column + 1)).ToString("N0", CultureInfo.InvariantCulture)))
                    {
                        Name = "Products",
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Height = 200,
                    }),
            ],
            Sample = ("CellGridSample.cs", CellGridSample.Create),
            Keys =
            [
                ("Up, Down, Left, Right, Page Up, Page Down, Home, End", "Go to another cell. Alt+Page Up and Alt+Page Down go to the sides"),
                ("Ctrl+Up, Down, Left, Right", "Go to the next end of the filled cells"),
                ("Shift with any of them", "Selects up to there"),
                ("Ctrl+Space, Shift+Space, Ctrl+A", "Select whole columns, whole rows, everything"),
                ("Ctrl+C, Ctrl+X, Ctrl+V", "Copies the selected cells as a table, cuts and pastes them"),
                ("A letter, F2, Enter, Tab", "Begin a new value, go on with the old one, and write it"),
                ("Del", "Empties the selected cells"),
                ("Ctrl+D, Ctrl+R", "Fill the selected cells from the first row or column"),
                ("Ctrl+Z, Ctrl+Y", "Take a change back, and do it again"),
                ("Esc and then Tab", "Leaves the cells"),
                ("A drag, Shift+Click, Ctrl+Click", "Select a range, up to there, and one more or one less"),
                ("The handle at the corner of a selection", "Fills more cells: numbers count on, and all else is repeated"),
                ("The frame of a selection", "Moves the cells, and copies them with Ctrl"),
                ("A click on a title, or on the corner", "Selects the row, the column or everything"),
                ("Alt+Shift+Up, Alt+Shift+Down", "Close and open the group of rows, or else of columns, in which the cell is"),
                ("A drag at the end of a title", "Makes the row or the column larger or smaller"),
                ("A double click there", "Gives it the size of its content"),
            ],
            Guide = Guide.CellGrids,
        },
        new("Log", Group, PageIcons.Log, "The output of a running program. It follows the newest line until someone scrolls away, and takes 100,000 lines a second from any thread.")
        {
            Stage = static () =>
            {
                var log = CreateLog();
                log.Height = 200;
                return new Stage(
                    log,
                    Knob.Switch("IsFollowing", log.Bind.IsFollowing),
                    Knob.Choice("Wrapping", log.Bind.Wrapping),
                    Knob.Text("SearchText", log.Bind.SearchText!),
                    Knob.Switch("MatchesCase", log.Bind.MatchesCase),
                    Knob.Switch("ShowsTime", log.Bind.ShowsTime),
                    Knob.Number("SourceWidth", log.Bind.SourceWidth, 20, 200),
                    Knob.Switch("IsEnabled", log.Bind.IsEnabled)) { FillsWidth = true };
            },
            Examples =
            [
                new("New lines", "Who reads older lines stays there. The bar says how many are new, and goes to the end.", static () =>
                {
                    var log = CreateLog();
                    (log.Height, log.HorizontalAlignment, log.IsFollowing) = (160, HorizontalAlignment.Stretch, false);
                    return log;
                }),
                new("The colors of a program", "It can write colors and bold letters as in a terminal. All other sequences do nothing.", static () =>
                {
                    var log = new LogDocument();
                    log.Add("\e[1mxenoatom\e[0m on \e[35mmain\e[0m \e[33m2 changed\e[0m");
                    log.Add("\e[32m+ Add the log\e[0m");
                    log.Add("\e[31m- Remove the old one\e[0m");
                    log.Add("\e[30;42m PASS \e[0m 121 tests \e[2min 1.4 s\e[0m");
                    return new LogView(log) { Name = "Output", ShowsTime = false, HorizontalAlignment = HorizontalAlignment.Stretch, Height = 100 };
                }),
            ],
            Sample = ("LogSample.cs", LogSample.Create),
            Keys =
            [
                ("Up, Down, Page Up, Page Down, Home", "Go to a line, and stay there"),
                ("End", "Goes to the newest line and follows it"),
                ("Shift with these, or with Left and Right", "Selects text"),
                ("Ctrl+C or ⌘C", "Copies it"),
                ("F3, on a Mac also ⌘G", "Goes to the next match, and with Shift to the one before"),
            ],
            Guide = Guide.Logs,
        },
    ];

    private sealed record AudioFile(int Number, string Name, LampState Lamp, string State, double Size, int Rate);

    private sealed record Plan(string Name, string Room, int Seats, decimal Price);

    private sealed record MonthCosts(string Month, decimal Rent, decimal Power, decimal Food, decimal Trips)
    {
        public decimal Sum => Rent + Power + Food + Trips;
    }

    /// <summary>What a home costs in half a year.</summary>
    private static DataGrid<MonthCosts, string> CreateMonthCosts() => new(
        new BindableList<MonthCosts>(
        [
            new("January", 1_180, 142.6m, 486.35m, 0), new("February", 1_180, 131.2m, 452.1m, 96.5m), new("March", 1_180, 118.9m, 511.75m, 0),
            new("April", 1_180, 88.4m, 497.2m, 384), new("May", 1_215, 61.75m, 530.6m, 72.9m), new("June", 1_215, 54.3m, 468.45m, 1_240),
        ]), static costs => costs.Month)
    {
        Name = "Costs",
        HorizontalAlignment = HorizontalAlignment.Stretch,
        Height = 284,
        FrozenColumns = 1,
        FrozenColumnsAtEnd = 1,
        ShowsFooter = true,
        RowFill = static costs => costs.Sum > 2_000 ? ThemeColor.CautionSoft : null,
        Columns =
        {
            new TextColumn<MonthCosts>("Month", static costs => costs.Month) { Width = Track.Auto.Min(100), Footer = static () => "Together" },
            CreateMoney("Rent", "Every month", static costs => costs.Rent),
            CreateMoney("Power", "Every month", static costs => costs.Power),
            CreateMoney("Food", "As it comes", static costs => costs.Food),
            CreateMoney("Trips", "As it comes", static costs => costs.Trips),
            CreateMoney("Sum", null, static costs => costs.Sum),
        },
    };

    private static NumberColumn<MonthCosts, decimal> CreateMoney(string name, string? group, Func<MonthCosts, decimal> get)
        => new(name, get) { Group = group, Width = Track.Auto.Min(96), Format = "N2", Summary = NumberSummary.Sum };

    private sealed class Option(string name, object value)
    {
        public string Name => name;

        public object Value { get; set; } = value;
    }

    /// <summary>The settings of a recorder. Each value has the control that fits it.</summary>
    private static DataGrid<Option, string> CreateOptions()
    {
        var number = new NumberColumn<Option, int>("Number", static option => (int)option.Value) { Write = static (option, value) => option.Value = value };
        var text = new TextColumn<Option>("Text", static option => (string)option.Value) { Write = static (option, value) => option.Value = value };
        var check = new CheckColumn<Option>("Check", static option => (bool)option.Value) { Write = static (option, value) => option.Value = value, Align = TextAlign.Start };
        return new DataGrid<Option, string>(
        [
            new("Project", "Evening session"), new("Sample rate in Hz", 48_000), new("Count-in bars", 2), new("Record when a note comes", true), new("Keep all takes", false), new("Folder", "Recordings/2027"),
        ], static option => option.Name)
        {
            Name = "Options",
            Width = 360,
            Height = 226,
            Columns =
            {
                new TextColumn<Option>("Option", static option => option.Name) { Width = Track.Share(1) },
                new MixedColumn<Option>("Value", option => option.Value switch { int => number, string => text, bool => check, _ => null }) { Width = Track.Fixed(150) },
            },
        };
    }

    private sealed record WorkWeek(string Name, double Monday, double Tuesday, double Wednesday, double Thursday, double Friday)
    {
        public double Sum => Monday + Tuesday + Wednesday + Thursday + Friday;
    }

    /// <summary>The hours of some people, whose cells somebody copies and pastes.</summary>
    private static DataGrid<WorkWeek, string> CreateHours()
    {
        var weeks = new BindableList<WorkWeek>(
        [
            new("Aiko", 8, 8, 7.5, 8, 6), new("Ines", 6, 6, 0, 6, 6), new("Lena", 8, 9, 8, 8.5, 5), new("Marek", 0, 8, 8, 8, 8), new("Tomás", 7, 7, 7, 7, 7),
        ]);
        return new DataGrid<WorkWeek, string>(weeks, static week => week.Name)
        {
            Name = "Hours",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MaxWidth = 560,
            Height = 220,
            SelectionUnit = DataGridSelectionUnit.Cells,
            FrozenColumns = 1,
            FrozenColumnsAtEnd = 1,
            ShowsFooter = true,
            Columns =
            {
                new TextColumn<WorkWeek>("Who", static week => week.Name) { Width = Track.Share(1).Min(90), Footer = static () => "Together" },
                CreateDay("Mon", static week => week.Monday, static (week, hours) => week with { Monday = hours }),
                CreateDay("Tue", static week => week.Tuesday, static (week, hours) => week with { Tuesday = hours }),
                CreateDay("Wed", static week => week.Wednesday, static (week, hours) => week with { Wednesday = hours }),
                CreateDay("Thu", static week => week.Thursday, static (week, hours) => week with { Thursday = hours }),
                CreateDay("Fri", static week => week.Friday, static (week, hours) => week with { Friday = hours }),
                new NumberColumn<WorkWeek, double>("Sum", static week => week.Sum) { Format = "0.0", Summary = NumberSummary.Sum },
            },
        };

        NumberColumn<WorkWeek, double> CreateDay(string title, Func<WorkWeek, double> get, Func<WorkWeek, double, WorkWeek> set) => new(title, get)
        {
            Format = "0.0",
            Width = Track.Fixed(64),
            Summary = NumberSummary.Sum,
            Write = (week, hours) => weeks[weeks.IndexOf(week)] = set(week, hours),
            Validate = static hours => hours is >= 0 and <= 12 ? null : "Use 0 to 12.",
        };
    }

    private static DataGrid<AudioFile, int> CreateFiles(int count) => new(
        new BindableList<AudioFile>(Enumerable.Range(1, count).Select(static i => new AudioFile(i, $"take-{i}.wav", i % 7 == 0 ? LampState.Fault : LampState.Ok, i % 7 == 0 ? "Clipped" : "Good", i * 37 % 900 / 10d, i % 3 == 0 ? 96 : 48))),
        static file => file.Number)
    {
        Name = "Files",
        Columns =
        {
            new TextColumn<AudioFile>("Name", static file => file.Name) { Width = Track.Share(1).Min(120), Footer = () => $"{count:N0} files" },
            new LampColumn<AudioFile>("State", static file => file.Lamp, static file => file.State),
            new NumberColumn<AudioFile, double>("Size", static file => file.Size) { Format = "0.0", Unit = "MB", Summary = NumberSummary.Sum },
            new NumberColumn<AudioFile, int>("Rate", static file => file.Rate) { Unit = "kHz" },
        },
    };

    private sealed record Work(int Id, string Name, string Who, int Days, decimal Price, double Done, params Work[] Parts)
    {
        public BindableList<Work>? Inside { get; } = Parts.Length == 0 ? null : [.. Parts];

        // It is made once, and not each time that a row is drawn.
        public string State { get; } = Done >= 1 ? "Done" : Done > 0 ? $"{Done * 100:0} %" : "Later";
    }

    /// <summary>The works in a house, with what they cost.</summary>
    private static DataGrid<Work, int> CreateWork()
    {
        var grid = new DataGrid<Work, int>(
        [
            new(1, "Kitchen", "Ines", 34, 21_480, .62,
                new(2, "Plumbing", "Marek", 6, 3_250, 1, new Work(3, "New pipes", "Marek", 4, 2_400, 1), new Work(4, "Sink and tap", "Marek", 2, 850, 1)),
                new(5, "Wiring", "Aiko", 5, 2_780, .8),
                new(6, "Floor tiles", "Tomás", 7, 4_950, .35),
                new(7, "Cupboards", "Ines", 16, 10_500, .4)),
            new(8, "Bathroom", "Tomás", 21, 13_900, .15,
                new(9, "Wall tiles", "Tomás", 9, 5_600, .25),
                new(10, "Shower", "Marek", 5, 4_100, 0),
                new(11, "Window", "Ines", 7, 4_200, .2)),
            new(12, "Roof", "Lena", 18, 27_300, 1),
            new(13, "Garden", "Lena", 9, 6_450, 0, new Work(14, "Terrace", "Lena", 6, 5_200, 0), new Work(15, "Apple trees", "Ines", 3, 1_250, 0)),
        ], static work => work.Id, static work => work.Inside)
        {
            Name = "Works",
            Columns =
            {
                new TextColumn<Work>("Work", static work => work.Name) { Width = Track.Share(1).Min(150), Icon = static work => work.Inside is null ? Icons.Tool : Icons.Home },
                new TextColumn<Work>("Who", static work => work.Who) { Width = Track.Fixed(110), Priority = 1 },
                new NumberColumn<Work, int>("Days", static work => work.Days) { Width = Track.Fixed(64), Priority = 2 },
                new NumberColumn<Work, decimal>("Price", static work => work.Price) { Format = "N0", Unit = "€" },
                new LampColumn<Work>("State", static work => work.Done >= 1 ? LampState.Ok : work.Done > 0 ? LampState.Busy : LampState.Off, static work => work.State) { Priority = 1 },
            },
        };
        grid.Expanded.Add([1, 2]);
        return grid;
    }

    private static DataGrid<Plan, string> CreatePlans(string name, double width) => new(
        new BindableList<Plan>([new("Studio A", "Ground floor", 12, 80), new("Studio B", "First floor", 6, 45.5m), new("Booth", "First floor", 1, 20)]),
        static plan => plan.Name)
    {
        Name = name,
        Width = width,
        Height = 130,
        Columns =
        {
            new TextColumn<Plan>("Name", static plan => plan.Name) { Width = Track.Share(1).Min(90) },
            new TextColumn<Plan>("Where", static plan => plan.Room) { Priority = 2 },
            new NumberColumn<Plan, int>("Seats", static plan => plan.Seats) { Priority = 1 },
            new NumberColumn<Plan, decimal>("Price", static plan => plan.Price) { Format = "0.00", Unit = "€" },
        },
    };

    /// <summary>A server that needs half a second for each page after the first one.</summary>
    private static async Task<Page<int>> LoadAsync(PageRequest request, CancellationToken cancellationToken)
    {
        const int total = 100_000;
        if (request.Start > 0)
        {
            await Task.Delay(TimeSpan.FromSeconds(.5), Application.Current.TimeProvider, cancellationToken);
        }

        return new Page<int>([.. Enumerable.Range(request.Start + 1, Math.Clamp(total - request.Start, 0, request.Count))], total);
    }

    private static LogView CreateLog()
    {
        var log = new LogDocument();
        var start = new DateTimeOffset(2026, 12, 30, 21, 47, 2, 114, TimeSpan.Zero);
        for (var i = 0; i < 4; i++)
        {
            var time = start.AddSeconds(4 * i);
            log.Add(LogSeverity.Debug, time, "network", "Scan of 11 channels");
            log.Add(LogSeverity.Info, time.AddMilliseconds(246), "network", "Wi-Fi: joined \"cedar\", channel 36");
            log.Add(LogSeverity.Info, time.AddMilliseconds(893), "packages", $"Update 1.8.{i}: all of the 64 files are copied and checked, and none of them has changed since");
            log.Add(LogSeverity.Warning, time.AddMilliseconds(1398), "printing", "No printer answers on the network");
            log.Add(LogSeverity.Error, time.AddMilliseconds(1399), "printing", "Stopped after 3 tries");
        }

        return new LogView(log) { Name = "Messages" };
    }

    private static TreeView<Entry, string> CreateTree(string name, BindableList<Entry> entries) => new(entries, static entry => entry.Key, static entry => entry.Children)
    {
        Name = name,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        ItemText = static entry => entry.Name.Value,
        ItemIcon = static entry => entry.Children is null ? Icons.File : Icons.Folder,
    };

    private static ListView<int, int> CreateNumbers(int count) => new(
        new BindableList<int>(Enumerable.Range(1, count)),
        static number => number)
    {
        ItemContent = static (number, _) => new TextBlock(() => $"{number.Value:N0}"),
        Name = "Numbers",
        RowHeight = 28,
        ItemText = static number => number.ToString(CultureInfo.InvariantCulture),
    };

    internal static TileView<int, int> CreatePhotos(State<bool> wall)
    {
        // Each tile has its own key, even when it shows the same file.
        var items = new BindableList<int>(Enumerable.Range(0, 60));
        var tiles = new TileView<int, int>(items, static i => i)
        {
            ItemContent = (item, _) => CreateTile(item),
            Name = "Photos",
            ItemText = static i => Photo(i).Name,
            SelectionMode = SelectionMode.Several,
            Height = 390,
            TileWidth = 144,
            RowHeight = 122,
        };
        return tiles.ShapeBy(() => wall.Value ? static i => Photo(i).Shape : null)
            .TilePadding(() => new InsetsF64(wall.Value ? 0 : 5));

        static SamplePhoto Photo(int index) => SamplePhoto.All[index % SamplePhoto.All.Length];

        Visual CreateTile(State<int> item) => new VStack(
            new Image { Fit = ImageFit.Cover, HorizontalAlignment = HorizontalAlignment.Stretch }
                .Path(() => Photo(item.Value).Path)
                .Name(() => Photo(item.Value).Description)
                .Grow(1).Shrink(1),
            new TextBlock(() => Photo(item.Value).Name) { Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End }
                .IsVisible(() => !wall.Value))
            { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
    }

    private static TileView<int, int> CreateTiles(int count) => new(
        new BindableList<int>(Enumerable.Range(1, count)),
        static number => number)
    {
        ItemContent = static (number, _) => new VStack(new Icon(Icons.File), new TextBlock(() => $"Note {number.Value:N0}")) { Spacing = 6 },
        Name = "Notes",
        TileWidth = 110,
        ItemText = static number => $"Note {number}",
    };

    private static SelectionList<string, string> CreateMonths() => new(new BindableList<string>(s_months), static month => month) { Name = "Months", ShowsAll = true, Height = 200 };

    private sealed class Entry(string name, params Entry[]? children)
    {
        public string Key { get; } = name;

        public State<string> Name { get; } = new(name);

        public BindableList<Entry>? Children { get; } = children is null ? null : new BindableList<Entry>(children);
    }
}
