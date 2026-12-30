// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>Draws a button as a card of a fixed width, with its content at the start.</summary>
internal sealed class CardButton : TimbreButton
{
    private const double Width = 146;

    public static new readonly CardButton Default = new();

    public override SizeHints Measure(Button control, MeasureContext context)
        => context.Content(control, new InsetsF64(12, 10), TextKind.Body).AtLeast(new SizeF64(Width, context.Sizes.Control + 12));

    public override void Arrange(Button control, ArrangeContext context)
    {
        if (control.Content is { } content)
        {
            context.Arrange(content, context.Bounds.Deflate(context.Round(new InsetsF64(12, 0))), HorizontalAlignment.Start, VerticalAlignment.Center);
        }
    }
}

/// <summary>A lamp that breathes while the machine works.</summary>
internal sealed class Lamp : Visual
{
    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(context.Sizes.Lamp, context.Sizes.Lamp));

    protected override void OnRender(DrawContext context)
    {
        using (context.Pulsing(Pulse.Breathe(new Motion(TimeSpan.FromSeconds(2)), .45)))
        {
            context.Surface(context.Bounds, context.Bounds.Width / 2, ThemeColor.Signal, Relief.Live);
        }
    }
}
