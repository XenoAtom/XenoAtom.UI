// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the header of a group in a list as a drawing: a plain area between two lines.</summary>
public class DraftListHeader : TimbreListHeader
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftListHeader Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(ListHeader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Look > ListHeaderKind.Float)
        {
            if (control.Look == ListHeaderKind.Line)
            {
                DrawLine(control, context, ThemeColor.LineStrong);
            }

            DrawHover(control, context);
            return;
        }

        var bounds = context.Bounds;
        context.Fill(bounds, ThemeColor.PlateLow);
        context.Fill(new RectF64(0, 0, bounds.Width, 1), ThemeColor.LineStrong);
        context.Fill(new RectF64(0, bounds.Height - 1, bounds.Width, bounds.Height), ThemeColor.LineStrong);
        DrawHover(control, context);
    }

    /// <inheritdoc/>
    protected override void DrawCurrent(ListHeader control, DrawContext context) => context.Outline(context.Bounds, 0, 1, ThemeColor.Accent);

    private static void DrawHover(ListHeader control, DrawContext context)
    {
        if (control is { CanClose: true, IsHovered: true })
        {
            context.Fill(context.Bounds, ThemeColor.Hover);
        }
    }
}
