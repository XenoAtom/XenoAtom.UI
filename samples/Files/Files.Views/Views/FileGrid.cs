// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Files.Views;

/// <summary>The files of the open folder, with what is known of them.</summary>
internal sealed class FileGrid
{
    private readonly FolderView _view;
    private bool _isSelecting;
    private bool _renamesNext;

    public FileGrid(FilesSession session, TimeZoneInfo zone, Action<FileEntry> open, Action<FileEntry, string> rename)
    {
        _view = session.View;
        Name = new TextColumn<FileEntry>("Name", static entry => entry.Name)
        {
            Width = Track.Share(1).Min(140),
            Order = static (a, b) => string.CompareOrdinal(a.Name, b.Name),
            Icon = GetIcon,
            Color = static entry => (entry.Marks & FileMarks.Hidden) != 0 ? ThemeColor.InkFaint : ThemeColor.Ink,
            Write = rename,
            Check = FileNames.Check,
            GetSelected = static (entry, name) => entry.IsFolder || name.LastIndexOf('.') <= 0 ? name.Length : name.LastIndexOf('.'),
        };
        Size = new SizeColumn { Width = Track.Auto, Priority = 1 };
        Kind = new TextColumn<FileEntry>("Kind", FileTexts.GetKind) { Width = Track.Auto, Priority = 3, Color = static _ => ThemeColor.InkSoft, Order = static (a, b) => string.CompareOrdinal(a.Name, b.Name) };
        Modified = new DateColumn(zone) { Width = Track.Auto, Priority = 2 };
        var place = new PlaceColumn(() => session.Current?.Path) { Width = Track.Share(.6).Min(80), CanSort = false, Priority = 1 };
        place.Bind.IsVisible.BindTo(new Computed<bool>(() => _view.Filter.Term.Length > 0));
        Grid = new DataGrid<FileEntry, long>(_view.Items, static entry => entry.Id)
        {
            Name = "Files",
            ItemText = static entry => entry.Name,
            SelectionMode = SelectionMode.Several,
            Selection = _view.Selection,
            SortsItems = false,
            EditsWithEnter = false,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            EmptyContent = CreateEmpty,
            Columns = { Name, place, Size, Kind, Modified },
            Sorts = { new DataGridSort(Name, IsDescending: false) },
        };
        Grid.OnActivated(e => open(e.Value));
        Grid.OnSelectionChanged(_ => OnSelected());
        _view.Arrived += entry =>
        {
            if (Grid.IndexOf(entry.Id) is >= 0 and var index)
            {
                // It moves the current row, and the others that have come with it stay selected.
                var selected = _view.Selection.Keys.ToArray();
                _isSelecting = true;
                Grid.GoTo(index);
                _view.Selection.Add(selected);
                _isSelecting = false;
            }

            if (_renamesNext)
            {
                _renamesNext = false;
                BeginRename();
            }
        };
        _ = new Follower<FileOrder>(GetOrder, order => _view.Order = order).Start();
    }

    public DataGrid<FileEntry, long> Grid { get; }

    public TextColumn<FileEntry> Name { get; }

    public SizeColumn Size { get; }

    public TextColumn<FileEntry> Kind { get; }

    public DateColumn Modified { get; }

    /// <summary>Lets the user write another name for the current file.</summary>
    public void BeginRename()
    {
        Grid.CurrentColumn = Name;
        Grid.BeginEdit();
    }

    /// <summary>Lets the user write another name for the file that comes next, such as a new folder.</summary>
    public void RenameWhenThere(string name)
    {
        _renamesNext = true;
        _view.SelectWhenThere([name]);
    }

    /// <summary>Gets the icon of a file.</summary>
    public static IconData GetIcon(FileEntry entry) => entry.Kind switch
    {
        FileKind.Folder => Icons.Folder,
        FileKind.FolderLink or FileKind.Link => Icons.Link,
        FileKind.Other => Icons.Plug,
        _ => FileIcons.Get(entry.Name),
    };

    private FileOrder GetOrder()
    {
        // Folders first and then one column: with more of them nobody would know why a file is where it is.
        var sort = Grid.Sorts.Count > 0 ? Grid.Sorts[0] : new DataGridSort(Name, IsDescending: false);
        var column = sort.Column == Size ? FileColumn.Size : sort.Column == Kind ? FileColumn.Kind : sort.Column == Modified ? FileColumn.Modified : FileColumn.Name;
        return _view.Order with { Column = column, IsDescending = sort.IsDescending };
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
            var keys = _view.Items.Select(static entry => entry.Id).Where(_view.Selection.Contains).ToArray();
            _view.Selection.Clear();
            _view.Selection.Add(keys);
        }
    }

    private Visual CreateEmpty() => new VStack(
        new TextBlock(() => GetEmptyText()).Color(ThemeColor.InkSoft).TextAlign(TextAlign.Center).Wrapping(TextWrapping.Wrap),
        new Button("Try again").IsVisible(() => _view.Error is not null).Click(TryAgain)) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new InsetsF64(16) };

    public Action TryAgain { get; init; } = static () => { };

    private string GetEmptyText()
        => _view.Error is { } error ? error.Message
            : _view.IsReading ? "Reading…"
            : _view.IsSearching ? "Searching…"
            : _view.Filter.Term.Length > 0 ? "Nothing has this name"
            : _view.TotalCount > 0 ? "Only hidden files are here"
            : "This folder is empty";
}
