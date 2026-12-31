// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>What one name in a folder was when somebody looked.</summary>
/// <param name="Id">A number of the app. It stays the same as long as the name does, so a row and the selection stay with the file.</param>
/// <param name="Folder">The path of the folder.</param>
/// <param name="Name">The name.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Size">The number of bytes of a file.</param>
/// <param name="Modified">When it was written, in UTC.</param>
/// <param name="Marks">What else is known.</param>
public sealed record FileEntry(long Id, string Folder, string Name, FileKind Kind, long Size, DateTime Modified, FileMarks Marks)
{
    private static long s_lastId;

    /// <summary>Gets the full path.</summary>
    public string Path => System.IO.Path.Join(Folder, Name);

    /// <summary>Gets whether somebody can go into it.</summary>
    public bool IsFolder => Kind is FileKind.Folder or FileKind.FolderLink;

    /// <summary>Gets another number for a file or a folder.</summary>
    internal static long GetNextId() => Interlocked.Increment(ref s_lastId);
}
