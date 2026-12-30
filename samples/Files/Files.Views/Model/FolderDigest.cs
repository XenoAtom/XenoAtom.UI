// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace Files.Model;

/// <summary>What is in a folder with all folders in it: how much room each type takes, and its newest pictures.</summary>
/// <param name="Count">How many files there are.</param>
/// <param name="Sizes">How many bytes the files of each <see cref="FileType"/> take.</param>
/// <param name="Pictures">The newest pictures, at most four.</param>
/// <param name="IsWhole">Whether all of it was read. Of a very large folder it is only a part, and the numbers are at least so high.</param>
public sealed record FolderDigest(int Count, ImmutableArray<long> Sizes, ImmutableArray<FileEntry> Pictures, bool IsWhole)
{
    private const int MostFiles = 50_000;
    private const int MostPictures = 4;

    /// <summary>Gets the size of all files together.</summary>
    public long Size => Sizes.Sum();

    /// <summary>Reads a folder. Links are not followed, because they can lead back to a folder around them.</summary>
    internal static FolderDigest Read(IFileSource source, string path, CancellationToken cancellationToken)
    {
        var (count, sizes, pictures, isWhole, hasMissing) = (0, new long[FileTypes.Count], new List<FileEntry>(), true, false);
        var folders = new Queue<string>([path]);
        while (isWhole && folders.TryDequeue(out var folder))
        {
            try
            {
                foreach (var entry in source.Read(folder, new EntryTable(folder)))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (entry.Kind == FileKind.Folder)
                    {
                        folders.Enqueue(entry.Path);
                        continue;
                    }

                    count++;
                    sizes[(int)FileTypes.Get(entry)] += entry.Size;
                    if (FileContentReader.IsPicture(entry.Name) && FileContentReader.CanRead(entry, mayLookInside: false))
                    {
                        Take(pictures, entry);
                    }

                    if (count >= MostFiles)
                    {
                        isWhole = false;
                        break;
                    }
                }
            }
            catch (Exception exception) when (folder != path && DiskThread.IsFromDisk(exception))
            {
                // What nobody may read is not counted, and the user hears that it is not all.
                hasMissing = true;
            }
        }

        return new FolderDigest(count, [.. sizes], [.. pictures], isWhole && !hasMissing);
    }

    private static void Take(List<FileEntry> pictures, FileEntry entry)
    {
        var place = pictures.FindIndex(other => other.Modified < entry.Modified);
        pictures.Insert(place < 0 ? pictures.Count : place, entry);
        if (pictures.Count > MostPictures)
        {
            pictures.RemoveAt(MostPictures);
        }
    }
}
