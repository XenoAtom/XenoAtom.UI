// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace Files.Model;

/// <summary>How many files of each type are in a folder, and how much room they take. It is counted where the files are sorted, so it always agrees with the list.</summary>
public sealed class FolderSummary
{
    /// <summary>So many pictures stand for a folder.</summary>
    public const int MostPictures = 4;

    private TypeCounts _counts;
    private TypeSizes _sizes;

    /// <summary>Gets a summary of nothing.</summary>
    public static FolderSummary Empty { get; } = new();

    /// <summary>Gets how many files and folders there are.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the size of all files together. The folders do not count, because nobody has looked into them.</summary>
    public long Size { get; private set; }

    /// <summary>Gets when the newest file was changed, or <see langword="null"/> without files.</summary>
    public DateTime? Newest { get; private set; }

    /// <summary>Gets how many were changed in the last seven days.</summary>
    public int RecentCount { get; private set; }

    /// <summary>Gets how many files are large.</summary>
    public int LargeCount { get; private set; }

    /// <summary>Gets the newest pictures, at most <see cref="MostPictures"/>, the newest first.</summary>
    public ImmutableArray<FileEntry> Pictures { get; private set; } = [];

    /// <summary>Gets how many there are of a type.</summary>
    /// <param name="type">The type.</param>
    public int GetCount(FileType type) => _counts[(int)type];

    /// <summary>Gets the size of all files of a type.</summary>
    /// <param name="type">The type.</param>
    public long GetSize(FileType type) => _sizes[(int)type];

    /// <summary>Gets the type of most files, or <see langword="null"/> when no type has more than half of them.</summary>
    public FileType? GetMain()
    {
        for (var type = 0; type < FileTypes.Count; type++)
        {
            if (_counts[type] * 2 > Count)
            {
                return (FileType)type;
            }
        }

        return null;
    }

    /// <summary>Counts one more. Only while the summary is made.</summary>
    internal void Add(FileEntry entry, FileType type, DateTime recent)
    {
        Count++;
        Size += entry.IsFolder ? 0 : entry.Size;
        _counts[(int)type]++;
        _sizes[(int)type] += entry.IsFolder ? 0 : entry.Size;
        RecentCount += entry.Modified >= recent ? 1 : 0;
        LargeCount += !entry.IsFolder && entry.Size >= FileFilter.Large ? 1 : 0;
        if (!entry.IsFolder && !(entry.Modified <= Newest))
        {
            Newest = entry.Modified;
        }

        if (type == FileType.Picture && (Pictures.Length < MostPictures || Pictures[^1].Modified < entry.Modified) && FileContentReader.IsPicture(entry.Name) && FileContentReader.CanRead(entry, mayLookInside: false))
        {
            var place = 0;
            while (place < Pictures.Length && Pictures[place].Modified >= entry.Modified)
            {
                place++;
            }

            Pictures = Pictures.Insert(place, entry);
            if (Pictures.Length > MostPictures)
            {
                Pictures = Pictures.RemoveAt(MostPictures);
            }
        }
    }

    [InlineArray(FileTypes.Count)]
    private struct TypeCounts
    {
        private int _first;
    }

    [InlineArray(FileTypes.Count)]
    private struct TypeSizes
    {
        private long _first;
    }
}
