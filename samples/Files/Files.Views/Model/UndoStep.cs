// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>One thing that a work has done, with all that is needed to take it back. <c>Around</c> is the number of the folder at the old place, so that nothing goes back into another one with its name.</summary>
internal abstract record UndoStep
{
    /// <summary>Something has another name, or is in another folder of the same disk.</summary>
    public sealed record Renamed(string From, string To, EntryStamp Stamp, FileNumber Around) : UndoStep;

    /// <summary>Something is new: a copy, or a folder.</summary>
    public sealed record Created(FileTree Tree) : UndoStep;

    /// <summary>Something has gone to another disk. The names are those that this disk could not have, by the path there.</summary>
    public sealed record MovedAcross(string From, FileTree Tree, IReadOnlyDictionary<string, string> Names, FileNumber Around) : UndoStep;

    /// <summary>Something is in the trash.</summary>
    public sealed record Trashed(string Path, EntryStamp Stamp, TrashedFile File, FileNumber Around) : UndoStep;

    /// <summary>An empty folder has gone, after all in it has moved.</summary>
    public sealed record RemovedFolder(string Path, FileNumber Around) : UndoStep;

    /// <summary>Nobody can take this back.</summary>
    public sealed record Impossible(string Reason) : UndoStep;
}
