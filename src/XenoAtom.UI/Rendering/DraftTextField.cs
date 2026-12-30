// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a field for text as a frame, with a second one inside while it has the keyboard.</summary>
public class DraftTextField : TimbreTextField
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftTextField Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(TextField control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled)
        {
            context.Fill(context.Bounds, ThemeColor.Well);
        }

        context.Outline(context.Bounds, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <inheritdoc/>
    protected override void DrawRing(TextField control, DrawContext context, ThemeColor color) => context.Outline(context.Bounds, 0, 2, color);
}
