// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Docs.Tests;

/// <summary>The files of the repository. All paths are relative to its root, with forward slashes.</summary>
internal static class Repository
{
    public static string Root { get; } = FindRoot();

    /// <summary>Gets the pages that somebody reads to use the library or to work on it.</summary>
    public static IEnumerable<string> GetPages() => ["readme.md", "SECURITY.md", .. GetFiles("doc", "*.md"), .. GetFiles("site", "*.md").Where(static path => !path.Contains("/.lunet/", StringComparison.Ordinal)), .. GetFiles("skills", "*.md")];

    public static IEnumerable<string> GetFiles(string folder, string pattern)
        => Directory.EnumerateFiles(Path.Combine(Root, folder), pattern, SearchOption.AllDirectories)
            .Select(static path => Path.GetRelativePath(Root, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal);

    public static string Read(string path) => File.ReadAllText(Path.Combine(Root, path)).ReplaceLineEndings("\n");

    /// <summary>Tells whether there is a file or a folder with exactly this name. GitHub makes a difference between a and A, Windows and macOS do not.</summary>
    public static bool Exists(string path)
    {
        var folder = Root;
        foreach (var name in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any(entry => Path.GetFileName(entry.AsSpan()).SequenceEqual(name)))
            {
                return false;
            }

            folder = Path.Combine(folder, name);
        }

        return true;
    }

    private static string FindRoot()
    {
        for (var folder = AppContext.BaseDirectory; folder is not null; folder = Path.GetDirectoryName(folder))
        {
            if (File.Exists(Path.Combine(folder, "src", "XenoAtom.UI.slnx")))
            {
                return folder;
            }
        }

        throw new InvalidOperationException($"{AppContext.BaseDirectory} is not in the repository.");
    }
}
