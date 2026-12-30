// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>
/// The names of one folder as they were read last. Reading it again gives the same objects for what has not changed, so that a folder with very many files costs little memory each time, and what is
/// new is known at once. One thread at a time uses it.
/// </summary>
public sealed class EntryTable
{
    private readonly Dictionary<string, FileEntry> _entries;
    private readonly Dictionary<string, FileEntry>.AlternateLookup<ReadOnlySpan<char>> _bySpan;
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
    private List<FileEntry> _gone = [];
    private List<FileEntry> _fresh = [];

    /// <summary>Initializes a new instance of the <see cref="EntryTable"/> class.</summary>
    /// <param name="folder">The path of the folder.</param>
    public EntryTable(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        Folder = folder;
        _entries = new Dictionary<string, FileEntry>(StringComparer.Ordinal);
        _bySpan = _entries.GetAlternateLookup<ReadOnlySpan<char>>();
    }

    /// <summary>Gets the path of the folder.</summary>
    public string Folder { get; private set; }

    /// <summary>Gets the number of names.</summary>
    internal int Count => _entries.Count;

    /// <summary>Gets all entries, in no order.</summary>
    internal IReadOnlyCollection<FileEntry> All => _entries.Values;

    /// <summary>Gets the entry for a name that a source has read.</summary>
    /// <param name="name">The name.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="size">The number of bytes of a file.</param>
    /// <param name="modified">When it was written, in UTC.</param>
    /// <param name="marks">What else is known.</param>
    /// <returns>The entry. It is the one from before when nothing has changed.</returns>
    public FileEntry Take(ReadOnlySpan<char> name, FileKind kind, long size, DateTime modified, FileMarks marks)
    {
        if (!_bySpan.TryGetValue(name, out var known))
        {
            return Set(new FileEntry(FileEntry.GetNextId(), Folder, name.ToString(), kind, size, modified, marks));
        }

        // The disk can give a name twice when somebody changes the folder meanwhile.
        _seen.Add(known.Name);
        if (known.Kind == kind && known.Size == size && known.Modified == modified && known.Marks == marks)
        {
            return known;
        }

        // A file that has become a folder is something else.
        _gone.Add(known);
        var isFolder = kind is FileKind.Folder or FileKind.FolderLink;
        return Set(known with { Id = known.IsFolder == isFolder ? known.Id : FileEntry.GetNextId(), Kind = kind, Size = size, Modified = modified, Marks = marks });
    }

    /// <summary>Begins to read the folder again.</summary>
    /// <param name="folder">Its path. It is another one when somebody has renamed it, or a folder around it.</param>
    internal void Begin(string folder)
    {
        _seen.Clear();
        if (folder != Folder)
        {
            Folder = folder;
            foreach (var entry in _entries.Values.ToArray())
            {
                _gone.Add(entry);
                Set(entry with { Folder = folder });
            }

            _seen.Clear();
        }
    }

    /// <summary>Takes out what was not read again since <see cref="Begin"/>.</summary>
    internal void End()
    {
        if (_seen.Count == _entries.Count)
        {
            return;
        }

        // Removing does not end the enumeration.
        foreach (var (name, entry) in _entries)
        {
            if (!_seen.Contains(name))
            {
                _entries.Remove(name);
                _gone.Add(entry);
            }
        }
    }

    /// <summary>Forgets all names, because nobody can read them any more.</summary>
    internal void Clear()
    {
        _gone.AddRange(_entries.Values);
        _entries.Clear();
    }

    /// <summary>Takes what has changed since the last call.</summary>
    /// <returns>The change, or <see langword="null"/> for none.</returns>
    internal EntryChange? TakeChange()
    {
        if (_gone.Count == 0 && _fresh.Count == 0)
        {
            return null;
        }

        var change = new EntryChange(_gone, _fresh);
        (_gone, _fresh) = ([], []);
        return change;
    }

    private FileEntry Set(FileEntry entry)
    {
        _entries[entry.Name] = entry;
        _seen.Add(entry.Name);
        _fresh.Add(entry);
        return entry;
    }
}

/// <summary>What has changed in some files. An entry can be in both lists, when it has come and gone again before somebody has asked.</summary>
/// <param name="Gone">The entries that count no more. For a file with another size or date this is the one from before.</param>
/// <param name="Fresh">The entries that are new.</param>
internal sealed record EntryChange(IReadOnlyList<FileEntry> Gone, IReadOnlyList<FileEntry> Fresh);
