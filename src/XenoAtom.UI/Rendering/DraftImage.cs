// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws an image, and its place as a thin frame while it is not there.</summary>
public class DraftImage : TimbreImage
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftImage Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawPlace(Image control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(context.Bounds, 0, 1, ThemeColor.Line);
        if (control.Error is not null)
        {
            DrawIcon(control, context);
        }
    }
}
