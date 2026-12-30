// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>Where the files are: this computer, or a disk that is only played.</summary>
/// <remarks>
/// <para>All methods wait for the disk, which can take minutes when it is one of the network. So the app calls them only with <see cref="DiskThread"/>, and never on the UI thread. They can be called on several threads at once.</para>
/// <para>They fail with an <see cref="IOException"/> or an <see cref="UnauthorizedAccessException"/>, whose message is for the user.</para>
/// </remarks>
public interface IFileSource
{
    /// <summary>Gets the name of the computer or the disk.</summary>
    string Name { get; }

    /// <summary>Gets where somebody can begin: the folder of the user and the disks.</summary>
    /// <returns>The places, in the order in which they are shown.</returns>
    IReadOnlyList<FilePlace> ReadPlaces();

    /// <summary>Reads what is in a folder, one name after the other, in the order of the disk.</summary>
    /// <param name="folder">The path of the folder.</param>
    /// <param name="table">What is known of the folder. It makes the entries, and gives back the same one for a file that has not changed.</param>
    /// <returns>The entries.</returns>
    IEnumerable<FileEntry> Read(string folder, EntryTable table);

    /// <summary>Looks at one name. It does not follow a link at the end of the path.</summary>
    /// <param name="path">The path.</param>
    /// <returns>What is there, or <see langword="null"/> for nothing.</returns>
    FileStamp? Look(string path);

    /// <summary>Opens a file for reading.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The content.</returns>
    Stream OpenRead(string path);

    /// <summary>Tells when something in a folder may have changed, but not in the folders in it. It can be wrong in both ways, so it is only a hint.</summary>
    /// <param name="folder">The path of the folder.</param>
    /// <param name="hint">Called on any thread, as often as the system likes. It gets <see langword="false"/> when nothing more will come, so that somebody has to begin another one.</param>
    /// <returns>What ends it, or <see langword="null"/> when nobody can tell.</returns>
    IDisposable? Watch(string folder, Action<bool> hint);

    /// <summary>Gets the path under which other programs find a file, or <see langword="null"/>. It waits for nothing.</summary>
    /// <param name="path">The path in this source.</param>
    string? GetLocalPath(string path);
}

/// <summary>A place where somebody can begin.</summary>
/// <param name="Path">The path of the folder.</param>
/// <param name="Name">The name that the user reads.</param>
/// <param name="Kind">What it is.</param>
public sealed record FilePlace(string Path, string Name, PlaceKind Kind);

/// <summary>What a place is.</summary>
public enum PlaceKind
{
    /// <summary>The folder of the user.</summary>
    Home,

    /// <summary>A disk.</summary>
    Disk,
}
