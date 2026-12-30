// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>Draws a button around a picture, with a ring in the accent when it is chosen.</summary>
internal sealed class PictureButton : TimbreButton
{
    public static new readonly PictureButton Default = new();

    public override SizeHints Measure(Button control, MeasureContext context) => context.Content(control, new InsetsF64(4), TextKind.BodySmall);

    public override void Arrange(Button control, ArrangeContext context)
    {
        if (control.Content is { } content)
        {
            context.Arrange(content, context.Bounds.Deflate(new InsetsF64(4)), HorizontalAlignment.Center, VerticalAlignment.Top);
        }
    }

    protected override void DrawFace(Button control, DrawContext context)
    {
        if (control.IsHovered || control.IsChecked == true)
        {
            context.Surface(context.Bounds, 8, ThemeColor.Choice, Relief.Choice);
        }

        if (control.IsChecked == true)
        {
            context.Outline(context.Bounds, 8, 1.5, ThemeColor.Accent);
        }
    }

    protected override void DrawMark(Button control, DrawContext context)
    {
    }

    protected override ThemeColor GetInk(Button control) => control.IsChecked == true ? ThemeColor.Ink : ThemeColor.InkSoft;
}
