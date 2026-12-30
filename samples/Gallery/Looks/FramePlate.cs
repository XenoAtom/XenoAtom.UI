// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>Draws a plate as a thin frame, for something that stands on another plate.</summary>
internal sealed class FramePlate : TimbrePlate
{
    public static new readonly FramePlate Default = new();

    protected override void DrawFace(Plate control, DrawContext context) => context.Outline(context.Bounds, context.Theme.Sizes.PlateRadius, 1, ThemeColor.Line);
}

/// <summary>Draws a plate as a place that is cut into another one, for code.</summary>
internal sealed class CodePlate : TimbrePlate
{
    public static new readonly CodePlate Default = new();

    protected override void DrawFace(Plate control, DrawContext context)
        => context.Surface(context.Bounds, context.Theme.Sizes.PlateRadius, ThemeColor.Well, Relief.Well);
}

/// <summary>A line between two parts of a plate.</summary>
internal sealed class Rule : Visual
{
    public Rule() => HorizontalAlignment = HorizontalAlignment.Stretch;

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(0, 1));

    protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, ThemeColor.Line);
}
