// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;

namespace XenoAtom.UI;

/// <summary>The shape of an icon: a path on a square grid. It has no color of its own, so it takes the one of the text beside it, and it is sharp at each scale.</summary>
/// <remarks>
/// <code>
/// static class AppIcons
/// {
///     public static IconData Wave =&gt; field ??= new("M1.5 8c2-7 4.5-7 6.5 0s4.5 7 6.5 0");
/// }
/// </code>
/// Write a set of icons as such properties, and not as static fields: then a native application contains only the icons that it names. The tool in
/// <c>eng/icons</c> writes them from SVG files.
/// </remarks>
public sealed class IconData
{
    /// <summary>Initializes a new instance of the <see cref="IconData"/> class.</summary>
    /// <param name="path">The path, in the language of the attribute <c>d</c> of SVG.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException"><paramref name="path"/> is not a path.</exception>
    public IconData(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Path = path;
        Shape = GeometryPath.Parse(path);
    }

    /// <summary>Gets the path as it was written.</summary>
    public string Path { get; }

    /// <summary>Gets the width and the height of the grid of the path. The icon fills its place with the whole grid, also where the path is empty.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a number above 0.</exception>
    public double Grid
    {
        get;
        init => field = value > 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A grid has a size above 0.");
    } = 16;

    /// <summary>Gets the width of the line, in units of the grid. The icons of Timbre have 1.4.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a number above 0.</exception>
    public double LineWidth
    {
        get;
        init => field = value > 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A line has a width above 0.");
    } = 1.4;

    /// <summary>Gets whether the inside of the path is filled, instead of a line along it.</summary>
    public bool IsFilled { get; init; }

    /// <summary>Gets whether the icon shows a direction of reading, such as an arrow to the next page. It is mirrored where the text goes from right to left.</summary>
    public bool IsDirectional { get; init; }

    /// <summary>Gets the path to draw.</summary>
    internal GeometryPath Shape { get; }
}
