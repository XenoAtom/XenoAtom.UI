// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>Draws a button as a round color, with a ring around the chosen one.</summary>
/// <param name="color">The color, or <see langword="null"/> for the accent of the theme itself.</param>
internal sealed class SwatchButton(ThemeColor? color) : ControlRenderer<Button>
{
    private const double Size = 18;

    public override SizeHints Measure(Button control, MeasureContext context)
    {
        // The place for a finger is larger than the color.
        var size = Math.Max(Size + 8, context.Sizes.Control);
        return new SizeHints(context.RoundUp(new SizeF64(size, size))) with { ShrinkX = 1 };
    }

    public override void Render(Button control, DrawContext context)
    {
        var center = context.Bounds.Center;
        var place = RectF64.FromSize(center.X - (Size / 2), center.Y - (Size / 2), Size, Size);
        context.Fill(place, Size / 2, color ?? (context.Theme.Mode == ThemeMode.Light ? Theme.Aubade : Theme.Nocturne)[ThemeColor.Accent]);
        if (control.IsChecked == true || control.IsHovered)
        {
            context.Outline(place.Inflate(new InsetsF64(3)), (Size / 2) + 3, 1.5, control.IsChecked == true ? ThemeColor.Ink : ThemeColor.LineStrong);
        }
    }
}
