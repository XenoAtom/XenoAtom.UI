// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="DropZone"/> with lines: a square instead of a disc, and the <see cref="DraftDropLook"/> of its skin around it.</summary>
public class DraftDropZone : TimbreDropZone
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftDropZone Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawDisc(DropZone control, DrawContext context, RectF64 place, ThemeColor disc, ThemeColor ink)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.State is DropZoneState.Over or DropZoneState.Refused or DropZoneState.Failed)
        {
            context.Fill(place, 0, disc);
        }
        else
        {
            context.Outline(place, 0, 1, ink);
        }
    }
}
