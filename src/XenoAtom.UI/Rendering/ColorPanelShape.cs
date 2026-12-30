// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The size and the places of a <see cref="ColorPanel"/> for all skins: the swatch beside the text and the contrasts, and a row for each fader.</summary>
internal static class ColorPanelShape
{
    // For the usual size of texts.
    private const double UsualWidth = 256;
    private const double LeastFader = 60;
    private const double LabelWidth = 12;
    private const double ValueWidth = 62;

    private const double Gap = 8;
    private const double SwatchGap = 12;
    private const double ContrastTop = 6;
    private const double ContrastGap = 10;
    private const double IconGap = 5;
    private const double ValuePadding = 8;

    public static SizeHints Measure(ColorPanel control, MeasureContext context)
    {
        var (top, line) = GetTop(control, context);
        var (row, labels, values) = GetRow(control, context);
        var (black, white) = control.GetContrastWidth(context);
        var scale = context.Sizes.TextScale;
        var side = top + context.Round(SwatchGap);
        var contrasts = (2 * (GetIcon(context.Sizes) + IconGap)) + ContrastGap + black + white + 2;
        var field = context.Measure(control.Field, LayoutConstraints.Unbounded);
        _ = line;
        var height = top + (control.Faders.Length * (row + context.Round(Gap)));
        var least = Math.Max(side + field.Min.Width, labels + values + (2 * Gap) + (LeastFader * scale));
        return new SizeHints
        {
            Min = context.RoundUp(new SizeF64(least, height)),
            Natural = context.RoundUp(new SizeF64(Math.Max(UsualWidth * scale, side + contrasts), height)),
            GrowX = 1,
            ShrinkX = 1,
            Baseline = field.Baseline,
        };
    }

    public static void Arrange(ColorPanel control, ArrangeContext context)
    {
        var bounds = context.Bounds;
        var field = context.Measure(control.Field, new LayoutConstraints(bounds.Size)).Natural.Height;
        var line = context.Measure(control.BlackText, new LayoutConstraints(bounds.Size)).Natural.Height;
        var top = field + context.Round(ContrastTop) + line;
        var left = Math.Min(bounds.Right, top + context.Round(SwatchGap));
        context.Arrange(control.Field, new RectF64(left, 0, bounds.Right, field), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);

        var icon = context.Round(GetIcon(context.Sizes) + IconGap);
        var start = Math.Min(bounds.Right, left + icon);
        var black = context.Measure(control.BlackText, new LayoutConstraints(bounds.Size)).Natural.Width;
        if (control.IsTranslucent)
        {
            context.Arrange(control.BlackText, new RectF64(left, top - line, bounds.Right, top), HorizontalAlignment.Start, VerticalAlignment.Center);
        }
        else
        {
            var end = Math.Min(bounds.Right, start + black);
            var second = Math.Min(bounds.Right, end + context.Round(ContrastGap) + icon);
            context.Arrange(control.BlackText, new RectF64(start, top - line, end, top), HorizontalAlignment.Start, VerticalAlignment.Center);
            context.Arrange(control.WhiteText, new RectF64(second, top - line, bounds.Right, top), HorizontalAlignment.Start, VerticalAlignment.Center);
        }

        var row = 0d;
        var labels = LabelWidth * context.Sizes.TextScale;
        for (var i = 0; i < control.Faders.Length; i++)
        {
            row = Math.Max(row, context.Measure(control.Faders[i], new LayoutConstraints(bounds.Size)).Natural.Height);
            labels = Math.Max(labels, context.Measure(control.Labels[i], new LayoutConstraints(bounds.Size)).Natural.Width);
        }

        row = Math.Max(row, GetWellHeight(context.Sizes));
        row = context.Round(row);
        labels = context.Round(labels);
        var values = Math.Min(bounds.Width, context.Round(ValueWidth * context.Sizes.TextScale));
        var y = top;
        for (var i = 0; i < control.Faders.Length; i++)
        {
            y += context.Round(Gap);
            context.Arrange(control.Labels[i], new RectF64(0, y, labels, y + row), HorizontalAlignment.Start, VerticalAlignment.Center);
            var (from, to) = (labels + context.Round(Gap), bounds.Right - values - context.Round(Gap));
            context.Arrange(control.Faders[i], new RectF64(from, y, Math.Max(from, to), y + row), HorizontalAlignment.Stretch, VerticalAlignment.Center);
            context.Arrange(control.Values[i], new RectF64(bounds.Right - values, y, bounds.Right - context.Round(ValuePadding), y + row), HorizontalAlignment.End, VerticalAlignment.Center);
            y += row;
        }
    }

    /// <summary>Gets the place of the swatch, a square beside the text.</summary>
    public static RectF64 GetSwatch(ColorPanel control, DrawContext context)
    {
        var field = control.Field;
        var side = Math.Max(0, control.IsRightToLeft ? context.Bounds.Right - field.Position.X - field.Size.Width - SwatchGap : field.Position.X - SwatchGap);
        return RectF64.FromSize(control.IsRightToLeft ? context.Bounds.Right - side : 0, 0, side, side);
    }

    /// <summary>Gets the place of what is behind the number of a fader.</summary>
    public static RectF64 GetWell(ColorPanel control, DrawContext context, int index)
    {
        var fader = control.Faders[index];
        var (sizes, scale) = (context.Theme.Sizes, control.Window!.Scale);
        var height = Visual.Round(GetWellHeight(sizes), scale);
        var width = Math.Min(context.Bounds.Width, Visual.Round(ValueWidth * sizes.TextScale, scale));
        var y = Visual.Round(fader.Position.Y + ((fader.Size.Height - height) / 2), scale);
        return RectF64.FromSize(control.IsRightToLeft ? 0 : context.Bounds.Right - width, y, width, height);
    }

    /// <summary>Draws the sign before a contrast that says whether the text can be read.</summary>
    public static void DrawSign(ColorPanel control, DrawContext context, TextBlock text, double contrast)
    {
        var side = GetIcon(context.Theme.Sizes);
        var left = control.IsRightToLeft ? text.Position.X + text.Size.Width + IconGap : text.Position.X - IconGap - side;
        var isReadable = contrast >= ColorPanel.ReadableContrast;
        context.Icon(isReadable ? Icons.Check : Icons.Warning, RectF64.FromSize(left, text.Position.Y + ((text.Size.Height - side) / 2), side, side), GetInk(control, contrast));
    }

    /// <summary>Gets the color of a contrast.</summary>
    public static ThemeColor GetInk(ColorPanel control, double contrast)
        => !control.IsEffectivelyEnabled ? ThemeColor.InkOff : double.IsNaN(contrast) ? ThemeColor.InkSoft : contrast >= ColorPanel.ReadableContrast ? ThemeColor.OkInk : ThemeColor.CautionInk;

    private static double GetIcon(ThemeSizes sizes) => sizes.SmallIcon - 1;

    private static double GetWellHeight(ThemeSizes sizes) => sizes.Control - 4;

    private static (double Top, double Line) GetTop(ColorPanel control, MeasureContext context)
    {
        var line = context.Measure(control.BlackText, LayoutConstraints.Unbounded).Natural.Height;
        _ = control.WhiteText.IsVisible ? context.Measure(control.WhiteText, LayoutConstraints.Unbounded) : default;
        return (context.Measure(control.Field, LayoutConstraints.Unbounded).Natural.Height + context.Round(ContrastTop) + line, line);
    }

    private static (double Height, double Labels, double Values) GetRow(ColorPanel control, MeasureContext context)
    {
        var scale = context.Sizes.TextScale;
        var (height, labels, values) = (GetWellHeight(context.Sizes), LabelWidth * scale, ValueWidth * scale);
        for (var i = 0; i < control.Faders.Length; i++)
        {
            labels = Math.Max(labels, context.Measure(control.Labels[i], LayoutConstraints.Unbounded).Natural.Width);
            height = Math.Max(height, context.Measure(control.Faders[i], LayoutConstraints.Unbounded).Natural.Height);
            _ = context.Measure(control.Values[i], LayoutConstraints.Unbounded);
        }

        return (context.Round(height), context.Round(labels), context.Round(values));
    }
}
