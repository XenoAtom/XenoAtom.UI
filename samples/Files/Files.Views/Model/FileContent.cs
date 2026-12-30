// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.Drawing;

namespace Files.Model;

/// <summary>What was read of the content of a file, to draw it small.</summary>
public sealed record FileContent
{
    /// <summary>Gets a small picture, or <see langword="null"/>. For a folder it is one of its pictures.</summary>
    public Bitmap? Picture { get; init; }

    /// <summary>Gets the size of the whole picture in pixels, or <see langword="null"/>.</summary>
    public Size32? PixelSize { get; init; }

    /// <summary>Gets the colors that take the most room in the picture, the largest first.</summary>
    public ImmutableArray<Color> Colors { get; init; } = [];

    /// <summary>Gets how long a sound is, or <see langword="null"/>.</summary>
    public TimeSpan? Length { get; init; }

    /// <summary>Gets how loud a sound is from its start to its end, each value from 0 to 1. Without samples that the app can read it is empty.</summary>
    public ImmutableArray<float> Wave { get; init; } = [];

    /// <summary>Gets a second line for the file, such as the size of a picture, or <see langword="null"/>.</summary>
    public string? Detail { get; init; }
}
