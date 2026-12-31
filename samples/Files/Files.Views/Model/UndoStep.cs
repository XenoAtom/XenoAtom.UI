// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>One thing that a work has done, with all that is needed to take it back.</summary>
internal abstract record UndoStep
{
    /// <summary>Something has another name, or is in another folder of the same disk.</summary>
    public sealed record Renamed(string From, string To, EntryStamp Stamp) : UndoStep;

    /// <summary>Something is new: a copy, or a folder.</summary>
    public sealed record Created(FileTree Tree) : UndoStep;

    /// <summary>Something has gone to another disk.</summary>
    public sealed record MovedAcross(string From, FileTree Tree) : UndoStep;

    /// <summary>Something is in the trash.</summary>
    public sealed record Trashed(string Path, EntryStamp Stamp, TrashedFile File) : UndoStep;

    /// <summary>An empty folder has gone, after all in it has moved.</summary>
    public sealed record RemovedFolder(string Path) : UndoStep;

    /// <summary>Nobody can take this back.</summary>
    public sealed record Impossible(string Reason) : UndoStep;
}

/// <summary>Something that a work has made, with all that was in it at the end.</summary>
/// <param name="Path">Where it is.</param>
/// <param name="Parts">What it consists of, by the path from there on. The first one is itself, with an empty path.</param>
internal sealed record FileTree(string Path, IReadOnlyList<(string Path, EntryStamp Stamp)> Parts)
{
    /// <summary>Gets whether all of it is still there, unchanged, and nothing else.</summary>
    public bool IsSame(IFileSource source, CancellationToken cancellationToken)
    {
        var open = new Queue<string>([""]);
        var stamps = Parts.ToDictionary(static part => part.Path, static part => part.Stamp, StringComparer.Ordinal);
        var count = 0;
        while (open.TryDequeue(out var part))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = System.IO.Path.Join(Path, part);
            if (!stamps.TryGetValue(part, out var stamp) || source.Look(path) is not { } now || !now.IsSame(stamp))
            {
                return false;
            }

            count++;
            if (now.Kind == FileKind.Folder)
            {
                foreach (var entry in source.Read(path, new EntryTable(path)))
                {
                    open.Enqueue(System.IO.Path.Join(part, entry.Name));
                }
            }
        }

        return count == stamps.Count;
    }
}
