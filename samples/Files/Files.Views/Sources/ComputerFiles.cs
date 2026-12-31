// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.IO.Enumeration;
using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;

namespace Files.Sources;

/// <summary>The files of this computer.</summary>
public sealed class ComputerFiles : IFileSource
{
    // Of a file whose content is somewhere else. .NET has only a name for the first one.
    private const FileAttributes Remote = FileAttributes.Offline | (FileAttributes)0x40000 | (FileAttributes)0x400000;

    private static readonly EnumerationOptions s_all = new() { AttributesToSkip = 0, IgnoreInaccessible = false, RecurseSubdirectories = false, ReturnSpecialDirectories = false };

    private static readonly (PlaceKind Kind, Environment.SpecialFolder? Folder, string Name)[] s_folders =
    [
        (PlaceKind.Desktop, Environment.SpecialFolder.DesktopDirectory, "Desktop"),
        (PlaceKind.Documents, Environment.SpecialFolder.MyDocuments, "Documents"),
        (PlaceKind.Downloads, null, "Downloads"),
        (PlaceKind.Pictures, Environment.SpecialFolder.MyPictures, "Pictures"),
        (PlaceKind.Music, Environment.SpecialFolder.MyMusic, "Music"),
        (PlaceKind.Films, Environment.SpecialFolder.MyVideos, OperatingSystem.IsMacOS() ? "Movies" : "Videos"),
    ];

    private const string NoteStart = "._";

    private readonly string? _home;
    private readonly IPlatformTrash? _trash;

    /// <summary>Initializes a new instance of the <see cref="ComputerFiles"/> class.</summary>
    /// <param name="trash">The trash of the system, or <see langword="null"/> when there is none.</param>
    /// <param name="home">Where the app begins, or <see langword="null"/> for the folder of the user.</param>
    public ComputerFiles(IPlatformTrash? trash, string? home = null) => (_trash, _home) = (trash, home is null ? null : Path.GetFullPath(home));

    /// <inheritdoc/>
    public string Name { get; } = Environment.MachineName;

    /// <inheritdoc/>
    public IReadOnlyList<FilePlace> ReadPlaces()
    {
        var places = new List<FilePlace>();
        var home = _home ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length > 0)
        {
            places.Add(new FilePlace(home, Path.GetFileName(Path.TrimEndingDirectorySeparator(home)), PlaceKind.Home));
            foreach (var (kind, folder, name) in s_folders)
            {
                // The user can have moved them to another place, and only the system knows where. It has no name for the last one.
                var path = _home is null && folder is { } known ? Environment.GetFolderPath(known) : Path.Join(home, name);
                if (path.Length > 0 && path != home && Directory.Exists(path))
                {
                    places.Add(new FilePlace(path, Path.GetFileName(Path.TrimEndingDirectorySeparator(path)), kind));
                }
            }
        }

        foreach (var drive in DriveInfo.GetDrives())
        {
            // On Linux and macOS most of them are parts of the system that nobody opens.
            var path = drive.RootDirectory.FullName;
            if (OperatingSystem.IsWindows() || path == "/" || path.StartsWith("/Volumes/", StringComparison.Ordinal) || path.StartsWith("/media/", StringComparison.Ordinal) || path.StartsWith("/run/media/", StringComparison.Ordinal) || path.StartsWith("/mnt/", StringComparison.Ordinal))
            {
                places.Add(new FilePlace(path, path == "/" ? "Computer" : OperatingSystem.IsWindows() ? path.TrimEnd('\\') : Path.GetFileName(path), PlaceKind.Disk));
            }
        }

        return places;
    }

    /// <inheritdoc/>
    public DiskSpace? ReadSpace(string path)
    {
        try
        {
            var drive = new DriveInfo(path);
            return new DiskSpace(drive.TotalSize, drive.AvailableFreeSpace);
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception) || exception is ArgumentException)
        {
            // Such as a drive without a disk in it.
            return null;
        }
    }

    /// <inheritdoc/>
    public IEnumerable<FileEntry> Read(string folder, EntryTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        // On a disk that keeps only the content of files, macOS writes the rest into a second file and takes both away together. So this is a part of the file, and no file of the user.
        var hasNotes = OperatingSystem.IsMacOS() && new DriveInfo(folder).DriveFormat is "exfat" or "msdos";

        // The enumeration looks at each file by itself, so a file that goes meanwhile is one with nothing in it, and no error.
        return new FileSystemEnumerable<FileEntry>(folder, (ref entry) =>
        {
            var kind = GetKind(entry.Attributes, entry.IsDirectory);
            return table.Take(entry.FileName, kind, kind == FileKind.File ? entry.Length : 0, entry.LastWriteTimeUtc.UtcDateTime, GetMarks(entry.Attributes) | (FileNames.IsPart(entry.FileName) ? FileMarks.Hidden : 0));
        }, s_all)
        {
            ShouldIncludePredicate = (ref entry) => !hasNotes || !entry.FileName.StartsWith(NoteStart, StringComparison.Ordinal) || Look(Path.Join(folder, entry.FileName[NoteStart.Length..])) is null,
        };
    }

    /// <inheritdoc/>
    public void MakeWritable(string path) => NativeFiles.MakeWritable(path);

    /// <inheritdoc/>
    public EntryStamp? Look(string path) => NativeFiles.Look(path);

    /// <inheritdoc/>
    public Stream OpenRead(string path) => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    /// <inheritdoc/>
    public IDisposable? Watch(string folder, Action<bool> hint)
    {
        ArgumentNullException.ThrowIfNull(hint);
        FileSystemWatcher? watcher = null;
        try
        {
            watcher = new FileSystemWatcher(folder)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.Attributes,
            };
            watcher.Created += (_, _) => hint(true);
            watcher.Changed += (_, _) => hint(true);
            watcher.Deleted += (_, _) => hint(true);
            watcher.Renamed += (_, _) => hint(true);
            watcher.Error += (_, e) => hint(e.GetException() is InternalBufferOverflowException);
            watcher.EnableRaisingEvents = true;
            return watcher;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or PlatformNotSupportedException)
        {
            // Linux has a limit for them, and some disks of the network have none. The date of the folder is what is left.
            watcher?.Dispose();
            return null;
        }
    }

    /// <inheritdoc/>
    public string? GetLocalPath(string path) => path;

    /// <inheritdoc/>
    public string? GetPath(string localPath) => Path.IsPathFullyQualified(localPath) ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(localPath)) : null;

    /// <inheritdoc/>
    public IReadOnlyList<FileNumber> GetNumbersAround(string folder) => NativeFiles.GetNumbersAround(folder);

    /// <inheritdoc/>
    public void CreateFolder(string path, bool isPrivate) => NativeFiles.CreateFolder(path, isPrivate);

    /// <inheritdoc/>
    public void Rename(string from, string to) => NativeFiles.Rename(from, to);

    /// <inheritdoc/>
    public void CopyFile(string from, string to, Action<FileNumber> made, Action<long> report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(made);
        ArgumentNullException.ThrowIfNull(report);
        NativeFiles.CopyFile(from, to, made, report, cancellationToken);
    }

    /// <inheritdoc/>
    public void CopyLink(string from, string to) => NativeFiles.CopyLink(from, to);

    /// <inheritdoc/>
    public void FinishFolder(string from, string to) => NativeFiles.FinishFolder(from, to);

    /// <inheritdoc/>
    public void Flush(string path) => NativeFiles.Flush(path);

    /// <inheritdoc/>
    public void Delete(string path, FileKind kind) => NativeFiles.Delete(path, kind);

    /// <inheritdoc/>
    public TrashedFile MoveToTrash(string path)
    {
        // This is a thread of its own, so it can wait.
        var trash = _trash ?? throw new FileException("This system has no trash.");
        var result = trash.MoveAsync(new FileList([path])).AsTask().GetAwaiter().GetResult()[0];
        return result.Error switch
        {
            null => new TrashedFile(result.Place, result),
            var error when DiskThread.IsFromDisk(error) => throw error,
            var error => throw new IOException(error.Message, error),
        };
    }

    /// <inheritdoc/>
    public void Restore(TrashedFile file, string path)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (_trash is not { } trash || file.Token is not TrashResult result)
        {
            throw new FileException("This system does not tell where a file is in its trash.");
        }

        trash.RestoreAsync(result).AsTask().GetAwaiter().GetResult();
    }

    internal static FileKind GetKind(FileAttributes attributes, bool isFolder)
    {
        // A file of a cloud is a reparse point on Windows too, but .NET shows it as a link only when it leads somewhere else.
        var isLink = (attributes & FileAttributes.ReparsePoint) != 0 && (attributes & Remote) == 0;
        return isLink ? (isFolder ? FileKind.FolderLink : FileKind.Link) : isFolder ? FileKind.Folder : (attributes & FileAttributes.Device) != 0 ? FileKind.Other : FileKind.File;
    }

    internal static FileMarks GetMarks(FileAttributes attributes)
        => ((attributes & FileAttributes.Hidden) != 0 ? FileMarks.Hidden : 0) | ((attributes & FileAttributes.ReadOnly) != 0 ? FileMarks.ReadOnly : 0) | ((attributes & Remote) != 0 ? FileMarks.Remote : 0);
}
