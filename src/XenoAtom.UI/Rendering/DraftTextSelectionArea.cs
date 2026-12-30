// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The area for selecting of Draft.</summary>
public class DraftTextSelectionArea : TimbreTextSelectionArea
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftTextSelectionArea Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFocus(TextSelectionArea control, DrawContext context) => context.Outline(context.Bounds.Inflate(3), 0, 2, ThemeColor.Accent);
}
