// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using Files.Model;

namespace Files.Sources;

/// <summary>
/// A disk that is only played, in memory. It can be slow, full, not readable or away, make no difference between <c>a</c> and <c>A</c>, have no trash, and lose its notifications. Folders in it can be
/// disks of their own. Any thread can use it.
/// </summary>
public sealed partial class PracticeFiles : IFileSource
{
    private static readonly char[] s_separators = ['/', '\\'];

    private readonly Lock _lock = new();
    private readonly TimeProvider _time;
    private readonly Node _root;
    private readonly Dictionary<string, List<Watcher>> _watchers = new(StringComparer.Ordinal);
    private ulong _lastNumber;
    private long _readCount;

    /// <summary>Initializes a new instance of the <see cref="PracticeFiles"/> class.</summary>
    /// <param name="time">The clock, for the dates of what changes.</param>
    /// <param name="isCaseSensitive">Whether <c>a</c> and <c>A</c> are two names.</param>
    public PracticeFiles(TimeProvider time, bool isCaseSensitive = true)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
        Main = new PracticeDisk(1, isCaseSensitive);
        _root = Create("", FileKind.Folder, Main);
    }

    /// <summary>Gets where the files begin. Each computer has such a path.</summary>
    public static string Root { get; } = Path.GetFullPath(OperatingSystem.IsWindows() ? @"P:\" : "/practice");

    private static string TrashRoot { get; } = Path.TrimEndingDirectorySeparator(Root) + "-trash";

    /// <inheritdoc/>
    public string Name => "Practice disk";

    /// <summary>Gets or sets how long each step waits, in real time.</summary>
    public TimeSpan Delay { get; set; }

    /// <summary>Gets or sets whether the disk does not answer: each step fails.</summary>
    public bool IsAway { get; set; }

    /// <summary>Gets what the disk can do. A folder can be a disk of its own, see <see cref="AddDisk"/>.</summary>
    internal PracticeDisk Main { get; }

    /// <summary>Gets or sets whether nothing tells of changes.</summary>
    public bool LosesHints { get; set; }

    /// <summary>Gets or sets what each step waits for, so that a test can hold it.</summary>
    internal ManualResetEventSlim? Gate { get; set; }

    /// <summary>Gets or sets the number of the next file. Some disks give the number of a file that has gone to the next new one.</summary>
    internal ulong NextNumber
    {
        get => _lastNumber + 1;
        set => _lastNumber = value - 1;
    }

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
        SampleFiles.Fill(disk, time);
        return disk;
    }

    /// <summary>Gets where somebody can begin. By default only the disk itself.</summary>
    internal List<FilePlace> Places { get; } = [new FilePlace(Root, "Practice disk", PlaceKind.Disk)];

    /// <inheritdoc/>
    public IReadOnlyList<FilePlace> ReadPlaces() => [.. Places];

    /// <inheritdoc/>
    public DiskSpace? ReadSpace(string path)
    {
        Wait(path: path);
        lock (_lock)
        {
            if (Follow(Find(path)) is not { } node || node.Disk.Capacity == long.MaxValue)
            {
                return null;
            }

            // In memory it takes no time to look at all files.
            var types = new long[FileTypes.Count];
            Add(node.Disk == Main ? _root : node);
            return new DiskSpace(node.Disk.Capacity, node.Disk.Capacity - node.Disk.Used, types);

            void Add(Node part)
            {
                if (part.Disk == node.Disk)
                {
                    types[(int)FileTypes.Get(part.Name, part.Kind)] += part.Length;
                    foreach (var child in part.Children?.Values ?? Enumerable.Empty<Node>())
                    {
                        Add(child);
                    }
                }
            }
        }
    }

    /// <inheritdoc/>
    public IEnumerable<FileEntry> Read(string folder, EntryTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        Wait(path: folder);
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
    public EntryStamp? Look(string path)
    {
        Wait(path: path);
        lock (_lock)
        {
            return Find(path) is { } node ? GetStamp(node) : null;
        }
    }

    /// <inheritdoc/>
    public Stream OpenRead(string path)
    {
        Wait(path: path);
        lock (_lock)
        {
            var node = Follow(Find(path)) ?? throw new FileNotFoundException("The file is not there any more.");
            return node.IsUnreadable ? throw new UnauthorizedAccessException($"You may not read this file: {node.Name}")
                : node.Kind != FileKind.File ? throw new IOException($"This has no content: {node.Name}")
                : node.Content is { } content ? new MemoryStream(content, writable: false)
                : new SampleStream(node.Length, node.Sample);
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

    /// <inheritdoc/>
    public string? GetPath(string localPath) => null;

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

    /// <summary>Creates a file whose content is made each time when somebody reads it.</summary>
    /// <param name="path">The path.</param>
    /// <param name="size">The number of bytes.</param>
    /// <param name="sample">Fills a part of the content, from a place on.</param>
    /// <param name="description">What a screen reader says about a picture.</param>
    internal void AddFile(string path, long size, SampleContent sample, string? description = null)
        => Change(path, node => (node.Content, node.Length, node.Sample) = (null, size, new SampleFile(sample, description)), FileKind.File);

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
            Put(oldParent, node, newParent, GetName(to));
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
            if (parent.Children!.Remove(GetName(path), out var node))
            {
                node.Disk.Used -= GetSize(node);
            }

            parent.Modified = GetNow();

            // As on Linux: the watch belongs to the folder and not to its name, and says nothing when the folder goes.
            var full = Path.TrimEndingDirectorySeparator(GetFull(path));
            foreach (var folder in _watchers.Keys.Where(folder => folder == full || folder.StartsWith(full + Path.DirectorySeparatorChar, StringComparison.Ordinal)).ToArray())
            {
                _watchers.Remove(folder);
            }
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

    // The practice root has no parent, whether it is a drive root or a folder on a Unix system.
    private static string? GetFolder(string path)
    {
        var full = Path.TrimEndingDirectorySeparator(GetFull(path));
        return full == Root ? null : Path.GetDirectoryName(full);
    }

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
                    child = Create(names[i], i < names.Length - 1 ? FileKind.Folder : kind ?? throw new FileNotFoundException(path), node.Disk);
                    child.Parent = node;
                    children.Add(child.Name, child);
                    node.Modified = child.Modified;
                }

                node = child;
            }

            if (kind is not null)
            {
                node.Modified = GetNow();
            }

            var size = node.Length;
            change(node);
            node.Disk.Used += node.Length - size;
        }

        Tell(path);
    }

    private Node Create(string name, FileKind kind, PracticeDisk disk) => new(name, ++_lastNumber, kind, disk)
    {
        Created = GetNow(),
        Modified = GetNow(),
        Marks = name.StartsWith('.') ? FileMarks.Hidden : 0,
        Children = kind == FileKind.Folder ? new Dictionary<string, Node>(disk.Names) : null,
    };

    private void Tell(string path)
    {
        if (LosesHints || GetFolder(path) is not { } folder)
        {
            return;
        }

        Watcher[] all;
        lock (_lock)
        {
            all = _watchers.TryGetValue(folder, out var list) ? [.. list] : [];
        }

        foreach (var watcher in all)
        {
            watcher.Hint(true);
        }
    }

    private static EntryStamp GetStamp(Node node) => new(new FileNumber(node.Disk.Number, node.Disk.HasNumbers || node.Length > 0 || node.Kind == FileKind.Folder ? node.Number : 0), node.Kind, node.Length, node.Modified, node.Marks, node.Created);

    /// <summary>Waits as the disk does, and fails when it is away or a test wants it.</summary>
    /// <param name="step">What somebody does.</param>
    /// <param name="path">With what.</param>
    private void Wait([System.Runtime.CompilerServices.CallerMemberName] string step = "", string path = "")
    {
        OnStep?.Invoke(step, path);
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

    private Node FindParent(string path) => FindParentOrLink(path) is { Children: not null } parent ? parent : throw new DirectoryNotFoundException(path);

    private Node? Find(string path)
    {
        if (path.StartsWith(TrashRoot, StringComparison.Ordinal))
        {
            return _trash.GetValueOrDefault(path);
        }

        path = GetFull(path);
        if (!path.StartsWith(Path.TrimEndingDirectorySeparator(Root), StringComparison.Ordinal))
        {
            return null;
        }

        Node? node = _root;
        foreach (var name in path[Math.Min(path.Length, Root.Length)..].Split(s_separators, StringSplitOptions.RemoveEmptyEntries))
        {
            node = Follow(node)?.Children?.GetValueOrDefault(name);
            if (node is { Disk.IsAway: true })
            {
                // Nobody finds a disk that somebody has pulled out.
                return null;
            }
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

    private sealed class Node(string name, ulong number, FileKind kind, PracticeDisk disk)
    {
        public PracticeDisk Disk { get; set; } = disk;

        /// <summary>Gets or sets the folder with it.</summary>
        public Node? Parent { get; set; }

        public string Name { get; set; } = name;

        public ulong Number => number;

        public FileKind Kind => kind;

        public long Length { get; set; }

        public byte[]? Content { get; set; }

        /// <summary>Gets or sets what makes the content, when it is not in memory. Without it there are zeros.</summary>
        public SampleFile? Sample { get; set; }

        public DateTime Created { get; init; }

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
