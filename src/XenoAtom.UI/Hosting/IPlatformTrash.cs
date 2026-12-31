// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Hosting;

/// <summary>The trash of a system. Any thread can call it. It never blocks: the answer comes later.</summary>
/// <remarks>It never deletes a file because the trash cannot take it, and nothing here empties a trash.</remarks>
public interface IPlatformTrash
{
    /// <summary>Moves files and folders into the trash, one after the other.</summary>
    /// <param name="files">What to move.</param>
    /// <param name="cancellationToken">Ends the work between two files. What is in the trash stays there, and the others get an <see cref="OperationCanceledException"/> as their error.</param>
    /// <returns>For each file, in the same order, whether it is in the trash now. One that fails does not stop the others.</returns>
    ValueTask<ImmutableArray<TrashResult>> MoveAsync(FileList files, CancellationToken cancellationToken = default);

    /// <summary>Brings a file or a folder back to where it was. It never replaces what is there now.</summary>
    /// <param name="moved">What <see cref="MoveAsync"/> has said about it.</param>
    /// <param name="cancellationToken">Ends the work before it has begun.</param>
    /// <returns>A task that fails when the file cannot come back. Then it is still in the trash.</returns>
    /// <exception cref="ArgumentException">The file was not moved.</exception>
    /// <exception cref="NotSupportedException">The system does not tell where it is: there is no <see cref="TrashResult.Place"/>.</exception>
    /// <exception cref="IOException">It is not in the trash any more, its folder has gone, or something else has its name now.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not do it.</exception>
    ValueTask RestoreAsync(TrashResult moved, CancellationToken cancellationToken = default);
}
