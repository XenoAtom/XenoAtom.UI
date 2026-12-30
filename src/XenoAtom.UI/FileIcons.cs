// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>Finds the icon for the kind of a file, by the ending of its name.</summary>
/// <remarks>A program that uses it contains these icons, and no others. The icon of a folder is <see cref="Icons.Folder"/>.</remarks>
public static class FileIcons
{
    /// <summary>Gets the icon for a file.</summary>
    /// <param name="name">Its name or its path.</param>
    /// <returns>The icon of its kind, or <see cref="Icons.File"/> for one that nobody knows.</returns>
    public static IconData Get(ReadOnlySpan<char> name)
    {
        // The names of folders can have a dot too.
        var ending = Path.GetExtension(name);
        Span<char> lower = stackalloc char[12];
        if (ending.Length is < 2 or > 12)
        {
            return Icons.File;
        }

        return lower[..ending.ToLowerInvariant(lower)] switch
        {
            ".txt" or ".md" or ".log" or ".rtf" or ".pdf" or ".doc" or ".docx" or ".odt" or ".pages" or ".tex" => Icons.Log,
            ".cs" or ".fs" or ".vb" or ".c" or ".h" or ".cpp" or ".hpp" or ".cc" or ".m" or ".mm" or ".rs" or ".go" or ".java" or ".kt" or ".swift" or ".py" or ".rb" or ".php" or ".lua" or ".js" or ".mjs" or ".ts" or ".jsx" or ".tsx"
                or ".html" or ".htm" or ".css" or ".scss" or ".json" or ".jsonl" or ".xml" or ".xaml" or ".yml" or ".yaml" or ".toml" or ".ini" or ".sql" or ".csproj" or ".props" or ".targets" or ".sln" or ".slnx" or ".glsl" or ".hlsl" => Icons.Code,
            ".png" or ".jpg" or ".jpeg" or ".gif" or ".webp" or ".bmp" or ".tif" or ".tiff" or ".svg" or ".ico" or ".icns" or ".heic" or ".avif" or ".psd" or ".raw" => Icons.Image,
            ".wav" or ".mp3" or ".flac" or ".ogg" or ".opus" or ".m4a" or ".aac" or ".aif" or ".aiff" or ".mid" or ".midi" => Icons.Note,
            ".mp4" or ".mov" or ".mkv" or ".avi" or ".webm" or ".m4v" or ".mpg" or ".mpeg" or ".wmv" => Icons.Video,
            ".zip" or ".7z" or ".rar" or ".tar" or ".gz" or ".tgz" or ".bz2" or ".xz" or ".zst" or ".nupkg" or ".jar" => Icons.Archive,
            ".csv" or ".tsv" or ".xls" or ".xlsx" or ".ods" or ".numbers" => Icons.Table,
            ".ppt" or ".pptx" or ".odp" => Icons.Display,
            ".ttf" or ".otf" or ".ttc" or ".woff" or ".woff2" => Icons.Text,
            ".exe" or ".msi" or ".bat" or ".cmd" or ".ps1" or ".sh" or ".zsh" or ".app" or ".com" or ".deb" or ".rpm" or ".pkg" or ".appimage" => Icons.Terminal,
            ".dmg" or ".iso" or ".img" or ".vhdx" or ".db" or ".sqlite" => Icons.Storage,
            _ => Icons.File,
        };
    }
}
