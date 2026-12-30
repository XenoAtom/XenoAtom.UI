// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a radio button as a circle of a line, with a dot while it is chosen.</summary>
public class DraftRadioButton : ControlRenderer<RadioButton>
{
    /// <summary>Gets the renderer.</summary>
    public static DraftRadioButton Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(RadioButton control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return LabeledMark.Measure(control, context, new SizeF64(context.Sizes.Icon, context.Sizes.Icon), LabeledMark.Gap, isMarkLast: false);
    }

    /// <inheritdoc/>
    public override void Arrange(RadioButton control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        LabeledMark.Arrange(control, context, context.Sizes.Icon, LabeledMark.Gap, isMarkLast: false);
    }

    /// <inheritdoc/>
    public override void Render(RadioButton control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = GetCircle(control, context);
        DrawFace(control, context, place);
        if (control.IsOn)
        {
            DrawMark(control, context, place);
        }

        context.Content(control, GetInk(control));
    }

    /// <summary>Draws the circle without its mark.</summary>
    /// <param name="control">The radio button.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the circle in the control.</param>
    protected virtual void DrawFace(RadioButton control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled && (control.IsHovered || control.IsPressed))
        {
            context.Fill(place, place.Width / 2, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        context.Outline(place, place.Width / 2, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <summary>Draws the dot.</summary>
    /// <param name="control">The radio button.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the circle in the control.</param>
    protected virtual void DrawMark(RadioButton control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var size = place.Width / 2;
        context.Fill(RectF64.FromSize(place.Center.X - (size / 2), place.Center.Y - (size / 2), size, size), size / 2, control.IsEffectivelyEnabled ? ThemeColor.AccentInk : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(RadioButton control, DrawContext context) => context.Outline(GetCircle(control, context).Inflate(3), (context.Theme.Sizes.Icon / 2) + 3, 1, ThemeColor.Accent);

    /// <summary>Gets the color of the label.</summary>
    /// <param name="control">The radio button.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(RadioButton control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff;
    }

    private static RectF64 GetCircle(RadioButton control, DrawContext context)
        => LabeledMark.GetPlace(control, context, new SizeF64(context.Theme.Sizes.Icon, context.Theme.Sizes.Icon), isMarkLast: false);
}
