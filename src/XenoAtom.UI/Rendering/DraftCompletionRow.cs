// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row in the list of an editor with square corners.</summary>
public class DraftCompletionRow : TimbreCompletionRow
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftCompletionRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(CompletionRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsCurrent || control.IsHovered)
        {
            context.Fill(context.Bounds, control.IsCurrent ? ThemeColor.Accent : ThemeColor.Hover);
        }
    }
}
