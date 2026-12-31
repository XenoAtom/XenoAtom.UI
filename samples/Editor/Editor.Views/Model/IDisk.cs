// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;

namespace Editor.Model;

/// <summary>Where the files are: this computer, or a disk that is only played.</summary>
/// <remarks>
/// All methods wait for the disk, so the app calls them on other threads, several at once. The exceptions are <see cref="GetFile"/> and <see cref="IsOfComputer"/>. They fail with an <see cref="IOException"/> or an
/// <see cref="UnauthorizedAccessException"/>, whose message is for the user.
/// </remarks>
public interface IDisk
{
    /// <summary>Gets whether other programs find the files under the same paths.</summary>
    bool IsOfComputer { get; }

    /// <summary>Gets the programs that can work with the files, or <see langword="null"/> when no other program finds them.</summary>
    IPrograms? Programs { get; }

    /// <summary>Reads what is in a folder, in the order of the disk.</summary>
    /// <param name="folder">The path of the folder.</param>
    IReadOnlyList<DiskEntry> Read(string folder);

    /// <summary>Looks at one path. It goes through links.</summary>
    /// <param name="path">The path.</param>
    /// <returns>What is there, or <see langword="null"/> for nothing.</returns>
    DiskEntry? Look(string path);

    /// <summary>Gets a file, which need not be there. It waits for nothing.</summary>
    /// <param name="path">The path.</param>
    FileGrant GetFile(string path);

    /// <summary>Opens a file for reading.</summary>
    /// <param name="path">The path.</param>
    Stream OpenRead(string path);

    /// <summary>Tells when something in a folder may have changed, but not in the folders in it. It can be wrong in both ways, so it is only a hint.</summary>
    /// <param name="folder">The path of the folder.</param>
    /// <param name="hint">Called on any thread, as often as the system likes.</param>
    /// <returns>What ends it, or <see langword="null"/> when nobody can tell.</returns>
    IDisposable? Watch(string folder, Action hint);

    /// <summary>Creates an empty file, and the folders around it.</summary>
    /// <param name="path">Its path. Nothing may be there.</param>
    void CreateFile(string path);

    /// <summary>Creates a folder, and those around it.</summary>
    /// <param name="path">Its path. Nothing may be there.</param>
    void CreateFolder(string path);

    /// <summary>Gives something another name. It never replaces anything.</summary>
    /// <param name="from">The path.</param>
    /// <param name="to">The new path.</param>
    void Rename(string from, string to);

    /// <summary>Moves something into the trash.</summary>
    /// <param name="path">The path.</param>
    /// <returns>What brings it back, or <see langword="null"/> when only the user can do that.</returns>
    Action? MoveToTrash(string path);
}

/// <summary>Something in a folder.</summary>
/// <param name="Name">Its name.</param>
/// <param name="IsFolder">Whether it is a folder, or a link to one.</param>
/// <param name="IsLink">Whether it is a link.</param>
/// <param name="Length">The number of bytes in the file.</param>
public readonly record struct DiskEntry(string Name, bool IsFolder, bool IsLink, long Length);
