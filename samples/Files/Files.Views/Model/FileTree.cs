// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>Something with all that was in it at one moment, so that a later step touches this and nothing else.</summary>
/// <param name="path">Where it is.</param>
/// <param name="parts">What it consists of, by the path from there on. The first one is itself, with an empty path, and a folder comes before what is in it.</param>
internal sealed class FileTree(string path, IReadOnlyList<(string Path, EntryStamp Stamp)> parts)
{
    private readonly Dictionary<string, EntryStamp> _stamps = parts.ToDictionary(static part => part.Path, static part => part.Stamp, StringComparer.Ordinal);

    public string Path => path;

    public IReadOnlyList<(string Path, EntryStamp Stamp)> Parts => parts;

    /// <summary>Looks at all that is in something. It never goes through a link.</summary>
    /// <param name="source">Where it is.</param>
    /// <param name="path">The path.</param>
    /// <param name="stamp">What somebody has seen there.</param>
    /// <param name="cancellationToken">Ends it.</param>
    /// <exception cref="FileException">Another disk is in it.</exception>
    public static FileTree Read(IFileSource source, string path, EntryStamp stamp, CancellationToken cancellationToken)
    {
        var parts = new List<(string Path, EntryStamp Stamp)> { ("", stamp) };
        for (var i = 0; i < parts.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (parts[i] is not { Stamp.Kind: FileKind.Folder } folder)
            {
                continue;
            }

            var place = System.IO.Path.Join(path, folder.Path);
            foreach (var entry in source.Read(place, new EntryTable(place)))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (source.Look(entry.Path) is { } next)
                {
                    parts.Add(next.Number.Disk == stamp.Number.Disk ? (System.IO.Path.Join(folder.Path, entry.Name), next) : throw new FileException($"{entry.Name} is a disk of its own, so it stays."));
                }
            }
        }

        return new FileTree(path, parts);
    }

    /// <summary>Gets the same with another path, after it was renamed.</summary>
    public FileTree At(string place) => new(place, parts);

    /// <summary>Gets whether all of it is still there, unchanged, and nothing else.</summary>
    public bool IsSame(IFileSource source, CancellationToken cancellationToken)
    {
        var open = new Queue<string>([""]);
        var count = 0;
        while (open.TryDequeue(out var part))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var place = System.IO.Path.Join(path, part);
            if (!_stamps.TryGetValue(part, out var stamp) || source.Look(place) is not { } now || !now.IsSame(stamp))
            {
                return false;
            }

            count++;
            if (now.Kind == FileKind.Folder)
            {
                foreach (var entry in source.Read(place, new EntryTable(place)))
                {
                    open.Enqueue(System.IO.Path.Join(part, entry.Name));
                }
            }
        }

        return count == parts.Count;
    }

    /// <summary>Looks whether one part and all folders on the way to it are still the same. A link in the place of such a folder would lead to files of somebody else.</summary>
    /// <returns><see langword="false"/> when it is not there any more.</returns>
    /// <exception cref="FileException">Something else is there, or the disk has gone.</exception>
    public bool Check(IFileSource source, int index)
    {
        var part = parts[index].Path;
        for (var end = 0; ;)
        {
            var way = part[..end];
            var place = System.IO.Path.Join(path, way);
            if (source.Look(place) is not { } now)
            {
                // When the folder around all of it has gone too, somebody has taken the disk away, and the file is still on it.
                return System.IO.Path.GetDirectoryName(path) is { } folder && source.Look(folder) is null
                    ? throw new FileException($"The folder with {System.IO.Path.GetFileName(path)} is not there any more.")
                    : false;
            }

            if (!now.IsSame(_stamps[way]))
            {
                throw new FileException($"{System.IO.Path.GetFileName(place)} has changed meanwhile, so it stays.");
            }

            if (end == part.Length)
            {
                return true;
            }

            var next = part.IndexOf(System.IO.Path.DirectorySeparatorChar, end + 1);
            end = next < 0 ? part.Length : next;
        }
    }

    /// <summary>Deletes one part for good, when it is still the same. A folder goes only when nothing is in it.</summary>
    /// <exception cref="FileException">It stays.</exception>
    public void Delete(IFileSource source, int index)
    {
        if (!Check(source, index))
        {
            return;
        }

        var place = System.IO.Path.Join(path, parts[index].Path);
        try
        {
            source.Delete(place, parts[index].Stamp.Kind);
        }
        catch (FileException exception) when (exception.Error == FileError.NotEmpty)
        {
            throw new FileException($"Something has come into {System.IO.Path.GetFileName(place)}, so it stays.");
        }
    }
}
