// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using Files.Model;

namespace Files.Sources;

/// <summary>A disk that is only played, in memory. It can be slow, not readable or away, and lose its notifications. Any thread can use it.</summary>
public sealed class PracticeFiles : IFileSource
{
    private static readonly char[] s_separators = ['/', '\\'];

    private readonly Lock _lock = new();
    private readonly TimeProvider _time;
    private readonly Node _root;
    private readonly Dictionary<string, List<Watcher>> _watchers = new(StringComparer.Ordinal);
    private readonly StringComparer _names;
    private ulong _lastNumber;
    private long _readCount;

    /// <summary>Initializes a new instance of the <see cref="PracticeFiles"/> class.</summary>
    /// <param name="time">The clock, for the dates of what changes.</param>
    /// <param name="isCaseSensitive">Whether <c>a</c> and <c>A</c> are two names.</param>
    public PracticeFiles(TimeProvider time, bool isCaseSensitive = true)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
        _names = isCaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
        _root = Create("", FileKind.Folder);
    }

    /// <summary>Gets where the files begin. Each computer has such a path.</summary>
    public static string Root { get; } = Path.GetFullPath(OperatingSystem.IsWindows() ? @"P:\" : "/practice");

    /// <inheritdoc/>
    public string Name => "Practice disk";

    /// <summary>Gets or sets how long each step waits, in real time.</summary>
    public TimeSpan Delay { get; set; }

    /// <summary>Gets or sets whether the disk does not answer: each step fails.</summary>
    public bool IsAway { get; set; }

    /// <summary>Gets or sets whether nothing tells of changes.</summary>
    public bool LosesHints { get; set; }

    /// <summary>Gets or sets what each step waits for, so that a test can hold it.</summary>
    internal ManualResetEventSlim? Gate { get; set; }

    /// <summary>Gets how often a folder was read.</summary>
    internal long ReadCount => Interlocked.Read(ref _readCount);

    /// <summary>Gets how many watches there are.</summary>
    internal int WatchCount
    {
        get
        {
            lock (_lock)
            {
                return _watchers.Values.Sum(static list => list.Count);
            }
        }
    }

    /// <summary>Creates a disk with some folders and files to look at.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>The disk.</returns>
    public static PracticeFiles CreateSample(TimeProvider time)
    {
        var disk = new PracticeFiles(time);
        SampleFiles.Fill(disk);
        return disk;
    }

    /// <inheritdoc/>
    public IReadOnlyList<FilePlace> ReadPlaces() => [new FilePlace(Root, "Practice disk", PlaceKind.Disk)];

    /// <inheritdoc/>
    public IEnumerable<FileEntry> Read(string folder, EntryTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        Wait();
        Interlocked.Increment(ref _readCount);
        (string Name, FileKind Kind, long Size, DateTime Modified, FileMarks Marks)[] all;
        lock (_lock)
        {
            var node = Follow(Find(folder)) ?? throw new DirectoryNotFoundException("The folder is not there any more.");
            if (node.Children is not { } children)
            {
                throw new IOException($"This is no folder: {node.Name}");
            }

            if (node.IsUnreadable)
            {
                throw new UnauthorizedAccessException($"You may not read this folder: {node.Name}");
            }

            all = [.. children.Values.Select(child => (child.Name, GetKind(child), child.Length, child.Modified, child.Marks))];
        }

        foreach (var (name, kind, size, modified, marks) in all)
        {
            yield return table.Take(name, kind, size, modified, marks);
        }
    }

    /// <inheritdoc/>
    public FileStamp? Look(string path)
    {
        Wait();
        lock (_lock)
        {
            return Find(path) is { } node ? new FileStamp(new FileNumber(1, node.Number), node.Kind, node.Length, node.Modified, node.Marks) : null;
        }
    }

    /// <inheritdoc/>
    public Stream OpenRead(string path)
    {
        Wait();
        lock (_lock)
        {
            var node = Follow(Find(path)) ?? throw new FileNotFoundException("The file is not there any more.");
            return node.IsUnreadable ? throw new UnauthorizedAccessException($"You may not read this file: {node.Name}")
                : node.Kind != FileKind.File ? throw new IOException($"This has no content: {node.Name}")
                : new MemoryStream(node.Content ?? new byte[node.Length], writable: false);
        }
    }

    /// <inheritdoc/>
    public IDisposable? Watch(string folder, Action<bool> hint)
    {
        ArgumentNullException.ThrowIfNull(hint);
        lock (_lock)
        {
            if (Find(folder) is null)
            {
                return null;
            }

            var watcher = new Watcher(this, folder, hint);
            if (!_watchers.TryGetValue(folder, out var list))
            {
                _watchers.Add(folder, list = []);
            }

            list.Add(watcher);
            return watcher;
        }
    }

    /// <inheritdoc/>
    public string? GetLocalPath(string path) => null;

    /// <summary>Creates a folder and those around it, as another program would.</summary>
    /// <param name="path">The path, from the root on or from the start of the computer.</param>
    public void AddFolder(string path) => Change(path, static _ => { }, FileKind.Folder);

    /// <summary>Writes a file, as another program would.</summary>
    /// <param name="path">The path.</param>
    /// <param name="content">What is in it.</param>
    public void Write(string path, byte[] content) => Change(path, node => (node.Content, node.Length) = (content, content.Length), FileKind.File);

    /// <summary>Writes a text file, as another program would.</summary>
    /// <param name="path">The path.</param>
    /// <param name="text">What is in it.</param>
    public void Write(string path, string text) => Write(path, Encoding.UTF8.GetBytes(text));

    /// <summary>Creates a file that has only a size, and zeros in it.</summary>
    /// <param name="path">The path.</param>
    /// <param name="size">The number of bytes.</param>
    /// <param name="modified">The date, or <see langword="null"/> for now.</param>
    public void AddFile(string path, long size, DateTime? modified = null) => Change(path, node => (node.Content, node.Length, node.Modified) = (null, size, modified ?? node.Modified), FileKind.File);

    /// <summary>Creates a link.</summary>
    /// <param name="path">The path of the link.</param>
    /// <param name="target">Where it leads.</param>
    public void AddLink(string path, string target) => Change(path, node => node.Target = target, FileKind.Link);

    /// <summary>Changes something of a name that is there.</summary>
    internal void SetNode(string path, bool? isUnreadable = null, FileMarks? marks = null, DateTime? modified = null) => Change(path, node =>
        (node.IsUnreadable, node.Marks, node.Modified) = (isUnreadable ?? node.IsUnreadable, marks ?? node.Marks, modified ?? node.Modified), null);

    /// <summary>Gives a name to something else, as another program would.</summary>
    /// <param name="from">The old path.</param>
    /// <param name="to">The new path.</param>
    public void Move(string from, string to)
    {
        lock (_lock)
        {
            var (oldParent, node) = (FindParent(from), Find(from) ?? throw new FileNotFoundException(from));
            var newParent = FindParent(to);
            oldParent.Children!.Remove(node.Name);
            node.Name = GetName(to);
            newParent.Children![node.Name] = node;
            oldParent.Modified = newParent.Modified = GetNow();
        }

        Tell(from);
        Tell(to);
    }

    /// <summary>Takes something away with all that is in it, as another program would.</summary>
    /// <param name="path">The path.</param>
    public void Remove(string path)
    {
        lock (_lock)
        {
            var parent = FindParent(path);
            parent.Children!.Remove(GetName(path));
            parent.Modified = GetNow();
        }

        Tell(path);
    }

    /// <summary>Says that so much has happened that nobody knows what, or that no watch works any more.</summary>
    internal void Overflow(bool isLost)
    {
        Watcher[] all;
        lock (_lock)
        {
            all = [.. _watchers.Values.SelectMany(static list => list)];
        }

        foreach (var watcher in all)
        {
            watcher.Hint(!isLost);
        }
    }

    private static string GetName(string path) => Path.GetFileName(Path.TrimEndingDirectorySeparator(path));

    private static string GetFull(string path) => Path.IsPathRooted(path) ? path : Path.Join(Root, path);

    private static string GetFolder(string path) => Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(GetFull(path)))!;

    private DateTime GetNow() => _time.GetUtcNow().UtcDateTime;

    private void Change(string path, Action<Node> change, FileKind? kind)
    {
        lock (_lock)
        {
            var node = _root;
            var names = GetFull(path)[Root.Length..].Split(s_separators, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < names.Length; i++)
            {
                var children = node.Children ?? throw new IOException($"This is no folder: {node.Name}");
                if (!children.TryGetValue(names[i], out var child))
                {
                    child = Create(names[i], i < names.Length - 1 ? FileKind.Folder : kind ?? throw new FileNotFoundException(path));
                    children.Add(child.Name, child);
                    node.Modified = child.Modified;
                }

                node = child;
            }

            if (kind is not null)
            {
                node.Modified = GetNow();
            }

            change(node);
        }

        Tell(path);
    }

    private Node Create(string name, FileKind kind) => new(name, ++_lastNumber, kind)
    {
        Modified = GetNow(),
        Marks = name.StartsWith('.') ? FileMarks.Hidden : 0,
        Children = kind == FileKind.Folder ? new Dictionary<string, Node>(_names) : null,
    };

    private void Tell(string path)
    {
        if (LosesHints)
        {
            return;
        }

        Watcher[] all;
        lock (_lock)
        {
            all = _watchers.TryGetValue(GetFolder(path), out var list) ? [.. list] : [];
        }

        foreach (var watcher in all)
        {
            watcher.Hint(true);
        }
    }

    private void Wait()
    {
        Gate?.Wait();
        if (Delay > TimeSpan.Zero)
        {
            Thread.Sleep(Delay);
        }

        if (IsAway)
        {
            throw new IOException("The disk does not answer.");
        }
    }

    private Node FindParent(string path) => Find(GetFolder(path)) is { Children: not null } parent ? parent : throw new DirectoryNotFoundException(path);

    private Node? Find(string path)
    {
        path = GetFull(path);
        if (!path.StartsWith(Path.TrimEndingDirectorySeparator(Root), StringComparison.Ordinal))
        {
            return null;
        }

        Node? node = _root;
        foreach (var name in path[Math.Min(path.Length, Root.Length)..].Split(s_separators, StringSplitOptions.RemoveEmptyEntries))
        {
            node = Follow(node)?.Children?.GetValueOrDefault(name);
        }

        return node;
    }

    /// <summary>Gets what a link leads to. After some links it is a circle.</summary>
    private Node? Follow(Node? node)
    {
        for (var i = 0; i < 8 && node?.Target is { } target; i++)
        {
            node = Find(target);
        }

        return node is { Target: not null } ? null : node;
    }

    private FileKind GetKind(Node node) => node.Kind == FileKind.Link && Follow(node)?.Kind == FileKind.Folder ? FileKind.FolderLink : node.Kind;

    private sealed class Node(string name, ulong number, FileKind kind)
    {
        public string Name { get; set; } = name;

        public ulong Number => number;

        public FileKind Kind => kind;

        public long Length { get; set; }

        public byte[]? Content { get; set; }

        public DateTime Modified { get; set; }

        public FileMarks Marks { get; set; }

        public string? Target { get; set; }

        public bool IsUnreadable { get; set; }

        public Dictionary<string, Node>? Children { get; init; }
    }

    private sealed class Watcher(PracticeFiles disk, string folder, Action<bool> hint) : IDisposable
    {
        public Action<bool> Hint => hint;

        public void Dispose()
        {
            lock (disk._lock)
            {
                if (disk._watchers.TryGetValue(folder, out var list) && list.Remove(this) && list.Count == 0)
                {
                    disk._watchers.Remove(folder);
                }
            }
        }
    }
}
