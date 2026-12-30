// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The size and the places of a closed <see cref="Select"/>, for both skins.</summary>
internal static class SelectShape
{
    public const double Side = 8;
    private const double Gap = 6;

    public static SizeHints Measure(Select control, MeasureContext context, TextKind kind)
    {
        var padding = context.Round(GetPadding(context.Sizes));
        var label = context.Measure(control.Label, context.Constraints.Deflate(padding), kind);
        var height = context.Style(static (ButtonStyle style) => style.Height) ?? context.Sizes.Control;
        var size = context.RoundUp(new SizeF64(control.GetWidestText(context, kind) + padding.Size.Width, Math.Max(height, context.MinSize.Height)));
        return new SizeHints
        {
            Min = new SizeF64(Math.Min(size.Width, height + padding.Size.Width), size.Height),
            Natural = size,
            ShrinkX = 1,
            Baseline = label.Baseline + ((size.Height - label.Natural.Height) / 2) ?? context.GetBaseline(size.Height),
        };
    }

    public static void Arrange(Select control, ArrangeContext context)
        => context.Arrange(control.Label, context.Bounds.Deflate(context.Round(GetPadding(context.Sizes))), HorizontalAlignment.Start, VerticalAlignment.Center);

    /// <summary>Draws the text, and the arrows at the end.</summary>
    public static void DrawContent(Select control, DrawContext context)
    {
        var isEnabled = control.IsEffectivelyEnabled;
        context.Draw(control.Label, !isEnabled ? ThemeColor.InkOff : control.ChosenIndex < 0 ? ThemeColor.InkFaint : ThemeColor.Ink);
        context.Icon(Icons.UpDown, RowShape.GetIconPlace(context, isRight: !control.IsRightToLeft), isEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
    }

    private static InsetsF64 GetPadding(ThemeSizes sizes) => new(Side, 0, Side + sizes.SmallIcon + Gap, 0);
}
