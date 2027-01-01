// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>A plate over a picture, which is seen through it.</summary>
internal sealed class GlassPlate : TimbrePlate
{
    public static new readonly GlassPlate Default = new();

    protected override void DrawFace(Plate control, DrawContext context)
    {
        var radius = Math.Min(context.Theme.Sizes.PlateRadius, context.Bounds.Height / 2);
        context.Fill(context.Bounds, radius, context.GetColor(ThemeColor.Plate).WithAlpha(.78));
        context.Outline(context.Bounds, radius, 1, context.GetColor(ThemeColor.Ink).WithAlpha(.12));
    }
}
