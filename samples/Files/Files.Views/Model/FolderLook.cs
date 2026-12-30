// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>How the files of a folder are shown.</summary>
public enum FilesView
{
    /// <summary>One below the other, with columns.</summary>
    List,

    /// <summary>Tiles of one size beside each other.</summary>
    Tiles,

    /// <summary>Pictures beside each other in their own shapes, without gaps.</summary>
    Wall,
}

/// <summary>What the files with a header together have in common.</summary>
public enum FileGroup
{
    /// <summary>There are no groups.</summary>
    None,

    /// <summary>When they were changed.</summary>
    Date,

    /// <summary>What they are.</summary>
    Type,
}

/// <summary>How somebody wants to see a folder. The app keeps it for the next time.</summary>
/// <param name="View">How the files are shown.</param>
/// <param name="Column">What they are sorted by.</param>
/// <param name="IsDescending">Whether the largest or newest one is first.</param>
/// <param name="Group">What the groups are.</param>
public sealed record FolderLook(FilesView View, FileColumn Column, bool IsDescending, FileGroup Group)
{
    /// <summary>Gets the look of a folder that has nothing special in it.</summary>
    public static FolderLook Plain { get; } = new(FilesView.List, FileColumn.Name, IsDescending: false, FileGroup.None);

    /// <summary>Gets the look of a folder with pictures or films.</summary>
    public static FolderLook Pictures { get; } = new(FilesView.Tiles, FileColumn.Modified, IsDescending: true, FileGroup.Date);

    /// <summary>Gets the look of the folder into which a browser loads: what came last is what somebody looks for.</summary>
    public static FolderLook Newest { get; } = new(FilesView.List, FileColumn.Modified, IsDescending: true, FileGroup.Date);
}

/// <summary>What is the same for all folders.</summary>
public sealed record FilesOptions
{
    /// <summary>The narrowest tile.</summary>
    public const double SmallestTile = 88;

    /// <summary>The widest tile.</summary>
    public const double LargestTile = 320;

    /// <summary>Gets the least width of a tile, in units.</summary>
    public double TileWidth { get; init; } = 184;

    /// <summary>Gets whether the rows of a list are low, with one line of text.</summary>
    public bool IsCompact { get; init; }

    /// <summary>Gets whether a list has a column with the size.</summary>
    public bool ShowsSize { get; init; } = true;

    /// <summary>Gets whether a list has a column with the kind.</summary>
    public bool ShowsKind { get; init; }

    /// <summary>Gets whether a list has a column with the date.</summary>
    public bool ShowsDate { get; init; } = true;

    /// <summary>Gets whether hidden files are shown.</summary>
    public bool ShowsHidden { get; init; }

    /// <summary>Gets whether the preview is there when it has room.</summary>
    public bool ShowsPreview { get; init; } = true;
}
