// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the dot of a property that is not the default as a square with a line around it.</summary>
public class DraftPropertyReset : TimbrePropertyReset
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftPropertyReset Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawDot(DrawContext context, RectF64 place, ThemeColor color) => context.Outline(place.Inflate(new InsetsF64(1)), 0, 1, color);
}
