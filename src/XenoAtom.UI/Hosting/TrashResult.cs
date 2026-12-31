// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>What has happened to a file that should go into the trash.</summary>
/// <param name="File">The file.</param>
/// <param name="Error">Why it is still where it was, or <see langword="null"/> when it is in the trash.</param>
public readonly record struct TrashResult(FileGrant File, Exception? Error)
{
    /// <summary>
    /// Gets the path that it has in the trash, or <see langword="null"/> when the system does not tell it, as Windows. With it <see cref="IPlatformTrash.RestoreAsync"/> can bring the file back.
    /// </summary>
    public string? Place { get; init; }

    /// <summary>Gets whether the file is in the trash.</summary>
    public bool IsMoved => Error is null && File is not null;
}
