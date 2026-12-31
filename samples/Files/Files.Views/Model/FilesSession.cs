// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;

namespace Files.Model;

/// <summary>What the app knows of a disk: the places, the folders that somebody looks at, and the panes with an open one. All of it belongs to the UI thread.</summary>
public sealed class FilesSession : IDisposable
{
    private static readonly TimeSpan s_step = TimeSpan.FromSeconds(1);

    // A folder that gets another name while the folder around it is read can be missing there. The next reading finds it.
    private static readonly TimeSpan s_longestGone = TimeSpan.FromSeconds(5);

    private readonly TimeProvider _time;
    private readonly CultureInfo _culture;
    private readonly CompareInfo _language;
    private readonly CancellationTokenSource _end = new();
    private readonly Dictionary<Folder, FolderReader> _readers = [];
    private readonly List<IDisposable> _others = [];

    // One is in it as often as somebody waits for it, so the end of one wait leaves the others alone.
    private readonly List<Folder> _loading = [];

    private readonly BindableList<FolderPane> _panes = [];
    private readonly BindableList<Folder> _pins = [];
    private readonly State<FilesOptions> _options = new(new FilesOptions());
    private readonly State<int> _version = new(0);
    private readonly State<DateSteps> _dates;

    // The folders that have a color or a look of their own, and what is known of those that nobody has met yet.
    private readonly HashSet<Folder> _marked = [];
    private readonly Dictionary<ItemId, (Folder Folder, long Time)> _gone = [];
    private readonly Dictionary<string, KnownFolder> _known = new(StringComparer.Ordinal);
    private DateOnly _day;
    private HashSet<Folder> _open = [];
    private bool _isWatched;
    private bool _isStepping;

    /// <summary>Initializes a new instance of the <see cref="FilesSession"/> class.</summary>
    /// <param name="source">Where the files are.</param>
    /// <param name="time">The clock.</param>
    /// <param name="language">The language that sorts names.</param>
    public FilesSession(IFileSource source, TimeProvider time, CultureInfo language)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(language);
        (Source, _time, _culture, _language) = (source, time, language, language.CompareInfo);
        _dates = new State<DateSteps>(new DateSteps(_day = GetToday(), time.LocalTimeZone, language));
    }

    /// <summary>Gets where the files are.</summary>
    public IFileSource Source { get; }

    /// <summary>Gets the folder of the user and the disks. The tree begins with them.</summary>
    public BindableList<Folder> Places { get; } = [];

    /// <summary>Gets the folders that each system has, such as the one for pictures.</summary>
    public BindableList<Folder> Shortcuts { get; } = [];

    /// <summary>Gets the panes, each with an open folder.</summary>
    public BindableList<FolderPane> Panes => _panes;

    /// <summary>Gets the groups by date. They change at midnight, while somebody can see the window.</summary>
    public DateSteps Dates => _dates.Value;

    /// <summary>Gets the folders that somebody has pinned, in their order.</summary>
    public BindableList<Folder> Pins => _pins;

    /// <summary>Gets or sets what is the same for all folders.</summary>
    public FilesOptions Options
    {
        get => _options.Value;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            var hadHidden = _options.Peek().ShowsHidden;
            _options.Value = value;
            if (value.ShowsHidden != hadHidden)
            {
                foreach (var pane in _panes)
                {
                    pane.View.Filter = pane.View.Filter with { ShowsHidden = value.ShowsHidden };
                }
            }
        }
    }

    /// <summary>Gets a number that changes when a folder has got another color or look.</summary>
    public int Version => _version.Value;

    /// <summary>Gets the time zone of the computer.</summary>
    public TimeZoneInfo Zone => _time.LocalTimeZone;

    /// <summary>Called when the app has something to say that nobody has asked for, such as that the open folder has gone.</summary>
    public event Action<string>? Told;

    /// <summary>Gets or sets whether somebody can see the window. Otherwise no timer runs, and only a notification of the system reads something.</summary>
    public bool IsWatched
    {
        get => _isWatched;
        set
        {
            if (value && !_isWatched)
            {
                RefreshAll();
            }

            _isWatched = value;
            Step();
        }
    }

    /// <summary>Gets whether the window has gone, so that nobody looks at anything any more. What waits for the disk goes on after that, on any thread.</summary>
    internal bool HasEnded => _end.IsCancellationRequested;

    /// <summary>Gets the folders that are followed.</summary>
    internal IReadOnlyDictionary<Folder, FolderReader> Readers => _readers;

    /// <summary>Reads the places.</summary>
    public async Task StartAsync()
    {
        var places = await DiskThread.Run(Source.ReadPlaces);
        if (_end.IsCancellationRequested)
        {
            return;
        }

        foreach (var place in places.Where(static place => place.Kind is PlaceKind.Home or PlaceKind.Disk))
        {
            Places.Add(Recall(new Folder(null, place.Name, place.Path, place.Kind, ReadChildrenAsync)));
        }

        foreach (var place in places.Where(static place => place.Kind is not (PlaceKind.Home or PlaceKind.Disk)))
        {
            if (Find(place.Path) is { } folder)
            {
                (folder.Place, folder.IsHidden) = (place.Kind, false);
                Shortcuts.Add(folder);
            }
        }

        ReadSpaces();
    }

    /// <summary>Takes what was kept from the last time. The places have to be there.</summary>
    /// <param name="memory">What was kept.</param>
    public void Recall(FilesMemory memory)
    {
        ArgumentNullException.ThrowIfNull(memory);
        Options = memory.Options;
        foreach (var known in memory.Folders)
        {
            _known[known.Path] = known;
        }

        foreach (var place in Places.Concat(Shortcuts))
        {
            Recall(place);
        }

        foreach (var path in memory.Pins)
        {
            if (Find(path) is { Place: null } folder && !_pins.Contains(folder))
            {
                _pins.Add(folder);
            }
        }
    }

    /// <summary>Gets the folders that have a color or a look of their own.</summary>
    internal IReadOnlyList<KnownFolder> GetKnownFolders()
        => [.. _marked.Where(static folder => folder.OwnColor is not null || folder.Look is not null).Select(static folder => new KnownFolder(folder.Path, folder.OwnColor, folder.Look)).Concat(_known.Values).DistinctBy(static known => known.Path).OrderBy(static known => known.Path, StringComparer.Ordinal)];

    /// <summary>Gives a folder a color of its own, or the usual one.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="color">The color, or <see langword="null"/>.</param>
    public void SetColor(Folder folder, FolderColor? color)
    {
        ArgumentNullException.ThrowIfNull(folder);
        folder.OwnColor = color;
        Mark(folder);
    }

    /// <summary>Pins a folder, or takes it away again.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="isPinned">Whether it is pinned from now on.</param>
    public void SetPinned(Folder folder, bool isPinned)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (!isPinned)
        {
            _pins.Remove(folder);
        }
        else if (folder.Place is null && !_pins.Contains(folder))
        {
            _pins.Add(folder);
        }
    }

    /// <summary>Asks each disk how much room it has.</summary>
    internal void ReadSpaces()
    {
        foreach (var disk in Places.Where(static place => place.Place == PlaceKind.Disk).ToArray())
        {
            // A disk that does not answer is not in the way of the others.
            _ = ReadAsync(disk);
        }

        async Task ReadAsync(Folder disk)
        {
            var path = disk.Path;
            disk.Space = await DiskThread.Run(() =>
            {
                try
                {
                    return Source.ReadSpace(path);
                }
                catch (Exception exception) when (DiskThread.IsFromDisk(exception))
                {
                    return null;
                }
            });
        }
    }

    internal void SetLook(Folder folder, FolderLook? look)
    {
        folder.Look = look;
        Mark(folder);
    }

    private void Mark(Folder folder)
    {
        _marked.Add(folder);
        _version.Value = _version.Peek() + 1;
    }

    /// <summary>Gives a folder that the app meets for the first time what it has had the last time.</summary>
    private Folder Recall(Folder folder)
    {
        if (_known.Count > 0 && _known.Remove(folder.Path, out var known))
        {
            (folder.OwnColor, folder.Look) = (known.Color, known.Look);
            _marked.Add(folder);
        }

        return folder;
    }

    /// <summary>Gets the folder of a file in the list, when it is one.</summary>
    /// <param name="entry">The file.</param>
    /// <returns>The folder, or <see langword="null"/>.</returns>
    public Folder? GetFolder(FileEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return !entry.IsFolder || Find(entry.Folder) is not { } parent ? null : GetChild(parent, entry.Name, entry.Kind == FileKind.FolderLink, (entry.Marks & FileMarks.Hidden) != 0);
    }

    /// <summary>Reads all again that somebody looks at.</summary>
    public void RefreshAll()
    {
        foreach (var reader in _readers.Values)
        {
            reader.Hint();
        }

        foreach (var pane in _panes)
        {
            pane.View.SearchAgain();
            pane.View.SettleNames();
        }
    }

    /// <summary>Says which folders the tree shows open, so that they are followed.</summary>
    /// <param name="folders">The folders.</param>
    public void SetOpen(HashSet<Folder> folders)
    {
        ArgumentNullException.ThrowIfNull(folders);
        _open = folders;
        UpdateReaders();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _end.Cancel();
        foreach (var reader in _readers.Values)
        {
            reader.Dispose();
        }

        _readers.Clear();
        foreach (var other in _others)
        {
            other.Dispose();
        }

        _others.Clear();
    }

    /// <summary>Ends something else with this session.</summary>
    /// <param name="other">What ends.</param>
    internal void EndWithThis(IDisposable other) => _others.Add(other);

    /// <summary>Finds a folder that is there, by its path.</summary>
    /// <returns>The folder, or <see langword="null"/> when nobody can read it.</returns>
    internal async Task<Folder?> FindAsync(string path)
        => await DiskThread.Run(() =>
        {
            try
            {
                return Source.Read(path, new EntryTable(path)).Any() || Source.Look(path)?.Kind == FileKind.Folder;
            }
            catch (Exception exception) when (DiskThread.IsFromDisk(exception))
            {
                return false;
            }
        }) ? Find(path) : null;

    /// <summary>Finds a folder by its path, from the nearest place around it.</summary>
    internal Folder? Find(string path)
    {
        // One that has gone has no place in the tree any more, and is still open.
        if (_panes.FirstOrDefault(pane => pane.OpenFolder?.Path == path) is { OpenFolder: { } current })
        {
            return current;
        }

        Folder? folder = null;
        foreach (var place in Places)
        {
            if (IsIn(path, place.Path) && place.Path.Length > (folder?.Path.Length ?? -1))
            {
                folder = place;
            }
        }

        if (folder is null)
        {
            return null;
        }

        foreach (var name in path[folder.Path.Length..].Split((char[])[Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            folder = GetChild(folder, name, isLink: null, isHidden: null);
        }

        return folder;
    }

    internal static bool IsIn(string path, string folder)
        => path.StartsWith(folder, StringComparison.Ordinal) && (path.Length == folder.Length || Path.EndsInDirectorySeparator(folder) || path[folder.Length] is '/' or '\\');

    /// <summary>Gets a folder in another one, also before somebody has read it.</summary>
    private Folder GetChild(Folder parent, string name, bool? isLink, bool? isHidden)
    {
        if (!parent.Known.TryGetValue(name, out var folder))
        {
            parent.Known.Add(name, folder = Recall(new Folder(parent, name, "", null, ReadChildrenAsync)));
        }

        (folder.IsLink, folder.IsHidden) = (isLink ?? folder.IsLink, isHidden ?? folder.IsHidden);
        return folder;
    }

    /// <summary>Gets a pane that shows nothing yet.</summary>
    public FolderPane CreatePane()
    {
        var pane = new FolderPane(this, new FolderView(Source, _language));
        pane.View.Filter = pane.View.Filter with { ShowsHidden = _options.Peek().ShowsHidden };
        pane.UpdateDates();
        _panes.Add(pane);
        return pane;
    }

    /// <summary>Ends a pane. Nobody reads its folder any more, unless another one shows it.</summary>
    /// <param name="pane">The pane.</param>
    public void Close(FolderPane pane)
    {
        ArgumentNullException.ThrowIfNull(pane);
        if (_panes.Remove(pane))
        {
            pane.View.Leave();
            UpdateReaders();
        }
    }

    /// <summary>Gets what reads the folder of a pane, from now on.</summary>
    internal FolderReader Follow(FolderPane pane)
    {
        UpdateReaders();
        return Follow(pane.OpenFolder!);
    }

    /// <summary>Follows what somebody looks at, and nothing else.</summary>
    private void UpdateReaders()
    {
        if (_end.IsCancellationRequested)
        {
            return;
        }

        foreach (var (folder, reader) in _readers)
        {
            if (!IsNeeded(folder))
            {
                _readers.Remove(folder);
                reader.Dispose();
            }
        }

        foreach (var pane in _panes)
        {
            if (pane.OpenFolder is { } current)
            {
                Follow(current);
            }
        }

        foreach (var folder in _open)
        {
            Follow(folder);
        }

        foreach (var folder in _loading)
        {
            Follow(folder);
        }
    }

    private bool IsNeeded(Folder folder) => _open.Contains(folder) || _loading.Contains(folder) || IsShown(folder);

    private bool IsShown(Folder folder)
    {
        foreach (var pane in _panes)
        {
            if (pane.OpenFolder == folder)
            {
                return true;
            }
        }

        return false;
    }

    private FolderReader Follow(Folder folder)
    {
        if (!_readers.TryGetValue(folder, out var reader))
        {
            reader = new FolderReader(Source, _time, _language, folder.Path);
            reader.Read += reading => Take(folder, reading);
            _readers.Add(folder, reader);
        }

        return reader;
    }

    /// <summary>Reads the folders in one, for the tree.</summary>
    private async Task<IReadOnlyList<Folder>> ReadChildrenAsync(Folder folder, CancellationToken cancellationToken)
    {
        _loading.Add(folder);
        try
        {
            var reader = Follow(folder);

            // After an error this is another try.
            var reading = reader.Last?.Error is null ? await reader.GetAsync() : await reader.ReadAgainAsync();
            cancellationToken.ThrowIfCancellationRequested();
            if (reading.Error is { } error)
            {
                throw error;
            }

            ShowNewest(folder);
            return GetChildren(folder);
        }
        finally
        {
            _loading.Remove(folder);
            UpdateReaders();
        }
    }

    private void Take(Folder folder, FolderReading reading)
    {
        if (!reading.IsComplete)
        {
            return;
        }

        folder.Stamp = reading.Stamp ?? folder.Stamp;
        if (reading.Error is not null)
        {
            if (folder.Children.IsLoaded)
            {
                folder.Children.Items.Clear();
                if (folder.Children is { IsLoading: false, Error: null })
                {
                    // The tree shows the reason in its place. Who waits for the folder already gets it from this reading.
                    _ = folder.Children.ReloadAsync();
                }
            }

            if (reading.Error is DirectoryNotFoundException && IsShown(folder))
            {
                Leave(folder);
            }

            return;
        }

        if (reading.Folders is { } folders)
        {
            Take(folder, folders);
        }

        if (folder.Children is { IsLoading: false, Error: not null })
        {
            // It can be read again.
            _ = folder.Children.ReloadAsync();
        }
    }

    /// <summary>Finds the folders that the app knows in what is there now. One with the same number, made at the same time, is the same one with another name.</summary>
    private void Take(Folder parent, ImmutableArray<SubFolder> folders)
    {
        var byId = new Dictionary<ItemId, Folder>();
        foreach (var (id, (gone, time)) in _gone)
        {
            if (_time.GetElapsedTime(time) > s_longestGone)
            {
                _gone.Remove(id);
            }
            else if (gone.Parent == parent)
            {
                byId.Add(id, gone);
            }
        }

        foreach (var known in parent.Known.Values)
        {
            if (known.Stamp?.Id is { } id)
            {
                byId[id] = known;
            }
        }

        var next = new Dictionary<string, Folder>(folders.Length, StringComparer.Ordinal);
        var taken = new HashSet<Folder>();
        foreach (var sub in folders)
        {
            if (sub.Stamp?.Id is { } id && byId.TryGetValue(id, out var folder) && taken.Add(folder))
            {
                _gone.Remove(id);
                next[sub.Name] = folder;
            }
        }

        var hasRenamed = false;
        foreach (var sub in folders)
        {
            if (!next.TryGetValue(sub.Name, out var folder))
            {
                // One that somebody has deleted and made again is the same for the user.
                folder = parent.Known.TryGetValue(sub.Name, out var same) && taken.Add(same) ? same : Recall(new Folder(parent, sub.Name, "", null, ReadChildrenAsync));
                next.Add(sub.Name, folder);
            }

            hasRenamed |= folder.Name != sub.Name;
            (folder.Name, folder.Stamp, folder.IsLink, folder.IsHidden) = (sub.Name, sub.Stamp ?? folder.Stamp, sub.IsLink, sub.IsHidden);
        }

        foreach (var (name, folder) in parent.Known)
        {
            if (taken.Contains(folder))
            {
                continue;
            }

            // The open folder can have gone. It stays known until its own reading says so.
            if (!(_panes.Any(pane => folder.IsAround(pane.OpenFolder)) && next.TryAdd(name, folder)) && folder.Stamp?.Id is { } id)
            {
                _gone[id] = (folder, _time.GetTimestamp());
            }
        }

        parent.Known.Clear();
        foreach (var (name, folder) in next)
        {
            parent.Known.Add(name, folder);
        }

        if (parent.Children.IsLoaded)
        {
            Show(parent.Children.Items, [.. folders.Select(sub => next[sub.Name])]);
        }

        if (hasRenamed)
        {
            foreach (var (folder, reader) in _readers)
            {
                reader.Path = folder.Path;
            }
        }
    }

    private IReadOnlyList<Folder> GetChildren(Folder folder) => _readers.TryGetValue(folder, out var reader) && reader.Folders is { } folders
        ? [.. folders.Where(sub => folder.Known.ContainsKey(sub.Name)).Select(sub => folder.Known[sub.Name])]
        : [];

    // The tree gets the folders a moment later, and what has changed in this moment is not among them.
    private async void ShowNewest(Folder folder)
    {
        await folder.Children.LoadAsync();
        if (folder.Children.IsLoaded && _readers.ContainsKey(folder))
        {
            Show(folder.Children.Items, [.. GetChildren(folder)]);
        }
    }

    /// <summary>Changes a list to another one in the same order, and touches only what is different.</summary>
    private static void Show(BindableList<Folder> items, Folder[] folders)
    {
        // One with another name has another place, so it goes out and comes again.
        var place = new Dictionary<Folder, int>(folders.Length);
        for (var i = 0; i < folders.Length; i++)
        {
            place.Add(folders[i], i);
        }

        // Of those that stay, the ones that are in their order already.
        var last = -1;
        for (var i = 0; i < items.Count;)
        {
            if (place.TryGetValue(items[i], out var index) && index > last)
            {
                last = index;
                i++;
            }
            else
            {
                items.RemoveAt(i);
            }
        }

        if (folders.Length - items.Count > 64)
        {
            items.Clear();
            items.AddRange(folders);
            return;
        }

        for (var i = 0; i < folders.Length; i++)
        {
            if (i >= items.Count || items[i] != folders[i])
            {
                items.Insert(i, folders[i]);
            }
        }
    }

    /// <summary>The open folder has gone. It can have another name, or be in a folder with another name. Otherwise the next one around it opens.</summary>
    private async void Leave(Folder folder)
    {
        for (var around = folder.Parent; around is not null; around = around.Parent)
        {
            // Its reading finds what has another name, and gives it to the folders that the app knows.
            var path = folder.Path;
            _loading.Add(around);
            FolderReading reading;
            try
            {
                reading = await Follow(around).ReadAgainAsync();
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                _loading.Remove(around);
            }

            UpdateReaders();
            if (!IsShown(folder) || folder.Path != path)
            {
                // Somebody has gone somewhere else, or it is there again.
                return;
            }

            if (reading.Error is null)
            {
                Told?.Invoke($"{folder.Name} is not there any more.");
                foreach (var pane in _panes.Where(pane => pane.OpenFolder == folder).ToArray())
                {
                    pane.Leave(folder, around);
                }

                return;
            }
        }
    }

    /// <summary>Looks each second for changes that nobody has told, while somebody can see the window.</summary>
    private async void Step()
    {
        if (_isStepping)
        {
            return;
        }

        _isStepping = true;
        while (_isWatched && !_end.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(s_step, _time, _end.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (GetToday() is var day && day != _day)
            {
                _day = day;
                _dates.Value = new DateSteps(day, Zone, _culture);
                foreach (var pane in _panes)
                {
                    pane.UpdateDates();
                }
            }

            foreach (var (folder, reader) in _readers)
            {
                reader.Check(IsShown(folder));
            }
        }

        _isStepping = false;
    }

    private DateOnly GetToday() => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
}
