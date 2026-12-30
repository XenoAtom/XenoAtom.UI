// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a switch as a frame with a square in it, which is filled while the switch is on.</summary>
public class DraftSwitch : ControlRenderer<Switch>
{
    private const int Cap = 1;

    /// <summary>Gets the renderer.</summary>
    public static DraftSwitch Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Switch control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return LabeledMark.Measure(control, context, TimbreSwitch.GetSize(context.Sizes), LabeledMark.WideGap, isMarkLast: true);
    }

    /// <inheritdoc/>
    public override void Arrange(Switch control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        LabeledMark.Arrange(control, context, TimbreSwitch.GetSize(context.Sizes).Width, LabeledMark.WideGap, isMarkLast: true);
    }

    /// <inheritdoc/>
    public override void Render(Switch control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = GetTrack(control, context);
        DrawFace(control, context, place);
        var way = control.IsOn ? place.Width - place.Height : 0;
        using (context.Moving(Cap, new PointF64(control.IsRightToLeft ? -way : way, 0), Motion.Sixteenth))
        {
            var side = place.Height - 6;
            DrawCap(control, context, RectF64.FromSize(control.IsRightToLeft ? place.Right - 3 - side : place.Left + 3, place.Top + 3, side, side));
        }

        context.Content(control, GetInk(control));
    }

    /// <summary>Draws the frame in which the square moves.</summary>
    /// <param name="control">The switch.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the frame in the control.</param>
    protected virtual void DrawFace(Switch control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled && (control.IsHovered || control.IsPressed))
        {
            context.Fill(place, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        context.Outline(place, 0, 1, !control.IsEffectivelyEnabled ? ThemeColor.Line : control.IsOn ? ThemeColor.Accent : ThemeColor.LineStrong);
    }

    /// <summary>Draws the square that says by its place whether the switch is on.</summary>
    /// <param name="control">The switch.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the square while the switch is off. The framework moves it.</param>
    protected virtual void DrawCap(Switch control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var color = !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsOn ? ThemeColor.Accent : ThemeColor.Ink;
        if (control.IsOn)
        {
            context.Fill(place, color);
        }
        else
        {
            context.Outline(place, 0, 1, color);
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(Switch control, DrawContext context) => context.Outline(GetTrack(control, context).Inflate(3), 0, 1, ThemeColor.Accent);

    /// <summary>Gets the color of the label.</summary>
    /// <param name="control">The switch.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(Switch control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff;
    }

    private static RectF64 GetTrack(Switch control, DrawContext context) => LabeledMark.GetPlace(control, context, TimbreSwitch.GetSize(context.Theme.Sizes), isMarkLast: true);
}
