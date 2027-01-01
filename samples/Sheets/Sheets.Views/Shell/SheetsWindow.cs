// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using Sheets.Views;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace Sheets.Shell;

/// <summary>The window of the app: the sheets as tabs in the title, the tools and the formula above the cells, and what the selected cells are together at the right.</summary>
public sealed class SheetsWindow
{
    private const double RoomForPane = 980;
    private const double Seam = 3;

    private readonly Application _application = Application.Current;
    private readonly Window _window;
    private readonly BookView _view;
    private readonly SheetActions _actions;
    private readonly TabView _tabs;
    private readonly Dictionary<Sheet, Tab> _tabOf = [];
    private readonly State<bool> _showsPane = new(true);
    private readonly CommandPalette _palette = new();

    private SheetsWindow(Workbook book, string name)
    {
        _window = new Window(name) { Width = 1500, Height = 900, MinWidth = 420, MinHeight = 320, PlacementKey = "main", Background = ThemeColor.Chassis };
        var bar = new TextArea { Name = "Formula", MinRows = 1, MaxRows = 6, HorizontalAlignment = HorizontalAlignment.Stretch };
        _view = new BookView(book, bar) { Say = text => Toast.Show(_window, text) };
        _actions = new SheetActions(_view);
        _tabs = new TabView { HasContentApart = true, Padding = default, NewTabCommand = _actions.NewSheet, CanCloseTabs = false, CanMoveTabs = false, Name = "Sheets" };
        _view.Grid.EditParts.Add(_tabs);
        _view.Grid.ContextMenu(_actions.CreateMenu());
        UpdateTabs();
        _tabs.SelectionChanged += (_, _) => ShowSelectedTab();
        _window.Watch(() => (_view.Sheet, string.Join('\n', book.Sheets.Select(static sheet => sheet.Name))), _ => UpdateTabs());

        var showPane = new Command("Show sums and chart", () => _showsPane.Value = !_showsPane.Value) { Icon = Icons.ChartBar, Gesture = KeyGesture.Primary(Key.P), CheckedWhen = () => HasPane, CanExecute = () => HasRoomForPane };
        var palette = new Command("Run a command", () => _palette.Open(_window)) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.K) };
        AddCommands(showPane, palette);

        var content = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
            .Top(_actions.CreateTools(showPane, palette).Margin(new InsetsF64(10, 8, 10, 6)))
            .Top(CreateFormulaBar(bar).Margin(new InsetsF64(10, 0, 10, 8)))
            .Center(_view.Grid);
        var selection = new SelectionPane(_view, _actions.AddChart);
        var pane = new If(() => HasPane, () => new Plate(selection.Visual) { Padding = default, Margin = new InsetsF64(Seam, 0, Seam, 0) }.Width(() => 320 * _application.Theme.TextScale));
        _window.TitleBar = CreateTitleBar(name);

        // In the order in which Tab goes through them.
        _window.Content = new Grid()
            .Columns(Track.Share(1), Track.Auto)
            .Rows(Track.Share(1), Track.Auto)
            .Cell(0, 0, new Plate(content) { Padding = default, Margin = new InsetsF64(Seam, 0, 0, 0) })
            .Cell(0, 1, pane)
            .Cell(1, 0, 1, 2, CreateStatusBar());

        // The keys work in the cells whenever they work nowhere else.
        _window.Watch(() => (_window.FocusedVisual is null, _view.Grid.Size.Height > 0), state =>
        {
            if (state is (true, true))
            {
                _ = _view.Grid.Focus();
            }
        });
    }

    private bool HasRoomForPane => _window.Size.Width / _application.Theme.TextScale >= RoomForPane;

    private bool HasPane => _showsPane.Value && HasRoomForPane;

    internal BookView View => _view;

    internal SheetActions Actions => _actions;

    internal TabView Tabs => _tabs;

    /// <summary>Creates the window.</summary>
    /// <param name="book">The document.</param>
    /// <param name="name">Its name.</param>
    /// <returns>The window.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static Window Create(Workbook book, string name) => Create(book, name, out _);

    internal static Window Create(Workbook book, string name, out SheetsWindow sheets)
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(name);
        sheets = new SheetsWindow(book, name);
        return sheets._window;
    }

    private TitleBar CreateTitleBar(string name)
    {
        var bar = new TitleBar { Title = "", HorizontalAlignment = HorizontalAlignment.Stretch };
        var sign = new HStack(
            new AppSign(),
            new TextBlock(name) { Kind = TextKind.Subheading, MaxLines = 1 }) { Spacing = 9, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(0, 0, 18, 0) };
        bar.Content = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }.Left(sign).Center(_tabs);
        return bar;
    }

    private EdgeLayout CreateFormulaBar(TextArea bar)
    {
        var name = new TextBox { Name = "Name of the cells", VerticalAlignment = VerticalAlignment.Top };
        name.Width(() => 112 * _application.Theme.TextScale);
        name.Watch(() => _view.SelectionName, text => name.Text = text);
        name.Submitted += (_, _) =>
        {
            if (!_view.GoTo(name.Text))
            {
                _view.Say($"There are no cells with the name {name.Text}. Write one such as B7, or A1:C9.");
                name.Text = _view.SelectionName;
            }
        };
        var sign = new Icon(SheetIcons.Function) { Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Top, Margin = new InsetsF64(10, 8, 8, 0) };
        return new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }.Left(name).Left(sign).Center(bar);
    }

    private StatusBar CreateStatusBar()
    {
        var grid = _view.Grid;
        var mode = new StatusItem("").Text(() => grid.IsEditing ? "Writing" : _view.Book.History.UndoName is { } last ? $"Last step: {last}" : "Ready");
        return new StatusBar(mode).End(
            new StatusItem("Average").Value(() => _view.Facts is var facts ? facts.Write(facts.Mean) : "").IsVisible(() => HasSum()),
            new StatusItem("Count").Value(() => $"{_view.Facts.Numbers:N0}").IsVisible(() => HasSum()),
            new StatusItem("Sum").Value(() => _view.Facts is var facts ? facts.Write(facts.Sum) : "").IsVisible(() => HasSum()));

        // The pane at the right says it too.
        bool HasSum() => !HasPane && _view.Facts is { HasSum: true, Numbers: > 1 };
    }

    private void AddCommands(Command pane, Command palette)
    {
        var next = new Command("Next sheet", () => GoToSheet(1)) { Icon = Icons.Right, Gesture = new KeyGesture(Key.PageDown, KeyModifiers.Control), CanExecute = () => _view.Book.Sheets.Count > 1 };
        var previous = new Command("Sheet before", () => GoToSheet(-1)) { Icon = Icons.Left, Gesture = new KeyGesture(Key.PageUp, KeyModifiers.Control), CanExecute = () => _view.Book.Sheets.Count > 1 };
        Command[] view = [_actions.Open, _actions.Save, _actions.NewSheet, next, previous, _actions.Freeze, pane];
        foreach (var command in (Command[])[.. _actions.OfCells, .. view, palette])
        {
            _window.Commands.Add(command);
        }

        // Many people know this key for it. The menus show the other one.
        _window.Commands.Add(new Command("Redo", _view.Redo) { Gesture = new KeyGesture(Key.Y, KeyModifiers.Control), CanExecute = () => _actions.Redo.IsEnabled });
        _palette.Add("Cells", () => _actions.OfCells).Add("View", () => view);
    }

    private void GoToSheet(int step)
    {
        var sheets = _view.Book.Sheets;
        for (var i = 0; i < sheets.Count; i++)
        {
            if (ReferenceEquals(sheets[i], _view.Sheet))
            {
                _tabs.SelectedTab = _tabOf[sheets[(i + step + sheets.Count) % sheets.Count]];
                ShowSelectedTab();
                return;
            }
        }
    }

    private void ShowSelectedTab()
    {
        if (_tabOf.FirstOrDefault(pair => ReferenceEquals(pair.Value, _tabs.SelectedTab)).Key is { } sheet && !ReferenceEquals(sheet, _view.Sheet))
        {
            _view.Show(sheet);
        }

        // Somebody who writes a formula goes on with it in the other sheet.
        _ = _view.Grid.Editor is CellTextEditor editor ? editor.ActiveField.Focus() : _view.Grid.Focus();
    }

    /// <summary>Makes the tabs those of the document, which also changes with each step that is taken back.</summary>
    private void UpdateTabs()
    {
        var sheets = _view.Book.Sheets;
        foreach (var gone in _tabOf.Keys.Where(sheet => !sheets.Contains(sheet)).ToArray())
        {
            _ = _tabs.Remove(_tabOf[gone]);
            _tabOf.Remove(gone);
        }

        for (var i = 0; i < sheets.Count; i++)
        {
            var sheet = sheets[i];
            if (!_tabOf.ContainsKey(sheet))
            {
                var tab = new Tab("", new ZStack()) { CanClose = false }.Text(() => sheet.Name).Tint(() => sheet.Color is SheetColor.None or SheetColor.Grey ? null : SheetHues.Get(sheet.Color)).ContextMenu(() => _actions.CreateMenu(sheet));
                _tabOf.Add(sheet, tab);
                _tabs.Insert(i, tab);
            }
        }

        if (sheets.Contains(_view.Sheet))
        {
            _tabs.SelectedTab = _tabOf[_view.Sheet];
        }
    }

    /// <summary>The sign of the app.</summary>
    private sealed class AppSign : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(context.RoundUp(new SizeF64(context.Sizes.Icon * 1.4, context.Sizes.Icon * 1.4)));

        protected override void OnRender(DrawContext context)
        {
            var side = context.Bounds.Width;
            context.Fill(context.Bounds, side * .28, ThemeColor.Accent);
            context.Icon(Icons.Grid, RectF64.FromSize(side * .19, side * .19, side * .62, side * .62), ThemeColor.OnAccent);
        }
    }
}
