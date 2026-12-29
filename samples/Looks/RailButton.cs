// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Looks;

/// <summary>Draws a button as an entry of a list, with a rail at its left. The button still does all that it does with its own renderer.</summary>
internal sealed class RailButton : ControlRenderer<Button>
{
    public static RailButton Default { get; } = new();

    public override SizeHints Measure(Button control, MeasureContext context)
        => context.Content(control, new InsetsF64(12, 0), TextKind.Body).AtLeast(new SizeF64(0, context.Sizes.Control));

    public override void Render(Button control, DrawContext context)
    {
        var bounds = context.Bounds;
        if (control.IsPressed)
        {
            context.Fill(bounds, ThemeColor.KeyDown);
        }

        context.Fill(new RectF64(bounds.Left, bounds.Top, bounds.Left + 3, bounds.Bottom), control.IsHovered ? ThemeColor.Accent : ThemeColor.Line);
        context.Content(control, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }
}
