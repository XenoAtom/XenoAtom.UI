// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.IO.Enumeration;
using Editor.Model;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;

namespace Editor.Sources;

/// <summary>The files of this computer.</summary>
/// <param name="trash">The trash of the system, or <see langword="null"/>.</param>
/// <param name="programs">The programs that find its files.</param>
public sealed class ComputerDisk(IPlatformTrash? trash, IPrograms programs) : IDisk
{
    private static readonly EnumerationOptions s_all = new() { AttributesToSkip = 0, IgnoreInaccessible = false, RecurseSubdirectories = false, ReturnSpecialDirectories = false };

    /// <summary>Initializes a new instance of the <see cref="ComputerDisk"/> class with the programs of this computer.</summary>
    /// <param name="trash">The trash of the system, or <see langword="null"/>.</param>
    public ComputerDisk(IPlatformTrash? trash)
        : this(trash, ComputerPrograms.Default)
    {
    }

    /// <inheritdoc/>
    public bool IsOfComputer => true;

    /// <inheritdoc/>
    public IPrograms? Programs => programs;

    /// <inheritdoc/>
    public IReadOnlyList<DiskEntry> Read(string folder)
        => [.. new FileSystemEnumerable<DiskEntry>(folder, static (ref entry) =>
            {
                var isLink = (entry.Attributes & FileAttributes.ReparsePoint) != 0;
                return new DiskEntry(entry.FileName.ToString(), entry.IsDirectory, isLink, entry.IsDirectory ? 0 : entry.Length);
            }, s_all)
        {
            // Pipes and devices are no files: reading one can wait for ever.
            ShouldIncludePredicate = static (ref entry) => (entry.Attributes & FileAttributes.Device) == 0,
        }];

    /// <inheritdoc/>
    public DiskEntry? Look(string path)
    {
        var name = Path.GetFileName(path);
        if (new FileInfo(path) is { Exists: true } file)
        {
            return new DiskEntry(name, IsFolder: false, file.LinkTarget is not null, file.Length);
        }

        return new DirectoryInfo(path) is { Exists: true } folder ? new DiskEntry(name, IsFolder: true, folder.LinkTarget is not null, 0) : null;
    }

    /// <inheritdoc/>
    public FileGrant GetFile(string path) => new(path);

    /// <inheritdoc/>
    public Stream OpenRead(string path) => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0);

    /// <inheritdoc/>
    public IDisposable? Watch(string folder, Action hint)
    {
        ArgumentNullException.ThrowIfNull(hint);
        FileSystemWatcher? watcher = null;
        try
        {
            watcher = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size };
            watcher.Created += (_, _) => hint();
            watcher.Changed += (_, _) => hint();
            watcher.Deleted += (_, _) => hint();
            watcher.Renamed += (_, _) => hint();
            watcher.Error += (_, _) => hint();
            watcher.EnableRaisingEvents = true;
            return watcher;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or PlatformNotSupportedException)
        {
            // Linux has a limit for them, and some disks of the network have none. Then the app looks when its window becomes active.
            watcher?.Dispose();
            return null;
        }
    }

    /// <inheritdoc/>
    public void CreateFile(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        new FileStream(path, FileMode.CreateNew).Dispose();
    }

    /// <inheritdoc/>
    public void CreateFolder(string path)
    {
        VerifyIsFree(path);
        Directory.CreateDirectory(path);
    }

    /// <inheritdoc/>
    public void Rename(string from, string to)
    {
        // On a disk that makes no difference between "a" and "A", the new name is there already: it is the file itself.
        if (!string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
        {
            VerifyIsFree(to);
        }

        if (Directory.Exists(from))
        {
            Directory.Move(from, to);
        }
        else
        {
            File.Move(from, to, overwrite: false);
        }
    }

    /// <inheritdoc/>
    public Action? MoveToTrash(string path)
    {
        if (trash is null)
        {
            throw new IOException("This system has no trash.");
        }

        // It is a thread of its own, so it can wait.
        var result = trash.MoveAsync(new FileList([path])).AsTask().GetAwaiter().GetResult()[0];
        return result switch
        {
            { Error: { } error } when Files.Model.DiskThread.IsFromDisk(error) => throw error,
            { Error: { } error } => throw new IOException(error.Message, error),
            { Place: null } => null,
            _ => () => trash.RestoreAsync(result).AsTask().GetAwaiter().GetResult(),
        };
    }

    private static void VerifyIsFree(string path)
    {
        if (Path.Exists(path))
        {
            throw new IOException($"{Path.GetFileName(path)} is there already.");
        }
    }
}
