// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Where the parts of the rows of a tree are: an arrow, an icon and the content, further from the side with each level.</summary>
internal static class TreeShape
{
    private const double ArrowGap = 5;
    private const double IconGap = 8;

    /// <summary>Gets where a row begins. In a deep tree the levels are nearer to each other, so that at least half of the width stays for the names.</summary>
    public static double GetStart(int level, int deepest, double width, ThemeSizes sizes)
    {
        // 18 beside an icon of 16. All of it grows with the text, as the icon does.
        var indent = sizes.Icon * 1.125;
        var step = deepest * indent > width / 2 ? width / 2 / deepest : indent;
        return RowShape.Side + (level * step);
    }

    /// <summary>Gets where the icon begins, or the content of a tree without icons.</summary>
    public static double GetIconStart(double start, ThemeSizes sizes) => start + GetArrowSize(sizes) + ArrowGap;

    public static double GetContentStart(double start, bool hasIcon, ThemeSizes sizes) => GetIconStart(start, sizes) + (hasIcon ? sizes.Icon + IconGap : 0);

    /// <summary>Gets the place of the arrow, from the start of the row.</summary>
    public static RectF64 GetArrowPlace(double start, double height, ThemeSizes sizes)
    {
        var size = GetArrowSize(sizes);
        return RectF64.FromSize(start, (height - size) / 2, size, size);
    }

    /// <summary>Gets where a press opens and closes the item. It is larger than the arrow, and as high as the row.</summary>
    public static RectF64 GetArrowTarget(double start, double height, ThemeSizes sizes) => new(Math.Max(0, start - 5), 0, GetIconStart(start, sizes) - 1, height);

    /// <summary>Gets a place in a row that begins at the right.</summary>
    public static RectF64 Mirror(RectF64 place, double width, bool isRightToLeft)
        => isRightToLeft ? RectF64.FromSize(width - place.Right, place.Top, place.Width, place.Height) : place;

    private static double GetArrowSize(ThemeSizes sizes) => sizes.Icon * .75;
}
