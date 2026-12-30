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

    internal Folder(Folder? parent, string name, string root, PlaceKind? place, Func<Folder, CancellationToken, Task<IReadOnlyList<Folder>>> read)
    {
        (Parent, _name, _root, Place) = (parent, new State<string>(name), root, place);
        Children = new LazyItems<Folder>(token => read(this, token));
    }

    /// <summary>Gets a number of the app that stays the same.</summary>
    public long Id { get; } = FileEntry.GetNextId();

    /// <summary>Gets the folder around it, or <see langword="null"/> for a place where somebody can begin.</summary>
    public Folder? Parent { get; }

    /// <summary>Gets what it is when somebody can begin here, and otherwise <see langword="null"/>.</summary>
    public PlaceKind? Place { get; }

    /// <summary>Gets the name that the user reads.</summary>
    public string Name
    {
        get => _name.Value;
        internal set => _name.Value = value;
    }

    /// <summary>Gets the full path.</summary>
    public string Path => Parent is null ? _root : System.IO.Path.Join(Parent.Path, Name);

    /// <summary>Gets whether it is a link to a folder.</summary>
    public bool IsLink { get; internal set; }

    /// <summary>Gets whether it is shown only when somebody asks for it.</summary>
    public bool IsHidden { get; internal set; }

    /// <summary>Gets the folders in it. They are read when somebody opens it in the tree.</summary>
    public LazyItems<Folder> Children { get; }

    /// <summary>Gets the number that the system gives it, by which it is found when it has another name.</summary>
    internal FileNumber? Number { get; set; }

    /// <summary>Gets the folders in it that the app knows, also those that the tree does not show.</summary>
    internal Dictionary<string, Folder> Known { get; } = new(StringComparer.Ordinal);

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
