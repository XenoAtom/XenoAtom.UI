// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;

namespace Editor.Model;

/// <summary>
/// A file that is written only when it is still there, or only when nothing is there. It looks before the writing, and once more in the last moment before the new file takes its place: a program can
/// create or delete the file while a disk is slow.
/// </summary>
/// <param name="file">The file.</param>
/// <param name="isThere">Whether it has to be there.</param>
internal sealed class GuardedFile(FileGrant file, bool isThere) : FileGrant(file.Name, file.Path)
{
    /// <summary>Gets whether nothing was written because of that.</summary>
    public bool HasRefused { get; private set; }

    /// <inheritdoc/>
    public override ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default) => file.OpenReadAsync(cancellationToken);

    /// <inheritdoc/>
    public override ValueTask<Stream> OpenWriteAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException("The app replaces files as a whole.");

    /// <inheritdoc/>
    public override ValueTask<FileStamp?> GetStampAsync(CancellationToken cancellationToken = default) => file.GetStampAsync(cancellationToken);

    /// <inheritdoc/>
    public override async ValueTask ReplaceAsync(Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken = default)
    {
        await LookAsync(cancellationToken).ConfigureAwait(false);
        await file.ReplaceAsync(async (stream, cancel) =>
        {
            await write(stream, cancel).ConfigureAwait(false);
            await LookAsync(cancel).ConfigureAwait(false);
        }, cancellationToken).ConfigureAwait(false);
    }

    private async Task LookAsync(CancellationToken cancellationToken)
    {
        if (await file.GetStampAsync(cancellationToken).ConfigureAwait(false) is not null != isThere)
        {
            HasRefused = true;
            throw new IOException(isThere ? "The file is not there any more." : "There is a file with this name already.");
        }
    }
}
