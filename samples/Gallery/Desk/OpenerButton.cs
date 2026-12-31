// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Desk;

/// <summary>Draws a button that opens a window: a badge with a name, with little room around them.</summary>
internal sealed class OpenerButton : TimbreButton
{
    public static new readonly OpenerButton Default = new();

    public override SizeHints Measure(Button control, MeasureContext context) => context.Content(control, new InsetsF64(5, 5, 14, 5), TextKind.Body);

    public override void Arrange(Button control, ArrangeContext context)
    {
        if (control.Content is { } content)
        {
            context.Arrange(content, context.Bounds.Deflate(context.Round(new InsetsF64(5, 0, 5, 0))), HorizontalAlignment.Start, VerticalAlignment.Center);
        }
    }
}
