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
}
