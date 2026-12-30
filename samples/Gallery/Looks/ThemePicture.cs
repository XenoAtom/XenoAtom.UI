// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>A small window in the colors of the theme that it stands in: a list, some text and the main button.</summary>
internal sealed class ThemePicture : Visual
{
    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(68, 44));

    protected override void OnRender(DrawContext context)
    {
        context.Fill(context.Bounds, 5, ThemeColor.Chassis);
        context.Fill(RectF64.FromSize(2, 2, 18, 40), 3, ThemeColor.PlateLow);
        context.Fill(RectF64.FromSize(22, 2, 44, 40), 3, ThemeColor.Plate);
        for (var i = 0; i < 4; i++)
        {
            context.Fill(RectF64.FromSize(5, 7 + (i * 6), i == 1 ? 12 : 9, 2), 1, i == 1 ? ThemeColor.Ink : ThemeColor.InkFaint);
        }

        context.Fill(RectF64.FromSize(27, 8, 18, 3), 1, ThemeColor.Ink);
        context.Fill(RectF64.FromSize(27, 15, 32, 2), 1, ThemeColor.InkFaint);
        context.Fill(RectF64.FromSize(27, 20, 26, 2), 1, ThemeColor.InkFaint);
        context.Fill(RectF64.FromSize(27, 29, 16, 8), 2, ThemeColor.Accent);
        context.Fill(RectF64.FromSize(45, 29, 14, 8), 2, ThemeColor.Key);
        context.Outline(context.Bounds, 5, 1, ThemeColor.Line);
    }
}
