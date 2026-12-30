// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a button of a window as an icon that gets a frame below the pointer.</summary>
public class DraftWindowButton : TimbreWindowButton
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftWindowButton Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(WindowButton control, DrawContext context, RectF64 face)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsPressed)
        {
            context.Fill(face, ThemeColor.KeyDown);
        }

        if (control.IsPressed || control.IsHovered)
        {
            context.Outline(face, 0, 1, ThemeColor.LineStrong);
        }
    }
}
