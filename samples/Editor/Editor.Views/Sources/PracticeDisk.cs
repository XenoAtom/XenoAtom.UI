// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using Editor.Model;
using XenoAtom.UI;

namespace Editor.Sources;

/// <summary>A disk that is only played, in memory. It can be away, and somebody else can change it, so tests and visitors see what a real one does.</summary>
/// <param name="time">The clock, for the dates of the files.</param>
public sealed class PracticeDisk(TimeProvider time) : IDisk
{
    private readonly Lock _lock = new();
    private readonly SortedDictionary<string, Item> _items = new(StringComparer.Ordinal) { [Root] = new Item() };
    private readonly List<Watcher> _watchers = [];
    private long _ticks;

    /// <summary>Gets the path of the folder with everything.</summary>
    public static string Root { get; } = OperatingSystem.IsWindows() ? @"P:\" : "/practice";

    /// <inheritdoc/>
    public bool IsOfComputer => false;

    /// <summary>Gets or sets the programs. By default there are none, because none of the computer finds these files. Played ones can answer for them.</summary>
    public IPrograms? Programs { get; set; }

    /// <summary>Gets or sets whether nobody can reach it, as a disk of the network whose computer sleeps.</summary>
    public bool IsAway { get; set; }

    /// <summary>Gets or sets what is asked before a file is written, for a test. It can throw or wait.</summary>
    public Action<string>? Writing { get; set; }

    /// <summary>Gets or sets what is asked before a file is read, for a test. It can throw or wait, and runs on the thread that reads.</summary>
    public Action<string>? Reading { get; set; }

    /// <summary>Gets how many folders are watched now.</summary>
    public int WatcherCount
    {
        get
        {
            lock (_lock)
            {
                return _watchers.Count;
            }
        }
    }

    /// <summary>Creates the disk with a small project on it.</summary>
    /// <param name="time">The clock.</param>
    /// <param name="folder">The path of the project.</param>
    public static PracticeDisk CreateSample(TimeProvider time, out string folder)
    {
        var disk = new PracticeDisk(time);
        folder = Path.Join(Root, "Tideline");
        using var stream = typeof(PracticeDisk).Assembly.GetManifestResourceStream("Practice.txt")!;
        var text = new StreamReader(stream, Encoding.UTF8).ReadToEnd().ReplaceLineEndings("\n");

        // Each file begins with a line such as "=== src/Program.cs".
        foreach (var part in text.Split("\n=== ").Skip(1))
        {
            var end = part.IndexOf('\n');
            disk.Write(Path.Join(folder, part[..end].Trim()), part[(end + 1)..].TrimEnd('\n') + "\n");
        }

        return disk;
    }

    /// <summary>Writes a file as another program does, with the folders around it.</summary>
    public void Write(string path, string text) => Write(path, Encoding.UTF8.GetBytes(text));

    /// <summary>Writes a file as another program does, with the folders around it.</summary>
    public void Write(string path, byte[] bytes)
    {
        path = Clean(path);
        lock (_lock)
        {
            AddFolders(Path.GetDirectoryName(path)!);
            _items[path] = new Item { Bytes = bytes, Changed = GetTime() };
        }

        Tell(path);
    }

    /// <summary>Gets the text of a file, or <see langword="null"/>.</summary>
    public string? TryRead(string path) => TryReadBytes(path) is { } bytes ? Encoding.UTF8.GetString(bytes) : null;

    /// <summary>Gets the bytes of a file, or <see langword="null"/>.</summary>
    public byte[]? TryReadBytes(string path)
    {
        lock (_lock)
        {
            return _items.GetValueOrDefault(Clean(path))?.Bytes;
        }
    }

    /// <summary>Deletes something as another program does.</summary>
    public void Delete(string path)
    {
        lock (_lock)
        {
            foreach (var (key, _) in GetTree(Clean(path)))
            {
                _items.Remove(key);
            }
        }

        Tell(path);
    }

    /// <inheritdoc/>
    public IReadOnlyList<DiskEntry> Read(string folder)
    {
        lock (_lock)
        {
            VerifyIsHere();
            folder = Clean(folder);
            return _items.GetValueOrDefault(folder) is not { Bytes: null }
                ? throw new DirectoryNotFoundException($"There is no folder {Path.GetFileName(folder)}.")
                : [.. _items.Where(item => item.Key != folder && Path.GetDirectoryName(item.Key) == folder).Select(static item => GetEntry(item.Key, item.Value))];
        }
    }

    /// <inheritdoc/>
    public DiskEntry? Look(string path)
    {
        lock (_lock)
        {
            VerifyIsHere();
            return _items.TryGetValue(Clean(path), out var item) ? GetEntry(Clean(path), item) : null;
        }
    }

    /// <inheritdoc/>
    public FileGrant GetFile(string path) => new PracticeFile(this, Clean(path));

    /// <inheritdoc/>
    public Stream OpenRead(string path)
    {
        Reading?.Invoke(path);
        lock (_lock)
        {
            VerifyIsHere();
            return _items.GetValueOrDefault(Clean(path)) switch
            {
                { Bytes: { } bytes } => new MemoryStream(bytes, writable: false),
                null => throw new FileNotFoundException($"There is no file {Path.GetFileName(path)}."),
                _ => throw new UnauthorizedAccessException($"{Path.GetFileName(path)} is a folder."),
            };
        }
    }

    /// <inheritdoc/>
    public IDisposable Watch(string folder, Action hint)
    {
        var watcher = new Watcher(this, Clean(folder), hint);
        lock (_lock)
        {
            _watchers.Add(watcher);
        }

        return watcher;
    }

    /// <inheritdoc/>
    public void CreateFile(string path) => Create(path, new Item { Bytes = [], Changed = GetTime() });

    /// <inheritdoc/>
    public void CreateFolder(string path) => Create(path, new Item { Changed = GetTime() });

    /// <inheritdoc/>
    public void Rename(string from, string to)
    {
        (from, to) = (Clean(from), Clean(to));
        lock (_lock)
        {
            VerifyIsFree(to);
            foreach (var (path, item) in GetTree(from))
            {
                _items.Remove(path);
                _items[to + path[from.Length..]] = item;
            }
        }

        Tell(from);
        Tell(to);
    }

    /// <inheritdoc/>
    public Action MoveToTrash(string path)
    {
        path = Clean(path);
        KeyValuePair<string, Item>[] tree;
        lock (_lock)
        {
            VerifyIsHere();
            tree = GetTree(path);
        }

        Delete(path);
        return () =>
        {
            lock (_lock)
            {
                VerifyIsFree(path);
                foreach (var (key, item) in tree)
                {
                    _items[key] = item;
                }
            }

            Tell(path);
        };
    }

    private static string Clean(string path) => path.Length > Root.Length ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) : Root;

    private static DiskEntry GetEntry(string path, Item item) => new(Path.GetFileName(path), item.Bytes is null, IsLink: false, item.Bytes?.Length ?? 0);

    // Two writes in the same moment have different dates, as on a real disk.
    private DateTimeOffset GetTime() => time.GetUtcNow().AddTicks(++_ticks);

    private void Create(string path, Item item)
    {
        path = Clean(path);
        lock (_lock)
        {
            VerifyIsFree(path);
            AddFolders(Path.GetDirectoryName(path)!);
            _items[path] = item;
        }

        Tell(path);
    }

    private KeyValuePair<string, Item>[] GetTree(string path)
        => _items.TryGetValue(path, out var item) ? [new(path, item), .. _items.Where(item => item.Key.StartsWith(path + Path.DirectorySeparatorChar, StringComparison.Ordinal))] : throw new FileNotFoundException($"There is no {Path.GetFileName(path)}.");

    private void AddFolders(string folder)
    {
        for (; !_items.ContainsKey(folder); folder = Path.GetDirectoryName(folder)!)
        {
            _items[folder] = new Item { Changed = GetTime() };
        }
    }

    private void VerifyIsHere()
    {
        if (IsAway)
        {
            throw new IOException("The practice disk does not answer.");
        }
    }

    private void VerifyIsFree(string path)
    {
        VerifyIsHere();
        if (_items.ContainsKey(path))
        {
            throw new IOException($"{Path.GetFileName(path)} is there already.");
        }
    }

    private void Tell(string path)
    {
        Watcher[] watchers;
        lock (_lock)
        {
            watchers = [.. _watchers.Where(watcher => watcher.Folder == Path.GetDirectoryName(Clean(path)))];
        }

        foreach (var watcher in watchers)
        {
            watcher.Hint();
        }
    }

    private sealed class Item
    {
        /// <summary>Gets the content, or <see langword="null"/> for a folder.</summary>
        public byte[]? Bytes { get; init; }

        public DateTimeOffset Changed { get; init; }
    }

    private sealed class Watcher(PracticeDisk disk, string folder, Action hint) : IDisposable
    {
        public string Folder => folder;

        public Action Hint => hint;

        public void Dispose()
        {
            lock (disk._lock)
            {
                disk._watchers.Remove(this);
            }
        }
    }

    /// <summary>A file on the disk. It has a path, but no other program finds anything there.</summary>
    private sealed class PracticeFile(PracticeDisk disk, string path) : FileGrant(System.IO.Path.GetFileName(path), path)
    {
        private readonly PracticeDisk _disk = disk;
        private readonly string _path = path;

        public override ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default) => new(_disk.OpenRead(_path));

        public override ValueTask<Stream> OpenWriteAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException("The app replaces files as a whole.");

        public override async ValueTask ReplaceAsync(Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken = default)
        {
            _disk.Writing?.Invoke(_path);
            using var content = new MemoryStream();
            await write(content, cancellationToken).ConfigureAwait(false);
            lock (_disk._lock)
            {
                _disk.VerifyIsHere();
            }

            _disk.Write(_path, content.ToArray());
        }

        public override ValueTask<FileStamp?> GetStampAsync(CancellationToken cancellationToken = default)
        {
            lock (_disk._lock)
            {
                _disk.VerifyIsHere();
                return new(_disk._items.GetValueOrDefault(_path) is { Bytes: { } bytes } item ? new FileStamp(bytes.Length, item.Changed) : (FileStamp?)null);
            }
        }
    }
}
