// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a plate as a frame.</summary>
public class DraftPlate : TimbrePlate
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftPlate Default { get; } = new();

    /// <inheritdoc/>
    public override void Render(Plate control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(context.Bounds, ThemeColor.Chassis);
        context.Outline(context.Bounds, 0, control.IsLit ? 2 : 1, control.IsLit ? ThemeColor.Accent : ThemeColor.Line);
        context.Content(control, context.Ink);
    }
}
