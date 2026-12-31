// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;

namespace Files.Sources;

/// <summary>Keeps the memory of the app in a file.</summary>
public sealed class FileStore : IFilesStore
{
    private readonly string _path;

    /// <summary>Initializes a new instance of the <see cref="FileStore"/> class.</summary>
    /// <param name="path">The file. Its folder is made with the first write.</param>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    public FileStore(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _path = path;
    }

    /// <inheritdoc/>
    public string? Read()
    {
        try
        {
            return File.ReadAllText(_path);
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            // The first start, or nobody may read it. Then the app begins as new.
            return null;
        }
    }

    /// <inheritdoc/>
    public void Write(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);

        // A program that ends in the middle leaves the old file whole.
        var part = $"{_path}.part";
        File.WriteAllText(part, text);
        File.Move(part, _path, overwrite: true);
    }
}
