// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;

namespace Files.Views;

/// <summary>The colors and the icons of folders, places and types. All colors come from the theme, so they are right on a dark and on a light ground, and none of them is the only sign for something.</summary>
internal static class FileHues
{
    /// <summary>Gets the color of a type of files.</summary>
    public static ThemeColor Get(FileType type) => type switch
    {
        FileType.Folder or FileType.Document => ThemeColor.Chart1,
        FileType.Sound => ThemeColor.Chart2,
        FileType.Film => ThemeColor.Chart3,
        FileType.Archive => ThemeColor.Chart4,
        FileType.Picture => ThemeColor.Chart5,
        FileType.Code => ThemeColor.Chart6,
        _ => ThemeColor.InkFaint,
    };

    /// <summary>Gets the color that somebody has given a folder, or <see langword="null"/>.</summary>
    public static ThemeColor? Get(Folder? folder) => folder?.Color is { } color ? Get(color) : null;

    /// <summary>Gets a color that a folder can have.</summary>
    public static ThemeColor Get(FolderColor color) => color switch
    {
        FolderColor.Orange => ThemeColor.Chart2,
        FolderColor.Rose => ThemeColor.Chart3,
        FolderColor.Yellow => ThemeColor.Chart4,
        FolderColor.Violet => ThemeColor.Chart5,
        FolderColor.Green => ThemeColor.Chart6,
        _ => ThemeColor.Chart1,
    };

    /// <summary>Gets the sign of a type of files.</summary>
    public static IconData GetIcon(FileType type) => type switch
    {
        FileType.Folder => Icons.Folder,
        FileType.Picture => Icons.Image,
        FileType.Film => Icons.Video,
        FileType.Sound => Icons.Sound,
        FileType.Document => Icons.Text,
        FileType.Code => Icons.Code,
        FileType.Archive => Icons.Archive,
        _ => Icons.File,
    };

    /// <summary>Gets the sign of a folder.</summary>
    public static IconData GetIcon(Folder folder) => folder.Place switch
    {
        PlaceKind.Home => Icons.Home,
        PlaceKind.Disk => Icons.Storage,
        PlaceKind.Desktop => Icons.Display,
        PlaceKind.Documents => Icons.Text,
        PlaceKind.Downloads => Icons.Download,
        PlaceKind.Pictures => Icons.Image,
        PlaceKind.Music => Icons.Sound,
        PlaceKind.Films => Icons.Video,
        _ => folder.IsLink ? Icons.Link : Icons.Folder,
    };
}
