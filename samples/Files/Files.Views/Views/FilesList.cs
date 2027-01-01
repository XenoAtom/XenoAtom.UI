// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Files.Views;

/// <summary>The files of the open folder: as a list with columns, as tiles, or as a wall of pictures. All three show the same files, and share the selection.</summary>
internal sealed class FilesList : IDisposable
{
    // With more files a header says nothing any more, and to find the groups of all of them takes time.
    private const int MostGrouped = 20_000;

    private readonly FilesContext _context;
    private readonly FolderPane _pane;
    private readonly FolderView _view;
    private readonly FileShapes _shapes;
    private readonly Action<FileEntry, string> _rename;
    private readonly State<long> _renamed = new(-1);
    private readonly Computed<FilesView> _shown;
    private readonly ContentSlot _slot;
    private (FileColumn Column, DataGridColumn<FileEntry> Shown)[] _columns = [];
    private bool _isSelecting;
    private bool _renamesNext;
    private readonly IDisposable[] _followers;
    private bool _writesSort;

    /// <summary>Initializes a new instance of the <see cref="FilesList"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="pane">The folder.</param>
    /// <param name="open">Opens a file or a folder, and says whether apart from what is open.</param>
    /// <param name="rename">Gives a file another name.</param>
    /// <param name="roomForWave">Whether the list is wide enough for the waves of sounds.</param>
    public FilesList(FilesContext context, FolderPane pane, Action<FileEntry, bool> open, Action<FileEntry, string> rename, Func<bool> roomForWave)
    {
        (_context, _pane, _view, _rename) = (context, pane, pane.View, rename);
        _shapes = new FileShapes(context.Session.Source);
        _shown = new Computed<FilesView>(() => pane.Look.View);
        Grid = CreateGrid(roomForWave);
        Tiles = CreateTiles(isWall: false);
        Wall = CreateTiles(isWall: true);
        foreach (var list in All)
        {
            Prepare(list, open);
        }

        _slot = new ContentSlot(new ComputedVisual(() => Get(_shown.Value)));
        _view.Arrived += OnArrived;
        _followers = [
            Dispatcher.Current.Follow<DataGridSort?>(() => Grid.Sorts.Count > 0 ? Grid.Sorts[0] : null, TakeSort),
            Dispatcher.Current.Follow(() => pane.Look, ShowSort),
            Dispatcher.Current.Follow<FileEntry[]>(() => _shown.Value == FilesView.Wall ? [.. _view.Items] : [], _shapes.Read),
        ];
    }

    /// <summary>Follows nothing any more, and reads nothing.</summary>
    public void Dispose()
    {
        _view.Arrived -= OnArrived;
        foreach (var follower in _followers)
        {
            follower.Dispose();
        }

        _shapes.Stop();
    }

    /// <summary>Gets the shapes of the pictures in the wall.</summary>
    internal FileShapes Shapes => _shapes;

    /// <summary>Gets the list with columns.</summary>
    public DataGrid<FileEntry, long> Grid { get; }

    /// <summary>Gets the tiles.</summary>
    public TileView<FileEntry, long> Tiles { get; }

    /// <summary>Gets the wall of pictures.</summary>
    public TileView<FileEntry, long> Wall { get; }

    /// <summary>Gets the column with the names.</summary>
    public TextColumn<FileEntry> Name { get; private set; } = null!;

    /// <summary>Gets the list that is shown now.</summary>
    public ItemsView<FileEntry, long> Current => Get(_shown.Value);

    /// <summary>Gets the three lists.</summary>
    public IEnumerable<ItemsView<FileEntry, long>> All => [Grid, Tiles, Wall];

    /// <summary>Gets the visual that shows one of them.</summary>
    public Visual Visual => _slot.Take();

    /// <summary>Gets what the button in an empty list does.</summary>
    public Action TryAgain { get; init; } = static () => { };

    /// <summary>Gets what the button in an empty folder does.</summary>
    public Command? NewFolder { get; init; }

    /// <summary>Lets the user write another name for the current file.</summary>
    public void BeginRename()
    {
        if (_shown.Value == FilesView.List)
        {
            Grid.CurrentColumn = Name;
            Grid.BeginEdit();
        }
        else if (_view.GetSelected() is [var entry])
        {
            _renamed.Value = entry.Id;
        }
    }

    /// <summary>Selects a file as soon as it is there, and lets the user write another name for it.</summary>
    public void RenameWhenThere(string name)
    {
        _renamesNext = true;
        _view.SelectWhenThere([name]);
    }

    private ItemsView<FileEntry, long> Get(FilesView view) => view switch
    {
        FilesView.Tiles => Tiles,
        FilesView.Wall => Wall,
        _ => Grid,
    };

    private DataGrid<FileEntry, long> CreateGrid(Func<bool> roomForWave)
    {
        var session = _context.Session;
        var picture = new PictureColumn(_context, _pane);
        picture.Bind.Width.BindTo(new Computed<Track>(() => Track.Fixed(picture.WidthNow)));
        Name = new TextColumn<FileEntry>("Name", static entry => entry.Name)
        {
            Shown = VisibleText.Of,
            Kind = TextKind.Label,
            Order = static (a, b) => string.CompareOrdinal(a.Name, b.Name),
            Color = static entry => (entry.Marks & FileMarks.Hidden) != 0 ? ThemeColor.InkFaint : ThemeColor.Ink,
            Detail = entry => session.Options.IsCompact ? null : _context.Contents.Get(entry, FileContents.SmallSide)?.Detail is { } detail ? detail : FileTexts.GetKind(entry),
            Write = _rename,
            Validate = FileNames.Check,
            GetSelected = static (entry, name) => GetSelectedLength(entry, name),
        };
        BindWidth(Name, static scale => Track.Share(1).Min(190 * scale));
        var place = new PlaceColumn(() => _pane.Current?.Path) { Width = Track.Share(.6).Min(80), CanSort = false, Priority = 1 };
        place.Bind.IsVisible.BindTo(new Computed<bool>(() => _view.Filter.Term.Length > 0));
        var wave = new WaveColumn(_context) { Width = Track.Fixed(WaveColumn.WaveWidth + 24), Priority = 5 };
        wave.Bind.IsVisible.BindTo(new Computed<bool>(() => roomForWave() && _view.Summary.GetCount(FileType.Sound) > 0));
        var size = new SizeColumn { Priority = 2 };
        BindWidth(size, static scale => Track.Fixed(92 * scale));
        size.Bind.IsVisible.BindTo(new Computed<bool>(() => session.Options.ShowsSize));
        var kind = new TextColumn<FileEntry>("Kind", FileTexts.GetKind) { Priority = 4, Color = static _ => ThemeColor.InkSoft, Order = static (a, b) => string.CompareOrdinal(a.Name, b.Name) };
        BindWidth(kind, static scale => Track.Fixed(128 * scale));
        kind.Bind.IsVisible.BindTo(new Computed<bool>(() => session.Options.ShowsKind));
        var date = new DateColumn(session) { Priority = 3 };
        BindWidth(date, static scale => Track.Fixed(142 * scale));
        date.Bind.IsVisible.BindTo(new Computed<bool>(() => session.Options.ShowsDate));
        _columns = [(FileColumn.Name, Name), (FileColumn.Size, size), (FileColumn.Kind, kind), (FileColumn.Modified, date)];
        var grid = new DataGrid<FileEntry, long>(_view.Items, static entry => entry.Id)
        {
            SortsItems = false,
            EditsWithEnter = false,
            Columns = { picture, Name, wave, place, size, kind, date },
            Sorts = { new DataGridSort(Name, IsDescending: false) },
        };
        grid.Bind.RowHeight.BindTo(new Computed<double>(() => (session.Options.IsCompact ? 30 : 50) * _context.TextScale));
        return grid;

        void BindWidth(DataGridColumn<FileEntry> column, Func<double, Track> getWidth) => column.Bind.Width.BindTo(new ColumnWidth(_context, getWidth).Binding);
    }

    // Names in large letters need wider tiles, but not as much wider as the letters: most of a tile is a picture.
    private double GetGrowth() => Math.Sqrt(_context.TextScale);

    private TileView<FileEntry, long> CreateTiles(bool isWall)
    {
        var session = _context.Session;
        var tiles = new TileView<FileEntry, long>(_view.Items, static entry => entry.Id) { ItemContent = (item, _) => new FileTile(_context, _pane, item, isWall, CreateEditor, _renamed) };
        tiles.Bind.TileWidth.BindTo(new Computed<double>(() => session.Options.TileWidth * GetGrowth()));
        if (isWall)
        {
            (tiles.Spacing, tiles.TilePadding) = (3, default);
            tiles.Bind.RowHeight.BindTo(new Computed<double>(() => session.Options.TileWidth * .9 * GetGrowth()));
            tiles.Bind.ItemShape.BindTo(new Computed<Func<FileEntry, double>?>(() =>
            {
                // Another function tells the wall that the shapes are other ones.
                var version = _shapes.Version;
                return entry => version >= 0 ? _shapes.Get(entry) : FileShapes.Usual;
            }));
        }
        else
        {
            (tiles.Spacing, tiles.TilePadding) = (4, new InsetsF64(6));
        }

        return tiles;
    }

    private void Prepare(ItemsView<FileEntry, long> list, Action<FileEntry, bool> open)
    {
        list.Name = "Files";
        list.ItemText = static entry => VisibleText.Of(entry.Name);
        list.SelectionMode = SelectionMode.Several;
        list.Selection = _view.Selection;
        list.VerticalAlignment = VerticalAlignment.Stretch;
        list.HorizontalAlignment = HorizontalAlignment.Stretch;
        list.EmptyContent = CreateEmpty;
        list.Bind.ItemGroup.BindTo(new Computed<Func<FileEntry, string>?>(() => HasGroups ? _view.Order.GetGroupName : null));
        list.Bind.GroupOrder.BindTo(new Computed<Comparison<string>?>(() => HasGroups ? _view.Order.CompareGroupNames : null));
        list.GroupHeaderKind = ListHeaderKind.Plain;
        list.Bind.GroupHeaderHeight.BindTo(new Computed<double>(() => 36 * _context.TextScale));
        list.GroupHeader = static group => new HStack(
            new TextBlock(() => group.Value.Name) { Kind = TextKind.Subheading, Color = ThemeColor.Ink },
            new TextBlock(() => $"{group.Value.Count:N0}") { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, VerticalAlignment = VerticalAlignment.Center }) { Spacing = 9 };
        list.Activated += (_, e) => open(e.Value, false);
        list.ActivatedApart += (_, e) => open(e.Value, true);
        list.SelectionChanged += (_, _) => OnSelected();
    }

    private bool HasGroups => _view.Order.Group != FileGroup.None && _view.Items.Count <= MostGrouped;

    private NameEditor CreateEditor(FileEntry entry)
    {
        var name = new State<string>(entry.Name);
        var box = new TextBox { Name = "Name", HorizontalAlignment = HorizontalAlignment.Stretch }.Text(name).Validate(FileNames.Check);
        var isOver = false;
        box.PreviewKeyDown += (Visual _, ref KeyEvent e) =>
        {
            if (e.Key is Key.Enter or Key.Escape && e.Modifiers == KeyModifiers.None)
            {
                e.IsHandled = true;
                End(keeps: e.Key == Key.Enter, takesKeyboard: true);
            }
        };
        var hadKeyboard = false;
        box.Watch(() => box.IsFocused, isFocused =>
        {
            if (hadKeyboard && !isFocused)
            {
                // Work somewhere else keeps the name, as in a cell of the list.
                End(keeps: true, takesKeyboard: false);
            }

            hadKeyboard |= isFocused;
        });
        Dispatcher.Current.Post(static ((TextBox box, FileEntry entry) state) =>
        {
            state.box.Focus();
            state.box.Select(0, GetSelectedLength(state.entry, state.entry.Name));
        }, (box, entry));

        // A window that closes, or a list that becomes another one, takes the field away before anybody hears that it has lost the keyboard.
        return new NameEditor(box, () => End(keeps: hadKeyboard, takesKeyboard: false));

        void End(bool keeps, bool takesKeyboard)
        {
            if (isOver || (keeps && takesKeyboard && FileNames.Check(name.Value) is not null))
            {
                return;
            }

            isOver = true;
            if (_renamed.Peek() == entry.Id)
            {
                _renamed.Value = -1;
            }

            if (takesKeyboard)
            {
                Current.Focus();
            }

            if (keeps && name.Peek() is var written && written != entry.Name && FileNames.Check(written) is null)
            {
                _rename(entry, written);
            }
        }
    }

    /// <summary>Gets how much of a name is selected when somebody writes another one: all without the ending.</summary>
    private static int GetSelectedLength(FileEntry entry, string name) => entry.IsFolder || name.LastIndexOf('.') <= 0 ? name.Length : name.LastIndexOf('.');

    private void OnArrived(FileEntry entry)
    {
        var list = Current;
        if (list.IndexOf(entry.Id) is >= 0 and var index)
        {
            // It moves the current row, and the others that have come with it stay selected.
            var selected = _view.Selection.Keys.ToArray();
            _isSelecting = true;
            list.GoTo(index);
            _view.Selection.Add(selected);
            _isSelecting = false;
        }

        if (_renamesNext)
        {
            _renamesNext = false;
            BeginRename();
        }
    }

    // A click on a title is one more way to choose the order.
    private void TakeSort(DataGridSort? sort)
    {
        if (_writesSort || sort is not { } chosen)
        {
            return;
        }

        var column = Array.Find(_columns, column => column.Shown == chosen.Column).Column;
        var look = _pane.Look;
        if (look.Column != column || look.IsDescending != chosen.IsDescending)
        {
            _pane.Look = look with { Column = column, IsDescending = chosen.IsDescending };
        }
    }

    private void ShowSort(FolderLook look)
    {
        var sort = new DataGridSort(Array.Find(_columns, column => column.Column == look.Column).Shown, look.IsDescending);
        if (Grid.Sorts.Count != 1 || Grid.Sorts[0] != sort)
        {
            _writesSort = true;
            Grid.Sorts.Clear();
            Grid.Sorts.Add(sort);
            _writesSort = false;
        }
    }

    private void OnSelected()
    {
        if (!_isSelecting)
        {
            _view.ForgetWanted();
            _renamesNext = false;
        }

        if (_view.Selection.HasAll)
        {
            // All that are here now. What comes later was not meant, and nobody must delete it with the others.
            var keys = _view.Items.Select(static entry => entry.Id).Where(key => _view.Selection.Contains(key)).ToArray();
            _view.Selection.Clear();
            _view.Selection.Add(keys);
        }
    }

    private Visual CreateEmpty()
    {
        var hasChoice = new Computed<bool>(() => _view.Filter is { HasChoice: true } or { Term.Length: > 0 });
        var isEmpty = new Computed<bool>(() => _view is { Error: null, IsReading: false, IsSearching: false });
        return new VStack(
            new EmptySign(_pane) { HorizontalAlignment = HorizontalAlignment.Center }.IsVisible(() => isEmpty.Value || _view.Error is not null),
            new TextBlock(() => GetEmptyText()) { HorizontalAlignment = HorizontalAlignment.Center, Kind = TextKind.Subheading, TextAlign = TextAlign.Center, Wrapping = TextWrapping.Wrap },
            new TextBlock("Drop files here, or make a folder.") { HorizontalAlignment = HorizontalAlignment.Center, Color = ThemeColor.InkSoft, TextAlign = TextAlign.Center, Wrapping = TextWrapping.Wrap }.IsVisible(() => isEmpty.Value && !hasChoice.Value && _view.TotalCount == 0),
            new Button("Try again") { HorizontalAlignment = HorizontalAlignment.Center }.IsVisible(() => _view.Error is not null).Click(() => TryAgain()),
            new Button("Show all files") { HorizontalAlignment = HorizontalAlignment.Center }.IsVisible(() => isEmpty.Value && hasChoice.Value).Click(() => _view.Filter = _view.Filter with { Term = "", Type = null, IsRecent = false, IsLarge = false }),
            new If(() => NewFolder is not null && isEmpty.Value && !hasChoice.Value && _view.TotalCount == 0, () => new Button(NewFolder!)) { HorizontalAlignment = HorizontalAlignment.Center })
        { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new InsetsF64(16) };
    }

    private string GetEmptyText()
        => _view.Error is { } error ? VisibleText.OfLines(error.Message)
            : _view.IsReading ? "Reading…"
            : _view.IsSearching ? "Searching…"
            : _view.Filter.Term.Length > 0 ? "Nothing has this name"
            : _view.Filter.HasChoice ? "No file here is like that"
            : _view.TotalCount > 0 ? "Only hidden files are here"
            : "This folder is empty";

    /// <summary>The field for another name.</summary>
    /// <param name="box">The field.</param>
    /// <param name="left">Is called when it has gone.</param>
    private sealed class NameEditor(TextBox box, Action left) : Component
    {
        protected override Visual Build() => box;

        protected override void OnDetached()
        {
            left();
            base.OnDetached();
        }
    }

    /// <summary>An open folder in its color, for a list with nothing in it.</summary>
    private sealed class EmptySign(FolderPane pane) : Visual
    {
        protected override XenoAtom.UI.SizeHints OnMeasure(XenoAtom.UI.Rendering.MeasureContext context) => new(new SizeF64(112, 100));

        protected override void OnRender(XenoAtom.UI.Rendering.DrawContext context)
            => context.DrawFolder(context.Bounds, FileHues.Get(pane.Current?.Color ?? FolderColor.Blue), null, pane.View.Error is not null ? Icons.Warning : pane.View.Filter is { HasChoice: true } or { Term.Length: > 0 } ? Icons.Search : Icons.Plus);
    }
}
