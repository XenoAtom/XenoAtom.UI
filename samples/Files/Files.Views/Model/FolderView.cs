// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Files.Model;

/// <summary>The files in the middle of the window: those of the open folder in their order, and with a search also those below it. All of it belongs to the UI thread.</summary>
public sealed class FolderView
{
    /// <summary>A search ends after so many files. Nobody reads more, and somebody who writes one more letter finds what is behind them.</summary>
    public const int MostFound = 10_000;

    // Up to so many files are sorted at once. It takes less than a millisecond, and the answer is there in the same frame.
    private const int MostAtOnce = 1000;

    private readonly IFileSource _source;
    private readonly State<int> _totalCount = new(0);
    private readonly State<FolderSummary> _summary = new(FolderSummary.Empty);
    private readonly State<bool> _isReading = new(false);
    private readonly State<bool> _isSearching = new(false);
    private readonly State<bool> _hasMore = new(false);
    private readonly State<Exception?> _error = new(null);
    private readonly State<FileOrder> _order;
    private readonly State<FileFilter> _filter;
    private readonly State<bool> _searchesBelow = new(true);
    private readonly HashSet<string> _wanted = new(StringComparer.Ordinal);

    // The files that show a name that the disk may not have yet, with the one that it had. The one with this name comes as another file.
    private readonly Dictionary<long, string> _renamed = [];
    private bool _isFilled;
    private FolderReader? _reader;
    private Work _work = new();
    private Search? _search;

    internal FolderView(IFileSource source, CompareInfo language)
    {
        _source = source;
        _order = new State<FileOrder>(new FileOrder(FileColumn.Name, IsDescending: false, language));
        _filter = new State<FileFilter>(new FileFilter("", ShowsHidden: false, language));
    }

    /// <summary>Gets the files that are shown.</summary>
    public BindableList<FileEntry> Items { get; } = [];

    /// <summary>Gets the selected files, by their <see cref="FileEntry.Id"/>.</summary>
    public XenoAtom.UI.Controls.ItemSelection<long> Selection { get; } = new();

    /// <summary>Gets how many files there are, with those that are not shown.</summary>
    public int TotalCount => _totalCount.Value;

    /// <summary>Gets what is in the folder by type, date and size. It counts what has the right name, also when a choice of the user hides it.</summary>
    public FolderSummary Summary => _summary.Value;

    /// <summary>Gets whether the folder is read for the first time.</summary>
    public bool IsReading => _isReading.Value;

    /// <summary>Gets whether folders below the open one are searched.</summary>
    public bool IsSearching => _isSearching.Value;

    /// <summary>Gets whether the search has ended early, because it has found <see cref="MostFound"/> files.</summary>
    public bool HasMore => _hasMore.Value;

    /// <summary>Gets why the folder cannot be read, or <see langword="null"/>.</summary>
    public Exception? Error => _error.Value;

    /// <summary>Gets or sets the order of the files.</summary>
    public FileOrder Order
    {
        get => _order.Value;
        set
        {
            if (value != _order.Peek())
            {
                _order.Value = value;
                Arrange();
            }
        }
    }

    /// <summary>Gets or sets which files are shown. A <see cref="FileFilter.Term"/> searches below the folder too.</summary>
    public FileFilter Filter
    {
        get => _filter.Value;
        set
        {
            if (value != _filter.Peek())
            {
                _filter.Value = value;
                SearchAgain();
                Arrange();
            }
        }
    }

    /// <summary>Gets or sets whether a search looks into the folders below the open one.</summary>
    public bool SearchesBelow
    {
        get => _searchesBelow.Value;
        set
        {
            _searchesBelow.Value = value;
            SearchAgain();
            Arrange();
        }
    }

    /// <summary>The first files of the open folder are there, or it is known that it has none.</summary>
    internal event Action? Filled;

    /// <summary>Called when what is wanted by <see cref="SelectWhenThere"/> is there. It gets the first one.</summary>
    internal event Action<FileEntry>? Arrived;

    /// <summary>Gets the selected files that the list shows, in its order. Nothing is done with one that nobody sees.</summary>
    public IReadOnlyList<FileEntry> GetSelected() => Selection.IsEmpty ? [] : [.. Items.Where(entry => Selection.Contains(entry.Id))];

    /// <summary>Selects files as soon as they are there, such as those that somebody has pasted just now.</summary>
    /// <param name="names">Their names in the open folder.</param>
    internal void SelectWhenThere(IEnumerable<string> names)
    {
        _wanted.Clear();
        _wanted.UnionWith(names);
        if (_wanted.Count > 0)
        {
            Selection.Clear();
            SelectWanted(Items);
        }
    }

    /// <summary>The user has selected something else, so nothing selects itself any more.</summary>
    internal void ForgetWanted() => _wanted.Clear();

    /// <summary>Shows another name for a file at once, before the disk has it. The next reading of the folder puts it at its place in the order.</summary>
    /// <param name="id">The file.</param>
    /// <param name="name">The name.</param>
    internal void ShowName(long id, string name)
    {
        if (Selection.Contains(id))
        {
            _wanted.Add(name);
        }

        for (var i = 0; i < Items.Count; i++)
        {
            if (Items[i].Id == id)
            {
                _renamed.TryAdd(id, Items[i].Name);
                Items[i] = Items[i] with { Name = name };
                return;
            }
        }
    }

    /// <summary>
    /// Works have ended, so the disk knows by now which names are true. A name that was changed and is back before the folder was read is no change for the disk, and nobody else would write it again.
    /// </summary>
    internal async void SettleNames()
    {
        if (_renamed.Count == 0 || _reader is not { } reader)
        {
            return;
        }

        var (names, work) = (_renamed.ToArray(), _work);
        try
        {
            await reader.ReadAgainAsync();
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (work.IsBusy)
        {
            // The names of a large folder are sorted on another thread, and are not in the list yet.
            await work.Idle.Task;
        }

        if (work != _work)
        {
            return;
        }

        foreach (var (id, name) in names)
        {
            _renamed.Remove(id);
            for (var i = 0; i < Items.Count; i++)
            {
                // One that the disk has with another name has gone from the list with this reading.
                if (Items[i].Id == id && Items[i].Name != name)
                {
                    Items[i] = Items[i] with { Name = name };
                }
            }
        }

        if (_wanted.Count > 0)
        {
            SelectWanted(Items);
        }
    }

    /// <summary>Shows another folder.</summary>
    internal void Show(FolderReader reader)
    {
        Leave();
        _reader = reader;
        _wanted.Clear();
        _renamed.Clear();
        Selection.Clear();
        Items.Clear();
        _work.Changes.AddRange(reader.Changes);
        (_totalCount.Value, _isReading.Value, _error.Value, _summary.Value) = (0, reader.Last is null, reader.Last?.Error, FolderSummary.Empty);
        reader.Read += Take;
        SearchAgain();
        Arrange();
    }

    /// <summary>Searches the folders below once more, because their files are not watched.</summary>
    internal void Leave()
    {
        if (_reader is not null)
        {
            _reader.Read -= Take;
        }

        _search?.Cancel();
        (_reader, _work, _search, _isFilled) = (null, new Work(), null, false);
    }

    /// <summary>Searches the folders below once more, because their files are not watched.</summary>
    internal void SearchAgain()
    {
        // What the last search has found goes, also what is still on its way.
        if (_search is { } last)
        {
            last.Cancel();
            _search = null;
            if (last.Found.Count > 0)
            {
                _work.Changes.Add(new EntryChange(last.Found, []));
            }
        }

        (_isSearching.Value, _hasMore.Value) = (false, false);
        if (_filter.Peek().Term.Length > 0 && _searchesBelow.Peek() && _reader is { } reader)
        {
            _isSearching.Value = true;
            _search = new Search(_source, reader.Path, _filter.Peek(), TakeFound);
        }
    }

    private void Take(FolderReading reading)
    {
        if (reading.IsComplete)
        {
            (_isReading.Value, _error.Value) = (false, reading.Error);
        }

        if (reading.Change is not null)
        {
            _work.Changes.Add(reading.Change);
            Arrange();
        }
    }

    private void TakeFound(Search search, List<FileEntry> found, bool isLast)
    {
        if (search != _search)
        {
            return;
        }

        if (found.Count > 0)
        {
            search.Found.AddRange(found);
            _work.Changes.Add(new EntryChange([], found));
        }

        if (found.Count > 0 || isLast)
        {
            // At the end also what only the search before has found has to go.
            Arrange();
        }

        if (isLast)
        {
            (_isSearching.Value, _hasMore.Value) = (false, search.Found.Count >= MostFound);
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void Arrange()
    {
        var work = _work;
        if (work.IsBusy)
        {
            // It looks for more before it ends.
            work.IsAsked = true;
            return;
        }

        do
        {
            work.IsAsked = false;
            var (changes, order, filter, entries) = (work.Changes, _order.Peek(), _filter.Peek(), work.Entries);
            work.Changes = [];
            EntryUpdate update;
            if (entries.Count + changes.Sum(static change => change.Fresh.Count) <= MostAtOnce)
            {
                update = entries.Update(changes, order, filter);
            }
            else
            {
                work.IsBusy = true;
                update = await Task.Run(() => entries.Update(changes, order, filter));
                work.IsBusy = false;
            }

            if (work != _work)
            {
                return;
            }

            Apply(changes, update);
        }
        while (work.IsAsked);
        work.Idle.TrySetResult();
        work.Idle = new TaskCompletionSource();
    }

    private void Apply(List<EntryChange> changes, EntryUpdate update)
    {
        update.Apply(Items);
        (_totalCount.Value, _summary.Value) = (update.TotalCount, update.Summary);
        if (!_isFilled && (update.TotalCount > 0 || !_isReading.Peek()))
        {
            _isFilled = true;
            Filled?.Invoke();
        }

        if (!Selection.IsEmpty)
        {
            // One that has only another size keeps its number, and stays selected.
            var alive = new HashSet<long>();
            foreach (var change in changes)
            {
                alive.UnionWith(change.Fresh.Select(static entry => entry.Id));
            }

            foreach (var entry in changes.SelectMany(static change => change.Gone))
            {
                if (!alive.Contains(entry.Id))
                {
                    Selection.Remove(entry.Id);
                }
            }
        }

        if (_wanted.Count > 0)
        {
            SelectWanted(changes.SelectMany(static change => change.Fresh));
        }
    }

    private void SelectWanted(IEnumerable<FileEntry> entries)
    {
        FileEntry? first = null;
        foreach (var entry in entries)
        {
            if (entry.Folder == _reader?.Path && (_renamed.ContainsKey(entry.Id) ? _wanted.Contains(entry.Name) : _wanted.Remove(entry.Name)))
            {
                Selection.Add(entry.Id);
                first ??= entry;
            }
        }

        if (first is not null)
        {
            Arrived?.Invoke(first);
        }
    }

    /// <summary>The work for one folder. When another one is open, what comes late from this one is thrown away.</summary>
    private sealed class Work
    {
        public ArrangedEntries Entries { get; } = new();

        public List<EntryChange> Changes { get; set; } = [];

        public bool IsBusy { get; set; }

        public bool IsAsked { get; set; }

        /// <summary>Gets or sets what ends when all changes until now are in the list.</summary>
        public TaskCompletionSource Idle { get; set; } = new();
    }

    /// <summary>One search in the folders below another one.</summary>
    private sealed class Search
    {
        private static readonly TimeSpan s_step = TimeSpan.FromMilliseconds(100);

        private readonly Dispatcher _dispatcher = Dispatcher.Current;
        private volatile bool _isCanceled;

        public Search(IFileSource source, string path, FileFilter filter, Action<Search, List<FileEntry>, bool> report)
            => _ = DiskThread.Run(() => Run(source, path, filter, report));

        /// <summary>Gets what it has found, for the UI thread.</summary>
        public List<FileEntry> Found { get; } = [];

        public void Cancel() => _isCanceled = true;

        private bool Run(IFileSource source, string path, FileFilter filter, Action<Search, List<FileEntry>, bool> report)
        {
            var (found, count, last) = (new List<FileEntry>(), 0, System.Diagnostics.Stopwatch.GetTimestamp());

            // The near ones first. The files of the open folder itself are in the list already.
            var folders = new Queue<(string Path, bool IsOpen)>([(path, true)]);
            while (count < MostFound && folders.TryDequeue(out var folder))
            {
                try
                {
                    foreach (var entry in source.Read(folder.Path, new EntryTable(folder.Path)))
                    {
                        if (_isCanceled)
                        {
                            return false;
                        }

                        // A hidden folder is searched only when somebody wants to see hidden files. A link can lead back to a folder around it.
                        if (entry.Kind == FileKind.Folder && (filter.ShowsHidden || (entry.Marks & FileMarks.Hidden) == 0))
                        {
                            folders.Enqueue((entry.Path, false));
                        }

                        if (!folder.IsOpen && filter.MatchesName(entry))
                        {
                            found.Add(entry);
                            count++;
                        }

                        if (count >= MostFound)
                        {
                            break;
                        }

                        if (found.Count > 0 && System.Diagnostics.Stopwatch.GetElapsedTime(last) > s_step)
                        {
                            Report(isLast: false);
                        }
                    }
                }
                catch (Exception exception) when (DiskThread.IsFromDisk(exception))
                {
                    // What the user may not read has nothing that they could find.
                }
            }

            Report(isLast: true);
            return true;

            void Report(bool isLast)
            {
                var part = found;
                (found, last) = ([], System.Diagnostics.Stopwatch.GetTimestamp());
                DiskThread.Tell(_dispatcher, _ => report(this, part, isLast), this);
            }
        }
    }
}
