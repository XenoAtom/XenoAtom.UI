// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace Sheets.Views;

/// <summary>The commands of the window, and the tools above the sheet.</summary>
internal sealed class SheetActions
{
    private readonly BookView _view;

    public SheetActions(BookView view)
    {
        _view = view;
        var (grid, history) = (view.Grid, view.Book.History);

        // While somebody writes, Ctrl+Z takes back letters.
        Undo = new Command("Undo", view.Undo) { Icon = Icons.Undo, Gesture = KeyGesture.Primary(Key.Z), CanExecute = () => !grid.IsEditing && history.UndoName is not null };
        Redo = new Command("Redo", view.Redo) { Icon = Icons.Redo, Gesture = KeyGesture.Primary(Key.Z, KeyModifiers.Shift), CanExecute = () => !grid.IsEditing && history.RedoName is not null };
        Bold = new Command("Bold", () =>
        {
            var isBold = !view.Look.IsBold;
            view.ChangeLook(isBold ? "Bold" : "Not bold", look => look with { IsBold = isBold });
        }) { Icon = Icons.Bold, Gesture = KeyGesture.Primary(Key.B), CheckedWhen = () => view.Look.IsBold };
        Fewer = new Command("Fewer decimals", () => view.ChangeLook("Fewer decimals", static look => look with { Number = look.Number.WithDecimals(-1) })) { Icon = SheetIcons.FewerDecimals, IsRepeatable = true };
        More = new Command("More decimals", () => view.ChangeLook("More decimals", static look => look with { Number = look.Number.WithDecimals(1) })) { Icon = SheetIcons.MoreDecimals, IsRepeatable = true };
        Left = CreateAlign("Align at the start", Icons.AlignLeft, TextAlign.Start);
        Center = CreateAlign("Center", Icons.AlignCenter, TextAlign.Center);
        Right = CreateAlign("Align at the end", Icons.AlignRight, TextAlign.End);
        Wrap = new Command("Wrap long texts", () =>
        {
            var wraps = !view.Look.Wraps;
            view.ChangeLook(wraps ? "Wrap long texts" : "Texts in one line", look => look with { Wraps = wraps });
        }) { Icon = SheetIcons.Wrap, CheckedWhen = () => view.Look.Wraps };
        Merge = new Command("Merge cells", view.ToggleMerged) { Icon = SheetIcons.Merge, CheckedWhen = () => view.IsMerged, CanExecute = () => view.CanMerge };
        Freeze = new Command("Keep titles in view", view.ToggleFrozen) { Icon = SheetIcons.Freeze, CheckedWhen = () => view.Sheet.Frozen != default };
        Sum = new Command("Sum", view.WriteSum) { Icon = SheetIcons.Sum, Gesture = new KeyGesture(Key.Equal, KeyModifiers.Alt), Importance = CommandImportance.High };
        Cut = new Command("Cut", () => grid.CutAsync()) { Icon = Icons.Cut };
        Copy = new Command("Copy", () => grid.CopyAsync()) { Icon = Icons.Copy };
        Paste = new Command("Paste", () => grid.PasteAsync()) { Icon = Icons.Paste };
        Clear = new Command("Clear", () => { _ = grid.Clear(); }) { Icon = Icons.Trash };
        NewSheet = new Command("New sheet", view.AddSheet) { Icon = Icons.Plus };
        InsertRows = new Command("Insert rows above", () => view.InsertLines(isRow: true)) { Icon = SheetIcons.InsertRows, CanExecute = () => view.CanChangeLines(isRow: true) };
        InsertColumns = new Command("Insert columns before", () => view.InsertLines(isRow: false)) { Icon = SheetIcons.InsertColumns, CanExecute = () => view.CanChangeLines(isRow: false) };
        RemoveRows = new Command("Delete rows", () => view.RemoveLines(isRow: true)) { Icon = SheetIcons.RemoveRows, CanExecute = () => view.CanChangeLines(isRow: true) };
        RemoveColumns = new Command("Delete columns", () => view.RemoveLines(isRow: false)) { Icon = SheetIcons.RemoveColumns, CanExecute = () => view.CanChangeLines(isRow: false) };
        SortUp = new Command("Sort ascending", () => view.Sort(isDescending: false)) { Icon = SheetIcons.SortUp, CanExecute = () => !grid.IsEditing };
        SortDown = new Command("Sort descending", () => view.Sort(isDescending: true)) { Icon = SheetIcons.SortDown, CanExecute = () => !grid.IsEditing };
        AddChart = new Command("Put the chart on the sheet", view.AddChart) { Icon = Icons.Pin, CanExecute = () => !grid.IsEditing && view.Chart is not null };
        Open = new Command("Open a CSV file", view.OpenAsync) { Icon = Icons.FolderOpen, Gesture = KeyGesture.Primary(Key.O), CanExecute = () => !grid.IsEditing };
        Save = new Command("Save the sheet as CSV", view.SaveAsync) { Icon = Icons.Save, Gesture = KeyGesture.Primary(Key.S), CanExecute = () => !grid.IsEditing };
    }

    public Command Undo { get; }

    public Command Redo { get; }

    public Command Bold { get; }

    public Command Fewer { get; }

    public Command More { get; }

    public Command Left { get; }

    public Command Center { get; }

    public Command Right { get; }

    public Command Wrap { get; }

    public Command Merge { get; }

    public Command Freeze { get; }

    public Command Sum { get; }

    public Command Cut { get; }

    public Command Copy { get; }

    public Command Paste { get; }

    public Command Clear { get; }

    public Command NewSheet { get; }

    public Command InsertRows { get; }

    public Command InsertColumns { get; }

    public Command RemoveRows { get; }

    public Command RemoveColumns { get; }

    public Command SortUp { get; }

    public Command SortDown { get; }

    public Command AddChart { get; }

    public Command Open { get; }

    public Command Save { get; }

    /// <summary>Gets what changes the cells.</summary>
    public IEnumerable<Command> OfCells => [Undo, Redo, Sum, Bold, Fewer, More, Left, Center, Right, Wrap, Merge, Clear, InsertRows, InsertColumns, RemoveRows, RemoveColumns, SortUp, SortDown, AddChart];

    /// <summary>Makes the row of tools.</summary>
    /// <param name="last">What stands at the end.</param>
    public ToolBar CreateTools(params ReadOnlySpan<Command> last)
    {
        var bar = new ToolBar([Undo, Redo]) { Name = "Tools", HorizontalAlignment = HorizontalAlignment.Stretch };
        bar.BeginGroup();
        var kinds = new Select<NumberKind>(NumberKind.General, GetName, NumberKind.General, NumberKind.Number, NumberKind.Money, NumberKind.Percent, NumberKind.Date) { Name = "How numbers are written" };
        kinds.Value(() => _view.Look.Number.Kind);
        bar.Add(kinds.OnChosen(e =>
        {
            var kind = e.Value;
            _view.ChangeLook(GetName(kind), look => look with { Number = GetLook(kind) });
            _ = _view.Grid.Focus();
        }));
        bar.Add(Fewer);
        bar.Add(More);
        bar.BeginGroup();
        bar.Add(Bold);
        bar.Add(CreateColors("Text color", SheetIcons.TextColor, static look => look.Ink, static (look, color) => look with { Ink = color }));
        bar.Add(CreateColors("Cell color", SheetIcons.Ground, static look => look.Ground, static (look, color) => look with { Ground = color }));
        bar.Add(CreateBorders());
        bar.BeginGroup();
        foreach (var command in (Command[])[Left, Center, Right, Wrap, Merge])
        {
            bar.Add(command);
        }

        bar.BeginGroup();
        bar.Add(Sum);
        bar.Add(SortUp);
        bar.Add(SortDown);
        bar.Add(Freeze);
        bar.BeginGroup();
        bar.Add(Open);
        bar.Add(Save);
        bar.BeginGroup();
        foreach (var command in last)
        {
            bar.Add(command);
        }

        return bar;
    }

    /// <summary>Makes the menu of the cells.</summary>
    public Menu CreateMenu() => new(new MenuItem(Cut), new MenuItem(Copy), new MenuItem(Paste), new MenuItem(Clear), new MenuSeparator(),
        new MenuItem(InsertRows), new MenuItem(InsertColumns), new MenuItem(RemoveRows), new MenuItem(RemoveColumns), new MenuSeparator(),
        new MenuItem(SortUp), new MenuItem(SortDown), new MenuSeparator(),
        new MenuItem(Sum), new MenuItem(Bold), new MenuItem(Merge), new MenuItem(Freeze));

    /// <summary>Makes the menu of the tab of a sheet.</summary>
    public Menu CreateMenu(Sheet sheet)
    {
        var colors = new MenuItem("Color");
        foreach (var color in Enum.GetValues<SheetColor>())
        {
            colors.Submenu!.Add(new MenuItem(new Command(Swatch.GetName(color), () => _view.SetColor(sheet, color)) { CheckedWhen = () => sheet.Color == color }));
        }

        return new Menu(
            new MenuItem("Rename", () => _view.RenameAsync(sheet)) { Icon = Icons.Edit },
            colors,
            new MenuSeparator(),
            new MenuItem(new Command("Delete", () => _view.RemoveSheet(sheet)) { Icon = Icons.Trash, CanExecute = () => !_view.Grid.IsEditing && _view.Book.Sheets.Count > 1 }) { IsDanger = true });
    }

    private static string GetName(NumberKind kind) => kind switch
    {
        NumberKind.Number => "Number",
        NumberKind.Money => "Money",
        NumberKind.Percent => "Percent",
        NumberKind.Date => "Date",
        _ => "General",
    };

    private static NumberLook GetLook(NumberKind kind) => kind switch
    {
        NumberKind.Number => new NumberLook(kind, 2),
        NumberKind.Money => new NumberLook(kind, 2, "\u20ac"),
        NumberKind.Percent => new NumberLook(kind, 1),
        _ => new NumberLook(kind),
    };

    private Command CreateAlign(string text, IconData icon, TextAlign align)
        => new(text, () =>
        {
            // The same again lets a number stand at the end and a text at the start.
            TextAlign? wanted = _view.Look.Align == align ? null : align;
            _view.ChangeLook(text, look => look with { Align = wanted });
        }) { Icon = icon, CheckedWhen = () => _view.Look.Align == align };

    private Button CreateColors(string name, IconData icon, Func<CellLook, SheetColor> get, Func<CellLook, SheetColor, CellLook> set)
    {
        Popup? popup = null;
        var button = new Button(new ColorSign(icon, () => get(_view.Look))) { Name = name, Kind = ButtonKind.Quiet };
        _ = button.Tooltip(name);
        return button.Click(() =>
        {
            var row = new HStack { Spacing = 4 };
            foreach (var color in Enum.GetValues<SheetColor>())
            {
                var choice = new Swatch(color, () => get(_view.Look) == color, () =>
                {
                    popup!.Close();
                    _view.ChangeLook(name, look => set(look, color));
                    _ = _view.Grid.Focus();
                });
                row.Add(choice);
            }

            popup = new Popup(row) { Padding = new InsetsF64(10) };
            popup.Open(button);
        });
    }

    private Button CreateBorders()
    {
        var menu = new Menu(
            Create("Line below", CellEdges.Bottom, CellLine.Thin),
            Create("Line above", CellEdges.Top, CellLine.Thin),
            Create("Double line below", CellEdges.Bottom, CellLine.Double),
            new MenuSeparator(),
            Create("All lines", CellEdges.All, CellLine.Thin),
            new MenuItem("Frame", () => _view.ChangeLook("Frame", static (cell, range, look) => look with
            {
                Edges = (cell.Row == range.Row ? CellEdges.Top : 0) | (cell.Row == range.RowEnd - 1 ? CellEdges.Bottom : 0) | (cell.Column == range.Column ? CellEdges.Start : 0) | (cell.Column == range.ColumnEnd - 1 ? CellEdges.End : 0),
                Line = CellLine.Medium,
            })),
            new MenuSeparator(),
            new MenuItem("No lines", () => _view.ChangeLook("No lines", static look => look with { Edges = CellEdges.None })));
        var button = new Button(new Icon(SheetIcons.Borders)) { Name = "Lines", Kind = ButtonKind.Quiet };
        _ = button.Tooltip("Lines");
        return button.Click(() => menu.Open(button));

        MenuItem Create(string text, CellEdges edges, CellLine line) => new(text, () => _view.ChangeLook(text, look => look with { Edges = edges == CellEdges.All ? edges : look.Edges | edges, Line = line }));
    }

    /// <summary>A sign with the color that the active cell has below it.</summary>
    private sealed class ColorSign(IconData icon, Func<SheetColor> get) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(context.Sizes.Icon, context.Sizes.Icon));

        protected override void OnRender(DrawContext context)
        {
            var (bounds, color) = (context.Bounds, get());
            var side = bounds.Width;
            context.Icon(icon, RectF64.FromSize(side * .08, 0, side * .84, side * .84), ThemeColor.Inherited);
            context.Fill(RectF64.FromSize(side * .08, side * .87, side * .84, Math.Max(2, side * .15)), 1, color == SheetColor.None ? ThemeColor.InkFaint : SheetHues.Get(color));
        }
    }
}

/// <summary>A color that somebody can choose.</summary>
internal sealed class Swatch(SheetColor color, Func<bool> isOn, Action press) : Pressable
{
    private static readonly string[] s_names = ["No color", "Grey", "Blue", "Green", "Yellow", "Orange", "Red", "Violet"];

    protected override bool TakesEnter => true;

    protected override int FadingStates => 0;

    protected override void OnPress() => press();

    protected override ControlRenderer GetRenderer(Skin skin) => SwatchRenderer.Default;

    protected override void Describe(ref XenoAtom.UI.Accessibility.Semantics semantics)
    {
        base.Describe(ref semantics);
        (semantics.Role, semantics.Name) = (XenoAtom.UI.Accessibility.Role.ToggleButton, s_names[(int)color]);
        semantics.Toggle = isOn() ? XenoAtom.UI.Accessibility.SemanticToggle.On : XenoAtom.UI.Accessibility.SemanticToggle.Off;
    }

    /// <summary>Gets what somebody reads for a color.</summary>
    public static string GetName(SheetColor color) => s_names[(int)color];

    private ThemeColor? Hue => color == SheetColor.None ? null : SheetHues.Get(color);

    private bool IsOn => isOn();

    private sealed class SwatchRenderer : ControlRenderer<Swatch>
    {
        public static SwatchRenderer Default { get; } = new();

        public override SizeHints Measure(Swatch control, MeasureContext context) => new(new SizeF64(context.Sizes.Icon + 12, context.Sizes.Icon + 12));

        public override void Render(Swatch control, DrawContext context)
        {
            var bounds = context.Bounds;
            var inner = bounds.Inflate(-4);
            if (control.Hue is { } hue)
            {
                context.Fill(inner, 4, hue);
            }
            else
            {
                context.Outline(inner, 4, 1, ThemeColor.LineStrong);
                context.Icon(Icons.Block, inner.Inflate(-4), ThemeColor.InkSoft);
            }

            if (control.IsOn || control.IsHovered)
            {
                context.Outline(bounds.Inflate(-1), 6, 1.5, control.IsOn ? ThemeColor.Ink : ThemeColor.LineStrong);
            }

            if (control.IsFocused && control.Window is { IsFocusVisible: true })
            {
                context.FocusRing(bounds, 7);
            }
        }
    }
}
