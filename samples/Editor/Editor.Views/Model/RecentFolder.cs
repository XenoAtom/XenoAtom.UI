// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace Editor.Model;

/// <summary>A folder that was open before, with what was seen in it then.</summary>
/// <param name="Path">Its path.</param>
public sealed record RecentFolder(string Path)
{
    /// <summary>Gets its name.</summary>
    public string Name => System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(Path)) is { Length: > 0 } name ? name : Path;

    /// <summary>Gets when it was opened last.</summary>
    public DateTimeOffset Opened { get; init; }

    /// <summary>Gets the branch, or <see langword="null"/>.</summary>
    public string? Branch { get; init; }

    /// <summary>Gets the number of files, or 0 when nobody has counted them.</summary>
    public int FileCount { get; init; }

    /// <summary>Gets how much of its text is of each kind, the most first.</summary>
    public ImmutableArray<(FileKind Kind, double Share)> Shares { get; init; } = [];

    /// <summary>Gets the files that were used last, as ways, the newest first.</summary>
    public ImmutableArray<string> Files { get; init; } = [];
}
