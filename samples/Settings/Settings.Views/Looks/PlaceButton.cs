// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Settings.Looks;

/// <summary>Draws a button as a row of the navigation: its content begins at the start, and the present place has the color of a choice.</summary>
internal sealed class PlaceButton : TimbreButton
{
    public static new readonly PlaceButton Default = new();

    private static readonly InsetsF64 s_padding = new(8, 4);

    public override SizeHints Measure(Button control, MeasureContext context)
        => context.Content(control, s_padding, TextKind.Body).AtLeast(new SizeF64(0, context.Sizes.Row));

    public override void Arrange(Button control, ArrangeContext context)
    {
        if (control.Content is { } content)
        {
            context.Arrange(content, context.Bounds.Deflate(context.Round(s_padding)), HorizontalAlignment.Stretch, VerticalAlignment.Center);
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
