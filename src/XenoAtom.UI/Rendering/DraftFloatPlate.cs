// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the plate of something that floats as a frame.</summary>
public class DraftFloatPlate : TimbreFloatPlate
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftFloatPlate Default { get; } = new();

    /// <inheritdoc/>
    public override void Render(FloatPlate control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(context.Bounds, ThemeColor.Float);
        context.Outline(context.Bounds, 0, 1, ThemeColor.Ink);
        context.Content(control, ThemeColor.Ink);
    }
}
