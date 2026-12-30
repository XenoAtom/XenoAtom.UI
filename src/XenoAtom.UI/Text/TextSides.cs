// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>Where the lines of a text stand in a place that is wider.</summary>
internal static class TextSides
{
    public static TextSide Get(TextAlign align, bool isRightToLeft) => align switch
    {
        TextAlign.Center => TextSide.Center,
        TextAlign.End => isRightToLeft ? TextSide.Left : TextSide.Right,
        _ => isRightToLeft ? TextSide.Right : TextSide.Left,
    };

    /// <summary>Gets where the lines start, from the left edge.</summary>
    public static double GetLeft(TextLines lines, TextSide side, double width, bool isRightToLeft)
    {
        if (side == TextSide.Left || lines.Lines is not [var line, ..])
        {
            return 0;
        }

        // Several lines meet at their side already, so all of them move by the same. What is wider than its place goes on at the end of the line.
        var room = width - line.Width;
        var left = room < 0 ? (isRightToLeft ? room : 0) : side == TextSide.Center ? room / 2 : room;
        return left - line.Left;
    }
}
