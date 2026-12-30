// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>Gives a file a new content without a moment in which it has only a part of it, see <see cref="FileGrant.ReplaceAsync"/>.</summary>
internal static class FileReplacement
{
    public static async Task RunAsync(string path, Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken)
    {
        // A link would become a file of its own.
        path = FindTarget(path);
        var exists = File.Exists(path);
        if (exists)
        {
            // Who can write into the folder can replace each file in it, also one that must not be written. So this asks first.
            File.OpenHandle(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete).Dispose();
        }

        FileStream? stream;
        var newPath = Path.Combine(Path.GetDirectoryName(path)!, $".{Path.GetFileName(path)}.{Path.GetRandomFileName()}");
        try
        {
            stream = Create(newPath, exists ? path : null);
        }
        catch (UnauthorizedAccessException) when (exists)
        {
            stream = null;
        }

        if (stream is null)
        {
            await WriteInPlaceAsync(path, write, cancellationToken).ConfigureAwait(false);
            return;
        }

        try
        {
            await using (stream.ConfigureAwait(false))
            {
                await write(stream, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);

                // Without this, a computer that loses its power can have the new name with an empty file.
                stream.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (exists && OperatingSystem.IsWindows())
            {
                // It also keeps who can read it, and other things that the system knows about the old file.
                File.Replace(newPath, path, destinationBackupFileName: null, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(newPath, path, overwrite: true);
            }
        }
        catch
        {
            try
            {
                File.Delete(newPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The first error says more.
            }

            throw;
        }
    }

    /// <summary>Gets the file to which a link leads, or the path itself when it is none. Nothing has to be there.</summary>
    public static string FindTarget(string path)
    {
        var file = new FileInfo(path);
        return file.LinkTarget is null ? path : file.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? path;
    }

    private static FileStream Create(string path, string? old)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None, Options = FileOptions.Asynchronous };
        if (OperatingSystem.IsWindows() || old is null)
        {
            return new FileStream(path, options);
        }

        var mode = File.GetUnixFileMode(old);
        options.UnixCreateMode = mode;
        var stream = new FileStream(path, options);
        try
        {
            // The rights of a new file lose what the system takes from all new files.
            File.SetUnixFileMode(stream.SafeFileHandle, mode);
            return stream;
        }
        catch
        {
            stream.Dispose();
            File.Delete(path);
            throw;
        }
    }

    private static async Task WriteInPlaceAsync(string path, Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream();
        await write(content, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous);
        await using (stream.ConfigureAwait(false))
        {
            content.Position = 0;

            // From here on it is not ended: the old content is gone.
            await content.CopyToAsync(stream, CancellationToken.None).ConfigureAwait(false);
            stream.Flush(flushToDisk: true);
        }
    }
}
