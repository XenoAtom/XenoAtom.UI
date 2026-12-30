// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;

namespace Files.Model;

/// <summary>What the app knows of a disk: the places, the folders that somebody looks at, and which one is open. All of it belongs to the UI thread.</summary>
public sealed class FilesSession : IDisposable
{
    private static readonly TimeSpan s_step = TimeSpan.FromSeconds(1);

    private readonly TimeProvider _time;
    private readonly CompareInfo _language;
    private readonly CancellationTokenSource _end = new();
    private readonly Dictionary<Folder, FolderReader> _readers = [];
    private readonly HashSet<Folder> _loading = [];
    private readonly State<Folder?> _current = new(null);
    private readonly BindableList<Visit> _back = [];
    private readonly BindableList<Visit> _forward = [];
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
        (Source, _time, _language) = (source, time, language.CompareInfo);
        View = new FolderView(source, _language);
    }

    /// <summary>Gets where the files are.</summary>
    public IFileSource Source { get; }

    /// <summary>Gets the places where somebody can begin.</summary>
    public BindableList<Folder> Places { get; } = [];

    /// <summary>Gets the open folder, or <see langword="null"/> before the first one.</summary>
    public Folder? Current => _current.Value;

    /// <summary>Gets the files of the open folder.</summary>
    public FolderView View { get; }

    /// <summary>Gets whether there is a folder to go back to.</summary>
    public bool CanGoBack => _back.Count > 0;

    /// <summary>Gets whether somebody has gone back.</summary>
    public bool CanGoForward => _forward.Count > 0;

    /// <summary>Gets whether there is a folder around the open one.</summary>
    public bool CanGoUp => _current.Value is { } folder && (folder.Parent is not null || (Path.GetDirectoryName(folder.Path) is { Length: > 0 } path && Places.Any(place => IsIn(path, place.Path))));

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

    /// <summary>Gets the folders that are followed.</summary>
    internal IReadOnlyDictionary<Folder, FolderReader> Readers => _readers;

    /// <summary>Reads the places and opens the first one.</summary>
    public async Task StartAsync()
    {
        var places = await DiskThread.Run(Source.ReadPlaces);
        if (_end.IsCancellationRequested)
        {
            return;
        }

        foreach (var place in places)
        {
            Places.Add(new Folder(null, place.Name, place.Path, place.Kind, ReadChildrenAsync));
        }

        if (_current.Peek() is null && Places.Count > 0)
        {
            Open(Places[0]);
        }
    }

    /// <summary>Opens a folder.</summary>
    /// <param name="folder">The folder.</param>
    public void Open(Folder folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (folder != _current.Peek())
        {
            Remember(_back);
            _forward.Clear();
            Show(folder, []);
        }
    }

    /// <summary>Opens the folder from before.</summary>
    public void GoBack() => Go(_back, _forward);

    /// <summary>Opens the folder from which somebody has gone back.</summary>
    public void GoForward() => Go(_forward, _back);

    /// <summary>Opens the folder around the open one, and selects this one in it.</summary>
    public async Task GoUpAsync()
    {
        if (_current.Peek() is not { } folder)
        {
            return;
        }

        var name = Path.GetFileName(folder.Path);
        if (folder.Parent is { } parent)
        {
            Open(parent);
        }
        else if (Path.GetDirectoryName(folder.Path) is { Length: > 0 } path)
        {
            // The folder of the user is a place of its own, and there is still something around it.
            await GoToAsync(path);
        }

        View.SelectWhenThere([name]);
    }

    /// <summary>Opens a folder by its path.</summary>
    /// <param name="path">What somebody has written.</param>
    /// <returns>What is wrong with it, or <see langword="null"/>.</returns>
    public async Task<string?> GoToAsync(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        path = path.Trim();
        var home = Places.FirstOrDefault(static place => place.Place == PlaceKind.Home);
        if (path == "~" || path.StartsWith("~/", StringComparison.Ordinal) || path.StartsWith("~\\", StringComparison.Ordinal))
        {
            path = home is null ? path : Path.Join(home.Path, path.AsSpan(1));
        }

        if (!Path.IsPathRooted(path))
        {
            return "Write the whole path, from the disk on.";
        }

        path = Path.GetFullPath(path);
        try
        {
            // It can be a link to a folder. So the reading says whether it is one.
            await DiskThread.Run(() => Source.Read(path, new EntryTable(path)).Any());
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return exception.Message;
        }

        if (Find(path) is not { } folder)
        {
            return "This belongs to no disk that the app knows.";
        }

        Open(folder);
        return null;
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

        View.SearchAgain();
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
    }

    /// <summary>Finds a folder by its path, from the nearest place around it.</summary>
    internal Folder? Find(string path)
    {
        if (_current.Peek() is { } current && current.Path == path)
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

    private static bool IsIn(string path, string folder)
        => path.StartsWith(folder, StringComparison.Ordinal) && (path.Length == folder.Length || Path.EndsInDirectorySeparator(folder) || path[folder.Length] is '/' or '\\');

    /// <summary>Gets a folder in another one, also before somebody has read it.</summary>
    private Folder GetChild(Folder parent, string name, bool? isLink, bool? isHidden)
    {
        if (!parent.Known.TryGetValue(name, out var folder))
        {
            parent.Known.Add(name, folder = new Folder(parent, name, "", null, ReadChildrenAsync));
        }

        (folder.IsLink, folder.IsHidden) = (isLink ?? folder.IsLink, isHidden ?? folder.IsHidden);
        return folder;
    }

    private void Go(BindableList<Visit> from, BindableList<Visit> to)
    {
        if (from.Count == 0)
        {
            return;
        }

        var visit = from[^1];
        from.RemoveAt(from.Count - 1);
        Remember(to);
        Show(visit.Folder, visit.Selected);
    }

    private void Remember(BindableList<Visit> visits)
    {
        if (_current.Peek() is { } folder)
        {
            visits.Add(new Visit(folder, [.. View.GetSelected().Select(static entry => entry.Name)]));
        }
    }

    private void Show(Folder folder, ImmutableArray<string> selected)
    {
        _current.Value = folder;
        UpdateReaders();
        View.Show(_readers[folder]);
        View.SelectWhenThere(selected);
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

        if (_current.Peek() is { } current)
        {
            Follow(current);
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

    private bool IsNeeded(Folder folder) => folder == _current.Peek() || _open.Contains(folder) || _loading.Contains(folder);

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

        folder.Number = reading.Stamp?.Number ?? folder.Number;
        if (reading.Error is not null)
        {
            if (folder.Children.IsLoaded)
            {
                // The tree shows the reason in its place.
                folder.Children.Items.Clear();
                _ = folder.Children.ReloadAsync();
            }

            if (reading.Error is DirectoryNotFoundException && folder == _current.Peek())
            {
                Leave(folder);
            }

            return;
        }

        if (reading.Folders is { } folders)
        {
            Take(folder, folders);
        }

        if (folder.Children.Error is not null)
        {
            // It can be read again.
            _ = folder.Children.ReloadAsync();
        }
    }

    /// <summary>Finds the folders that the app knows in what is there now. One with the same number and another name is the same one.</summary>
    private void Take(Folder parent, ImmutableArray<SubFolder> folders)
    {
        var byNumber = new Dictionary<FileNumber, Folder>();
        foreach (var known in parent.Known.Values)
        {
            if (known.Number is { } number)
            {
                byNumber.TryAdd(number, known);
            }
        }

        var next = new Dictionary<string, Folder>(folders.Length, StringComparer.Ordinal);
        var taken = new HashSet<Folder>();
        foreach (var sub in folders)
        {
            if (sub.Number is { } number && byNumber.TryGetValue(number, out var folder) && taken.Add(folder))
            {
                next[sub.Name] = folder;
            }
        }

        var hasRenamed = false;
        foreach (var sub in folders)
        {
            if (!next.TryGetValue(sub.Name, out var folder))
            {
                // One that somebody has deleted and made again is the same for the user.
                folder = parent.Known.TryGetValue(sub.Name, out var same) && taken.Add(same) ? same : new Folder(parent, sub.Name, "", null, ReadChildrenAsync);
                next.Add(sub.Name, folder);
            }

            hasRenamed |= folder.Name != sub.Name;
            (folder.Name, folder.Number, folder.IsLink, folder.IsHidden) = (sub.Name, sub.Number ?? folder.Number, sub.IsLink, sub.IsHidden);
        }

        // The open folder can have gone. It stays known until its own reading says so.
        foreach (var (name, folder) in parent.Known)
        {
            if (!taken.Contains(folder) && folder.IsAround(_current.Peek()))
            {
                next.TryAdd(name, folder);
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
            if (folder != _current.Peek() || folder.Path != path)
            {
                // Somebody has gone somewhere else, or it is there again.
                return;
            }

            if (reading.Error is null)
            {
                Told?.Invoke($"{folder.Name} is not there any more.");
                Show(around, []);
                foreach (var visits in (BindableList<Visit>[])[_back, _forward])
                {
                    for (var i = visits.Count - 1; i >= 0; i--)
                    {
                        if (folder.IsAround(visits[i].Folder) || visits[i].Folder == around)
                        {
                            visits.RemoveAt(i);
                        }
                    }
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

            foreach (var reader in _readers.Values)
            {
                reader.Check();
            }
        }

        _isStepping = false;
    }

    /// <summary>A folder that was open, and what was selected in it.</summary>
    private readonly record struct Visit(Folder Folder, ImmutableArray<string> Selected);
}
