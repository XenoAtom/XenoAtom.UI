// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>A file or a folder that the user has given to the application: in a dialog, by dropping it, or from the clipboard.</summary>
/// <remarks>
/// Some systems give only access to it, and no path. So read <see cref="Path"/> only when nothing else helps, and expect that there is none. A window system with grants of its own derives from
/// this class.
/// </remarks>
public class FileGrant
{
    /// <summary>Initializes a new instance of the <see cref="FileGrant"/> class.</summary>
    /// <param name="path">The path. It becomes a full one, and nothing has to be there.</param>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty, or no path.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    public FileGrant(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        Path = System.IO.Path.GetFullPath(path);
        var name = System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(Path));
        Name = name.Length > 0 ? name : Path;
    }

    /// <summary>Initializes a new instance of the <see cref="FileGrant"/> class, for a system that gives a name and no path.</summary>
    /// <param name="name">The name that the user reads.</param>
    /// <param name="path">The path, or <see langword="null"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    protected FileGrant(string name, string? path)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        (Name, Path) = (name, path);
    }

    /// <summary>Gets the name that the user reads, with its ending.</summary>
    public string Name { get; }

    /// <summary>Gets the full path, or <see langword="null"/> where the system does not tell it.</summary>
    public string? Path { get; }

    /// <summary>Gets the link to it that programs exchange, such as <c>file:///home/ada/a%20b.txt</c>.</summary>
    /// <returns>The link, or <see langword="null"/> when there is no <see cref="Path"/>.</returns>
    public Uri? GetLink()
    {
        if (Path is not { } path)
        {
            return null;
        }

        // Uri itself would read a % in a name as the start of a letter, and a # as the end of the path.
        var isWindows = OperatingSystem.IsWindows();
        var isNetwork = isWindows && path.StartsWith(@"\\", StringComparison.Ordinal);
        var parts = (isWindows ? path.Replace('\\', '/') : path).TrimStart('/').Split('/');

        // On Windows the first one is the letter of a disk, which keeps its colon, or a computer.
        for (var i = isWindows ? 1 : 0; i < parts.Length; i++)
        {
            parts[i] = Uri.EscapeDataString(parts[i]);
        }

        return new Uri((isNetwork ? "file://" : "file:///") + string.Join('/', parts));
    }

    /// <summary>Opens the file for reading. It does not keep the calling thread waiting for the disk.</summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The content. The caller disposes it.</returns>
    /// <exception cref="IOException">The file cannot be opened.</exception>
    /// <exception cref="UnauthorizedAccessException">The application is not allowed to read it, or it is a folder.</exception>
    public virtual ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
        => OpenAsync(static path => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous), cancellationToken);

    /// <summary>Opens the file for writing, and creates it when it is not there. What was in it is gone as soon as it is open.</summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The empty file. The caller disposes it.</returns>
    /// <exception cref="IOException">The file cannot be opened.</exception>
    /// <exception cref="UnauthorizedAccessException">The application is not allowed to write it, or it is a folder.</exception>
    public virtual ValueTask<Stream> OpenWriteAsync(CancellationToken cancellationToken = default)
        => OpenAsync(static path => new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous), cancellationToken);

    /// <summary>
    /// Gives the file a new content. The old one is there until the new one is complete, so an error, or an application that ends, loses nothing. The file keeps its rights, and a link stays a link.
    /// </summary>
    /// <param name="write">Writes the new content. It can be called on any thread.</param>
    /// <param name="cancellationToken">Ends it. The file stays as it was.</param>
    /// <returns>A task that ends when the file has its new content.</returns>
    /// <remarks>
    /// The new content comes into a file beside the old one, which then takes its place. Where an application can change the file and not its folder, all of the new content is made before the first
    /// byte of the file changes, and the old one is written back when the disk is full. Only a computer that stops in this moment can leave a part of both.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="write"/> is <see langword="null"/>.</exception>
    /// <exception cref="IOException">The file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The application is not allowed to write it, or it is a folder.</exception>
    public virtual ValueTask ReplaceAsync(Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(write);
        return new ValueTask(FileReplacement.RunAsync(GetPath(), write, cancellationToken));
    }

    /// <summary>Gets what tells whether the file has changed: compare it with the one from before.</summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The stamp, or <see langword="null"/> when there is no file.</returns>
    /// <exception cref="IOException">The system does not tell it.</exception>
    public virtual async ValueTask<FileStamp?> GetStampAsync(CancellationToken cancellationToken = default)
    {
        var path = GetPath();
        return await Task.Run(() => FileReplacement.GetStamp(FileReplacement.FindTarget(path)), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Gives the file a new content, and tells the stamp of what was written.</summary>
    /// <param name="write">Writes the new content.</param>
    /// <param name="getLength">Gets how many bytes it has written.</param>
    /// <param name="cancellationToken">Ends it.</param>
    /// <returns>The stamp, or <see langword="null"/> when another program has written the file since.</returns>
    internal async Task<FileStamp?> ReplaceAndGetStampAsync(Func<Stream, CancellationToken, Task> write, Func<long> getLength, CancellationToken cancellationToken)
    {
        if (GetType() == typeof(FileGrant))
        {
            return await FileReplacement.RunAsync(GetPath(), write, cancellationToken).ConfigureAwait(false);
        }

        // A file of the app tells its stamp only afterwards. One with another length is not from this text.
        await ReplaceAsync(write, cancellationToken).ConfigureAwait(false);
        return await GetStampAsync(CancellationToken.None).ConfigureAwait(false) is { } stamp && stamp.Length == getLength() ? stamp : null;
    }

    /// <summary>Returns <see cref="Name"/>.</summary>
    /// <returns>The name.</returns>
    public override string ToString() => Name;

    private string GetPath() => Path ?? throw new NotSupportedException($"{GetType().Name} gives no path, so it has to open {Name} itself.");

    private async ValueTask<Stream> OpenAsync(Func<string, FileStream> open, CancellationToken cancellationToken)
    {
        var path = GetPath();

        // A disk of the network can need seconds only to open a file. No WaitAsync: a file that opens after it would stay open.
        return await Task.Run(() => open(path), cancellationToken).ConfigureAwait(false);
    }
}
