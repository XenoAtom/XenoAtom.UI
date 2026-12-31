// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Rendering;

/// <summary>The values of one row of a chart, with the name of the row above them, and for each series its sign, its name and its value.</summary>
internal static class ChartPlate
{
    private const double Sign = 8;
    private const double SignRoom = 16;
    private const double ColumnGap = 14;
    private const double TitleGap = 3;

    private static readonly InsetsF64 s_padding = new(10, 7, 10, 8);

    /// <summary>Writes the texts.</summary>
    /// <param name="chart">The chart.</param>
    /// <param name="texts">Gets the texts: the name of the row, and two for each series.</param>
    /// <param name="row">The row.</param>
    /// <param name="current">The series to which somebody has gone, or -1.</param>
    /// <param name="maxWidth">The largest width of a name.</param>
    /// <returns>The size of the plate.</returns>
    public static SizeF64 Write(Chart chart, ReusableTexts texts, double row, int current, double maxWidth)
    {
        Span<char> text = stackalloc char[ChartAxis.MaxLength];
        texts.Count = 0;
        texts.Add(chart, chart.GetRowName(row, 0, text), TextKind.Caption, maxWidth);
        var (names, values) = (0d, 0d);
        for (var i = 0; i < chart.SeriesCount; i++)
        {
            if (chart.TryGetValue(i, row, out var value))
            {
                var name = texts[texts.Add(chart, chart.GetSeries(i).Name, i == current ? TextKind.LabelStrong : TextKind.BodySmall, maxWidth)];
                var length = chart.WriteValue(value, text);
                (names, values) = (Math.Max(names, name.Width), Math.Max(values, texts[texts.Add(chart, text[..length], TextKind.Numeric)].Width));
            }
        }

        return new SizeF64(
            Math.Ceiling(s_padding.Size.Width + Math.Max(texts[0].Width, SignRoom + names + ColumnGap + values)),
            Math.Ceiling(s_padding.Size.Height + texts[0].Height + TitleGap + (texts.Count / 2 * GetRowHeight(texts))));
    }

    /// <summary>Draws the texts on a plate that is there already.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="chart">The chart.</param>
    /// <param name="texts">The texts.</param>
    /// <param name="row">The row.</param>
    /// <param name="place">The place of the plate.</param>
    public static void Draw(DrawContext context, Chart chart, ReusableTexts texts, double row, RectF64 place)
    {
        var top = place.Top + s_padding.Top;
        texts.Draw(context, 0, place.Left + s_padding.Left, top, ThemeColor.InkFaint);
        top += texts[0].Height + TitleGap;
        var (index, rowHeight) = (1, GetRowHeight(texts));
        for (var i = 0; i < chart.SeriesCount && index < texts.Count; i++)
        {
            if (!chart.TryGetValue(i, row, out _))
            {
                continue;
            }

            var middle = top + (rowHeight / 2);
            ChartSign.Draw(context, chart.GetSeries(i), new PointF64(place.Left + s_padding.Left + (Sign / 2), middle), Sign, chart.GetSeries(i).ShownColor);
            texts.Draw(context, index, place.Left + s_padding.Left + SignRoom, middle - (texts[index].Height / 2), ThemeColor.InkSoft);
            texts.Draw(context, index + 1, place.Right - s_padding.Right - texts[index + 1].Width, middle - (texts[index + 1].Height / 2), ThemeColor.Ink);
            index += 2;
            top += rowHeight;
        }
    }

    private static double GetRowHeight(ReusableTexts texts) => texts.Count > 1 ? texts[2].Height + 2 : 0;
}
