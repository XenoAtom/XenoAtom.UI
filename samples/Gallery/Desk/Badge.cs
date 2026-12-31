// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Rendering;

namespace Gallery.Desk;

/// <summary>An icon on a color, so that a kind of window is found at first sight.</summary>
internal sealed class Badge(IconData icon, Color color) : Visual
{
    private const double Side = 32;
    private const double IconSide = 18;

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(Side, Side));

    protected override void OnRender(DrawContext context)
    {
        context.Fill(context.Bounds, 9, color);
        context.Icon(icon, RectF64.FromSize((Side - IconSide) / 2, (Side - IconSide) / 2, IconSide, IconSide), Colors.White);
    }
}
