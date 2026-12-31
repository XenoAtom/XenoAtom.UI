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

    /// <summary>Gets where somebody can begin: the folder of the user, the disks, and the folders that each system has, such as the one for pictures.</summary>
    /// <returns>The places, in the order in which they are shown.</returns>
    IReadOnlyList<FilePlace> ReadPlaces();

    /// <summary>Gets how much is on a disk.</summary>
    /// <param name="path">The path of a folder on it.</param>
    /// <returns>The numbers, or <see langword="null"/> when the disk does not tell.</returns>
    DiskSpace? ReadSpace(string path);

    /// <summary>Reads what is in a folder, one name after the other, in the order of the disk.</summary>
    /// <param name="folder">The path of the folder.</param>
    /// <param name="table">What is known of the folder. It makes the entries, and gives back the same one for a file that has not changed.</param>
    /// <returns>The entries.</returns>
    IEnumerable<FileEntry> Read(string folder, EntryTable table);

    /// <summary>Looks at one name. It does not follow a link at the end of the path.</summary>
    /// <param name="path">The path.</param>
    /// <returns>What is there, or <see langword="null"/> for nothing.</returns>
    EntryStamp? Look(string path);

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

    /// <summary>Gets the path in this source of a file that another program gives, or <see langword="null"/>. It waits for nothing.</summary>
    /// <param name="localPath">The path of the computer.</param>
    string? GetPath(string localPath);

    /// <summary>Gets the numbers of a folder and of all around it, the innermost first. It goes through links, so it says where the folder really is.</summary>
    /// <param name="folder">The path of the folder.</param>
    /// <returns>The numbers, at least one.</returns>
    IReadOnlyList<FileNumber> GetNumbersAround(string folder);

    /// <summary>Creates a folder.</summary>
    /// <param name="path">Its path.</param>
    /// <param name="isPrivate">Whether only the user can look into it, until <see cref="FinishFolder"/> gives it the rights of another one. Otherwise it has the usual rights.</param>
    /// <exception cref="FileException">Something has the name, or the disk does not allow it.</exception>
    void CreateFolder(string path, bool isPrivate);

    /// <summary>Gives something another name, also one in another folder of the same disk. It never replaces anything, and never goes through a link at the end of a path.</summary>
    /// <param name="from">The path.</param>
    /// <param name="to">The new path.</param>
    /// <exception cref="FileException">Something has the name, the disk does not allow it, or it is on another disk.</exception>
    void Rename(string from, string to);

    /// <summary>Copies a file with all that the system keeps of it, such as its date.</summary>
    /// <param name="from">The path of the file.</param>
    /// <param name="to">The path of the copy. Nothing may be there. After an error a part of it can be.</param>
    /// <param name="made">Gets the number of the copy, also when the rest fails. Without this call nobody knows whether a file with this name is the copy.</param>
    /// <param name="report">Gets the number of bytes that are copied, now and then.</param>
    /// <param name="cancellationToken">Ends the copy.</param>
    /// <exception cref="FileException">Something has the name, or the disk does not allow it.</exception>
    void CopyFile(string from, string to, Action<FileNumber> made, Action<long> report, CancellationToken cancellationToken);

    /// <summary>Copies a link itself, and not what it leads to.</summary>
    /// <param name="from">The path of the link.</param>
    /// <param name="to">The path of the copy. Nothing may be there.</param>
    /// <exception cref="FileException">Something has the name, or the disk does not allow it.</exception>
    void CopyLink(string from, string to);

    /// <summary>Gives a copied folder the date and the rights of the other one, after all in it was copied.</summary>
    /// <param name="from">The path of the folder.</param>
    /// <param name="to">The path of its copy.</param>
    void FinishFolder(string from, string to);

    /// <summary>Lets the user change a copied folder again, after <see cref="FinishFolder"/> has given it the rights of one that nobody may change. When this does not work, the next step says so.</summary>
    /// <param name="path">The path of the copy.</param>
    void MakeWritable(string path);

    /// <summary>Waits until a file is on the disk itself, so that a loss of power does not take it.</summary>
    /// <param name="path">The path of the file.</param>
    void Flush(string path);

    /// <summary>Deletes one file, one link itself, or one empty folder. Nobody can bring it back.</summary>
    /// <param name="path">The path.</param>
    /// <param name="kind">What it is. The caller has looked just before.</param>
    /// <exception cref="FileException">The folder is not empty.</exception>
    void Delete(string path, FileKind kind);

    /// <summary>Moves something into the trash of the system. A link goes itself.</summary>
    /// <param name="path">The path.</param>
    /// <returns>What brings it back.</returns>
    TrashedFile MoveToTrash(string path);

    /// <summary>Brings something back from the trash. It never replaces anything.</summary>
    /// <param name="file">What <see cref="MoveToTrash"/> has given.</param>
    /// <param name="path">Where it was.</param>
    void Restore(TrashedFile file, string path);
}

/// <summary>Something in the trash.</summary>
/// <param name="Place">The path at which <see cref="IFileSource.Look"/> finds it there, or <see langword="null"/> when the system does not tell. Then nobody can bring it back but the user.</param>
/// <param name="Token">What the source needs for it.</param>
public sealed record TrashedFile(string? Place, object? Token);

/// <summary>A place where somebody can begin.</summary>
/// <param name="Path">The path of the folder.</param>
/// <param name="Name">The name that the user reads.</param>
/// <param name="Kind">What it is.</param>
public sealed record FilePlace(string Path, string Name, PlaceKind Kind);

/// <summary>How much is on a disk.</summary>
/// <param name="Total">The number of bytes that it can have.</param>
/// <param name="Free">The number of bytes that are free for this user.</param>
/// <param name="ByType">How many bytes the files of each type have, by the number of the <see cref="FileType"/>, or <see langword="null"/> when nobody has counted: on a real disk this takes minutes.</param>
public sealed record DiskSpace(long Total, long Free, IReadOnlyList<long>? ByType = null)
{
    /// <summary>Gets whether so little is free that somebody should know.</summary>
    public bool IsNearlyFull => Total > 0 && Free < Total / 10;
}

/// <summary>What a place is. The tree begins with the first two, and the others are folders in them.</summary>
public enum PlaceKind
{
    /// <summary>The folder of the user.</summary>
    Home,

    /// <summary>A disk.</summary>
    Disk,

    /// <summary>What lies on the desktop.</summary>
    Desktop,

    /// <summary>The folder for documents.</summary>
    Documents,

    /// <summary>The folder for what comes from the internet.</summary>
    Downloads,

    /// <summary>The folder for pictures.</summary>
    Pictures,

    /// <summary>The folder for music.</summary>
    Music,

    /// <summary>The folder for films.</summary>
    Films,
}
