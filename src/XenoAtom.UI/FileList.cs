// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections;
using System.Collections.Immutable;

namespace XenoAtom.UI;

/// <summary>The files and folders that a user has chosen, dropped or copied.</summary>
public sealed class FileList : IReadOnlyList<FileGrant>
{
    private readonly ImmutableArray<FileGrant> _files;

    /// <summary>Initializes a new instance of the <see cref="FileList"/> class.</summary>
    /// <param name="files">The files.</param>
    /// <exception cref="ArgumentException">One of them is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="files"/> is <see langword="null"/>.</exception>
    public FileList(IEnumerable<FileGrant> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        _files = [.. files];
        foreach (var file in _files)
        {
            if (file is null)
            {
                throw new ArgumentException("A file is null.", nameof(files));
            }
        }
    }

    /// <summary>Initializes a new instance of the <see cref="FileList"/> class.</summary>
    /// <param name="paths">The paths of the files.</param>
    /// <exception cref="ArgumentException">One of them is empty, or no path.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="paths"/> is <see langword="null"/>.</exception>
    public FileList(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var files = ImmutableArray.CreateBuilder<FileGrant>();
        foreach (var path in paths)
        {
            files.Add(new FileGrant(path));
        }

        _files = files.DrainToImmutable();
    }

    private FileList() => _files = [];

    /// <summary>Gets a list without a file.</summary>
    public static FileList Empty { get; } = new();

    /// <summary>Gets how many files there are.</summary>
    public int Count => _files.Length;

    /// <summary>Gets a file.</summary>
    /// <param name="index">Its place.</param>
    /// <returns>The file.</returns>
    /// <exception cref="IndexOutOfRangeException"><paramref name="index"/> is not in the list.</exception>
    public FileGrant this[int index] => _files[index];

    /// <summary>Goes through the files.</summary>
    /// <returns>What does it.</returns>
    public ImmutableArray<FileGrant>.Enumerator GetEnumerator() => _files.GetEnumerator();

    IEnumerator<FileGrant> IEnumerable<FileGrant>.GetEnumerator() => ((IEnumerable<FileGrant>)_files).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable)_files).GetEnumerator();

    /// <summary>Returns the names of the files.</summary>
    /// <returns>The names, with a comma between them.</returns>
    public override string ToString() => string.Join(", ", _files);
}
