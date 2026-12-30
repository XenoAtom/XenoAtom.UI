// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.IO.Enumeration;
using Files.Model;

namespace Files.Sources;

/// <summary>The files of this computer.</summary>
public sealed class ComputerFiles : IFileSource
{
    // Of a file whose content is somewhere else. .NET has only a name for the first one.
    private const FileAttributes Remote = FileAttributes.Offline | (FileAttributes)0x40000 | (FileAttributes)0x400000;

    private static readonly EnumerationOptions s_all = new() { AttributesToSkip = 0, IgnoreInaccessible = false, RecurseSubdirectories = false, ReturnSpecialDirectories = false };

    private readonly string? _home;

    /// <summary>Initializes a new instance of the <see cref="ComputerFiles"/> class.</summary>
    /// <param name="home">Where the app begins, or <see langword="null"/> for the folder of the user.</param>
    public ComputerFiles(string? home = null) => _home = home is null ? null : Path.GetFullPath(home);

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
    public IEnumerable<FileEntry> Read(string folder, EntryTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        // The enumeration looks at each file by itself, so a file that goes meanwhile is one with nothing in it, and no error.
        return new FileSystemEnumerable<FileEntry>(folder, (ref entry) =>
        {
            var kind = GetKind(entry.Attributes, entry.IsDirectory);
            return table.Take(entry.FileName, kind, kind == FileKind.File ? entry.Length : 0, entry.LastWriteTimeUtc.UtcDateTime, GetMarks(entry.Attributes));
        }, s_all);
    }

    /// <inheritdoc/>
    public FileStamp? Look(string path) => NativeFiles.Look(path);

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

    internal static FileKind GetKind(FileAttributes attributes, bool isFolder)
    {
        // A file of a cloud is a reparse point on Windows too, but .NET shows it as a link only when it leads somewhere else.
        var isLink = (attributes & FileAttributes.ReparsePoint) != 0 && (attributes & Remote) == 0;
        return isLink ? (isFolder ? FileKind.FolderLink : FileKind.Link) : isFolder ? FileKind.Folder : (attributes & FileAttributes.Device) != 0 ? FileKind.Other : FileKind.File;
    }

    internal static FileMarks GetMarks(FileAttributes attributes)
        => ((attributes & FileAttributes.Hidden) != 0 ? FileMarks.Hidden : 0) | ((attributes & FileAttributes.ReadOnly) != 0 ? FileMarks.ReadOnly : 0) | ((attributes & Remote) != 0 ? FileMarks.Remote : 0);
}
