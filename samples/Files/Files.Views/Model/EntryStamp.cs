// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>The number that the system gives a file. It stays when the file gets another name, and two paths with the same one lead to the same file.</summary>
/// <param name="Disk">The disk.</param>
/// <param name="File">The file on this disk, or 0 when the disk gives none that stays, such as exFAT for an empty file.</param>
public readonly record struct FileNumber(ulong Disk, UInt128 File)
{
    /// <summary>Gets whether two paths lead to the same file for sure.</summary>
    /// <param name="other">The number of the other one.</param>
    public bool IsSameFile(FileNumber other) => File != 0 && this == other;
}

/// <summary>What a path leads to at one moment, without following a link. Two that are equal mean that nobody has changed it.</summary>
/// <param name="Number">Which file it is.</param>
/// <param name="Kind">What it is. A link to a folder is only a <see cref="FileKind.Link"/> here, because nobody has looked where it goes.</param>
/// <param name="Size">The number of bytes of a file. For a folder it is 0.</param>
/// <param name="Modified">When it was written, in UTC. For a folder: when a name has come or gone.</param>
/// <param name="Marks">What else is known.</param>
/// <param name="Created">When it was made, in UTC, or <see langword="default"/> when the disk does not know, or gives no number twice.</param>
public readonly record struct EntryStamp(FileNumber Number, FileKind Kind, long Size, DateTime Modified, FileMarks Marks = FileMarks.None, DateTime Created = default)
{
    /// <summary>Gets what stays when it gets another name, or <see langword="null"/> when the disk gives it no number.</summary>
    internal ItemId? Id => Number.File == 0 ? null : new ItemId(Number, Created);

    /// <summary>Gets whether this is the same file as at another moment, and nobody has changed it. For a folder, what is in it does not count.</summary>
    /// <param name="other">What was seen at the other moment.</param>
    public bool IsSame(EntryStamp other) => IsSameItem(other) && (Kind == FileKind.Folder || (Size == other.Size && Modified == other.Modified));

    /// <summary>Gets whether this is the same file as at another moment, also when somebody has written into it since. Many disks give the number of a file that has gone to the next new one, so the date counts too.</summary>
    /// <param name="other">What was seen at the other moment.</param>
    public bool IsSameItem(EntryStamp other) => Number == other.Number && Kind == other.Kind && (Created == other.Created || Created == default || other.Created == default);
}

/// <summary>Finds a folder that has another name. Many disks give the number of one that has gone to the next new one, so its number alone does not say that it is the same.</summary>
/// <param name="Number">The number.</param>
/// <param name="Created">When it was made, or <see langword="default"/> when the disk does not know.</param>
internal readonly record struct ItemId(FileNumber Number, DateTime Created);
