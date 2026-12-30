// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>Draws a button as a row of a list: its content stands at the start, and the chosen one has the color of a choice.</summary>
internal sealed class PlaceButton : TimbreButton
{
    public static new readonly PlaceButton Default = new();

    public override SizeHints Measure(Button control, MeasureContext context)
        => context.Content(control, new InsetsF64(8, 0), TextKind.Body).AtLeast(new SizeF64(0, context.Sizes.Row));

    public override void Arrange(Button control, ArrangeContext context)
    {
        if (control.Content is { } content)
        {
            context.Arrange(content, context.Bounds.Deflate(context.Round(new InsetsF64(8, 0))), HorizontalAlignment.Start, VerticalAlignment.Center);
        }
    }

    protected override void DrawFace(Button control, DrawContext context)
    {
        if (control.IsChecked == true)
        {
            context.Surface(context.Bounds, GetRadius(context), ThemeColor.Choice, Relief.Choice);
        }
        else if (control.IsHovered)
        {
            context.Fill(context.Bounds, GetRadius(context), ThemeColor.Hover);
        }
    }

    protected override void DrawMark(Button control, DrawContext context)
    {
    }

    protected override ThemeColor GetInk(Button control) => control.IsChecked == true || control.IsHovered ? ThemeColor.Ink : ThemeColor.InkSoft;
}
