// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI;

/// <summary>A kind of files that a <see cref="FileDialog"/> offers.</summary>
public sealed class FileDialogFilter
{
    /// <summary>Initializes a new instance of the <see cref="FileDialogFilter"/> class.</summary>
    /// <param name="name">The name that the user reads, such as "Pictures".</param>
    /// <param name="extensions">The endings of the names, without a dot. Without one, all files.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty.</exception>
    public FileDialogFilter(string name, ImmutableArray<string> extensions)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        (Name, Extensions) = (name, extensions.IsDefault ? [] : extensions);
    }

    /// <summary>Gets the name that the user reads.</summary>
    public string Name { get; }

    /// <summary>Gets the endings of the names. When it is empty, these are all files.</summary>
    public ImmutableArray<string> Extensions { get; }
}
