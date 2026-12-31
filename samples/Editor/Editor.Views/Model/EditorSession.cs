// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Text;

namespace Editor.Model;

/// <summary>What is open: the folder, and the texts. It knows no window.</summary>
public sealed class EditorSession : IDisposable
{
    private const int MostFolders = 24;
    private const int MostFiles = 20;

    private static readonly TimeSpan s_lastSave = TimeSpan.FromSeconds(5);

    // A program that writes many files gives many hints. This is not seen as a delay.
    private static readonly TimeSpan s_quiet = TimeSpan.FromMilliseconds(150);

    private readonly Dispatcher _dispatcher = Dispatcher.Current;
    private readonly Dictionary<string, IDisposable?> _watchers = new(StringComparer.Ordinal);
    private readonly HashSet<string> _hinted = new(StringComparer.Ordinal);
    private readonly IDisposable _watch;
    private readonly ProblemFinder _problems;
    private readonly State<WorkFolder?> _folder = new(null);
    private readonly State<DotNetRun?> _run = new(null);
    private readonly State<GitChanges?> _changes = new(null);
    private readonly List<OpenDocument> _documents = [];
    private readonly State<EditorOptions> _options = new(new EditorOptions());
    private UnsavedKeeper? _keeper;
    private bool _isWaiting;

    /// <summary>Initializes a new instance of the <see cref="EditorSession"/> class.</summary>
    /// <param name="disk">The disk.</param>
    /// <param name="time">The clock.</param>
    public EditorSession(IDisk disk, TimeProvider time)
    {
        (Disk, Time) = (disk, time);
        _watch = _dispatcher.Follow<string[]>(() => [.. Texts.Select(static text => Path.GetDirectoryName(text.Path)).OfType<string>().Distinct(StringComparer.Ordinal)], Watch);
        _problems = new ProblemFinder(this);
    }

    /// <summary>Called with a message for the user, and with what somebody can do about it: a name and an action, or nothing.</summary>
    public event Action<string, string?, Action?>? Told;

    /// <summary>Called when a document has gone with its file, because the user has moved it to the trash.</summary>
    public event Action<OpenDocument>? Removed;

    /// <summary>Gets the disk.</summary>
    public IDisk Disk { get; }

    /// <summary>Gets the clock.</summary>
    public TimeProvider Time { get; }

    /// <summary>Gets the open folder, or <see langword="null"/>.</summary>
    public WorkFolder? Folder => _folder.Value;

    /// <summary>Gets what builds and tests the open folder, or <see langword="null"/> when no program finds it.</summary>
    public DotNetRun? Run => _run.Value;

    /// <summary>Gets what is different from the last commit, or <see langword="null"/> when no program finds the folder. Nobody asks git until somebody wants to see it.</summary>
    public GitChanges? Changes => _changes.Value;

    /// <summary>Gets the open texts.</summary>
    public BindableList<OpenText> Texts { get; } = [];

    /// <summary>Gets the folders that were open, the newest first.</summary>
    public BindableList<RecentFolder> Recent { get; } = [];

    /// <summary>Gets or sets what the user has chosen.</summary>
    public EditorOptions Options
    {
        get => _options.Value;
        set => _options.Value = value;
    }

    /// <summary>Gets whether the window has gone.</summary>
    public bool HasEnded { get; private set; }

    /// <summary>Opens a folder in the place of the one that is open.</summary>
    /// <param name="path">Its path.</param>
    public WorkFolder OpenFolder(string path)
    {
        CloseFolder();
        var folder = _folder.Value = new WorkFolder(Disk, path, Time);
        if (Disk.Programs is { } programs)
        {
            (_run.Value, _changes.Value) = (new DotNetRun(programs, folder, Time), new GitChanges(programs, path));
        }

        Remember(new RecentFolder(path) { Opened = Time.GetUtcNow() }, static (old, now) => old with { Opened = now.Opened });
        Learn(folder);
        return folder;
    }

    /// <summary>Closes the folder.</summary>
    public void CloseFolder()
    {
        _run.Peek()?.Dispose();
        _changes.Peek()?.Dispose();
        _folder.Peek()?.Dispose();
        (_run.Value, _changes.Value, _folder.Value) = (null, null, null);
    }

    /// <summary>Finds a document by its number, or <see langword="null"/>.</summary>
    /// <param name="id">The number.</param>
    public OpenDocument? FindDocument(int id) => _documents.Find(document => document.Id == id);

    /// <summary>Gets the document of a file. It is the same one each time, and reads nothing.</summary>
    /// <param name="path">The path.</param>
    public OpenDocument GetDocument(string path) => _documents.Find(document => document.Path == path) ?? Add(new OpenDocument(GetFreeId(), path, Find(path)));

    /// <summary>Gets the document of an open text.</summary>
    /// <param name="text">The text.</param>
    public OpenDocument GetDocument(OpenText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var document = _documents.Find(document => document.Text == text);
        if (document is null && text.Path is { } path && _documents.Find(document => document.Text is null && document.Path == path) is { } known)
        {
            known.Fill(text);
            document = known;
        }

        return document ?? Add(new OpenDocument(GetFreeId(), text.Path, text));
    }

    /// <summary>Takes a document of the last time, with its number.</summary>
    /// <param name="id">The number.</param>
    /// <param name="path">The path of its file, or <see langword="null"/>.</param>
    /// <param name="text">Its text when it was kept, or <see langword="null"/> to read the file later.</param>
    /// <returns>The document, or <see langword="null"/> when another one has the number or the file already.</returns>
    public OpenDocument? RecallDocument(int id, string? path, OpenText? text)
    {
        if (FindDocument(id) is not null || _documents.Exists(document => text is null ? document.Path == path : document.Text == text))
        {
            return null;
        }

        return Add(new OpenDocument(id, path, text));
    }

    /// <summary>Gets the text of a document, and begins to read its file when nobody has done it yet.</summary>
    /// <param name="document">A document that <see cref="OpenDocument.IsThere"/>.</param>
    public OpenText Read(OpenDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Text is not { } text)
        {
            document.Fill(text = Open(document.Path ?? throw new InvalidOperationException("The text of this document is gone.")));
        }

        return text;
    }

    /// <summary>Closes a text without a question.</summary>
    /// <param name="document">Its document.</param>
    public void Close(OpenDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Text is { } text)
        {
            document.Empty();
            Texts.Remove(text);
        }
    }

    /// <summary>Opens a file. One that is open already is the same text.</summary>
    /// <param name="path">Its path.</param>
    public OpenText Open(string path)
    {
        if (Find(path) is { } open)
        {
            return open;
        }

        var text = new OpenText(this, path, "", TextDocument.Open(Disk.GetFile(path)));
        Texts.Add(text);
        return text;
    }

    /// <summary>Finds an open text by its path, or <see langword="null"/>.</summary>
    /// <param name="path">The path.</param>
    public OpenText? Find(string path)
    {
        foreach (var text in Texts)
        {
            if (text.Path == path)
            {
                return text;
            }
        }

        return null;
    }

    /// <summary>Makes a text that has no file yet.</summary>
    public OpenText Create()
    {
        var text = new OpenText(this, null, GetFreeName("New text"), new TextDocument());
        Texts.Add(text);
        return text;
    }

    /// <summary>Keeps the texts that nobody has saved from now on.</summary>
    /// <param name="store">Where. It is open.</param>
    public void Keep(UnsavedStore store) => _keeper = new UnsavedKeeper(this, store);

    /// <summary>Gets the id under which a text is kept, or <see langword="null"/> when it is not.</summary>
    /// <param name="text">The text.</param>
    public string? GetKeptId(OpenText text) => _keeper?.GetId(text);

    /// <summary>Brings a text back that was kept. It comes over the one of its file, as one step.</summary>
    /// <param name="kept">What was kept.</param>
    /// <returns>The text, or <see langword="null"/> when the app has ended meanwhile.</returns>
    public async Task<OpenText?> RestoreAsync(KeptText kept)
    {
        TextDocument? document = null;
        if (kept.Path is { } path && Find(path) is null)
        {
            try
            {
                if (await DiskThread.Run(() => Disk.Look(path)) is { IsFolder: false })
                {
                    document = TextDocument.Open(Disk.GetFile(path));
                    await document.Loading;
                }
            }
            catch (Exception exception) when (DiskThread.IsFromDisk(exception) || exception is InvalidDataException or OperationCanceledException)
            {
                // The file has gone, or cannot be read now. The text is here all the same.
                document = null;
            }
        }

        if (HasEnded)
        {
            return null;
        }

        // A file that is open already, such as with the texts of two processes, keeps the one that it has.
        var text = kept.Path is { } file && Find(file) is null
            ? new OpenText(this, file, "", document ?? new TextDocument())
            : new OpenText(this, null, GetFreeName(kept.Path is null ? kept.Name : $"{kept.Name} (not saved)"), new TextDocument());
        text.Restore(kept);
        Texts.Add(text);
        _keeper?.Adopt(text, kept);
        return text;
    }

    /// <summary>Keeps all changes without a pause, because the app ends.</summary>
    /// <returns>The texts with changes that are lost when it ends.</returns>
    public async Task<IReadOnlyList<OpenText>> KeepAllAsync() => _keeper is null ? [.. Texts.Where(static text => text.IsChanged)] : await _keeper.FlushAsync();

    /// <summary>The same when the window has gone, and the program may end at once. A disk that does not answer holds it for a moment only.</summary>
    public void KeepAll() => _keeper?.Flush(s_lastSave);

    /// <summary>Takes what the app has known when it ended.</summary>
    /// <param name="memory">It.</param>
    public void Recall(EditorMemory memory)
    {
        Options = memory.Options;
        foreach (var folder in memory.Folders)
        {
            if (Recent.Count < MostFolders && !Recent.Any(recent => recent.Path == folder.Path))
            {
                Recent.Add(folder.ToRecent());
            }
        }

        // The one that is open now can have been known.
        if (Recent.Count > 0 && Recent[0] is { Files.Length: 0 } first && memory.Folders.FirstOrDefault(folder => folder.Path == first.Path)?.ToRecent() is { } known)
        {
            Recent[0] = first with { Files = known.Files, Branch = first.Branch ?? known.Branch, FileCount = first.FileCount > 0 ? first.FileCount : known.FileCount, Shares = first.Shares.Length > 0 ? first.Shares : known.Shares };
        }
    }

    /// <summary>Creates an empty file or a folder.</summary>
    /// <param name="folder">The way of the folder in which it is.</param>
    /// <param name="name">Its name, or a way with folders that need not be there.</param>
    /// <param name="isFolder">Whether it is a folder.</param>
    /// <returns>Its way, or <see langword="null"/> when that has failed. Then the user was told why.</returns>
    public async Task<string?> CreateAsync(string folder, string name, bool isFolder)
    {
        if (_folder.Peek() is not { } root)
        {
            return null;
        }

        var way = folder + name;
        var isDone = await TryAsync($"{name} cannot be created.", async () =>
        {
            await DiskThread.Run(() =>
            {
                (isFolder ? (Action<string>)Disk.CreateFolder : Disk.CreateFile)(root.GetPath(way));
                return true;
            });
            await root.RefreshAsync(folder);
        });
        return !isDone ? null : isFolder ? way + "/" : way;
    }

    /// <summary>Gives a file or a folder another name. Open texts go with it, also those with changes.</summary>
    /// <param name="path">Its path.</param>
    /// <param name="name">The new name.</param>
    /// <returns>Whether it has the name. If not, the user was told why.</returns>
    public Task<bool> RenameAsync(string path, string name)
    {
        var (around, to) = (Path.GetDirectoryName(path)!, Path.Join(Path.GetDirectoryName(path), name));
        var texts = GetTextsIn(path);
        return TryAsync($"{Path.GetFileName(path)} keeps its name.", () => RunAloneAsync(texts, 0, async () =>
        {
            // The file of a text that is open can be gone, and then the disk would allow it.
            if (Texts.FirstOrDefault(text => text.Path is { } file && IsIn(file, to) && !IsIn(file, path)) is { } other)
            {
                throw new IOException($"{other.Name} is open here, with a text of its own. Close it first.");
            }

            await DiskThread.Run(() =>
            {
                Disk.Rename(path, to);
                return true;
            });

            await RefreshAsync(around);
            if (_folder.Peek() is { } root)
            {
                Rename(root, path, to);
            }

            // One of before can have another file meanwhile.
            foreach (var text in GetTextsIn(path))
            {
                text.MoveTo(to + text.Path![path.Length..]);
            }

            foreach (var document in GetUnreadIn(path))
            {
                document.MoveTo(to + document.Path![path.Length..]);
            }
        }));
    }

    /// <summary>Moves a file or a folder to the trash. A text without changes goes with its file, and one with changes stays.</summary>
    /// <param name="path">Its path.</param>
    /// <returns>Whether it is there. If not, the user was told why.</returns>
    public async Task<bool> MoveToTrashAsync(string path)
    {
        var (name, around, texts) = (Path.GetFileName(path), Path.GetDirectoryName(path)!, GetTextsIn(path));
        Action? undo = null;
        var isDone = await TryAsync($"{name} is not in the trash.", () => RunAloneAsync(texts, 0, async () => undo = await DiskThread.Run(() => Disk.MoveToTrash(path))));
        if (!isDone)
        {
            return false;
        }

        foreach (var text in GetTextsIn(path))
        {
            if (text.Document.IsModified)
            {
                await text.CheckAsync();
            }
            else
            {
                Removed?.Invoke(GetDocument(text));
            }
        }

        foreach (var document in GetUnreadIn(path))
        {
            Removed?.Invoke(document);
        }

        await RefreshAsync(around);
        Say($"{name} is in the trash.", undo is null ? null : "Undo", undo is null ? null : async () =>
        {
            await TryAsync($"{name} is still in the trash.", () => DiskThread.Run(() =>
            {
                undo();
                return true;
            }));
            await RefreshAsync(around);
            CheckTexts();
        });
        return true;
    }

    /// <summary>Somebody works in a file, so it is the first of the last ones.</summary>
    /// <param name="text">The text.</param>
    public void Touch(OpenText text)
    {
        if (Folder is { } folder && text.Path is { } path && folder.GetWay(path) is { } way && Recent.FirstOrDefault(recent => recent.Path == folder.Path) is { } recent && (recent.Files is not [var last, ..] || last != way))
        {
            Recent[Recent.IndexOf(recent)] = recent with { Files = [way, .. recent.Files.Where(file => file != way).Take(MostFiles - 1)] };
        }
    }

    /// <summary>Looks at the files of all open texts.</summary>
    public void CheckTexts()
    {
        foreach (var text in Texts.ToArray())
        {
            _ = text.CheckAsync();
        }
    }

    /// <summary>Tells the user something.</summary>
    /// <param name="text">The text.</param>
    /// <param name="action">The name of what somebody can do about it, or <see langword="null"/>.</param>
    /// <param name="run">What that does.</param>
    public void Say(string text, string? action = null, Action? run = null)
    {
        if (!HasEnded)
        {
            Told?.Invoke(text, action, run);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (HasEnded)
        {
            return;
        }

        KeepAll();
        HasEnded = true;
        _keeper?.Dispose();
        _problems.Dispose();
        _watch.Dispose();
        Watch([]);
        _run.Peek()?.Dispose();
        _changes.Peek()?.Dispose();
        _folder.Peek()?.Dispose();
    }

    private static bool IsIn(string path, string folder) => path == folder || (path.StartsWith(folder, StringComparison.Ordinal) && path[folder.Length] == Path.DirectorySeparatorChar);

    private OpenText[] GetTextsIn(string path) => [.. Texts.Where(text => text.Path is { } file && IsIn(file, path))];

    private OpenDocument[] GetUnreadIn(string path) => [.. _documents.Where(document => document is { Text: null, Path: { } file } && IsIn(file, path))];

    // Not one after the other: what is open before the app has read what it knows must not get a number from the last time.
    private int GetFreeId()
    {
        int id;
        do
        {
            id = Random.Shared.Next(1, int.MaxValue);
        }
        while (FindDocument(id) is not null);
        return id;
    }

    private OpenDocument Add(OpenDocument document)
    {
        _documents.Add(document);
        return document;
    }

    private string GetFreeName(string name)
    {
        var free = name;
        for (var i = 2; Texts.Any(text => text.Name == free); i++)
        {
            free = $"{name} {i}";
        }

        return free;
    }

    private async Task<bool> TryAsync(string failure, Func<Task> action)
    {
        try
        {
            await action();
            return true;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            Say($"{failure} {exception.Message}");
            return false;
        }
    }

    /// <summary>Does something while nobody reads or writes some texts.</summary>
    private static Task RunAloneAsync(OpenText[] texts, int start, Func<Task> action) => start == texts.Length ? action() : texts[start].RunAloneAsync(async () =>
    {
        await RunAloneAsync(texts, start + 1, action);
        return true;
    });

    private async Task RefreshAsync(string path)
    {
        if (_folder.Peek() is { } root && (path == root.Path ? "" : root.GetWay(path) + "/") is not "/" and var way)
        {
            await root.RefreshAsync(way);
        }
    }

    /// <summary>The last files of the folder have their new names in the list, too. A file that is gone can have had the new name before, and then it is there once.</summary>
    private void Rename(WorkFolder root, string from, string to)
    {
        if (Recent.FirstOrDefault(recent => recent.Path == root.Path) is { } recent)
        {
            var files = recent.Files.Select(file => root.GetPath(file) is var path && IsIn(path, from) ? root.GetWay(to + path[from.Length..]) ?? file : file).Distinct(StringComparer.Ordinal).ToImmutableArray();
            if (!files.SequenceEqual(recent.Files))
            {
                Recent[Recent.IndexOf(recent)] = recent with { Files = files };
            }
        }
    }

    /// <summary>Watches the folders of the open texts.</summary>
    private void Watch(string[] folders)
    {
        foreach (var folder in _watchers.Keys.Where(folder => !folders.Contains(folder)).ToArray())
        {
            _watchers.Remove(folder, out var watcher);
            watcher?.Dispose();
        }

        foreach (var folder in folders)
        {
            if (!_watchers.ContainsKey(folder))
            {
                _watchers[folder] = Disk.Watch(folder, () => DiskThread.Tell(_dispatcher, static hint => hint.Session.OnHint(hint.Folder), (Session: this, Folder: folder)));
            }
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void OnHint(string folder)
    {
        _hinted.Add(folder);
        if (_isWaiting || HasEnded)
        {
            return;
        }

        _isWaiting = true;
        await Task.Delay(s_quiet, Time);
        _isWaiting = false;
        var texts = Texts.Where(text => text.Path is { } path && _hinted.Contains(Path.GetDirectoryName(path)!)).ToArray();
        _hinted.Clear();
        foreach (var text in HasEnded ? [] : texts)
        {
            _ = text.CheckAsync();
        }
    }

    private void Remember(RecentFolder folder, Func<RecentFolder, RecentFolder, RecentFolder> join)
    {
        if (Recent.FirstOrDefault(recent => recent.Path == folder.Path) is { } old)
        {
            Recent.Remove(old);
            folder = join(old, folder);
        }

        Recent.Insert(0, folder);
        while (Recent.Count > MostFolders)
        {
            Recent.RemoveAt(Recent.Count - 1);
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void Learn(WorkFolder folder)
    {
        // The tree comes first: it is what somebody looks at.
        await folder.Loading;
        await folder.Files.ReadAsync();
        if (!HasEnded && _folder.Peek() == folder && folder.Files.IsThere && Recent.FirstOrDefault(recent => recent.Path == folder.Path) is { } recent)
        {
            Recent[Recent.IndexOf(recent)] = recent with { Branch = folder.Branch, FileCount = folder.Files.Files.Length, Shares = folder.Files.Shares };
        }
    }
}
