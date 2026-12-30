// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws keys in frames.</summary>
public class DraftKeyCap : TimbreKeyCap
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftKeyCap Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawCap(KeyCap control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(place, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }
}
