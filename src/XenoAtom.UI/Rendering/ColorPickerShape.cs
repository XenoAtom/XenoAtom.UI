// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The size and the places of a closed <see cref="ColorPicker"/>, for both skins: a swatch, the text of the color, and an arrow.</summary>
internal static class ColorPickerShape
{
    private const double Gap = 7;
    private const double ArrowGap = 6;

    public static SizeHints Measure(ColorPicker control, MeasureContext context)
    {
        var height = context.Style(static (ButtonStyle style) => style.Height) ?? context.Sizes.Control;
        var padding = context.Round(GetPadding(context.Sizes));
        var width = control.GetWidestText(context) + padding.Size.Width;
        return context.Content(control, padding, TextKind.Numeric).AtLeast(context.RoundUp(new SizeF64(width, Math.Max(height, context.MinSize.Height))));
    }

    public static void Arrange(ColorPicker control, ArrangeContext context)
        => context.Arrange(control.Label, context.Bounds.Deflate(context.Round(GetPadding(context.Sizes))), HorizontalAlignment.Start, VerticalAlignment.Center);

    /// <summary>Gets the place of the swatch, at the start.</summary>
    public static RectF64 GetSwatch(ColorPicker control, DrawContext context) => RowShape.GetIconPlace(context, isRight: control.IsRightToLeft);

    /// <summary>Draws the text, and the arrow at the end.</summary>
    public static void DrawContent(ColorPicker control, DrawContext context)
    {
        var isEnabled = control.IsEffectivelyEnabled;
        context.Draw(control.Label, isEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        context.Icon(Icons.ChevronDown, RowShape.GetIconPlace(context, isRight: !control.IsRightToLeft), isEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
    }

    private static InsetsF64 GetPadding(ThemeSizes sizes) => new(RowShape.Side + sizes.SmallIcon + Gap, 0, RowShape.Side + sizes.SmallIcon + ArrowGap, 0);
}
