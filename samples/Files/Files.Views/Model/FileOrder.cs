// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Files.Model;

/// <summary>By what files are sorted.</summary>
public enum FileColumn
{
    /// <summary>The name.</summary>
    Name,

    /// <summary>The size.</summary>
    Size,

    /// <summary>The ending of the name.</summary>
    Kind,

    /// <summary>The date.</summary>
    Modified,
}

/// <summary>The order of files. Folders are always first, and files that are equal are in the order of their names.</summary>
/// <param name="Column">By what they are sorted.</param>
/// <param name="IsDescending">Whether the largest is first.</param>
/// <param name="Language">The language that compares names. Numbers in them count as numbers, so <c>file 9</c> is before <c>file 10</c>.</param>
public sealed record FileOrder(FileColumn Column, bool IsDescending, CompareInfo Language) : IComparer<FileEntry>
{
    // Fewer are sorted without keys, which cost memory.
    private const int FewEntries = 1000;
    private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.NumericOrdering;

    /// <summary>Compares two names. Only the same name is equal, so the order never depends on the disk.</summary>
    /// <summary>Gets what the files with a header together have in common. The folders are always the first group.</summary>
    public FileGroup Group { get; init; }

    /// <summary>Gets the borders between the groups by date.</summary>
    public DateSteps? Dates { get; init; }

    /// <summary>Gets the name of the group of a file.</summary>
    /// <param name="entry">The file.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entry"/> is <see langword="null"/>.</exception>
    public string GetGroupName(FileEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsFolder ? FileTypes.GetName(FileType.Folder) : Group == FileGroup.Date ? Dates!.GetName(GetGroup(entry)) : FileTypes.GetName((FileType)GetGroup(entry));
    }

    /// <summary>Compares the names of two groups, as the files in them are compared.</summary>
    /// <param name="x">The name of a group.</param>
    /// <param name="y">The name of another group.</param>
    public int CompareGroupNames(string x, string y)
    {
        var folders = FileTypes.GetName(FileType.Folder);
        if (x == folders || y == folders)
        {
            return x == y ? 0 : x == folders ? -1 : 1;
        }

        var result = Group == FileGroup.Date ? Dates!.FindGroup(x).CompareTo(Dates.FindGroup(y)) : FileTypes.Find(x).CompareTo(FileTypes.Find(y));
        return Group == FileGroup.Date && Column == FileColumn.Modified && !IsDescending ? -result : result;
    }

    private int GetGroup(FileEntry entry) => Group == FileGroup.Date ? Dates!.GetGroup(entry.Modified) : (int)FileTypes.Get(entry);

    internal static int CompareNames(string x, string y, CompareInfo language)
        => language.Compare(x, y, Options) is not 0 and var result ? result : string.CompareOrdinal(x, y);

    /// <inheritdoc/>
    public int Compare(FileEntry? x, FileEntry? y)
    {
        if (ReferenceEquals(x, y) || x is null || y is null)
        {
            return x is null ? (y is null ? 0 : -1) : y is null ? 1 : 0;
        }

        return Compare(x, y, null, null);
    }

    private int Compare(FileEntry x, FileEntry y, byte[]? keyX, byte[]? keyY)
    {
        if (x.IsFolder != y.IsFolder)
        {
            return x.IsFolder ? -1 : 1;
        }

        if (Group != FileGroup.None && GetGroup(x).CompareTo(GetGroup(y)) is not 0 and var byGroup)
        {
            // The oldest first turns the groups around, too.
            return Group == FileGroup.Date && Column == FileColumn.Modified && !IsDescending ? -byGroup : byGroup;
        }

        var result = Column switch
        {
            FileColumn.Size => x.Size.CompareTo(y.Size),
            FileColumn.Modified => x.Modified.CompareTo(y.Modified),
            FileColumn.Kind when !x.IsFolder => Path.GetExtension(x.Name.AsSpan()).CompareTo(Path.GetExtension(y.Name.AsSpan()), StringComparison.OrdinalIgnoreCase),
            FileColumn.Name => CompareNames(x, y, keyX, keyY),
            _ => 0,
        };
        return result != 0 ? (IsDescending ? -result : result) : CompareNames(x, y, keyX, keyY);
    }

    /// <summary>Sorts files.</summary>
    /// <param name="entries">The files. They are left as they are.</param>
    /// <returns>The files in their order.</returns>
    internal FileEntry[] Sort(FileEntry[] entries)
    {
        if (entries.Length < FewEntries)
        {
            FileEntry[] few = [.. entries];
            Array.Sort(few, this);
            return few;
        }

        // To compare two names by the rules of a language is slow, and a sort does it 17 times for each of 100,000. The bytes of a key say the same, and each name needs only one.
        var keys = new NameKey[entries.Length];
        Parallel.For(0, entries.Length, i => keys[i] = new NameKey(entries[i], Language.GetSortKey(entries[i].Name, Options).KeyData));
        Array.Sort(keys, (x, y) => Compare(x.Entry, y.Entry, x.Key, y.Key));
        return Array.ConvertAll(keys, static key => key.Entry);
    }

    private int CompareNames(FileEntry x, FileEntry y, byte[]? keyX, byte[]? keyY)
        => (keyX is null || keyY is null ? CompareNames(x.Name, y.Name, Language) : keyX.AsSpan().SequenceCompareTo(keyY) is not 0 and var byKey ? byKey : string.CompareOrdinal(x.Name, y.Name)) is not 0 and var result ? result
            : string.CompareOrdinal(x.Folder, y.Folder) is not 0 and var folder ? folder
            : x.Id.CompareTo(y.Id);

    private readonly record struct NameKey(FileEntry Entry, byte[] Key);
}
