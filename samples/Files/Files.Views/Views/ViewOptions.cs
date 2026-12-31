// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace Files.Views;

/// <summary>How a folder is shown: the buttons in its head, and all options together one click away.</summary>
internal sealed class ViewOptions : IDisposable
{
    private const double FlyoutWidth = 348;

    private readonly FilesContext _context;
    private readonly FolderPane _pane;
    private readonly Func<bool> _hasChips;
    private readonly List<Run> _followers = [];

    /// <summary>Initializes a new instance of the <see cref="ViewOptions"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="pane">The folder.</param>
    /// <param name="hasChips">Whether the filters are here, because the head has no room for them.</param>
    public ViewOptions(FilesContext context, FolderPane pane, Func<bool> hasChips) => (_context, _pane, _hasChips) = (context, pane, hasChips);

    private FilesOptions Options
    {
        get => _context.Session.Options;
        set => _context.Session.Options = value;
    }

    /// <summary>Follows nothing any more.</summary>
    public void Dispose()
    {
        foreach (var follower in _followers)
        {
            follower.Dispose();
        }
    }

    /// <summary>Makes the switch between tiles, a wall and a list.</summary>
    public Visual CreateSegments() => Choose("View", () => _pane.Look.View, view => _pane.Look = _pane.Look with { View = view }, static view => $"{view}", FilesView.Tiles, FilesView.Wall, FilesView.List);

    /// <summary>Makes the button that says and changes the order.</summary>
    public Visual CreateSortButton(Func<bool> hasText)
    {
        var menu = new Menu();
        foreach (var column in Enum.GetValues<FileColumn>())
        {
            menu.Add(new MenuItem(new Command(GetName(column), () => SortBy(column)) { CheckedWhen = () => _pane.Look.Column == column }));
        }

        menu.Add(new MenuSeparator());
        menu.Add(new MenuItem(new Command("The other way round", () => _pane.Look = _pane.Look with { IsDescending = !_pane.Look.IsDescending }) { Icon = Icons.UpDown }));
        var button = new Button(new HStack(new Icon(Icons.Sort), new TextBlock(() => $"{GetOrder(_pane.Look)}").IsVisible(hasText)) { Spacing = 7 }) { Kind = ButtonKind.Quiet }.Name(() => $"Sort: {GetOrder(_pane.Look)}");
        return button.Click(() => menu.Open(button));
    }

    /// <summary>Makes the button that opens all options.</summary>
    public Visual CreateButton(Func<bool> hasText)
    {
        Popup? popup = null;
        var button = new Button(new HStack(new Icon(Icons.Faders), new TextBlock("View").IsVisible(hasText), new Icon(Icons.ChevronDown).IsVisible(hasText)) { Spacing = 6 }) { Name = "View options" };
        return button.Click(() =>
        {
            popup ??= new Popup(CreateFlyout()) { Padding = new InsetsF64(16) };
            popup.Open(button);
        });
    }

    private static string GetName(FileColumn column) => column switch
    {
        FileColumn.Name => "Name",
        FileColumn.Size => "Size",
        FileColumn.Kind => "Kind",
        _ => "Date",
    };

    private static string GetOrder(FolderLook look) => (look.Column, look.IsDescending) switch
    {
        (FileColumn.Name, false) => "By name",
        (FileColumn.Name, true) => "By name, Z first",
        (FileColumn.Size, false) => "Smallest first",
        (FileColumn.Size, true) => "Largest first",
        (FileColumn.Kind, false) => "By kind",
        (FileColumn.Kind, true) => "By kind, last first",
        (_, false) => "Oldest first",
        _ => "Newest first",
    };

    // Somebody who asks for the size wants to see the largest one, and for a date the newest.
    private void SortBy(FileColumn column) => _pane.Look = _pane.Look with { Column = column, IsDescending = column is FileColumn.Size or FileColumn.Modified };

    private VStack CreateFlyout()
    {
        var cards = new Grid { ColumnSpacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch }
            .Columns(Track.Share(1), Track.Share(1), Track.Share(1))
            .Cell(0, 0, CreateCard("Tiles", FilesView.Tiles)).Cell(0, 1, CreateCard("Wall", FilesView.Wall)).Cell(0, 2, CreateCard("List", FilesView.List));
        var isList = new Computed<bool>(() => _pane.Look.View == FilesView.List);
        var width = new State<double>(Options.TileWidth);
        var size = new Slider(width) { Name = "Size of the tiles", Minimum = FilesOptions.SmallestTile, Maximum = FilesOptions.LargestTile, Step = 8, DefaultValue = new FilesOptions().TileWidth, HorizontalAlignment = HorizontalAlignment.Stretch };
        _followers.Add(new Follower<double>(() => width.Value, value => Options = Options with { TileWidth = value }).Start());
        _followers.Add(new Follower<double>(() => Options.TileWidth, value => width.Value = value).Start());
        return new VStack(
            new If(_hasChips, () => FilterChip.CreateRow(_pane.View)) { HorizontalAlignment = HorizontalAlignment.Stretch },
            cards,
            CreateRow("Size", size).IsVisible(() => !isList.Value),
            CreateRow("Rows", Choose("Rows", () => Options.IsCompact, value => Options = Options with { IsCompact = value }, static isCompact => isCompact ? "Compact" : "High", false, true)).IsVisible(() => isList.Value),
            CreateRow("Sort by", Choose("Sort by", () => _pane.Look.Column, SortBy, GetName, FileColumn.Name, FileColumn.Modified, FileColumn.Size, FileColumn.Kind)),
            CreateRow("Group by", Choose("Group by", () => _pane.Look.Group, value => _pane.Look = _pane.Look with { Group = value }, static group => group switch { FileGroup.None => "None", FileGroup.Date => "Date", _ => "Kind" }, FileGroup.None, FileGroup.Date, FileGroup.Type)),
            CreateRow("Columns", new HStack(
                CreateColumn("Size", () => Options.ShowsSize, value => Options = Options with { ShowsSize = value }),
                CreateColumn("Kind", () => Options.ShowsKind, value => Options = Options with { ShowsKind = value }),
                CreateColumn("Date", () => Options.ShowsDate, value => Options = Options with { ShowsDate = value })) { Spacing = 4 }).IsVisible(() => isList.Value),
            CreateRow("Color", CreateColors()),
            new Rule(),
            CreateSwitch(_context.TwoFolders.Text, () => _context.TwoFolders.IsChecked == true, _ => _context.TwoFolders.Execute()),
            CreateSwitch("Preview", () => _context.Preview.IsChecked == true, _ => _context.Preview.Execute()),
            CreateSwitch("Hidden files", () => Options.ShowsHidden, value => Options = Options with { ShowsHidden = value })) { Spacing = 12 }.Width(() => FlyoutWidth * _context.TextScale);
    }

    private DockLayout CreateRow(string text, Visual control) => new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
        .Left(new TextBlock(text) { Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Center }.Width(() => 76 * _context.TextScale))
        .Center(control);

    private static SegmentedControl<T> Choose<T>(string name, Func<T> get, Action<T> set, Func<T, string> getText, params ReadOnlySpan<T> choices)
        => new SegmentedControl<T>(new Computed<T>(get), choice => new TextBlock(getText(choice)), choices) { Name = name }.OnChosen(e => set(e.Value));

    private static ToggleButton CreateColumn(string text, Func<bool> get, Action<bool> set)
    {
        var button = new ToggleButton(new TextBlock(text));
        button.IsOn(new Computed<bool>(get));
        return button.OnToggled(_ => set(!get()));
    }

    private static DockLayout CreateSwitch(string text, Func<bool> get, Action<bool> set)
    {
        var button = new Switch { Name = text, HorizontalAlignment = HorizontalAlignment.End };
        button.IsOn(new Computed<bool>(get));
        return new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch }.Right(button.OnToggled(_ => set(!get()))).Center(new TextBlock(text) { VerticalAlignment = VerticalAlignment.Center });
    }

    private HStack CreateColors()
    {
        var row = new HStack { Spacing = 4 };
        foreach (var color in Enum.GetValues<FolderColor>())
        {
            row.Add(new Swatch(color, () => _pane.Current?.Color == color, () =>
            {
                if (_pane.Current is { } folder)
                {
                    _context.Session.SetColor(folder, folder.OwnColor == color ? null : color);
                }
            }));
        }

        return row;
    }

    private Card CreateCard(string text, FilesView view) => new(text, view, () => _pane.Look.View == view, () => _pane.Look = _pane.Look with { View = view }) { HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>One of the views, as a small picture with its name.</summary>
    private sealed class Card : Pressable
    {
        private readonly Action _press;
        private readonly Func<bool> _isOn;

        public Card(string text, FilesView view, Func<bool> isOn, Action press)
        {
            (Text, View, _isOn, _press) = (text, view, isOn, press);
            AddChild(Label = new TextBlock(text) { MaxLines = 1 });
        }

        public string Text { get; }

        public FilesView View { get; }

        public Visual Label { get; }

        public bool IsOn => _isOn();

        protected override bool TakesEnter => true;

        protected override void OnPress() => _press();

        protected override ControlRenderer GetRenderer(Skin skin) => CardRenderer.Default;

        protected override void Describe(ref Semantics semantics)
        {
            base.Describe(ref semantics);
            (semantics.Role, semantics.Name) = (Role.RadioButton, Text);
            semantics.Actions |= SemanticActions.Press | SemanticActions.Select;
            semantics.States |= IsOn ? SemanticStates.Selected : SemanticStates.None;
        }
    }

    private sealed class CardRenderer : ControlRenderer<Card>
    {
        private const double PictureHeight = 58;

        public static CardRenderer Default { get; } = new();

        public override SizeHints Measure(Card control, MeasureContext context)
        {
            var label = context.Measure(control.Label, LayoutConstraints.Unbounded, TextKind.Label).Natural;
            return new SizeHints(context.RoundUp(new SizeF64(Math.Max(90, label.Width + 12), PictureHeight + label.Height + 8))) { GrowX = 1 };
        }

        public override void Arrange(Card control, ArrangeContext context)
            => context.Arrange(control.Label, new RectF64(0, PictureHeight, context.Bounds.Width, context.Bounds.Height - 6), HorizontalAlignment.Center, VerticalAlignment.Center);

        public override void Render(Card control, DrawContext context)
        {
            var (bounds, isOn) = (context.Bounds, control.IsOn);
            context.Fill(bounds, 7, isOn ? ThemeColor.AccentSoft : control.IsHovered ? ThemeColor.KeyHover : ThemeColor.Well);
            if (isOn)
            {
                context.Outline(bounds, 7, 2, ThemeColor.Accent);
            }

            var left = (bounds.Width - 62) / 2;
            switch (control.View)
            {
                case FilesView.Tiles:
                    for (var i = 0; i < 6; i++)
                    {
                        context.Fill(RectF64.FromSize(left + ((i % 3) * 22), 14 + ((i / 3) * 19), 18, 15), 2.5, i % 2 == 0 ? ThemeColor.Chart5 : ThemeColor.Chart1);
                    }

                    break;
                case FilesView.Wall:
                    ReadOnlySpan<(double Left, double Width, double Top)> pictures = [(0, 26, 0), (28, 14, 0), (44, 18, 0), (0, 14, 1), (16, 22, 1), (40, 22, 1)];
                    var number = 0;
                    foreach (var (at, width, row) in pictures)
                    {
                        context.Fill(RectF64.FromSize(left + at, 14 + (row * 18), width, 16), (number++ % 3) switch { 0 => ThemeColor.Chart3, 1 => ThemeColor.Chart2, _ => ThemeColor.Chart6 });
                    }

                    break;
                default:
                    for (var i = 0; i < 3; i++)
                    {
                        context.Fill(RectF64.FromSize(left + 2, 14 + (i * 12), 11, 9), 2, i switch { 0 => ThemeColor.Chart1, 1 => ThemeColor.Chart6, _ => ThemeColor.Chart4 });
                        context.Fill(RectF64.FromSize(left + 18, 16.5 + (i * 12), 42, 4), 2, ThemeColor.InkFaint);
                    }

                    break;
            }

            context.Draw(control.Label, isOn ? ThemeColor.Ink : ThemeColor.InkSoft);
            if (control.IsFocused && control.Window is { IsFocusVisible: true })
            {
                context.FocusRing(bounds, 7);
            }
        }
    }

    /// <summary>A color that a folder can have.</summary>
    private sealed class Swatch(FolderColor color, Func<bool> isOn, Action press) : Pressable
    {
        public FolderColor Color => color;

        public bool IsOn => isOn();

        protected override bool TakesEnter => true;

        protected override void OnPress() => press();

        protected override ControlRenderer GetRenderer(Skin skin) => SwatchRenderer.Default;

        protected override void Describe(ref Semantics semantics)
        {
            base.Describe(ref semantics);
            (semantics.Role, semantics.Name) = (Role.RadioButton, $"{color}");
            semantics.Actions |= SemanticActions.Press | SemanticActions.Select;
            semantics.States |= IsOn ? SemanticStates.Selected : SemanticStates.None;
        }
    }

    private sealed class SwatchRenderer : ControlRenderer<Swatch>
    {
        private const double Size = 20;

        public static SwatchRenderer Default { get; } = new();

        public override SizeHints Measure(Swatch control, MeasureContext context)
        {
            var side = Math.Max(Size + 8, context.Sizes.Control);
            return new SizeHints(context.RoundUp(new SizeF64(side, side)));
        }

        public override void Render(Swatch control, DrawContext context)
        {
            var center = context.Bounds.Center;
            var place = RectF64.FromSize(center.X - (Size / 2), center.Y - (Size / 2), Size, Size);
            if (control.IsOn)
            {
                context.DrawChip(place, FileHues.Get(control.Color), Icons.Check);
            }
            else
            {
                context.Fill(place, 6, FileHues.Get(control.Color));
            }

            if (control.IsHovered || control.IsOn)
            {
                context.Outline(place.Inflate(new InsetsF64(3)), 8, 1.5, control.IsOn ? ThemeColor.Ink : ThemeColor.LineStrong);
            }

            if (control.IsFocused && control.Window is { IsFocusVisible: true })
            {
                context.FocusRing(place.Inflate(new InsetsF64(3)), 8);
            }
        }
    }
}
