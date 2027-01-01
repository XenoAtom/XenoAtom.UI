// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace Files.Model;

/// <summary>A folder that the app knows: a row of the tree and a part of the way. It is one object as long as the folder is there, also with another name. All of it belongs to the UI thread.</summary>
public sealed class Folder
{
    private readonly string _root;
    private readonly State<string> _name;
    private readonly State<FolderColor?> _color = new(null);
    private readonly State<DiskSpace?> _space = new(null);
    private readonly State<bool> _isLink = new(false);

    internal Folder(Folder? parent, string name, string root, PlaceKind? place, Func<Folder, CancellationToken, Task<IReadOnlyList<Folder>>> read)
    {
        (Parent, _name, _root, Place) = (parent, new State<string>(name), root, place);
        Children = new LazyItems<Folder>(token => read(this, token));
    }

    /// <summary>Gets a number of the app that stays the same.</summary>
    public long Id { get; } = FileEntry.GetNextId();

    /// <summary>Gets the folder around it, or <see langword="null"/> for a place where somebody can begin.</summary>
    public Folder? Parent { get; }

    /// <summary>Gets what it is when each system has it, such as a disk or the folder for pictures, and otherwise <see langword="null"/>.</summary>
    public PlaceKind? Place { get; internal set; }

    /// <summary>Gets the name that the user reads.</summary>
    public string Name
    {
        get => _name.Value;
        internal set => _name.Value = value;
    }

    /// <summary>Gets the full path.</summary>
    public string Path => Parent is null ? _root : System.IO.Path.Join(Parent.Path, Name);

    /// <summary>Gets whether <see cref="Path"/> is a path, without making it.</summary>
    /// <param name="path">The path.</param>
    public bool IsAt(ReadOnlySpan<char> path)
    {
        if (Parent is null)
        {
            return path.SequenceEqual(_root);
        }

        if (!path.EndsWith(Name, StringComparison.Ordinal))
        {
            return false;
        }

        // The path of a disk can end with a separator itself.
        var around = path[..^Name.Length];
        return System.IO.Path.EndsInDirectorySeparator(around) && (Parent.IsAt(around[..^1]) || Parent.IsAt(around));
    }

    /// <summary>Gets whether it is a link to a folder.</summary>
    public bool IsLink
    {
        get => _isLink.Value;
        internal set => _isLink.Value = value;
    }

    /// <summary>Gets whether it is shown only when somebody asks for it.</summary>
    public bool IsHidden { get; internal set; }

    /// <summary>Gets the folders in it. They are read when somebody opens it in the tree.</summary>
    public LazyItems<Folder> Children { get; }

    /// <summary>Gets the color that somebody has given it, or <see langword="null"/>.</summary>
    public FolderColor? OwnColor
    {
        get => _color.Value;
        internal set => _color.Value = value;
    }

    /// <summary>Gets its color, or <see langword="null"/> when nobody has given one to it or to a folder around it.</summary>
    public FolderColor? Color => OwnColor ?? Parent?.Color;

    /// <summary>Gets how much room is on this disk, or <see langword="null"/> when nobody knows.</summary>
    public DiskSpace? Space
    {
        get => _space.Value;
        internal set => _space.Value = value;
    }

    /// <summary>Gets or sets how somebody wants to see it, or <see langword="null"/> when the app chooses.</summary>
    internal FolderLook? Look { get; set; }

    /// <summary>Gets what the disk has said of it the last time, by which it is found when it has another name.</summary>
    internal EntryStamp? Stamp { get; set; }

    /// <summary>Gets the folders in it that the app knows, also those that the tree does not show.</summary>
    internal Dictionary<string, Folder> Known { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the folder that the app knows and that is the nearest one to a place: what has a name in a folder, one that is around it, or this one. It is <see langword="null"/> when the place is not in this folder.</summary>
    /// <param name="path">The path of a folder, which can be some folders deeper than this one.</param>
    /// <param name="name">The name in it.</param>
    internal Folder? FindNearest(ReadOnlySpan<char> path, ReadOnlySpan<char> name)
    {
        var start = path;
        while (!IsAt(start))
        {
            start = System.IO.Path.GetDirectoryName(start);
            if (start.IsEmpty)
            {
                return null;
            }
        }

        var folder = this;
        for (var rest = path[start.Length..]; !rest.IsEmpty;)
        {
            if (System.IO.Path.EndsInDirectorySeparator(rest[..1]))
            {
                rest = rest[1..];
                continue;
            }

            var end = rest.IndexOfAny(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
            var part = end < 0 ? rest : rest[..end];
            if (!folder.Known.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(part, out var next))
            {
                return folder;
            }

            folder = next;
            rest = rest[part.Length..];
        }

        return folder.Known.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var last) ? last : folder;
    }

    /// <summary>Gets whether this is a folder, or around it.</summary>
    internal bool IsAround(Folder? folder)
    {
        for (; folder is not null; folder = folder.Parent)
        {
            if (folder == this)
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public override string ToString() => Path;
}
