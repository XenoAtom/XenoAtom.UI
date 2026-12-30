// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a line of a log. An error has a bar at the side where the text begins, and no ground.</summary>
public class DraftLogRow : TimbreLogRow
{
    private const double Bar = 3;

    /// <summary>Gets the renderer.</summary>
    public static new DraftLogRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(LogRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Line.Severity is >= LogSeverity.Warning and var severity && control.IsEffectivelyEnabled)
        {
            var bounds = context.Bounds;
            context.Fill(RectF64.FromSize(control.IsRightToLeft ? bounds.Right - Bar : 0, 0, Bar, bounds.Height), severity == LogSeverity.Warning ? ThemeColor.Caution : ThemeColor.Fault);
        }
    }

    /// <inheritdoc/>
    protected override void DrawCurrent(LogRow control, DrawContext context) => context.Outline(context.Bounds, 0, 1, ThemeColor.Accent);
}
