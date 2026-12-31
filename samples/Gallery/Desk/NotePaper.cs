// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Desk;

/// <summary>Draws a plate as a yellow paper with a stronger strip at the top.</summary>
internal sealed class NotePaper : TimbrePlate
{
    public static new readonly NotePaper Default = new();

    protected override void DrawFace(Plate control, DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, Color.Parse("#FFE48F"));
        context.Fill(RectF64.FromSize(0, 0, bounds.Width, 6), Color.Parse("#F5B93A"));
    }
}
