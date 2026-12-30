// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a day of a month flat and with corners. The day of now has a frame.</summary>
public class DraftCalendarDay : TimbreCalendarDay
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftCalendarDay Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(CalendarDay control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsChosen)
        {
            context.Fill(context.Bounds, control.IsEffectivelyEnabled ? ThemeColor.Accent : ThemeColor.Choice);
        }
        else if (control.IsEffectivelyEnabled && (control.IsHovered || control.IsPressed))
        {
            context.Fill(new RectF64(0, context.Bounds.Height - 2, context.Bounds.Width, context.Bounds.Height), control.IsPressed ? ThemeColor.Accent : ThemeColor.LineStrong);
        }
    }

    /// <inheritdoc/>
    protected override void DrawToday(CalendarDay control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(context.Bounds.Deflate(1), 0, 1, control.IsChosen && control.IsEffectivelyEnabled ? ThemeColor.OnAccent : ThemeColor.Signal);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(CalendarDay control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(control.IsChosen ? context.Bounds.Deflate(3) : context.Bounds, 0, control.IsChosen ? 1 : 2, control.IsChosen ? ThemeColor.OnAccent : ThemeColor.Accent);
    }
}
