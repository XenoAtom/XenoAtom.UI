// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// The size and the places of a <see cref="ColorPanel"/> for all skins, from the top to the bottom: the text with its label and the pipette, the area with the strip for the hue, the color of now
/// and from before with the contrasts, the models, the rows of a model, and the colors of the app.
/// </summary>
internal static class ColorPanelShape
{
    // For the usual size of texts.
    private const double UsualWidth = 292;
    private const double NowWidth = 48;
    private const double BeforeWidth = 28;

    private const double AreaHeight = 136;
    private const double LeastArea = 80;
    private const double Gap = 8;
    private const double LabelGap = 6;
    private const double SwatchGap = 3;
    private const double IconGap = 5;

    public static SizeHints Measure(ColorPanel control, MeasureContext context)
    {
        var scale = context.Sizes.TextScale;
        var usual = UsualWidth * scale;
        var width = Math.Min(usual, context.Constraints.MaxWidth);
        var gap = context.Round(Gap);
        var (label, field) = (MeasureAll(context, control.FormatPart), MeasureAll(context, control.Field));
        var pipette = MeasureAll(context, control.PipettePart).Natural;
        var top = Math.Max(Math.Max(label.Natural.Height, field.Natural.Height), pipette.Height);
        var strip = context.Measure(control.HueStrip, LayoutConstraints.Unbounded).Natural.Width;
        _ = context.Measure(control.Area, LayoutConstraints.Unbounded);
        var line = context.Measure(control.BlackText, LayoutConstraints.Unbounded).Natural.Height;
        _ = context.Measure(control.WhiteText, LayoutConstraints.Unbounded);
        var pair = context.Round(GetPairHeight(line, context.Sizes));
        var (black, white) = control.GetContrastWidth(context);
        var contrasts = ((NowWidth + BeforeWidth) * scale) + SwatchGap + gap + GetIcon(context.Sizes) + IconGap + Math.Max(black, white);
        var height = top + gap + context.Round(AreaHeight) + gap + pair;
        var least = Math.Max(contrasts, label.Natural.Width + LabelGap + field.Min.Width + (pipette.Width > 0 ? LabelGap + pipette.Width : 0));
        least = Math.Max(least, LeastArea + gap + strip);
        for (var i = -1; i <= 4; i++)
        {
            var hints = context.Measure(GetPart(control, i), new LayoutConstraints(width, double.PositiveInfinity));
            if (hints.Natural.Height > 0)
            {
                height += gap + context.Round(hints.Natural.Height);
                least = Math.Max(least, i is -1 or 4 ? 0 : hints.Min.Width);
            }
        }

        return new SizeHints
        {
            Min = context.RoundUp(new SizeF64(least, height)),
            Natural = context.RoundUp(new SizeF64(Math.Max(least, usual), height)),
            GrowX = 1,
            ShrinkX = 1,
        };

        static SizeHints MeasureAll(MeasureContext context, Visual part) => context.Measure(part, LayoutConstraints.Unbounded);
    }

    public static void Arrange(ColorPanel control, ArrangeContext context)
    {
        var bounds = context.Bounds;
        var (scale, gap) = (context.Sizes.TextScale, context.Round(Gap));
        var room = new LayoutConstraints(bounds.Width, double.PositiveInfinity);

        var label = context.Measure(control.FormatPart, LayoutConstraints.Unbounded).Natural;
        var field = context.Measure(control.Field, LayoutConstraints.Unbounded).Natural.Height;
        var pipette = context.Measure(control.PipettePart, LayoutConstraints.Unbounded).Natural;
        var y = context.Round(Math.Max(Math.Max(label.Height, field), pipette.Height));
        var from = Math.Min(bounds.Right, context.Round(label.Width + LabelGap));
        var button = Math.Max(from, bounds.Right - pipette.Width);
        var to = pipette.Width > 0 ? Math.Max(from, button - LabelGap) : bounds.Right;
        context.Arrange(control.FormatPart, new RectF64(0, 0, Math.Min(bounds.Right, label.Width), y), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        context.Arrange(control.Field, new RectF64(from, 0, to, y), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        context.Arrange(control.PipettePart, new RectF64(button, 0, bounds.Right, y), HorizontalAlignment.Stretch, VerticalAlignment.Center);

        y += gap;
        var (area, strip) = (context.Round(AreaHeight), context.Measure(control.HueStrip, LayoutConstraints.Unbounded).Natural.Width);
        var left = Math.Max(0, bounds.Right - strip);
        context.Arrange(control.Area, new RectF64(0, y, Math.Max(0, left - gap), y + area), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(control.HueStrip, new RectF64(left, y, bounds.Right, y + area), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);

        y += area + gap;
        var line = context.Measure(control.BlackText, LayoutConstraints.Unbounded).Natural.Height;
        var pair = context.Round(GetPairHeight(line, context.Sizes));
        var now = context.Round(NowWidth * scale) + SwatchGap;
        var before = Math.Min(bounds.Right, now + context.Round(BeforeWidth * scale));
        context.Arrange(control.BeforePart, new RectF64(Math.Min(now, before), y, before, y + pair), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        var text = Math.Min(bounds.Right, before + gap);
        if (control.IsTranslucent)
        {
            context.Arrange(control.BlackText, new RectF64(text, y, bounds.Right, y + pair), HorizontalAlignment.Start, VerticalAlignment.Center);
        }
        else
        {
            var start = Math.Min(bounds.Right, text + context.Round(GetIcon(context.Sizes) + IconGap));
            var first = y + context.Round((pair - (2 * line)) / 2);
            context.Arrange(control.BlackText, new RectF64(start, first, bounds.Right, first + line), HorizontalAlignment.Start, VerticalAlignment.Center);
            context.Arrange(control.WhiteText, new RectF64(start, first + line, bounds.Right, first + (2 * line)), HorizontalAlignment.Start, VerticalAlignment.Center);
        }

        y += pair;
        for (var i = -1; i <= 4; i++)
        {
            var part = GetPart(control, i);
            var height = context.Round(context.Measure(part, room).Natural.Height);
            y += height > 0 ? gap : 0;
            context.Arrange(part, new RectF64(0, y, bounds.Right, y + height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            y += height;
        }
    }

    /// <summary>Gets the place of the color of now, beside the one from before.</summary>
    public static RectF64 GetSwatch(ColorPanel control)
    {
        var before = control.BeforePart;
        return control.IsRightToLeft
            ? new RectF64(before.Position.X + before.Size.Width + SwatchGap, before.Position.Y, control.Size.Width, before.Position.Y + before.Size.Height)
            : new RectF64(0, before.Position.Y, Math.Max(0, before.Position.X - SwatchGap), before.Position.Y + before.Size.Height);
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

    // Below the contrasts: the models, the rows of each of them, of which all but one are empty, and the colors of the app.
    private static Visual GetPart(ColorPanel control, int index)
        => index < 0 ? control.ModelsPart : index < 4 ? control.GetRowsPart((ColorModel)index) : control.SwatchesPart;

    private static double GetIcon(ThemeSizes sizes) => sizes.SmallIcon - 1;

    // The colors are as high as the two lines beside them.
    private static double GetPairHeight(double line, ThemeSizes sizes) => Math.Max(2 * line, sizes.Control);
}
