// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Where the parts of the rows of a tree are: an arrow, an icon and the content, further from the side with each level.</summary>
internal static class TreeShape
{
    private const double Indent = 18;
    private const double Arrow = 12;
    private const double ArrowGap = 5;
    private const double IconGap = 8;

    /// <summary>Gets where a row begins. In a deep tree the levels are nearer to each other, so that at least half of the width stays for the names.</summary>
    public static double GetStart(int level, int deepest, double width)
    {
        var step = deepest * Indent > width / 2 ? width / 2 / deepest : Indent;
        return RowShape.Side + (level * step);
    }

    /// <summary>Gets where the icon begins, or the content of a tree without icons.</summary>
    public static double GetIconStart(double start) => start + Arrow + ArrowGap;

    public static double GetContentStart(double start, bool hasIcon, ThemeSizes sizes) => GetIconStart(start) + (hasIcon ? sizes.Icon + IconGap : 0);

    /// <summary>Gets the place of the arrow, from the start of the row.</summary>
    public static RectF64 GetArrowPlace(double start, double height) => RectF64.FromSize(start, (height - Arrow) / 2, Arrow, Arrow);

    /// <summary>Gets where a press opens and closes the item. It is larger than the arrow, and as high as the row.</summary>
    public static RectF64 GetArrowTarget(double start, double height) => new(Math.Max(0, start - 5), 0, GetIconStart(start) - 1, height);

    /// <summary>Gets a place in a row that begins at the right.</summary>
    public static RectF64 Mirror(RectF64 place, double width, bool isRightToLeft)
        => isRightToLeft ? RectF64.FromSize(width - place.Right, place.Top, place.Width, place.Height) : place;
}
