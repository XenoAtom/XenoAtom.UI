// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Videos;

/// <summary>The folders of the repository that the tool reads and writes.</summary>
internal static class Folders
{
    /// <summary>Gets the root of the repository.</summary>
    public static string Root { get; } = FindRoot();

    /// <summary>Gets the folder <c>videos</c>.</summary>
    public static string Videos => Path.Join(Root, "videos");

    /// <summary>Gets the folder with everything that the tool makes. It is not in git.</summary>
    public static string Output => Path.Join(Videos, "output");

    /// <summary>Gets the folder with the pages of the promotional videos.</summary>
    public static string Promos => Path.Join(Videos, "promos");

    /// <summary>Deletes a folder that the tool has made.</summary>
    /// <exception cref="VideosException">It is not in <see cref="Output"/>.</exception>
    public static void Clear(string folder)
    {
        if (!Path.GetFullPath(folder).StartsWith(Output + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new VideosException($"{folder} is not in {Output}, so it stays.");
        }

        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Makes sure that nobody else does the same at this time, until the result is disposed.</summary>
    /// <param name="name">What is done.</param>
    /// <exception cref="VideosException">Another process of this tool does it.</exception>
    public static IDisposable Lock(string name)
    {
        Directory.CreateDirectory(Output);
        try
        {
            return new FileStream(Path.Join(Output, $"{name}.lock"), FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new VideosException($"Another process of this tool does \"{name}\" already.", exception);
        }
    }

    private static string FindRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Join(folder.FullName, "src", "XenoAtom.UI.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new VideosException("The tool is not in the repository of XenoAtom.UI, whose samples it needs.");
    }
}
