// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;

namespace Files.Sources;

/// <summary>The steps with which the app changes the disk.</summary>
public sealed partial class PracticeFiles
{
    private readonly Dictionary<string, Node> _trash = new(StringComparer.Ordinal);
    private ulong _lastDisk = 1;
    private int _lastTrashed;

    /// <summary>Gets or sets what is called before each step, with its name and the path. It can fail, or change something in this moment as another program would.</summary>
    internal Action<string, string>? OnStep { get; set; }

    /// <summary>Gets the names of what is in the trash.</summary>
    internal IReadOnlyList<string> Trash
    {
        get
        {
            lock (_lock)
            {
                return [.. _trash.Values.Select(static node => node.Name)];
            }
        }
    }

    /// <summary>Makes a folder that is a disk of its own.</summary>
    /// <param name="path">The path of the folder, which is not there yet.</param>
    /// <param name="isCaseSensitive">Whether <c>a</c> and <c>A</c> are two names.</param>
    /// <returns>What it can do.</returns>
    internal PracticeDisk AddDisk(string path, bool isCaseSensitive = true)
    {
        AddFolder(GetFolder(path) ?? throw new DirectoryNotFoundException(path));
        lock (_lock)
        {
            var parent = FindParent(path);
            var disk = new PracticeDisk(++_lastDisk, isCaseSensitive);
            var node = Create(GetName(path), FileKind.Folder, disk);
            Attach(node, parent, node.Name);
            return disk;
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<FileNumber> GetNumbersAround(string folder)
    {
        Wait(path: folder);
        lock (_lock)
        {
            var numbers = new List<FileNumber>();
            for (var node = Follow(Find(folder)); node is not null; node = node.Parent)
            {
                numbers.Add(new FileNumber(node.Disk.Number, node.Number));
            }

            return numbers.Count > 0 ? numbers : throw new DirectoryNotFoundException("The folder is not there any more.");
        }
    }

    /// <inheritdoc/>
    public void CreateFolder(string path, bool isPrivate)
    {
        Wait(path: path);
        lock (_lock)
        {
            Add(path, FileKind.Folder);
        }

        Tell(path);
    }

    /// <inheritdoc/>
    public void Rename(string from, string to)
    {
        Wait(path: from);
        lock (_lock)
        {
            var node = Find(from) ?? throw new FileNotFoundException($"{GetName(from)} is not there any more.");
            var parent = GetWritable(to);
            if (node.Disk != parent.Disk)
            {
                throw new FileException(FileError.OtherDisk, $"{node.Name} is on another disk.");
            }

            for (var around = parent; around is not null; around = around.Parent)
            {
                if (around == node)
                {
                    throw new IOException($"{node.Name} cannot go into itself.");
                }
            }

            Check(parent, GetName(to));
            Put(GetWritable(from), node, parent, GetName(to));
        }

        Tell(from);
        Tell(to);
    }

    /// <inheritdoc/>
    public void CopyFile(string from, string to, Action<FileNumber> made, Action<long> report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(made);
        ArgumentNullException.ThrowIfNull(report);
        Wait(path: from);
        Node copy;
        long length;
        lock (_lock)
        {
            var source = Find(from) ?? throw new FileNotFoundException($"{GetName(from)} is not there any more.");
            if (source.IsUnreadable)
            {
                throw new UnauthorizedAccessException($"You may not read this file: {source.Name}");
            }

            (copy, length) = (Add(to, FileKind.File), source.Length);
        }

        try
        {
            report(0);

            // In parts, so that a full disk, a cancel and a disk that goes leave a part of the file.
            const int PartCount = 4;
            for (var i = 1; i <= PartCount; i++)
            {
                Wait("CopyPart", from);
                cancellationToken.ThrowIfCancellationRequested();
                lock (_lock)
                {
                    var next = length * i / PartCount;
                    if (copy.Disk.IsAway || Find(from) is null)
                    {
                        throw new IOException($"The disk with {GetName(from)} is not there any more.");
                    }

                    if (copy.Disk.Used + next - copy.Length > copy.Disk.Capacity)
                    {
                        throw new IOException("There is no room on this disk any more.");
                    }

                    copy.Disk.Used += next - copy.Length;
                    copy.Length = next;
                    report(next);
                }
            }

            lock (_lock)
            {
                if (Find(from) is { } source)
                {
                    (copy.Content, copy.Sample, copy.Modified, copy.Marks) = (source.Content is { } content && content.Length >= length ? content[..(int)length] : null, source.Sample, source.Modified, source.Marks);
                }
            }
        }
        finally
        {
            made(GetStamp(copy).Number);
        }

        Tell(to);
    }

    /// <inheritdoc/>
    public void CopyLink(string from, string to)
    {
        Wait(path: from);
        lock (_lock)
        {
            var source = Find(from) ?? throw new FileNotFoundException($"{GetName(from)} is not there any more.");
            Add(to, FileKind.Link).Target = source.Target;
        }

        Tell(to);
    }

    /// <inheritdoc/>
    public void FinishFolder(string from, string to)
    {
        Wait(path: to);
        lock (_lock)
        {
            if (Find(from) is { } source && Find(to) is { } copy)
            {
                (copy.Modified, copy.Marks) = (source.Modified, source.Marks);
            }
        }
    }

    /// <inheritdoc/>
    public void MakeWritable(string path)
    {
        lock (_lock)
        {
            if (Find(path) is { } node)
            {
                node.Marks &= ~FileMarks.ReadOnly;
            }
        }
    }

    /// <inheritdoc/>
    public void Flush(string path) => Wait(path: path);

    /// <inheritdoc/>
    public void Delete(string path, FileKind kind)
    {
        Wait(path: path);
        lock (_lock)
        {
            var node = Find(path) ?? throw new FileNotFoundException($"{GetName(path)} is not there any more.");
            if ((node.Kind == FileKind.Folder) != (kind == FileKind.Folder))
            {
                throw new IOException($"{node.Name} is something else now.");
            }

            if (node.Children is { Count: > 0 })
            {
                throw new FileException(FileError.NotEmpty, $"{node.Name} is not empty.");
            }

            Detach(node, GetWritable(path));
            node.Disk.Used -= node.Length;
        }

        Tell(path);
    }

    /// <inheritdoc/>
    public TrashedFile MoveToTrash(string path)
    {
        Wait(path: path);
        string place;
        lock (_lock)
        {
            var node = Find(path) ?? throw new FileNotFoundException($"{GetName(path)} is not there any more.");
            if (!node.Disk.HasTrash)
            {
                throw new IOException($"The disk with {node.Name} has no trash.");
            }

            Detach(node, GetWritable(path));
            place = Path.Join(TrashRoot, (++_lastTrashed).ToString(System.Globalization.CultureInfo.InvariantCulture));
            _trash.Add(place, node);
        }

        Tell(path);
        return new TrashedFile(place, null);
    }

    /// <inheritdoc/>
    public void Restore(TrashedFile file, string path)
    {
        ArgumentNullException.ThrowIfNull(file);
        Wait(path: path);
        lock (_lock)
        {
            if (file.Place is not { } place || !_trash.TryGetValue(place, out var node))
            {
                throw new IOException($"{GetName(path)} is not in the trash any more.");
            }

            var parent = GetWritable(path);
            Check(parent, GetName(path));
            _trash.Remove(place);
            Attach(node, parent, GetName(path));
        }

        Tell(path);
    }

    /// <summary>Gets all names in a folder, also the hidden ones.</summary>
    internal IReadOnlyList<string> GetNames(string folder)
    {
        lock (_lock)
        {
            return [.. Find(folder)!.Children!.Keys];
        }
    }

    /// <summary>Gets the texts of all files in the trash.</summary>
    internal IReadOnlyList<string> GetTrashContents()
    {
        lock (_lock)
        {
            var texts = new List<string>();
            foreach (var node in _trash.Values)
            {
                Add(node);
            }

            return texts;

            void Add(Node node)
            {
                texts.AddRange(node.Content is { } content ? [System.Text.Encoding.UTF8.GetString(content)] : []);
                foreach (var child in node.Children?.Values ?? Enumerable.Empty<Node>())
                {
                    Add(child);
                }
            }
        }
    }

    /// <summary>Takes away all that is in the trash.</summary>
    internal void EmptyTrash()
    {
        lock (_lock)
        {
            _trash.Clear();
        }
    }

    private static long GetSize(Node node) => node.Length + (node.Children?.Values.Sum(GetSize) ?? 0);

    private static void Check(Node parent, string name)
    {
        if (parent.Children!.ContainsKey(name))
        {
            throw new FileException(FileError.NameTaken, $"{name} is there already.");
        }

        if (parent.Disk.IsStrict && !FileNames.IsForWindows(name))
        {
            throw new FileException(FileError.NameNotAllowed, $"This disk does not allow the name {name}.");
        }
    }

    /// <summary>Gets the folder around something, when somebody may write into it.</summary>
    private Node GetWritable(string path)
    {
        var parent = Follow(FindParentOrLink(path)) is { Children: not null } folder ? folder : throw new DirectoryNotFoundException("The folder is not there any more.");
        return (parent.Marks & FileMarks.ReadOnly) == 0 ? parent : throw new UnauthorizedAccessException($"You may not write into {parent.Name}.");
    }

    private Node? FindParentOrLink(string path) => GetFolder(path) is { } folder ? Find(folder) : null;

    private Node Add(string path, FileKind kind)
    {
        var parent = GetWritable(path);
        var name = GetName(path);
        Check(parent, name);
        var node = Create(name, kind, parent.Disk);
        Attach(node, parent, name);
        return node;
    }

    private void Detach(Node node, Node parent)
    {
        parent.Children!.Remove(node.Name);
        parent.Modified = GetNow();
        node.Parent = null;
    }

    private void Attach(Node node, Node parent, string name)
    {
        (node.Name, node.Parent) = (name, parent);
        parent.Children!.Add(name, node);
        parent.Modified = GetNow();
    }

    /// <summary>Gives something another place, and replaces what is there.</summary>
    private void Put(Node from, Node node, Node to, string name)
    {
        Detach(node, from);
        to.Children!.Remove(name);
        Attach(node, to, name);
    }
}
