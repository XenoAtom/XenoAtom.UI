// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;

namespace Files.Model;

/// <summary>What somebody does with a file. It gives the file its color and its shape. The order is the one in which the app shows them.</summary>
public enum FileType
{
    /// <summary>A folder, or a link to one.</summary>
    Folder,

    /// <summary>Something to look at.</summary>
    Picture,

    /// <summary>Something to watch.</summary>
    Film,

    /// <summary>Something to hear.</summary>
    Sound,

    /// <summary>Something to read, such as a letter or a table.</summary>
    Document,

    /// <summary>The source of a program, or data for one.</summary>
    Code,

    /// <summary>Something with files in it, such as a zip file or the image of a disk.</summary>
    Archive,

    /// <summary>Everything else.</summary>
    Other,
}

/// <summary>Finds the type of a file by the ending of its name.</summary>
public static class FileTypes
{
    /// <summary>The number of types.</summary>
    public const int Count = (int)FileType.Other + 1;

    private static readonly string[] s_names = ["Folders", "Pictures", "Films", "Sounds", "Documents", "Code", "Archives", "Other files"];
    private static readonly string[] s_single = ["Folder", "Picture", "Film", "Sound", "Document", "Code", "Archive", "File"];

    /// <summary>Gets the name for several files of a type.</summary>
    /// <param name="type">The type.</param>
    public static string GetName(FileType type) => s_names[(int)type];

    /// <summary>Finds a type by its name for several files.</summary>
    internal static int Find(string name) => Array.IndexOf(s_names, name);

    /// <summary>Gets the name for one file of a type.</summary>
    /// <param name="type">The type.</param>
    public static string GetSingleName(FileType type) => s_single[(int)type];

    /// <summary>Gets the type of a file.</summary>
    /// <param name="entry">The file.</param>
    public static FileType Get(FileEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Get(entry.Name, entry.Kind);
    }

    /// <summary>Gets the type of a name.</summary>
    /// <param name="name">The name.</param>
    /// <param name="kind">What it is.</param>
    public static FileType Get(string name, FileKind kind)
    {
        if (kind is FileKind.Folder or FileKind.FolderLink)
        {
            return FileType.Folder;
        }

        var icon = kind == FileKind.Other ? Icons.File : FileIcons.Get(name);
        return icon == Icons.File || icon == Icons.Terminal ? FileType.Other
            : icon == Icons.Image ? FileType.Picture
            : icon == Icons.Video ? FileType.Film
            : icon == Icons.Note ? FileType.Sound
            : icon == Icons.Code ? FileType.Code
            : icon == Icons.Archive || icon == Icons.Storage ? FileType.Archive
            : FileType.Document;
    }
}
