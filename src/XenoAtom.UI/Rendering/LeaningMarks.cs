// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the marks of progress. They lean with the slope of the logo, 3 : 8, to the side to which the text goes.</summary>
internal static class LeaningMarks
{
    private const double Slope = 3 / 8d;

    /// <summary>Gets how far the upper end of a mark is ahead of its lower end.</summary>
    public static double GetLean(double height) => height * Slope;

    /// <summary>Draws one mark.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of its lower end, from the start of the line of text, with its height.</param>
    /// <param name="isRightToLeft">Whether the place counts from the right side.</param>
    /// <param name="color">The color.</param>
    public static void Fill(DrawContext context, RectF64 place, bool isRightToLeft, ThemeColor color) => Fill(context, place, isRightToLeft, color, Slope);

    /// <summary>Draws one mark that leans more or less than the logo.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of its lower end, from the start of the line of text, with its height.</param>
    /// <param name="isRightToLeft">Whether the place counts from the right side.</param>
    /// <param name="color">The color.</param>
    /// <param name="slope">How far its upper end is ahead, of its height.</param>
    public static void Fill(DrawContext context, RectF64 place, bool isRightToLeft, ThemeColor color, double slope)
    {
        var start = place.Left + (place.Height * slope);
        var lean = isRightToLeft
            ? new Matrix3x2F64(-1, 0, slope, 1, context.Bounds.Right - start, place.Top)
            : new Matrix3x2F64(1, 0, -slope, 1, start, place.Top);
        context.Recorder.FillRect(new RectF64(0, 0, place.Width, place.Height), context.GetColor(color), lean * context.Transform);
    }
}
