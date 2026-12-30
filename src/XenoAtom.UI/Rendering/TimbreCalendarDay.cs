// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a day of a month in the design system Timbre. The chosen one has the accent, and the day of now a short line below its number.</summary>
public class TimbreCalendarDay : ControlRenderer<CalendarDay>
{
    // Beside a text that is wider than a number.
    private const double Side = 4;

    private const double MarkWidth = 10;
    private const double MarkHeight = 2;
    private const double MarkSpace = 3;

    /// <summary>Gets the renderer.</summary>
    public static TimbreCalendarDay Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(CalendarDay control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return context.Measure(control.Label, context.Constraints, TextKind.Numeric).Inflate(context.Round(new InsetsF64(Side, 0))).AtLeast(context.RoundUp(new SizeF64(context.Sizes.Control, context.Sizes.Control)));
    }

    /// <inheritdoc/>
    public override void Arrange(CalendarDay control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.Label, context.Bounds, HorizontalAlignment.Center, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(CalendarDay control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        context.Draw(control.Label, GetInk(control));
        if (control.IsToday)
        {
            DrawToday(control, context);
        }
    }

    /// <summary>Draws what is behind the number: nothing while it rests.</summary>
    /// <param name="control">The day.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(CalendarDay control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.ControlRadius;
        if (control.IsChosen && control.IsEffectivelyEnabled)
        {
            context.Surface(context.Bounds, radius, ThemeColor.Accent, Relief.Selection);
        }
        else if (control.IsChosen)
        {
            context.Outline(context.Bounds, radius, 1, ThemeColor.LineStrong);
        }
        else if (control.IsEffectivelyEnabled && (control.IsHovered || control.IsPressed))
        {
            context.Fill(context.Bounds, radius, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Choice);
        }
    }

    /// <summary>Draws the mark of the day of now.</summary>
    /// <param name="control">The day.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawToday(CalendarDay control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        context.Fill(RectF64.FromSize((bounds.Width - MarkWidth) / 2, bounds.Height - MarkSpace - MarkHeight, MarkWidth, MarkHeight), MarkHeight / 2, control.IsChosen && control.IsEffectivelyEnabled ? ThemeColor.OnAccent : ThemeColor.Signal);
    }

    /// <summary>Gets the color of the number.</summary>
    /// <param name="control">The day.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(CalendarDay control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsChosen ? ThemeColor.OnAccent : control.IsInMonth ? ThemeColor.Ink : ThemeColor.InkFaint;
    }

    /// <inheritdoc/>
    /// <remarks>The days stand close to each other, so the ring is inside. On the accent it has the color of the number.</remarks>
    protected override void DrawFocus(CalendarDay control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(control.IsChosen ? context.Bounds.Deflate(2) : context.Bounds, Math.Max(0, context.Theme.Sizes.ControlRadius - (control.IsChosen ? 2 : 0)), control.IsChosen ? 1 : 2, control.IsChosen ? ThemeColor.OnAccent : ThemeColor.Accent);
    }
}
