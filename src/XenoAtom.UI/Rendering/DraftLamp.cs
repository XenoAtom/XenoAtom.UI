// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a lamp as a frame with a smaller square in it when it is on.</summary>
public class DraftLamp : TimbreLamp
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftLamp Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawMark(Lamp control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(place, 0, 1, GetColor(control.State));
        if (control.State != LampState.Off)
        {
            context.Fill(place.Deflate(2), GetColor(control.State));
        }
    }
}
