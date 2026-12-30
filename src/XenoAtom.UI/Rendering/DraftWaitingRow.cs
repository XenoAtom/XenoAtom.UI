// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row whose item is on its way as an empty frame in the place of the text.</summary>
public class DraftWaitingRow : TimbreWaitingRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftWaitingRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawBar(WaitingRow control, DrawContext context, RectF64 bounds)
    {
        context.Outline(bounds, 0, 1, ThemeColor.LineStrong);
    }
}
